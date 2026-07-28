using Microsoft.EntityFrameworkCore;
using NMB_HlabSystem_Backend_.Data;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace NMB_HlabSystem_Backend_
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            builder.Services.AddControllersWithViews();

            builder.Services.AddDbContext<ApplicationDbContext>(options =>
                options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

            builder.Services.Configure<NMB_HlabSystem_Backend_.Services.SmtpSettings>(
                builder.Configuration.GetSection("Smtp"));

            builder.Services.AddScoped<
                NMB_HlabSystem_Backend_.Services.IEmailService,
                NMB_HlabSystem_Backend_.Services.SmtpEmailService>();

            builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.LogoutPath = "/Account/Logout";
    });

            var app = builder.Build();

            using (var scope = app.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var emailService = scope.ServiceProvider.GetRequiredService<NMB_HlabSystem_Backend_.Services.IEmailService>();
                var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
                var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

                await db.Database.MigrateAsync();

                await DbInitializer.SeedInitialAdminAsync(db, emailService, config, logger);
            }

            // Configure the HTTP request pipeline.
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