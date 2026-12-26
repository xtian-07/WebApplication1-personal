using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Services;

namespace WebApplication1.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class LeaveRequestController : Controller
    {
        private readonly ApplicationDbContext _context;

        public LeaveRequestController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var leaveRequests = await _context.LeaveRequests
                .Include(lr => lr.Employee)
                .OrderByDescending(lr => lr.DateofStartLeave)
                .ToListAsync();

            return View(leaveRequests);
        }

        private static readonly HashSet<string> AllowedStatuses = new(StringComparer.Ordinal)
        {
            "Accepted",
            "Rejected"
        };

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SetStatus(int id, string status)
        {
            if (!AllowedStatuses.Contains(status))
            {
                return BadRequest("Invalid status value.");
            }

            var leaveRequest = await _context.LeaveRequests.FindAsync(id);
            if (leaveRequest == null)
            {
                return NotFound();
            }

            if (leaveRequest.Status != "Pending")
            {
                TempData["ErrorMessage"] = "This leave request has already been reviewed.";
                return RedirectToAction(nameof(Index));
            }

            leaveRequest.Status = status;
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Leave request {leaveRequest.LeaveRequestId} marked as {status}.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var leave = await _context.LeaveRequests.FindAsync(id);
            if (leave == null)
            {
                return NotFound();
            }
            _context.LeaveRequests.Remove(leave);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Leave request deleted.";

            return RedirectToAction(nameof(Index));
        }
    }
}