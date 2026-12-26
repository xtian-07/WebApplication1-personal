using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using WebApplication1.Areas.Employee.Controllers;
using WebApplication1.Models;
using WebApplication1.Services;
using WebApplication1.ViewsModel;
using Xunit;

namespace WebApplication1.Tests;

public class AccountControllerTests
{
    private static ApplicationDbContext CreateInMemoryContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        return new ApplicationDbContext(options);
    }

    private static Mock<UserManager<IdentityUser>> CreateMockUserManager()
    {
        var store = new Mock<IUserStore<IdentityUser>>();
        return new Mock<UserManager<IdentityUser>>(
            store.Object,
            new Mock<IOptions<IdentityOptions>>().Object,
            new Mock<IPasswordHasher<IdentityUser>>().Object,
            Array.Empty<IUserValidator<IdentityUser>>(),
            Array.Empty<IPasswordValidator<IdentityUser>>(),
            new Mock<ILookupNormalizer>().Object,
            new IdentityErrorDescriber(),
            new Mock<IServiceProvider>().Object,
            new Mock<ILogger<UserManager<IdentityUser>>>().Object);
    }

    private static Mock<SignInManager<IdentityUser>> CreateMockSignInManager(UserManager<IdentityUser> userManager)
    {
        var contextAccessor = new Mock<IHttpContextAccessor>();
        contextAccessor.Setup(x => x.HttpContext).Returns(new DefaultHttpContext());

        var claimsFactory = new Mock<IUserClaimsPrincipalFactory<IdentityUser>>();

        return new Mock<SignInManager<IdentityUser>>(
            userManager,
            contextAccessor.Object,
            claimsFactory.Object,
            new Mock<IOptions<IdentityOptions>>().Object,
            new Mock<ILogger<SignInManager<IdentityUser>>>().Object,
            new Mock<IAuthenticationSchemeProvider>().Object,
            new Mock<IUserConfirmation<IdentityUser>>().Object);
    }

    private static Mock<RoleManager<IdentityRole>> CreateMockRoleManager()
    {
        var store = new Mock<IRoleStore<IdentityRole>>();
        return new Mock<RoleManager<IdentityRole>>(
            store.Object,
            Array.Empty<IRoleValidator<IdentityRole>>(),
            new Mock<ILookupNormalizer>().Object,
            new IdentityErrorDescriber(),
            new Mock<ILogger<RoleManager<IdentityRole>>>().Object);
    }

    private static (
        AccountController Controller,
        Mock<UserManager<IdentityUser>> UserManager,
        Mock<SignInManager<IdentityUser>> SignInManager,
        Mock<RoleManager<IdentityRole>> RoleManager,
        Mock<IUrlHelper> UrlHelper) CreateController(ApplicationDbContext context)
    {
        var userManager = CreateMockUserManager();
        var signInManager = CreateMockSignInManager(userManager.Object);
        var roleManager = CreateMockRoleManager();
        var urlHelper = new Mock<IUrlHelper>();

        var controller = new AccountController(
            context,
            userManager.Object,
            signInManager.Object,
            roleManager.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
            },
            Url = urlHelper.Object
        };

        return (controller, userManager, signInManager, roleManager, urlHelper);
    }

    [Fact]
    public void Register_Get_ReturnsViewWithRegisterViewModel()
    {
        // Arrange
        using var context = CreateInMemoryContext();
        var (controller, _, _, _, _) = CreateController(context);

        // Act
        var result = controller.Register();

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        Assert.IsType<RegisterViewModel>(viewResult.Model);
    }

    [Fact]
    public async Task Register_Post_ValidModel_CreatesUserEmployeeRoleAndRedirectsHome()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        var (controller, userManager, signInManager, roleManager, _) = CreateController(context);

        var model = new RegisterViewModel
        {
            Name = "Geneva Cabutotan",
            Email = "geneva@example.com",
            Password = "Password123!"
        };

        roleManager.Setup(r => r.RoleExistsAsync("User")).ReturnsAsync(true);
        userManager
            .Setup(u => u.CreateAsync(It.IsAny<IdentityUser>(), model.Password))
            .Callback<IdentityUser, string>((u, _) => u.Id = "user-001")
            .ReturnsAsync(IdentityResult.Success);
        userManager.Setup(u => u.AddToRoleAsync(It.IsAny<IdentityUser>(), "User")).ReturnsAsync(IdentityResult.Success);
        signInManager.Setup(s => s.SignInAsync(It.IsAny<IdentityUser>(), false, null)).Returns(Task.CompletedTask);

        // Act
        var result = await controller.Register(model);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("Index", redirectResult.ActionName);
        Assert.Equal("Home", redirectResult.ControllerName);
        Assert.Equal("", redirectResult.RouteValues?["area"]);

        var employee = await context.Employees.SingleAsync();
        Assert.Equal("Geneva Cabutotan", employee.Name);
        Assert.Equal("geneva@example.com", employee.Email);
        Assert.Equal("user-001", employee.UserId);
    }

    [Fact]
    public async Task Register_Post_WhenSavingEmployeeFails_DeletesCreatedUserAndReturnsViewWithError()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        // Force DbUpdateException by inserting a duplicate EmployeeId or using a disposed context
        var (controller, userManager, _, roleManager, _) = CreateController(context);

        var model = new RegisterViewModel
        {
            Name = "Geneva Cabutotan",
            Email = "geneva@example.com",
            Password = "Password123!"
        };

        roleManager.Setup(r => r.RoleExistsAsync("User")).ReturnsAsync(true);
        userManager
            .Setup(u => u.CreateAsync(It.IsAny<IdentityUser>(), model.Password))
            .Callback<IdentityUser, string>((u, _) => u.Id = "user-err")
            .ReturnsAsync(IdentityResult.Success);
        userManager.Setup(u => u.AddToRoleAsync(It.IsAny<IdentityUser>(), "User")).ReturnsAsync(IdentityResult.Success);
        userManager.Setup(u => u.DeleteAsync(It.IsAny<IdentityUser>())).ReturnsAsync(IdentityResult.Success);

        await context.DisposeAsync(); // Causes SaveChangesAsync to throw ObjectDisposedException

        // Act
        var result = await controller.Register(model);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        Assert.Same(model, viewResult.Model);
        Assert.False(controller.ModelState.IsValid);
        userManager.Verify(u => u.DeleteAsync(It.Is<IdentityUser>(u => u.Id == "user-err")), Times.Once);
    }

    [Fact]
    public void Login_Get_SetsReturnUrlAndReturnsLoginViewModel()
    {
        // Arrange
        using var context = CreateInMemoryContext();
        var (controller, _, _, _, _) = CreateController(context);

        // Act
        var result = controller.Login("/Employee/Employee");

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        Assert.Equal("/Employee/Employee", controller.ViewData["ReturnUrl"]);
        Assert.IsType<LoginViewModel>(viewResult.Model);
    }

    [Fact]
    public async Task Login_Post_AdminUser_RedirectsToAdminEmployeeIndex()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        var (controller, userManager, signInManager, _, _) = CreateController(context);

        var model = new LoginViewModel
        {
            Email = "admin@example.com",
            Password = "Password123!",
            RememberMe = false
        };

        var adminUser = new IdentityUser { Id = "admin-1", Email = model.Email, UserName = model.Email };

        signInManager
            .Setup(s => s.PasswordSignInAsync(model.Email, model.Password, false, false))
            .ReturnsAsync(Microsoft.AspNetCore.Identity.SignInResult.Success);
        userManager.Setup(u => u.FindByEmailAsync(model.Email)).ReturnsAsync(adminUser);
        userManager.Setup(u => u.IsInRoleAsync(adminUser, "Admin")).ReturnsAsync(true);

        // Act
        var result = await controller.Login(model);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("Index", redirectResult.ActionName);
        Assert.Equal("Employee", redirectResult.ControllerName);
        Assert.Equal("Admin", redirectResult.RouteValues?["area"]);
    }

    [Fact]
    public async Task Login_Post_LocalReturnUrl_RedirectsToReturnUrl()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        var (controller, userManager, signInManager, _, urlHelper) = CreateController(context);

        var model = new LoginViewModel
        {
            Email = "geneva@example.com",
            Password = "Password123!",
            RememberMe = true
        };

        var user = new IdentityUser { Id = "user-1", Email = model.Email, UserName = model.Email };

        signInManager
            .Setup(s => s.PasswordSignInAsync(model.Email, model.Password, true, false))
            .ReturnsAsync(Microsoft.AspNetCore.Identity.SignInResult.Success);
        userManager.Setup(u => u.FindByEmailAsync(model.Email)).ReturnsAsync(user);
        userManager.Setup(u => u.IsInRoleAsync(user, "Admin")).ReturnsAsync(false);
        urlHelper.Setup(u => u.IsLocalUrl("/Employee/Employee")).Returns(true);

        // Act
        var result = await controller.Login(model, "/Employee/Employee");

        // Assert
        var redirectResult = Assert.IsType<RedirectResult>(result);
        Assert.Equal("/Employee/Employee", redirectResult.Url);
    }

    [Fact]
    public async Task Login_Post_InvalidCredentials_AddsModelErrorAndReturnsView()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        var (controller, _, signInManager, _, _) = CreateController(context);

        var model = new LoginViewModel
        {
            Email = "geneva@example.com",
            Password = "WrongPassword!",
            RememberMe = false
        };

        signInManager
            .Setup(s => s.PasswordSignInAsync(model.Email, model.Password, false, false))
            .ReturnsAsync(Microsoft.AspNetCore.Identity.SignInResult.Failed);

        // Act
        var result = await controller.Login(model);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        Assert.Same(model, viewResult.Model);
        Assert.False(controller.ModelState.IsValid);
    }

    [Fact]
    public async Task Logout_Post_SignsOutAndRedirectsToLogin()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        var (controller, _, signInManager, _, _) = CreateController(context);
        signInManager.Setup(s => s.SignOutAsync()).Returns(Task.CompletedTask);

        // Act
        var result = await controller.Logout();

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(AccountController.Login), redirectResult.ActionName);
        signInManager.Verify(s => s.SignOutAsync(), Times.Once);
    }
}