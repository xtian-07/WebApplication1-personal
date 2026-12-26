using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using WebApplication1.Dto;
using WebApplication1.Models;
using WebApplication1.Services;

namespace WebApplication1.Areas.Employee.Controllers
{
    [Area("Employee")]
    [Authorize(Roles = "User")]
    public class LeaveRequestController : Controller
    {
        private readonly ApplicationDbContext _context;

        public LeaveRequestController(ApplicationDbContext context)
        {
            _context = context;
        }

        [Authorize]
        public async Task<IActionResult> Index()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var leaveRequests = await _context.LeaveRequests
                .Include(lr => lr.Employee)
                .Where(lr => lr.Employee != null && lr.Employee.UserId == userId)
                .OrderByDescending(lr => lr.DateofStartLeave)
                .ToListAsync();

            return View(leaveRequests);
        }

        [Authorize]
        [HttpGet]
        public async Task<IActionResult> Create()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var employee = await _context.Employees.FirstOrDefaultAsync(e => e.UserId == userId);

            if (employee == null)
            {
                TempData["Error"] = "No employee profile is linked to your account yet.";
                return RedirectToAction("Index", "Home", new { area = "" });
            }

            return View(new LeaveRequestDto());
        }

        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(LeaveRequestDto dto)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var employee = await _context.Employees.FirstOrDefaultAsync(e => e.UserId == userId);

            if (employee == null)
            {
                ModelState.AddModelError(string.Empty, "No employee profile is linked to your account.");
            }

            if (!ModelState.IsValid)
            {
                return View(dto);
            }

            var leaveRequest = new LeaveRequestModel
            {
                TypeofLeave = dto.TypeofLeave,
                DateofStartLeave = dto.DateofStart,
                DateofEndLeave = dto.DateofEnd,
                Status = "Pending",
                EmployeeId = employee!.EmployeeId
            };

            _context.LeaveRequests.Add(leaveRequest);
            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }


        

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var leave = await _context.LeaveRequests
                .Include(lr => lr.Employee)
                .FirstOrDefaultAsync(lr => lr.LeaveRequestId == id);

            if (leave == null) return NotFound();
            if (leave.Employee?.UserId != userId) return Forbid();

            if (leave.Status != "Pending")
            {
                TempData["ErrorMessage"] = $"This leave request is already {leave.Status} and cannot be deleted.";
                return RedirectToAction(nameof(Index));
            }

            _context.LeaveRequests.Remove(leave);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Leave request deleted.";
            return RedirectToAction(nameof(Index));
        }


        [Authorize]
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var leave = await _context.LeaveRequests
                .Include(lr => lr.Employee)
                .FirstOrDefaultAsync(lr => lr.LeaveRequestId == id);

            if (leave == null)
            {
                return NotFound();
            }

            var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (leave.Employee?.UserId != currentUserId)
            {
                return Forbid();
            }

            if (leave.Status == "Accepted" || leave.Status == "Rejected")
            {
                TempData["ErrorMessage"] = $"This leave request is already {leave.Status} and cannot be edited.";
                return RedirectToAction(nameof(Index));
            }

            var leaveRequestDto = new LeaveRequestDto
            {
                TypeofLeave = leave.TypeofLeave,
                DateofStart = leave.DateofStartLeave,
                DateofEnd = leave.DateofEndLeave,
            };

            return View(leaveRequestDto);
        }

        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, LeaveRequestDto leaveRequestDto)
        {
            if (!ModelState.IsValid)
            {
                return View(leaveRequestDto);
            }

            var leave = await _context.LeaveRequests
                .Include(lr => lr.Employee)
                .FirstOrDefaultAsync(lr => lr.LeaveRequestId == id);

            if (leave == null)
            {
                return NotFound();
            }

            var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (leave.Employee?.UserId != currentUserId)
            {
                return Forbid();
            }

            if (leave.Status == "Accepted" || leave.Status == "Rejected")
            {
                TempData["ErrorMessage"] = $"This leave request is already {leave.Status} and cannot be edited.";
                return RedirectToAction(nameof(Index));
            }

            leave.TypeofLeave = leaveRequestDto.TypeofLeave;
            leave.DateofStartLeave = leaveRequestDto.DateofStart;
            leave.DateofEndLeave = leaveRequestDto.DateofEnd;

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Leave request updated.";
            return RedirectToAction(nameof(Index));
        }
    }
}