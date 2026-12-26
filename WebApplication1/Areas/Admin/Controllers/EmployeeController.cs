using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using WebApplication1.Models;
using WebApplication1.Services;

namespace WebApplication1.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class EmployeeController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<IdentityUser> _userManager;

        public EmployeeController(ApplicationDbContext context, UserManager<IdentityUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index()
        {
            var allEmployees = await _context.Employees
                .Include(e => e.User)
                .ToListAsync();
            return View(allEmployees);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Name,Email,ContactNumber,Position")] EmployeeModel employee)
        {
            if (string.IsNullOrWhiteSpace(employee.Email))
            {
                ModelState.AddModelError(nameof(employee.Email), "Email is required.");
            }

            if (!ModelState.IsValid)
            {
                TempData["ErrorMessage"] = GetValidationMessage();
                return RedirectToAction(nameof(Index));
            }

            _context.Employees.Add(employee);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Employee added.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("Name,Email,ContactNumber,Position")] EmployeeModel model)
        {
            var employee = await _context.Employees.FindAsync(id);
            if (employee == null)
            {
                return NotFound();
            }

            if (string.IsNullOrWhiteSpace(model.Email))
            {
                ModelState.AddModelError(nameof(model.Email), "Email is required.");
            }

            if (!ModelState.IsValid)
            {
                TempData["ErrorMessage"] = GetValidationMessage();
                return RedirectToAction(nameof(Index));
            }

            employee.Name = model.Name;
            employee.Email = model.Email;
            employee.ContactNumber = model.ContactNumber;
            employee.Position = model.Position;
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Employee details updated.";
            return RedirectToAction(nameof(Index));
        }

        private string GetValidationMessage()
        {
            return string.Join(" ", ModelState.Values
                .SelectMany(value => value.Errors)
                .Select(error => error.ErrorMessage));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var employee = await _context.Employees.FindAsync(id);
            if (employee == null)
            {
                return NotFound();
            }
            var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!string.IsNullOrEmpty(employee.UserId) && employee.UserId == currentUserId)
            {
                TempData["ErrorMessage"] = "You cannot delete the account of the currently logged-in user.";
                return RedirectToAction(nameof(Index));
            }
            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                _context.Employees.Remove(employee);
                await _context.SaveChangesAsync();

                if (!string.IsNullOrEmpty(employee.UserId))
                {
                    var user = await _userManager.FindByIdAsync(employee.UserId);
                    if (user != null)
                    {
                        var result = await _userManager.DeleteAsync(user);
                        if (!result.Succeeded)
                        {
                            await transaction.RollbackAsync();
                            TempData["ErrorMessage"] = "Failed to delete the linked user account.";
                            return RedirectToAction(nameof(Index));
                        }
                    }
                }

                await transaction.CommitAsync();
                TempData["SuccessMessage"] = "Employee and linked user account deleted.";
            }
            catch (DbUpdateException)
            {
                await transaction.RollbackAsync();
                TempData["ErrorMessage"] = "Cannot delete this employee because they have related records (such as leave requests).";
            }
            return RedirectToAction(nameof(Index));
        }
    }
}