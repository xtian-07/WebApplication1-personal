using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Models;
using WebApplication1.Services;
using WebApplication1.ViewsModel;

namespace WebApplication1.Controllers
{
    [Authorize]
    public class ScheduleController : Controller
    {
        private static readonly Dictionary<string, (TimeOnly Start, TimeOnly End)> TypeHours = new()
        {
            ["Opening"] = (new TimeOnly(7, 0), new TimeOnly(13, 0)),
            ["Mid"] = (new TimeOnly(13, 0), new TimeOnly(19, 0)),
            ["Closing"] = (new TimeOnly(19, 0), new TimeOnly(1, 0))
        };

        // The Leave Request page uses "Accepted"; "Approved" is kept in case that changes.
        private static readonly string[] ApprovedStatuses = { "Accepted", "Approved" };

        private readonly ApplicationDbContext _context;

        public ScheduleController(ApplicationDbContext context)
        {
            _context = context;
        }

        // Weekly grid. Admins see every employee (optionally filtered by position).
        // Employees only ever see their own row, enforced here on the server.
        public async Task<IActionResult> Index(DateOnly? week, string? position)
        {
            var isAdmin = User.IsInRole("Admin");
            var weekStart = StartOfWeek(week ?? DateOnly.FromDateTime(DateTime.Today));
            var weekEnd = weekStart.AddDays(6);

            var employeesQuery = _context.Employees.AsQueryable();
            if (isAdmin)
            {
                if (!string.IsNullOrWhiteSpace(position))
                {
                    employeesQuery = employeesQuery.Where(e => e.Position == position);
                }
            }
            else
            {
                var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                employeesQuery = employeesQuery.Where(e => e.UserId == userId);
            }

            var employees = await employeesQuery.OrderBy(e => e.Name).ToListAsync();
            var ids = employees.Select(e => e.EmployeeId).ToList();

            var shifts = await _context.Shifts
                .Include(s => s.Employee)
                .Where(s => ids.Contains(s.EmployeeId) && s.ShiftDate >= weekStart && s.ShiftDate <= weekEnd)
                .OrderBy(s => s.ShiftDate)
                .ThenBy(s => s.StartTime)
                .ToListAsync();

            // Approved leave overlapping this week, shown as "On leave" in the grid.
            var leaves = await _context.LeaveRequests
                .Where(l => ids.Contains(l.EmployeeId)
                            && ApprovedStatuses.Contains(l.Status)
                            && l.DateofStartLeave <= weekEnd
                            && l.DateofEndLeave >= weekStart)
                .ToListAsync();

            var model = new ScheduleWeekViewModel
            {
                WeekStart = weekStart,
                Days = Enumerable.Range(0, 7).Select(i => weekStart.AddDays(i)).ToList(),
                Shifts = shifts,
                IsAdmin = isAdmin,
                Position = position,
                Rows = employees.Select(e => new ScheduleWeekRow
                {
                    Employee = e,
                    Shifts = shifts.Where(s => s.EmployeeId == e.EmployeeId).ToList(),
                    Leaves = leaves.Where(l => l.EmployeeId == e.EmployeeId).ToList()
                }).ToList()
            };

            if (isAdmin)
            {
                model.Positions = await _context.Employees
                    .Where(e => e.Position != "")
                    .Select(e => e.Position)
                    .Distinct()
                    .OrderBy(p => p)
                    .ToListAsync();
            }

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> AssignEmployee(int id, int employeeId)
        {
            var shift = await _context.Shifts.FindAsync(id);
            if (shift == null)
            {
                return NotFound();
            }

            var model = new ShiftModel
            {
                ShiftId = shift.ShiftId,
                EmployeeId = employeeId,
                ShiftDate = shift.ShiftDate,
                ShiftType = shift.ShiftType,
                StartTime = shift.StartTime,
                EndTime = shift.EndTime
            };

            await ValidateShift(model);
            if (!ModelState.IsValid)
            {
                TempData["ErrorMessage"] = GetModelErrors();
                return RedirectToAction(nameof(Index), new { week = shift.ShiftDate.ToString("yyyy-MM-dd") });
            }

            shift.EmployeeId = employeeId;
            await _context.SaveChangesAsync();

            TempData["Message"] = "Employee assigned to shift.";
            return RedirectToAction(nameof(Index), new { week = shift.ShiftDate.ToString("yyyy-MM-dd") });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> CreateFromGrid(int employeeId, DateOnly shiftDate, string shiftType)
        {
            if (string.IsNullOrWhiteSpace(shiftType) || !TypeHours.TryGetValue(shiftType, out var hours))
            {
                return BadRequest("Invalid shift type.");
            }

            var model = new ShiftModel
            {
                EmployeeId = employeeId,
                ShiftDate = shiftDate,
                ShiftType = shiftType,
                StartTime = hours.Start,
                EndTime = hours.End
            };

            await ValidateShift(model);

            if (!ModelState.IsValid)
            {
                TempData["ErrorMessage"] = GetModelErrors();
                return RedirectToAction(nameof(Index), new { week = model.ShiftDate.ToString("yyyy-MM-dd") });
            }

            _context.Shifts.Add(model);
            await _context.SaveChangesAsync();

            TempData["Message"] = "Shift added.";
            return RedirectToAction(nameof(Index), new { week = model.ShiftDate.ToString("yyyy-MM-dd") });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Delete(int id)
        {
            var shift = await _context.Shifts.FindAsync(id);
            if (shift == null)
            {
                return NotFound();
            }

            var week = shift.ShiftDate.ToString("yyyy-MM-dd");
            _context.Shifts.Remove(shift);
            await _context.SaveChangesAsync();

            TempData["Message"] = "Shift removed.";
            return RedirectToAction(nameof(Index), new { week });
        }

        // The business rules from the FSD: valid times, no overlapping shifts
        // for the same employee, and no shift on a day of approved leave.
        private async Task ValidateShift(ShiftModel model)
        {
            EmployeeModel? employee = null;
            if (model.EmployeeId > 0)
            {
                employee = await _context.Employees.FindAsync(model.EmployeeId);
                if (employee == null)
                {
                    ModelState.AddModelError(nameof(model.EmployeeId), "Choose an employee from the list.");
                }
            }
            else
            {
                ModelState.AddModelError(nameof(model.EmployeeId), "Choose an employee from the list.");
            }

            var dateOk = model.ShiftDate != default;
            if (!dateOk)
            {
                ModelState.AddModelError(nameof(model.ShiftDate), "Choose a date.");
            }

            var overnight = model.EndTime < model.StartTime;
            var timesOk = model.EndTime > model.StartTime
                || (model.ShiftType == "Closing" && overnight);
            if (!timesOk)
            {
                ModelState.AddModelError(nameof(model.EndTime), "The end time must be after the start time.");
            }

            if (employee == null || !dateOk)
            {
                return;
            }

            if (timesOk)
            {
                var alreadyAssigned = await _context.Shifts.AnyAsync(s =>
                    s.EmployeeId == model.EmployeeId
                    && s.ShiftDate == model.ShiftDate
                    && s.ShiftType == model.ShiftType
                    && s.ShiftId != model.ShiftId);

                if (alreadyAssigned)
                {
                    ModelState.AddModelError(nameof(model.EmployeeId),
                        $"{employee.Name} is already assigned to the {model.ShiftType} shift on {model.ShiftDate:MMM d, yyyy}.");
                }

                var existingShifts = await _context.Shifts
                    .Where(s =>
                    s.EmployeeId == model.EmployeeId
                    && s.ShiftId != model.ShiftId
                    && s.ShiftType != model.ShiftType
                    && s.ShiftDate >= model.ShiftDate.AddDays(-1)
                    && s.ShiftDate <= model.ShiftDate.AddDays(1))
                    .ToListAsync();

                var start = model.ShiftDate.ToDateTime(model.StartTime);
                var endDate = overnight ? model.ShiftDate.AddDays(1) : model.ShiftDate;
                var end = endDate.ToDateTime(model.EndTime);
                var overlaps = existingShifts.Any(shift =>
                {
                    var existingStart = shift.ShiftDate.ToDateTime(shift.StartTime);
                    var existingEndDate = shift.EndTime < shift.StartTime
                        ? shift.ShiftDate.AddDays(1)
                        : shift.ShiftDate;
                    var existingEnd = existingEndDate.ToDateTime(shift.EndTime);
                    return existingStart < end && start < existingEnd;
                });

                if (overlaps)
                {
                    ModelState.AddModelError(nameof(model.StartTime),
                        $"{employee.Name} already has a shift that overlaps these hours on {model.ShiftDate:MMM d, yyyy}.");
                }
            }

            var leaveEndDate = overnight ? model.ShiftDate.AddDays(1) : model.ShiftDate;
            var onLeave = await _context.LeaveRequests.AnyAsync(l =>
                l.EmployeeId == model.EmployeeId
                && ApprovedStatuses.Contains(l.Status)
                && l.DateofStartLeave <= leaveEndDate
                && l.DateofEndLeave >= model.ShiftDate);

            if (onLeave)
            {
                ModelState.AddModelError(nameof(model.ShiftDate),
                    $"{employee.Name} is on approved leave on {model.ShiftDate:MMM d, yyyy}.");
            }
        }

        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> AvailableEmployees(DateOnly date, string shiftType)
        {
            if (date == default || string.IsNullOrWhiteSpace(shiftType) || !TypeHours.ContainsKey(shiftType))
            {
                return BadRequest("Choose a valid date and shift type.");
            }

            var employees = await GetAvailableEmployees(date, GetShiftEndDate(date, shiftType));
            return Json(employees.Select(e => new
            {
                e.EmployeeId,
                Label = string.IsNullOrWhiteSpace(e.Position) ? e.Name : $"{e.Name} ({e.Position})"
            }));
        }

        private Task<List<EmployeeModel>> GetAvailableEmployees(DateOnly date, DateOnly shiftEndDate)
        {
            return _context.Employees
                .Where(e => !_context.LeaveRequests.Any(l =>
                    l.EmployeeId == e.EmployeeId
                    && ApprovedStatuses.Contains(l.Status)
                    && l.DateofStartLeave <= shiftEndDate
                    && l.DateofEndLeave >= date))
                .OrderBy(e => e.Name)
                .ToListAsync();
        }

        private static DateOnly GetShiftEndDate(DateOnly date, string shiftType)
        {
            var hours = TypeHours[shiftType];
            return hours.End < hours.Start ? date.AddDays(1) : date;
        }

        private string GetModelErrors()
        {
            return string.Join(" ", ModelState.Values
                .SelectMany(value => value.Errors)
                .Select(error => error.ErrorMessage));
        }

        // The week starts on Monday.
        private static DateOnly StartOfWeek(DateOnly date)
        {
            var diff = ((int)date.DayOfWeek + 6) % 7;
            return date.AddDays(-diff);
        }
    }
}