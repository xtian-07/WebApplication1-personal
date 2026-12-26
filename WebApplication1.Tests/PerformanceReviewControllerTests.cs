using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Moq;
using WebApplication1.Areas.Employee.Controllers;
using WebApplication1.Models;
using WebApplication1.Services;
using Xunit;

namespace WebApplication1.Tests;

public class PerformanceReviewControllerTests
{
    private static ApplicationDbContext CreateInMemoryContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        return new ApplicationDbContext(options);
    }

    private static PerformanceReviewController CreateController(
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
        return new PerformanceReviewController(context)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
            TempData = new TempDataDictionary(httpContext, tempDataProvider.Object)
        };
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
    public async Task Index_ReturnsOnlyCurrentUserReviews_OrderedDescendingByReviewId()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        var emp1 = SeedEmployee(context, employeeId: 1, userId: "user-123", name: "User One");
        var emp2 = SeedEmployee(context, employeeId: 2, userId: "user-999", name: "User Two");

        context.PerformanceReviews.AddRange(
            new PerformanceReviewModel
            {
                ReviewId = 1,
                EmployeeId = emp1.EmployeeId,
                Employee = emp1,
                Rating = 4,
                Review = "Consistent shift execution.",
                Acknowledged = true,
                CreatedAt = new DateTime(2026, 3, 1, 10, 0, 0, DateTimeKind.Utc)
            },
            new PerformanceReviewModel
            {
                ReviewId = 5,
                EmployeeId = emp1.EmployeeId,
                Employee = emp1,
                Rating = 5,
                Review = "Strong customer service and teamwork.",
                Acknowledged = false,
                CreatedAt = new DateTime(2026, 6, 15, 14, 30, 0, DateTimeKind.Utc)
            },
            new PerformanceReviewModel
            {
                ReviewId = 9,
                EmployeeId = emp2.EmployeeId,
                Employee = emp2,
                Rating = 3,
                Review = "Needs faster peak-hour prep.",
                Acknowledged = false,
                CreatedAt = new DateTime(2026, 7, 1, 9, 0, 0, DateTimeKind.Utc)
            }
        );
        await context.SaveChangesAsync();

        var controller = CreateController(context, userId: "user-123");

        // Act
        var result = await controller.Index();

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsAssignableFrom<List<PerformanceReviewModel>>(viewResult.Model);
        Assert.Equal(2, model.Count);
        Assert.Equal(5, model[0].ReviewId);
        Assert.Equal(1, model[1].ReviewId);
    }

    [Fact]
    public async Task Acknowledge_NonExistentId_ReturnsNotFound()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        var controller = CreateController(context, userId: "user-123");

        // Act
        var result = await controller.Acknowledge(999);

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task Acknowledge_DifferentUser_ReturnsForbidWithoutModifyingReview()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        var ownerEmp = SeedEmployee(context, employeeId: 1, userId: "owner-user");
        context.PerformanceReviews.Add(new PerformanceReviewModel
        {
            ReviewId = 3,
            EmployeeId = ownerEmp.EmployeeId,
            Employee = ownerEmp,
            Rating = 4,
            Review = "Great reliability.",
            Acknowledged = false
        });
        await context.SaveChangesAsync();

        var controller = CreateController(context, userId: "other-user");

        // Act
        var result = await controller.Acknowledge(3);

        // Assert
        Assert.IsType<ForbidResult>(result);
        var unchanged = await context.PerformanceReviews.FindAsync(3);
        Assert.NotNull(unchanged);
        Assert.False(unchanged.Acknowledged);
    }

    [Fact]
    public async Task Acknowledge_OwnerUser_SetsAcknowledgedTrueSetsTempDataAndRedirectsToIndex()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        var emp = SeedEmployee(context, employeeId: 1, userId: "user-123");
        context.PerformanceReviews.Add(new PerformanceReviewModel
        {
            ReviewId = 4,
            EmployeeId = emp.EmployeeId,
            Employee = emp,
            Rating = 5,
            Review = "Exceeded quarterly goals.",
            Acknowledged = false
        });
        await context.SaveChangesAsync();

        var controller = CreateController(context, userId: "user-123");

        // Act
        var result = await controller.Acknowledge(4);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(PerformanceReviewController.Index), redirectResult.ActionName);
        Assert.Equal("Review acknowledged.", controller.TempData["Message"]);

        var updated = await context.PerformanceReviews.FindAsync(4);
        Assert.NotNull(updated);
        Assert.True(updated.Acknowledged);
    }
}