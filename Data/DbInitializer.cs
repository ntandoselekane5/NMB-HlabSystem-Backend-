using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using NMB_HlabSystem_Backend_.Data;
using NMB_HlabSystem_Backend_.Models;
using NMB_HlabSystem_Backend_.Services;
using NMB_HlabSystem_Backend_.Utilities;


namespace NMB_HlabSystem_Backend_.Data
{
    public static class DbInitializer
    {
        // Call this once at startup (see Program.cs snippet below).
        // Safe to run every time the app starts - it's a no-op once an
        // Admin already exists.
        public static async Task SeedInitialAdminAsync(
            ApplicationDbContext db,
            IEmailService emailService,
            IConfiguration config,
            ILogger logger)
        {
            bool adminExists = await db.Users.AnyAsync(u => u.Role == UserRole.Admin);
            if (adminExists) return;

            var email = config["InitialAdmin:Email"];
            var firstName = config["InitialAdmin:FirstName"] ?? "System";
            var surname = config["InitialAdmin:Surname"] ?? "Administrator";
            var phone = config["InitialAdmin:Phone"] ?? "0000000000";

            if (string.IsNullOrWhiteSpace(email))
            {
                logger.LogWarning(
                    "No InitialAdmin:Email configured - skipping first-admin seed. " +
                    "Add an 'InitialAdmin' section to appsettings.json to enable it.");
                return;
            }

            var passwordHasher = new PasswordHasher<User>();
            var tempPassword = SecureTokenGenerator.GenerateTemporaryPassword();

            var admin = new User
            {
                FirstName = firstName,
                Surname = surname,
                Phone = phone,
                Email = email,
                Role = UserRole.Admin,
                MustChangePassword = true
            };
            admin.PasswordHash = passwordHasher.HashPassword(admin, tempPassword);

            db.Users.Add(admin);
            await db.SaveChangesAsync();

            // Log it - this runs before the app is necessarily reachable from
            // outside, so the console log is the fallback of record even if
            // the email below fails (e.g. SMTP not configured yet).
            logger.LogWarning(
                "Seeded initial Admin account. Email: {Email} | Temporary password: {Password} " +
                "-- store this securely and delete it from logs after first login.",
                email, tempPassword);

            try
            {
                await emailService.SendAsync(
                    email,
                    "Your Admin account has been created",
                    $"<p>An initial Admin account has been created.</p>" +
                    $"<p>Username: <b>{email}</b></p>" +
                    $"<p>Temporary password: <b>{tempPassword}</b></p>" +
                    $"<p>You will be required to change this password on first login.</p>");
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex,
                    "Could not email the initial Admin credentials - check the console log above instead.");
            }
        }
    }
}
