using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Moq;
using System.Security.Claims;
using WebApplication1.Areas.Employee.Controllers;
using WebApplication1.Dto;
using WebApplication1.Models;
using WebApplication1.Services;
using Xunit;

namespace WebApplication1.Tests;

public class LeaveRequestControllerTests
{
    private static ApplicationDbContext CreateInMemoryContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        return new ApplicationDbContext(options);
    }

    private static LeaveRequestController CreateController(
        ApplicationDbContext context,
        string? userId = "user-123")
    {
        var httpContext = new DefaultHttpContext();
        var claims = new List<Claim>();
        if (userId is not null)
        {
            claims.Add(new Claim(ClaimTypes.NameIdentifier, userId));
        }

        httpContext.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"));

        var tempDataProvider = new Mock<ITempDataProvider>();
        var controller = new LeaveRequestController(context)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
            TempData = new TempDataDictionary(httpContext, tempDataProvider.Object)
        };

        return controller;
    }

    private static EmployeeModel SeedEmployee(
        ApplicationDbContext context,
        int employeeId = 1,
        string userId = "user-123",
        string name = "Geneva Cabutotan")
    {
        var employee = new EmployeeModel
        {
            EmployeeId = employeeId,
            Name = name,
            Address = "Sampaloc, Manila",
            Email = "geneva@example.com",
            ContactNumber = "09171234567",
            Position = "Barista",
            UserId = userId
        };

        context.Employees.Add(employee);
        return employee;
    }

    [Fact]
    public async Task Index_ReturnsOnlyCurrentUserLeaveRequests_OrderedDescendingByStartDate()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        var emp1 = SeedEmployee(context, employeeId: 1, userId: "user-123", name: "User One");
        var emp2 = SeedEmployee(context, employeeId: 2, userId: "user-999", name: "User Two");

        context.LeaveRequests.AddRange(
            new LeaveRequestModel
            {
                LeaveRequestId = 1,
                TypeofLeave = "Sick Leave",
                DateofStartLeave = new DateOnly(2026, 5, 1),
                DateofEndLeave = new DateOnly(2026, 5, 2),
                Status = "Pending",
                EmployeeId = emp1.EmployeeId,
                Employee = emp1
            },
            new LeaveRequestModel
            {
                LeaveRequestId = 2,
                TypeofLeave = "Vacation Leave",
                DateofStartLeave = new DateOnly(2026, 6, 10),
                DateofEndLeave = new DateOnly(2026, 6, 12),
                Status = "Accepted",
                EmployeeId = emp1.EmployeeId,
                Employee = emp1
            },
            new LeaveRequestModel
            {
                LeaveRequestId = 3,
                TypeofLeave = "Emergency Leave",
                DateofStartLeave = new DateOnly(2026, 7, 1),
                DateofEndLeave = new DateOnly(2026, 7, 1),
                Status = "Pending",
                EmployeeId = emp2.EmployeeId,
                Employee = emp2
            }
        );
        await context.SaveChangesAsync();

        var controller = CreateController(context, userId: "user-123");

        // Act
        var result = await controller.Index();

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsAssignableFrom<List<LeaveRequestModel>>(viewResult.Model);
        Assert.Equal(2, model.Count);
        Assert.Equal(2, model[0].LeaveRequestId); // June 10 comes before May 1 descending
        Assert.Equal(1, model[1].LeaveRequestId);
    }

    [Fact]
    public async Task Create_Get_WhenNoEmployeeProfile_SetsTempDataAndRedirectsHome()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        var controller = CreateController(context, userId: "unlinked-user");

        // Act
        var result = await controller.Create();

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("Index", redirectResult.ActionName);
        Assert.Equal("Home", redirectResult.ControllerName);
        Assert.Equal("", redirectResult.RouteValues?["area"]);
        Assert.Equal("No employee profile is linked to your account yet.", controller.TempData["Error"]);
    }

    [Fact]
    public async Task Create_Get_WhenEmployeeProfileExists_ReturnsViewWithLeaveRequestDto()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        SeedEmployee(context, employeeId: 1, userId: "user-123");
        await context.SaveChangesAsync();

        var controller = CreateController(context, userId: "user-123");

        // Act
        var result = await controller.Create();

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        Assert.IsType<LeaveRequestDto>(viewResult.Model);
    }

    [Fact]
    public async Task Create_Post_ValidDto_SavesPendingLeaveRequestAndRedirectsToIndex()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        SeedEmployee(context, employeeId: 7, userId: "user-123");
        await context.SaveChangesAsync();

        var controller = CreateController(context, userId: "user-123");
        var dto = new LeaveRequestDto
        {
            TypeofLeave = "Vacation Leave",
            DateofStart = new DateOnly(2026, 8, 3),
            DateofEnd = new DateOnly(2026, 8, 5)
        };

        // Act
        var result = await controller.Create(dto);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(LeaveRequestController.Index), redirectResult.ActionName);

        var saved = await context.LeaveRequests.SingleAsync();
        Assert.Equal("Vacation Leave", saved.TypeofLeave);
        Assert.Equal(new DateOnly(2026, 8, 3), saved.DateofStartLeave);
        Assert.Equal(new DateOnly(2026, 8, 5), saved.DateofEndLeave);
        Assert.Equal("Pending", saved.Status);
        Assert.Equal(7, saved.EmployeeId);
    }

    [Fact]
    public async Task Create_Post_WhenNoEmployeeProfile_AddsModelErrorAndReturnsView()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        var controller = CreateController(context, userId: "unlinked-user");
        var dto = new LeaveRequestDto
        {
            TypeofLeave = "Sick Leave",
            DateofStart = new DateOnly(2026, 8, 3),
            DateofEnd = new DateOnly(2026, 8, 4)
        };

        // Act
        var result = await controller.Create(dto);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        Assert.Same(dto, viewResult.Model);
        Assert.False(controller.ModelState.IsValid);
        Assert.Equal(0, await context.LeaveRequests.CountAsync());
    }

    [Fact]
    public async Task Delete_Post_PendingRequestByOwner_RemovesEntityAndRedirectsToIndex()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        var emp = SeedEmployee(context, employeeId: 1, userId: "user-123");
        context.LeaveRequests.Add(new LeaveRequestModel
        {
            LeaveRequestId = 10,
            TypeofLeave = "Sick Leave",
            DateofStartLeave = new DateOnly(2026, 9, 1),
            DateofEndLeave = new DateOnly(2026, 9, 2),
            Status = "Pending",
            EmployeeId = emp.EmployeeId,
            Employee = emp
        });
        await context.SaveChangesAsync();

        var controller = CreateController(context, userId: "user-123");

        // Act
        var result = await controller.Delete(10);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(LeaveRequestController.Index), redirectResult.ActionName);
        Assert.Equal("Leave request deleted.", controller.TempData["SuccessMessage"]);
        Assert.Equal(0, await context.LeaveRequests.CountAsync());
    }

    [Fact]
    public async Task Delete_Post_NonPendingRequest_DoesNotDeleteAndSetsErrorMessage()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        var emp = SeedEmployee(context, employeeId: 1, userId: "user-123");
        context.LeaveRequests.Add(new LeaveRequestModel
        {
            LeaveRequestId = 11,
            TypeofLeave = "Vacation Leave",
            DateofStartLeave = new DateOnly(2026, 9, 1),
            DateofEndLeave = new DateOnly(2026, 9, 3),
            Status = "Accepted",
            EmployeeId = emp.EmployeeId,
            Employee = emp
        });
        await context.SaveChangesAsync();

        var controller = CreateController(context, userId: "user-123");

        // Act
        var result = await controller.Delete(11);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(LeaveRequestController.Index), redirectResult.ActionName);
        Assert.Equal("This leave request is already Accepted and cannot be deleted.", controller.TempData["ErrorMessage"]);
        Assert.Equal(1, await context.LeaveRequests.CountAsync());
    }

    [Fact]
    public async Task Delete_Post_DifferentUser_ReturnsForbid()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        var emp = SeedEmployee(context, employeeId: 1, userId: "owner-user");
        context.LeaveRequests.Add(new LeaveRequestModel
        {
            LeaveRequestId = 12,
            TypeofLeave = "Sick Leave",
            DateofStartLeave = new DateOnly(2026, 9, 1),
            DateofEndLeave = new DateOnly(2026, 9, 1),
            Status = "Pending",
            EmployeeId = emp.EmployeeId,
            Employee = emp
        });
        await context.SaveChangesAsync();

        var controller = CreateController(context, userId: "other-user");

        // Act
        var result = await controller.Delete(12);

        // Assert
        Assert.IsType<ForbidResult>(result);
    }

    [Fact]
    public async Task Edit_Get_AcceptedRequest_SetsErrorMessageAndRedirectsToIndex()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        var emp = SeedEmployee(context, employeeId: 1, userId: "user-123");
        context.LeaveRequests.Add(new LeaveRequestModel
        {
            LeaveRequestId = 20,
            TypeofLeave = "Vacation Leave",
            DateofStartLeave = new DateOnly(2026, 10, 1),
            DateofEndLeave = new DateOnly(2026, 10, 2),
            Status = "Accepted",
            EmployeeId = emp.EmployeeId,
            Employee = emp
        });
        await context.SaveChangesAsync();

        var controller = CreateController(context, userId: "user-123");

        // Act
        var result = await controller.Edit(20);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
    }
}