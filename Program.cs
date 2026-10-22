using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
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
            builder.Services.AddMemoryCache();
            builder.Services.AddResponseCompression(options =>
            {
                options.EnableForHttps = true;
                options.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(new[] { "image/svg+xml" });
            });

            builder.Services.AddDbContext<ApplicationDbContext>(options =>
                options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

            builder.Services.Configure<SmtpSettings>(
                builder.Configuration.GetSection("Smtp"));

            builder.Services.AddScoped<IEmailService, SmtpEmailService>();
            builder.Services.AddScoped<ILabManagerService, LabManagerDbService>();
            builder.Services.AddScoped<ILabTechnicianWorkflowService, LabTechnicianWorkflowService>();
            builder.Services.AddScoped<IDoctorWorkflowService, DoctorWorkflowService>();

            var keysDirectory = Path.Combine(builder.Environment.ContentRootPath, "dpkeys");
            try
            {
                Directory.CreateDirectory(keysDirectory);
                var probe = Path.Combine(keysDirectory, ".write-test");
                File.WriteAllText(probe, "ok");
                File.Delete(probe);
                builder.Services.AddDataProtection()
                    .PersistKeysToFileSystem(new DirectoryInfo(keysDirectory))
                    .SetApplicationName("NMB-HlabSystem");
            }
            catch (Exception ex)
            {
                Console.WriteLine("Data-protection keys will stay in memory: " + ex.Message);
            }

            builder.Services.AddAntiforgery(options =>
            {
                options.Cookie.Name = "NmbHlab.Antiforgery";
                options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
            });

            // Saved messages (after add, edit, or delete) travel in this cookie.
            // It must be essential, or IIS can drop it and the next page looks unchanged.
            builder.Services.Configure<CookieTempDataProviderOptions>(options =>
            {
                options.Cookie.Name = "NmbHlab.TempData";
                options.Cookie.IsEssential = true;
                options.Cookie.HttpOnly = true;
                options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                options.Cookie.SameSite = SameSiteMode.Lax;
            });

            builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
                .AddCookie(options =>
                {
                    options.Cookie.Name = "NmbHlab.Auth";
                    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                    options.LoginPath = "/Account/Login";
                    options.AccessDeniedPath = "/Account/AccessDenied";
                    options.LogoutPath = "/Account/Logout";

                    // Recheck account status on authenticated requests.
                    options.Events.OnValidatePrincipal = async context =>
                    {
                        var idValue = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                        var stamp = context.Principal?.FindFirstValue(User.SecurityStampClaim);
                        if (!int.TryParse(idValue, out var userId) || string.IsNullOrEmpty(stamp))
                        {
                            context.RejectPrincipal();
                            context.HttpContext.Items["AuditSkipLogout"] = true;
                            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                            return;
                        }

                        var cache = context.HttpContext.RequestServices.GetRequiredService<IMemoryCache>();
                        var cacheKey = "auth:" + userId + ":" + stamp;
                        if (cache.TryGetValue(cacheKey, out bool active) && active)
                            return;

                        var db = context.HttpContext.RequestServices.GetRequiredService<ApplicationDbContext>();
                        active = await db.Users.AsNoTracking().AnyAsync(u =>
                            u.Id == userId && u.IsActive && u.SecurityStamp == stamp);
                        if (!active)
                        {
                            context.RejectPrincipal();
                            // Automatic session revocation is not a voluntary Logout event.
                            context.HttpContext.Items["AuditSkipLogout"] = true;
                            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                            return;
                        }

                        cache.Set(cacheKey, true, TimeSpan.FromSeconds(30));
                    };

                    options.Events.OnSigningIn = context =>
                    {
                        if (context.Request.PathBase.HasValue)
                            context.CookieOptions.Path = context.Request.PathBase.Value!;
                        return AuditCookieEvents.RecordAsync(context.HttpContext, context.Principal, "Login");
                    };

                    options.Events.OnSigningOut = context =>
                    {
                        if (context.Request.PathBase.HasValue)
                            context.CookieOptions.Path = context.Request.PathBase.Value!;
                        return context.HttpContext.Items.ContainsKey("AuditSkipLogout")
                            ? Task.CompletedTask
                            : AuditCookieEvents.RecordAsync(context.HttpContext, context.HttpContext.User, "Logout");
                    };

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

            app.UseResponseCompression();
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
