using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Services;
using WebApplication1.ViewsModel;

namespace WebApplication1.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class HomeController : Controller
    {
        private static readonly string[] ApprovedStatuses = { "Accepted", "Approved" };

        private readonly ApplicationDbContext _context;

        public HomeController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var today = DateOnly.FromDateTime(DateTime.Today);
            var weekStart = StartOfWeek(today);
            var weekEnd = weekStart.AddDays(6);

            var pendingLeaveRequests = await _context.LeaveRequests
                .Include(l => l.Employee)
                .Where(l => l.Status == "Pending")
                .OrderBy(l => l.Employee!.Name)
                .ThenBy(l => l.DateofStartLeave)
                .ToListAsync();

            var employeesOnLeave = await _context.LeaveRequests
                .Include(l => l.Employee)
                .Where(l => ApprovedStatuses.Contains(l.Status)
                            && l.DateofStartLeave <= today
                            && l.DateofEndLeave >= today)
                .OrderBy(l => l.Employee!.Name)
                .ToListAsync();

            var employees = await _context.Employees
                .Select(e => new { e.EmployeeId, e.Name })
                .ToListAsync();
            var reviewScores = await _context.PerformanceReviews
                .GroupBy(r => r.EmployeeId)
                .Select(g => new
                {
                    EmployeeId = g.Key,
                    AverageScore = (double?)g.Average(r => r.Rating)
                })
                .ToDictionaryAsync(r => r.EmployeeId, r => r.AverageScore);

            var model = new AdminDashboardViewModel
            {
                AdminName = User.Identity?.Name ?? string.Empty,
                PendingRequests = pendingLeaveRequests.Count,
                PendingLeaveRequests = pendingLeaveRequests,
                EmployeesOnLeaveToday = employeesOnLeave
                    .GroupBy(l => l.EmployeeId)
                    .Select(g => g.First())
                    .ToList(),
                ThisWeeksShifts = await _context.Shifts
                    .Include(s => s.Employee)
                    .Where(s => s.ShiftDate >= weekStart && s.ShiftDate <= weekEnd)
                    .OrderBy(s => s.ShiftDate)
                    .ThenBy(s => s.StartTime)
                    .ToListAsync(),
                Days = Enumerable.Range(0, 7).Select(i => weekStart.AddDays(i)).ToList(),
                TopEmployees = employees
                    .Select(e => new AdminDashboardEmployeeViewModel
                    {
                        Name = e.Name,
                        AverageScore = reviewScores.GetValueOrDefault(e.EmployeeId)
                    })
                    .OrderByDescending(e => e.AverageScore.HasValue)
                    .ThenByDescending(e => e.AverageScore)
                    .ThenBy(e => e.Name)
                    .Take(5)
                    .ToList()
            };
            model.OnLeaveToday = model.EmployeesOnLeaveToday.Count;

            return View(model);
        }

        private static DateOnly StartOfWeek(DateOnly date)
        {
            var diff = ((int)date.DayOfWeek + 6) % 7;
            return date.AddDays(-diff);
        }
    }
}
