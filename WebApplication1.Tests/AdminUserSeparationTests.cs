using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using WebApplication1.Areas.Employee.Controllers;
using WebApplication1.Controllers;
using WebApplication1.Models;
using WebApplication1.Services;
using WebApplication1.ViewsModel;
using Xunit;

namespace WebApplication1.Tests;

public class AdminUserSeparationTests
{
    private static ApplicationDbContext CreateInMemoryContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        return new ApplicationDbContext(options);
    }

    private static ClaimsPrincipal CreatePrincipalWithRole(string userId, string role)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, userId),
            new(ClaimTypes.Role, role)
        };

        return new ClaimsPrincipal(new ClaimsIdentity(claims, authenticationType: "TestAuth"));
    }

    private static ScheduleController CreateScheduleController(
        ApplicationDbContext context,
        string userId,
        string role)
    {
        var httpContext = new DefaultHttpContext
        {
            User = CreatePrincipalWithRole(userId, role)
        };

        var tempDataProvider = new Mock<ITempDataProvider>();
        return new ScheduleController(context)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
            TempData = new TempDataDictionary(httpContext, tempDataProvider.Object)
        };
    }

    private static (
        AccountController Controller,
        Mock<UserManager<IdentityUser>> UserManager,
        Mock<SignInManager<IdentityUser>> SignInManager) CreateAccountController(ApplicationDbContext context)
    {
        var userStore = new Mock<IUserStore<IdentityUser>>();
        var userManager = new Mock<UserManager<IdentityUser>>(
            userStore.Object,
            new Mock<IOptions<IdentityOptions>>().Object,
            new Mock<IPasswordHasher<IdentityUser>>().Object,
            Array.Empty<IUserValidator<IdentityUser>>(),
            Array.Empty<IPasswordValidator<IdentityUser>>(),
            new Mock<ILookupNormalizer>().Object,
            new IdentityErrorDescriber(),
            new Mock<IServiceProvider>().Object,
            new Mock<ILogger<UserManager<IdentityUser>>>().Object);

        var contextAccessor = new Mock<IHttpContextAccessor>();
        contextAccessor.Setup(x => x.HttpContext).Returns(new DefaultHttpContext());

        var signInManager = new Mock<SignInManager<IdentityUser>>(
            userManager.Object,
            contextAccessor.Object,
            new Mock<IUserClaimsPrincipalFactory<IdentityUser>>().Object,
            new Mock<IOptions<IdentityOptions>>().Object,
            new Mock<ILogger<SignInManager<IdentityUser>>>().Object,
            new Mock<IAuthenticationSchemeProvider>().Object,
            new Mock<IUserConfirmation<IdentityUser>>().Object);

        var roleStore = new Mock<IRoleStore<IdentityRole>>();
        var roleManager = new Mock<RoleManager<IdentityRole>>(
            roleStore.Object,
            Array.Empty<IRoleValidator<IdentityRole>>(),
            new Mock<ILookupNormalizer>().Object,
            new IdentityErrorDescriber(),
            new Mock<ILogger<RoleManager<IdentityRole>>>().Object);

        var controller = new AccountController(
            context,
            userManager.Object,
            signInManager.Object,
            roleManager.Object)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        return (controller, userManager, signInManager);
    }

    [Fact]
    public async Task ScheduleIndex_UserRole_SeesOnlyOwnRow_WhileAdminRole_SeesAllEmployees()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        context.Employees.AddRange(
            new EmployeeModel
            {
                EmployeeId = 1,
                Name = "Geneva Cabutotan",
                Address = "Sampaloc, Manila",
                Email = "geneva@example.com",
                ContactNumber = "09171234567",
                Position = "Barista",
                UserId = "user-1"
            },
            new EmployeeModel
            {
                EmployeeId = 2,
                Name = "Marco Santos",
                Address = "Quezon City",
                Email = "marco@example.com",
                ContactNumber = "09181234567",
                Position = "Admin/Manager",
                UserId = "user-2"
            }
        );
        await context.SaveChangesAsync();

        var monday = new DateOnly(2026, 5, 4);
        var userController = CreateScheduleController(context, userId: "user-1", role: "User");
        var adminController = CreateScheduleController(context, userId: "admin-1", role: "Admin");

        // Act
        var userResult = await userController.Index(monday, position: null);
        var adminResult = await adminController.Index(monday, position: null);

        // Assert - User sees only their own row
        var userView = Assert.IsType<ViewResult>(userResult);
        var userModel = Assert.IsType<ScheduleWeekViewModel>(userView.Model);
        Assert.False(userModel.IsAdmin);
        Assert.Single(userModel.Rows);
        Assert.Equal("user-1", userModel.Rows[0].Employee.UserId);
        Assert.Empty(userModel.Positions);

        // Assert - Admin sees all employees and position filter list
        var adminView = Assert.IsType<ViewResult>(adminResult);
        var adminModel = Assert.IsType<ScheduleWeekViewModel>(adminView.Model);
        Assert.True(adminModel.IsAdmin);
        Assert.Equal(2, adminModel.Rows.Count);
        Assert.Contains("Barista", adminModel.Positions);
        Assert.Contains("Admin/Manager", adminModel.Positions);
    }

    [Fact]
    public async Task Login_AdminRole_RedirectsToAdminAreaEmployeeIndex_WhileUserRole_RedirectsToHome()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        var (controller, userManager, signInManager) = CreateAccountController(context);

        var adminUser = new IdentityUser { Id = "admin-1", Email = "admin@example.com", UserName = "admin@example.com" };
        var normalUser = new IdentityUser { Id = "user-1", Email = "user@example.com", UserName = "user@example.com" };

        signInManager
            .Setup(s => s.PasswordSignInAsync(It.IsAny<string>(), It.IsAny<string>(), false, false))
            .ReturnsAsync(Microsoft.AspNetCore.Identity.SignInResult.Success);

        userManager.Setup(u => u.FindByEmailAsync("admin@example.com")).ReturnsAsync(adminUser);
        userManager.Setup(u => u.IsInRoleAsync(adminUser, "Admin")).ReturnsAsync(true);

        userManager.Setup(u => u.FindByEmailAsync("user@example.com")).ReturnsAsync(normalUser);
        userManager.Setup(u => u.IsInRoleAsync(normalUser, "Admin")).ReturnsAsync(false);

        // Act
        var adminRedirect = await controller.Login(new LoginViewModel
        {
            Email = "admin@example.com",
            Password = "Password123!",
            RememberMe = false
        });

        var userRedirect = await controller.Login(new LoginViewModel
        {
            Email = "user@example.com",
            Password = "Password123!",
            RememberMe = false
        });

        // Assert - Admin lands in Admin area
        var adminAction = Assert.IsType<RedirectToActionResult>(adminRedirect);
        Assert.Equal("Admin", adminAction.RouteValues?["area"]);
        Assert.Equal("Employee", adminAction.ControllerName);
        Assert.Equal("Index", adminAction.ActionName);

        // Assert - Regular user lands on Home Index
        var userAction = Assert.IsType<RedirectToActionResult>(userRedirect);
        Assert.Equal("", userAction.RouteValues?["area"]);
        Assert.Equal("Home", userAction.ControllerName);
        Assert.Equal("Index", userAction.ActionName);
    }
}