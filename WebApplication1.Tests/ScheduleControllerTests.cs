using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Moq;
using WebApplication1.Controllers;
using WebApplication1.Models;
using WebApplication1.Services;
using WebApplication1.ViewsModel;
using Xunit;

namespace WebApplication1.Tests;

public class ScheduleControllerTests
{
    private static ApplicationDbContext CreateInMemoryContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        return new ApplicationDbContext(options);
    }

    private static ScheduleController CreateController(
        ApplicationDbContext context,
        string userId = "user-123",
        string role = "User")
    {
        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, userId),
                new Claim(ClaimTypes.Role, role)
            ], "TestAuth"))
        };

        var tempDataProvider = new Mock<ITempDataProvider>();
        return new ScheduleController(context)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
            TempData = new TempDataDictionary(httpContext, tempDataProvider.Object)
        };
    }

    private static EmployeeModel SeedEmployee(
        ApplicationDbContext context,
        int employeeId,
        string userId,
        string name,
        string position = "Barista")
    {
        var employee = new EmployeeModel
        {
            EmployeeId = employeeId,
            Name = name,
            Address = "Sampaloc, Manila",
            Email = $"{name.Replace(" ", ".").ToLowerInvariant()}@example.com",
            ContactNumber = "09171234567",
            Position = position,
            UserId = userId
        };

        context.Employees.Add(employee);
        return employee;
    }

    [Fact]
    public async Task Index_NonAdminUser_ReturnsOnlyOwnEmployeeRow()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        var emp1 = SeedEmployee(context, employeeId: 1, userId: "user-123", name: "Geneva Cabutotan", position: "Barista");
        var emp2 = SeedEmployee(context, employeeId: 2, userId: "user-999", name: "Other Staff", position: "Admin/Manager");

        var monday = new DateOnly(2026, 5, 4);
        context.Shifts.AddRange(
            new ShiftModel
            {
                ShiftId = 1,
                EmployeeId = emp1.EmployeeId,
                Employee = emp1,
                ShiftDate = monday,
                ShiftType = "Opening",
                StartTime = new TimeOnly(7, 0),
                EndTime = new TimeOnly(13, 0)
            },
            new ShiftModel
            {
                ShiftId = 2,
                EmployeeId = emp2.EmployeeId,
                Employee = emp2,
                ShiftDate = monday,
                ShiftType = "Mid",
                StartTime = new TimeOnly(13, 0),
                EndTime = new TimeOnly(19, 0)
            }
        );
        await context.SaveChangesAsync();

        var controller = CreateController(context, userId: "user-123", role: "User");

        // Act
        var result = await controller.Index(monday, position: "Admin/Manager");

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<ScheduleWeekViewModel>(viewResult.Model);
        Assert.False(model.IsAdmin);
        Assert.Equal(monday, model.WeekStart);
        Assert.Single(model.Rows);
        Assert.Equal(1, model.Rows[0].Employee.EmployeeId);
    }

    [Fact]
    public async Task Index_AdminUser_FiltersByPositionAndPopulatesPositions()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        SeedEmployee(context, employeeId: 1, userId: "user-1", name: "Alice", position: "Barista");
        SeedEmployee(context, employeeId: 2, userId: "user-2", name: "Bob", position: "Admin/Manager");
        await context.SaveChangesAsync();

        var controller = CreateController(context, userId: "admin-1", role: "Admin");
        var monday = new DateOnly(2026, 5, 4);

        // Act
        var result = await controller.Index(monday, position: "Barista");

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<ScheduleWeekViewModel>(viewResult.Model);
        Assert.True(model.IsAdmin);
        Assert.Single(model.Rows);
        Assert.Equal("Alice", model.Rows[0].Employee.Name);
        Assert.Contains("Barista", model.Positions);
        Assert.Contains("Admin/Manager", model.Positions);
    }

    [Fact]
    public async Task CreateFromGrid_InvalidShiftType_ReturnsBadRequest()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        var controller = CreateController(context, userId: "admin-1", role: "Admin");

        // Act
        var result = await controller.CreateFromGrid(1, new DateOnly(2026, 5, 4), "Graveyard");

        // Assert
        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("Invalid shift type.", badRequest.Value);
    }

    [Fact]
    public async Task CreateFromGrid_ValidClosingShift_SavesOvernightHoursAndRedirectsToWeek()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        SeedEmployee(context, employeeId: 1, userId: "user-123", name: "Geneva Cabutotan");
        await context.SaveChangesAsync();

        var controller = CreateController(context, userId: "admin-1", role: "Admin");
        var shiftDate = new DateOnly(2026, 5, 6);

        // Act
        var result = await controller.CreateFromGrid(1, shiftDate, "Closing");

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(ScheduleController.Index), redirectResult.ActionName);
        Assert.Equal("2026-05-06", redirectResult.RouteValues?["week"]);
        Assert.Equal("Shift added.", controller.TempData["Message"]);

        var saved = await context.Shifts.SingleAsync();
        Assert.Equal("Closing", saved.ShiftType);
        Assert.Equal(new TimeOnly(19, 0), saved.StartTime);
        Assert.Equal(new TimeOnly(1, 0), saved.EndTime);
    }

    [Fact]
    public async Task CreateFromGrid_EmployeeOnApprovedLeave_DoesNotAddShiftAndSetsErrorTempData()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        SeedEmployee(context, employeeId: 1, userId: "user-123", name: "Geneva Cabutotan");
        context.LeaveRequests.Add(new LeaveRequestModel
        {
            LeaveRequestId = 1,
            EmployeeId = 1,
            TypeofLeave = "Vacation Leave",
            DateofStartLeave = new DateOnly(2026, 5, 5),
            DateofEndLeave = new DateOnly(2026, 5, 7),
            Status = "Accepted"
        });
        await context.SaveChangesAsync();

        var controller = CreateController(context, userId: "admin-1", role: "Admin");
        var shiftDate = new DateOnly(2026, 5, 6);

        // Act
        var result = await controller.CreateFromGrid(1, shiftDate, "Opening");

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(ScheduleController.Index), redirectResult.ActionName);
        Assert.Equal(0, await context.Shifts.CountAsync());
        Assert.NotNull(controller.TempData["ErrorMessage"]);
    }

    [Fact]
    public async Task AssignEmployee_ValidShiftAndEmployee_UpdatesEmployeeIdAndRedirects()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        var emp1 = SeedEmployee(context, employeeId: 1, userId: "user-1", name: "Alice");
        var emp2 = SeedEmployee(context, employeeId: 2, userId: "user-2", name: "Bob");
        context.Shifts.Add(new ShiftModel
        {
            ShiftId = 10,
            EmployeeId = emp1.EmployeeId,
            ShiftDate = new DateOnly(2026, 5, 5),
            ShiftType = "Opening",
            StartTime = new TimeOnly(7, 0),
            EndTime = new TimeOnly(13, 0)
        });
        await context.SaveChangesAsync();

        var controller = CreateController(context, userId: "admin-1", role: "Admin");

        // Act
        var result = await controller.AssignEmployee(id: 10, employeeId: emp2.EmployeeId);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(ScheduleController.Index), redirectResult.ActionName);
        Assert.Equal("Employee assigned to shift.", controller.TempData["Message"]);

        var updated = await context.Shifts.FindAsync(10);
        Assert.NotNull(updated);
        Assert.Equal(2, updated.EmployeeId);
    }

    [Fact]
    public async Task Delete_ExistingShift_RemovesShiftAndRedirectsToShiftWeek()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        SeedEmployee(context, employeeId: 1, userId: "user-1", name: "Alice");
        context.Shifts.Add(new ShiftModel
        {
            ShiftId = 20,
            EmployeeId = 1,
            ShiftDate = new DateOnly(2026, 5, 8),
            ShiftType = "Mid",
            StartTime = new TimeOnly(13, 0),
            EndTime = new TimeOnly(19, 0)
        });
        await context.SaveChangesAsync();

        var controller = CreateController(context, userId: "admin-1", role: "Admin");

        // Act
        var result = await controller.Delete(20);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(ScheduleController.Index), redirectResult.ActionName);
        Assert.Equal("2026-05-08", redirectResult.RouteValues?["week"]);
        Assert.Equal("Shift removed.", controller.TempData["Message"]);
        Assert.Equal(0, await context.Shifts.CountAsync());
    }
}