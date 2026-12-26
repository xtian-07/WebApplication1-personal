using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Models;
using WebApplication1.Services;

namespace WebApplication1.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class PerformanceReviewController : Controller
    {
        private readonly ApplicationDbContext _context;

        public PerformanceReviewController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index(int? employeeId)
        {
            var query = _context.PerformanceReviews
                .Include(r => r.Employee)
                .AsQueryable();

            if (employeeId.HasValue)
            {
                query = query.Where(r => r.EmployeeId == employeeId.Value);
            }

            await LoadEmployees(employeeId);

            var reviews = await query
                .OrderByDescending(r => r.CreatedAt)
                .ThenByDescending(r => r.ReviewId)
                .ToListAsync();
            return View(reviews);
        }

        [HttpGet]
        public async Task<IActionResult> Create()
        {
            await LoadEmployees();
            return View(new PerformanceReviewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("EmployeeId,Rating,Review")] PerformanceReviewModel model)
        {
            if (model.EmployeeId > 0 &&
                !await _context.Employees.AnyAsync(e => e.EmployeeId == model.EmployeeId))
            {
                ModelState.AddModelError(nameof(model.EmployeeId), "Choose an employee from the list.");
            }

            if (!ModelState.IsValid)
            {
                await LoadEmployees(model.EmployeeId);
                return View(model);
            }

            model.CreatedAt = DateTime.Now;
            model.Acknowledged = false;
            _context.PerformanceReviews.Add(model);
            await _context.SaveChangesAsync();

            TempData["Message"] = "Review saved.";
            return RedirectToAction(nameof(Index));
        }

        private async Task LoadEmployees(int? selectedId = null)
        {
            var employees = await _context.Employees.OrderBy(e => e.Name).ToListAsync();
            ViewBag.Employees = new SelectList(employees, "EmployeeId", "Name", selectedId);
        }
    }
}