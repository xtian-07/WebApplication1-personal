using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Models;
using WebApplication1.Services;

namespace WebApplication1
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // Add services to the container.
            builder.Services.AddControllersWithViews();
            builder.Services.AddHostedService<ExpiredLeaveRequestCleanupService>();

            var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
            builder.Services.AddDbContext<ApplicationDbContext>(options =>
                options.UseSqlServer(connectionString));

            builder.Services.AddIdentity<IdentityUser, IdentityRole>()
                .AddEntityFrameworkStores<ApplicationDbContext>()
                .AddDefaultTokenProviders();

            builder.Services.ConfigureApplicationCookie(options =>
            {
                options.LoginPath = "/Employee/Account/Login";
                options.AccessDeniedPath = "/Home/AccessDenied";
            });

            var app = builder.Build();

            // Configure the HTTP request pipeline.
            if (!app.Environment.IsDevelopment())
            {
                app.UseExceptionHandler("/Home/Error");
                // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
                app.UseHsts();
            }

            app.UseHttpsRedirection();
            app.UseRouting();

            app.UseAuthentication();
            app.UseAuthorization();

            app.MapStaticAssets();

            app.MapControllerRoute(
                name: "areas",
                pattern: "{area:exists}/{controller=Employee}/{action=Index}/{id?}")
                .WithStaticAssets();

            app.MapControllerRoute(
                name: "default",
                pattern: "{controller=Home}/{action=Index}/{id?}")
                .WithStaticAssets();

            using (var scope = app.Services.CreateScope())
            {
                var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
                var userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
                var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

                foreach (var role in new[] { "Admin", "User" })
                {
                    if (!await roleManager.RoleExistsAsync(role))
                    {
                        await roleManager.CreateAsync(new IdentityRole(role));
                    }
                }

                var adminEmail = "admin@crewbrew.local";
                var adminPassword = builder.Configuration["SeedAdminPassword"];

                var adminUser = await userManager.FindByEmailAsync(adminEmail);
                if (adminUser == null && !string.IsNullOrWhiteSpace(adminPassword))
                {
                    adminUser = new IdentityUser
                    {
                        UserName = adminEmail,
                        Email = adminEmail,
                        EmailConfirmed = true
                    };

                    var createResult = await userManager.CreateAsync(adminUser, adminPassword);
                    if (createResult.Succeeded)
                    {
                        await userManager.AddToRoleAsync(adminUser, "Admin");
                    }
                }

                var sampleEmployees = new[]
                {
                    new EmployeeModel
                    {
                        Name = "Maya Santos",
                        Email = "maya.santos@example.com",
                        ContactNumber = "09171234567",
                        Position = "Barista"
                    },
                    new EmployeeModel
                    {
                        Name = "Daniel Reyes",
                        Email = "daniel.reyes@example.com",
                        ContactNumber = "09181234567",
                        Position = "Barista"
                    },
                    new EmployeeModel
                    {
                        Name = "Sophia Cruz",
                        Email = "sophia.cruz@example.com",
                        ContactNumber = "09191234567",
                        Position = "Admin/Manager"
                    },
                    new EmployeeModel
                    {
                        Name = "Gabriel Flores",
                        Email = "gabriel.flores@example.com",
                        ContactNumber = "09201234567",
                        Position = "Barista"
                    },
                    new EmployeeModel
                    {
                        Name = "Isabella Garcia",
                        Email = "isabella.garcia@example.com",
                        ContactNumber = "09211234567",
                        Position = "Barista"
                    }
                };

                foreach (var sampleEmployee in sampleEmployees)
                {
                    if (!await context.Employees.AnyAsync(e => e.Email == sampleEmployee.Email))
                    {
                        context.Employees.Add(sampleEmployee);
                    }
                }

                await context.SaveChangesAsync();

                var sampleReviews = new Dictionary<string, (int Rating, string Comment)[]>
                {
                    ["maya.santos@example.com"] = new[]
                    {
                        (5, "Consistently provides excellent customer service and keeps the bar organized."),
                        (5, "Improved beverage preparation speed while maintaining quality.")
                    },
                    ["daniel.reyes@example.com"] = new[]
                    {
                        (4, "Reliable, quick to learn new tasks, and works well during busy shifts."),
                        (5, "Demonstrates strong progress in following opening and closing procedures.")
                    },
                    ["sophia.cruz@example.com"] = new[]
                    {
                        (4, "Strong team leader who communicates clearly and supports daily operations."),
                        (4, "Effective at coordinating staff and resolving shift issues.")
                    },
                    ["gabriel.flores@example.com"] = new[]
                    {
                        (3, "Shows good teamwork and consistently prepares orders accurately."),
                        (4, "Continues developing confidence during high-volume periods.")
                    },
                    ["isabella.garcia@example.com"] = new[]
                    {
                        (3, "Friendly, dependable, and consistently receives positive customer feedback."),
                        (3, "Shows initiative and helps teammates complete daily tasks.")
                    }
                };

                foreach (var reviewSet in sampleReviews)
                {
                    var employee = await context.Employees
                        .FirstOrDefaultAsync(e => e.Email == reviewSet.Key);

                    if (employee == null)
                    {
                        continue;
                    }

                    var existingCount = await context.PerformanceReviews
                        .CountAsync(r => r.EmployeeId == employee.EmployeeId);

                    for (var index = existingCount; index < reviewSet.Value.Length; index++)
                    {
                        context.PerformanceReviews.Add(new PerformanceReviewModel
                        {
                            EmployeeId = employee.EmployeeId,
                            Rating = reviewSet.Value[index].Rating,
                            Review = reviewSet.Value[index].Comment,
                            Acknowledged = false,
                            CreatedAt = DateTime.Now.AddDays(index - existingCount)
                        });
                    }
                }

                await context.SaveChangesAsync();
            }

            await app.RunAsync();
        }
    }
}