using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Areas.Employee.Controllers;
using WebApplication1.Dto;
using WebApplication1.Models;
using WebApplication1.Services;
using Xunit;

namespace WebApplication1.Tests;

public class EmployeeControllerTests
{
    // Keep your CreateInMemoryContext, CreateController, BuildEmployee, and [Fact] methods here
    private static ApplicationDbContext CreateInMemoryContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        return new ApplicationDbContext(options);
    }

    private static EmployeeController CreateController(ApplicationDbContext context, string? userId = "user-123")
    {
        var controller = new EmployeeController(context);

        var claims = new List<Claim>();
        if (userId is not null)
        {
            claims.Add(new Claim(ClaimTypes.NameIdentifier, userId));
        }

        var identity = new ClaimsIdentity(claims, authenticationType: "TestAuth");
        var principal = new ClaimsPrincipal(identity);

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = principal }
        };

        return controller;
    }

    private static EmployeeModel BuildEmployee(
        int id = 1,
        string userId = "user-123",
        string name = "Geneva Cabutotan",
        string address = "Sampaloc, Manila",
        string? email = "geneva@example.com",
        string contactNumber = "09171234567",
        string position = "Barista")
    {
        return new EmployeeModel
        {
            EmployeeId = id,
            Name = name,
            Address = address,
            Email = email,
            ContactNumber = contactNumber,
            Position = position,
            UserId = userId,
            User = new IdentityUser
            {
                Id = userId,
                UserName = email ?? userId,
                Email = email
            }
        };
    }

    [Fact]
    public async Task Index_ReturnsEmployeeOnlyView_WithCurrentUserEmployee()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        context.Employees.AddRange(
            BuildEmployee(
                id: 1,
                userId: "user-123",
                name: "Geneva Cabutotan",
                address: "Sampaloc, Manila",
                email: "geneva@example.com",
                contactNumber: "09171234567",
                position: "Barista"),
            BuildEmployee(
                id: 2,
                userId: "user-999",
                name: "Other Staff",
                address: "Makati City",
                email: "other@example.com",
                contactNumber: "09187654321",
                position: "Admin/Manager")
        );
        await context.SaveChangesAsync();

        var controller = CreateController(context, userId: "user-123");

        // Act
        var result = await controller.Index();

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        Assert.Equal("EmployeeOnly", viewResult.ViewName);

        var model = Assert.IsType<EmployeeModel>(viewResult.Model);
        Assert.Equal("user-123", model.UserId);
        Assert.Equal("Geneva Cabutotan", model.Name);
        Assert.Equal("Barista", model.Position);
        Assert.NotNull(model.User);
    }

    [Fact]
    public void Create_Get_ReturnsViewWithEmptyEmployeeDto()
    {
        // Arrange
        using var context = CreateInMemoryContext();
        var controller = CreateController(context);

        // Act
        var result = controller.Create();

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        Assert.IsType<EmployeeDto>(viewResult.Model);
    }

    [Fact]
    public async Task Create_Post_ValidDto_SavesEmployeeWithCurrentUserIdAndRedirectsToIndex()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        var controller = CreateController(context, userId: "user-123");
        var dto = new EmployeeDto
        {
            Name = "Geneva Cabutotan",
            Email = "geneva@example.com",
            ContactNumber = "09171234567",
            Position = "Barista"
        };

        // Act
        var result = await controller.Create(dto);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(EmployeeController.Index), redirectResult.ActionName);

        var saved = await context.Employees.SingleAsync();
        Assert.Equal("user-123", saved.UserId);
        Assert.Equal("Geneva Cabutotan", saved.Name);
        Assert.Equal("geneva@example.com", saved.Email);
        Assert.Equal("09171234567", saved.ContactNumber);
        Assert.Equal("Barista", saved.Position);
        Assert.NotNull(saved.LeaveRequests);
    }

    [Fact]
    public async Task Create_Post_InvalidModelState_ReturnsViewWithoutSaving()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        var controller = CreateController(context, userId: "user-123");
        controller.ModelState.AddModelError(nameof(EmployeeModel.Position), "Choose Barista or Admin/Manager.");

        var dto = new EmployeeDto
        {
            Name = "Geneva Cabutotan",
            Email = "geneva@example.com",
            ContactNumber = "09171234567",
            Position = "Shift Lead"
        };

        // Act
        var result = await controller.Create(dto);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        Assert.Same(dto, viewResult.Model);
        Assert.Equal(0, await context.Employees.CountAsync());
    }

    [Fact]
    public async Task Edit_Get_NonExistentId_ReturnsNotFound()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        var controller = CreateController(context, userId: "user-123");

        // Act
        var result = await controller.Edit(999);

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task Edit_Get_DifferentUserId_ReturnsForbid()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        context.Employees.Add(BuildEmployee(id: 1, userId: "owner-user", position: "Admin/Manager"));
        await context.SaveChangesAsync();

        var controller = CreateController(context, userId: "other-user");

        // Act
        var result = await controller.Edit(1);

        // Assert
        Assert.IsType<ForbidResult>(result);
    }

    [Fact]
    public async Task Edit_Get_OwnerUserId_ReturnsViewWithPopulatedDto()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        context.Employees.Add(BuildEmployee(
            id: 1,
            userId: "user-123",
            name: "Geneva Cabutotan",
            email: "geneva@example.com",
            contactNumber: "09171234567",
            position: "Barista"));
        await context.SaveChangesAsync();

        var controller = CreateController(context, userId: "user-123");

        // Act
        var result = await controller.Edit(1);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        var dto = Assert.IsType<EmployeeDto>(viewResult.Model);
        Assert.Equal("Geneva Cabutotan", dto.Name);
        Assert.Equal("geneva@example.com", dto.Email);
        Assert.Equal("09171234567", dto.ContactNumber);
        Assert.Equal("Barista", dto.Position);
    }

    [Fact]
    public async Task Edit_Post_ValidUpdateByOwner_UpdatesEntityAndRedirectsToIndex()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        context.Employees.Add(BuildEmployee(
            id: 1,
            userId: "user-123",
            name: "Old Name",
            email: "old@example.com",
            contactNumber: "09170000001",
            position: "Barista"));
        await context.SaveChangesAsync();

        var controller = CreateController(context, userId: "user-123");
        var updatedDto = new EmployeeDto
        {
            Name = "Updated Name",
            Email = "new@example.com",
            ContactNumber = "09179999999",
            Position = "Admin/Manager"
        };

        // Act
        var result = await controller.Edit(1, updatedDto);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(EmployeeController.Index), redirectResult.ActionName);

        var updated = await context.Employees.FindAsync(1);
        Assert.NotNull(updated);
        Assert.Equal("Updated Name", updated.Name);
        Assert.Equal("new@example.com", updated.Email);
        Assert.Equal("09179999999", updated.ContactNumber);
        Assert.Equal("Admin/Manager", updated.Position);
    }

    [Fact]
    public async Task Edit_Post_DifferentUserId_ReturnsForbidWithoutModifyingRecord()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        context.Employees.Add(BuildEmployee(
            id: 1,
            userId: "owner-user",
            name: "Protected Name",
            position: "Admin/Manager"));
        await context.SaveChangesAsync();

        var controller = CreateController(context, userId: "intruder-user");
        var attemptDto = new EmployeeDto
        {
            Name = "Hacked Name",
            Email = "hacked@example.com",
            ContactNumber = "09179999998",
            Position = "Barista"
        };

        // Act
        var result = await controller.Edit(1, attemptDto);

        // Assert
        Assert.IsType<ForbidResult>(result);
        var unchanged = await context.Employees.FindAsync(1);
        Assert.Equal("Protected Name", unchanged!.Name);
        Assert.Equal("Admin/Manager", unchanged.Position);
    }
}