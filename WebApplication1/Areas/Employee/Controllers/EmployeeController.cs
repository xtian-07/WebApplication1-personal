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
    public class EmployeeController : Controller
    {
        private readonly ApplicationDbContext _context;

        public EmployeeController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var currentEmployee = await _context.Employees
                .Include(e => e.User)
                .FirstOrDefaultAsync(e => e.UserId == userId);

            return View("EmployeeOnly", currentEmployee);
        }

        [HttpGet]
        public IActionResult Create()
        {
            return View(new EmployeeDto());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(EmployeeDto employeeDto)
        {
            if (!ModelState.IsValid)
            {
                return View(employeeDto);
            }

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var employee = new EmployeeModel
            {
                Name = employeeDto.Name,
                Email = employeeDto.Email,
                ContactNumber = employeeDto.ContactNumber,
                Position = employeeDto.Position,
                UserId = userId
            };

            _context.Employees.Add(employee);
            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var employee = await _context.Employees
                .Include(e => e.User)
                .FirstOrDefaultAsync(e => e.EmployeeId == id);
            if (employee == null)
            {
                return NotFound();
            }

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (employee.UserId != userId)
            {
                return Forbid();
            }

            var employeeDto = new EmployeeDto
            {
                Name = employee.Name,
                Email = employee.Email ?? employee.User?.Email ?? string.Empty,
                ContactNumber = employee.ContactNumber,
                Position = employee.Position
            };

            return View(employeeDto);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, EmployeeDto employeeDto)
        {
            var employee = await _context.Employees.FindAsync(id);
            if (employee == null)
            {
                return NotFound();
            }

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (employee.UserId != userId)
            {
                return Forbid();
            }

            if (!ModelState.IsValid)
            {
                return View(employeeDto);
            }

            employee.Name = employeeDto.Name;
            employee.Email = employeeDto.Email;
            employee.ContactNumber = employeeDto.ContactNumber;
            employee.Position = employeeDto.Position;

            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }
    }
}