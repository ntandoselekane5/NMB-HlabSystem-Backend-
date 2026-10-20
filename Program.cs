using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using NMB_HlabSystem_Backend_.Data;
using NMB_HlabSystem_Backend_.Models;
using NMB_HlabSystem_Backend_.Services;
using System.Security.Claims;

namespace NMB_HlabSystem_Backend_
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            var reset = args.Any(a => string.Equals(a, "--reset-database", StringComparison.OrdinalIgnoreCase));
            var reseed = reset || args.Any(a => string.Equals(a, "--reseed-demo", StringComparison.OrdinalIgnoreCase));
            if (reseed || args.Any(a => string.Equals(a, "--seed-only", StringComparison.OrdinalIgnoreCase)))
            {
                var seedBuilder = WebApplication.CreateBuilder(args);
                seedBuilder.Services.AddDbContext<ApplicationDbContext>(options =>
                    options.UseSqlServer(seedBuilder.Configuration.GetConnectionString("DefaultConnection")));
                seedBuilder.Services.Configure<SmtpSettings>(seedBuilder.Configuration.GetSection("Smtp"));
                seedBuilder.Services.AddScoped<IEmailService, SmtpEmailService>();
                seedBuilder.Services.AddHttpContextAccessor();
                await using var seedApp = seedBuilder.Build();
                using (var scope = seedApp.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                    var emailService = scope.ServiceProvider.GetRequiredService<IEmailService>();
                    var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
                    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
                    if (reset)
                        await DbInitializer.ResetDatabaseAsync(db, logger);
                    else
                        await db.Database.MigrateAsync();
                    await DbInitializer.SeedInitialAdminAsync(db, emailService, config, logger);
                    await DbInitializer.SeedLabWorkflowStatusesAsync(db, logger);
                    await DbInitializer.SeedDemoDataAsync(db, config, logger, forceReseed: reseed);

                    // Validate and repair all seeded data before deployment
                    await DbInitializer.ValidateAndRepairAsync(db, logger);
                }
                Console.WriteLine(reset ? "Database reset and reseeded." : reseed ? "Demo data rebuilt." : "Seed-only completed.");
                return;
            }

            var builder = WebApplication.CreateBuilder(args);

            builder.Services.AddControllersWithViews(options =>
                options.Filters.Add<InactiveRequestExceptionFilter>());
            builder.Services.AddHttpContextAccessor();

            builder.Services.AddDbContext<ApplicationDbContext>(options =>
                options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

            builder.Services.Configure<SmtpSettings>(
                builder.Configuration.GetSection("Smtp"));

            builder.Services.AddScoped<IEmailService, SmtpEmailService>();
            builder.Services.AddScoped<ILabManagerService, LabManagerDbService>();
            builder.Services.AddScoped<ILabTechnicianWorkflowService, LabTechnicianWorkflowService>();
            builder.Services.AddScoped<IDoctorWorkflowService, DoctorWorkflowService>();

            builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
                .AddCookie(options =>
                {
                    options.LoginPath = "/Account/Login";
                    options.AccessDeniedPath = "/Account/AccessDenied";
                    options.LogoutPath = "/Account/Logout";

                    // Recheck account status on authenticated requests.
                    options.Events.OnValidatePrincipal = async context =>
                    {
                        var idValue = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                        var stamp = context.Principal?.FindFirstValue(User.SecurityStampClaim);
                        var db = context.HttpContext.RequestServices.GetRequiredService<ApplicationDbContext>();
                        if (!int.TryParse(idValue, out var userId) || string.IsNullOrEmpty(stamp) ||
                            !await db.Users.AsNoTracking().AnyAsync(u => u.Id == userId && u.IsActive && u.SecurityStamp == stamp))
                        {
                            context.RejectPrincipal();
                            // Automatic session revocation is not a voluntary Logout event.
                            context.HttpContext.Items["AuditSkipLogout"] = true;
                            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                        }
                    };

                    options.Events.OnSigningIn = context =>
                        AuditCookieEvents.RecordAsync(context.HttpContext, context.Principal, "Login");

                    options.Events.OnSigningOut = context =>
                        context.HttpContext.Items.ContainsKey("AuditSkipLogout")
                            ? Task.CompletedTask
                            : AuditCookieEvents.RecordAsync(context.HttpContext, context.HttpContext.User, "Logout");

                    options.Events.OnRedirectToLogin = context =>
                    {
                        if (context.Request.Path.StartsWithSegments("/api"))
                        {
                            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                            return Task.CompletedTask;
                        }
                        context.Response.Redirect(context.RedirectUri);
                        return Task.CompletedTask;
                    };

                    options.Events.OnRedirectToAccessDenied = context =>
                    {
                        if (context.Request.Path.StartsWithSegments("/api"))
                        {
                            context.Response.StatusCode = StatusCodes.Status403Forbidden;
                            return Task.CompletedTask;
                        }
                        context.Response.Redirect(context.RedirectUri);
                        return Task.CompletedTask;
                    };
                });

            var app = builder.Build();

            using (var scope = app.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var emailService = scope.ServiceProvider.GetRequiredService<IEmailService>();
                var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
                var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

                await db.Database.MigrateAsync();
                await DbInitializer.SeedInitialAdminAsync(db, emailService, config, logger);
                await DbInitializer.SeedLabWorkflowStatusesAsync(db, logger);
                await DbInitializer.SeedDemoDataAsync(db, config, logger);

                // Validate and repair seeded data for production readiness
                await DbInitializer.ValidateAndRepairAsync(db, logger);
            }

            if (!app.Environment.IsDevelopment())
            {
                app.UseExceptionHandler("/Home/Error");
                app.UseHsts();
            }

            app.UseHttpsRedirection();
            app.UseRouting();
            app.UseAuthentication();
            app.UseAuthorization();

            app.MapStaticAssets();
            app.MapControllerRoute(
                name: "default",
                pattern: "{controller=Home}/{action=Index}/{id?}")
                .WithStaticAssets();

            app.Run();
        }
    }
}
