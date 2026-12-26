using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Services;

namespace WebApplication1.Areas.Employee.Controllers
{
    [Area("Employee")]
    [Authorize(Roles = "User")]
    public class PerformanceReviewController : Controller
    {
        private readonly ApplicationDbContext _context;

        public PerformanceReviewController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var reviews = await _context.PerformanceReviews
                .Include(r => r.Employee)
                .Where(r => r.Employee != null && r.Employee.UserId == userId)
                .OrderByDescending(r => r.ReviewId)
                .ToListAsync();

            return View(reviews);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Acknowledge(int id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var review = await _context.PerformanceReviews
                .Include(r => r.Employee)
                .FirstOrDefaultAsync(r => r.ReviewId == id);

            if (review == null)
            {
                return NotFound();
            }

            if (review.Employee?.UserId != userId)
            {
                return Forbid();
            }

            review.Acknowledged = true;
            await _context.SaveChangesAsync();
            TempData["Message"] = "Review acknowledged.";
            return RedirectToAction(nameof(Index));
        }
    }
}