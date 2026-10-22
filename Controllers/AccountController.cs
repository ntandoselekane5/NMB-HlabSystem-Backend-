using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NMB_HlabSystem_Backend_.Data;
using NMB_HlabSystem_Backend_.Models;
using NMB_HlabSystem_Backend_.Services;
using NMB_HlabSystem_Backend_.ViewModels;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using NMB_HlabSystem_Backend_.Utilities;

namespace NMB_HlabSystem_Backend_.Controllers
{
    public class AccountController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly PasswordHasher<User> _passwordHasher;
        private readonly IEmailService _emailService;

        public AccountController(ApplicationDbContext db, IEmailService emailService)
        {
            _db = db;
            _emailService = emailService;
            _passwordHasher = new PasswordHasher<User>();
        }

        [HttpGet]
        public IActionResult Register() => View();

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(PatientRegisterViewModel model)
        {
            model.Email = (model.Email ?? "").Trim();
            model.Username = model.Email;
            ModelState.Remove(nameof(model.Username));

            if (!ModelState.IsValid) return View(model);

            var email = model.Email.ToLower();
            bool emailTaken = await _db.Users.AnyAsync(u =>
                u.Email.ToLower() == email || u.Username.ToLower() == email);
            if (emailTaken)
            {
                ModelState.AddModelError(nameof(model.Email), "An account with this email already exists.");
                return View(model);
            }

            bool idTaken = await _db.Users.AnyAsync(u => u.SAIdNumber == model.SouthAfricanIdNumber);
            if (idTaken)
            {
                ModelState.AddModelError(nameof(model.SouthAfricanIdNumber), "An account already exists with this ID number.");
                return View(model);
            }

            var user = new User
            {
                Username = model.Email.Trim(),
                FirstName = model.FirstName.Trim(),
                Surname = model.Surname.Trim(),
                SAIdNumber = model.SouthAfricanIdNumber.Trim(),
                DateOfBirth = model.DateOfBirth,
                Phone = model.Cellphone.Trim(),
                Address = model.HomeAddress.Trim(),
                Email = model.Email.Trim(),
                Role = UserRole.Patient,
                MustChangePassword = false
            };
            user.PasswordHash = _passwordHasher.HashPassword(user, model.Password);

            user.PatientProfile = new PatientProfile
            {
                MedicalAidProvider = string.IsNullOrWhiteSpace(model.MedicalAidProvider) ? null : model.MedicalAidProvider.Trim(),
                MedicalAidNumber = string.IsNullOrWhiteSpace(model.MedicalAidNumber) ? null : model.MedicalAidNumber.Trim(),
                EmergencyContactName = model.EmergencyContactName.Trim(),
                EmergencyContactPhone = model.EmergencyContactPhone.Trim()
            };

            _db.Users.Add(user);
            await _db.SaveChangesAsync();

            TempData["LoginMessage"] = "Registration successful. You can now log in.";
            return RedirectToAction(nameof(Login));
        }

        [HttpGet]
        public IActionResult Login() => View();

        [HttpGet]
        public IActionResult AccessDenied() => View();

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(string email, string password)
        {
            var login = (email ?? string.Empty).Trim().ToLower();
            var user = await _db.Users.FirstOrDefaultAsync(u =>
                u.Email.ToLower() == login || u.Username.ToLower() == login);

            if (user == null || !user.IsActive ||
                _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, password) == PasswordVerificationResult.Failed)
            {
                ModelState.AddModelError(string.Empty, "Invalid email or password.");
                return View();
            }

            await SignInUserAsync(user);

            if (user.MustChangePassword)
            {
                switch (user.Role)
                {
                    case UserRole.Admin:
                        return RedirectToAction("UpdatePassword", "Admin");

                    case UserRole.Doctor:
                        return RedirectToAction("UpdatePassword", "Doctor");

                    case UserRole.LabTechnician:
                        return RedirectToAction("UpdatePassword", "LabTechnician");

                    case UserRole.LabManager:
                        return RedirectToAction("UpdatePassword", "LabManager");

                    case UserRole.Patient:
                        return RedirectToAction("UpdatePassword", "Patient");

                    default:
                        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                        return RedirectToAction(nameof(Login));
                }
            } // wherever your change-password action lives

            switch (user.Role)
            {
                case UserRole.Admin:
                    return RedirectToAction("Dashboard", "Admin");

                case UserRole.Doctor:
                    return RedirectToAction("Dashboard", "Doctor");

                case UserRole.LabTechnician:
                    return RedirectToAction("Dashboard", "LabTechnician");

                case UserRole.LabManager:
                    return RedirectToAction("Dashboard", "LabManager");

                case UserRole.Patient:
                    return RedirectToAction("Dashboard", "Patient");

                default:
                    await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                    return RedirectToAction(nameof(Login));
            } // adjust per role landing page later
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            if (int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            {
                await _db.Users.Where(u => u.Id == userId)
                    .ExecuteUpdateAsync(s => s.SetProperty(u => u.SecurityStamp, Models.User.NewSecurityStamp()));
            }
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction(nameof(Login));
        }

        [HttpGet]
        public IActionResult ForgotPassword() => View();

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ForgotPassword(string email)
        {
            if (string.IsNullOrWhiteSpace(email) ||
                !new EmailAddressAttribute().IsValid(email) ||
                !email.Contains('.', StringComparison.Ordinal))
            {
                ModelState.AddModelError(string.Empty, "Enter a valid email address.");
                return View();
            }

            var normalized = email.Trim().ToLower();
            var user = await _db.Users.FirstOrDefaultAsync(u => u.IsActive && u.Email.ToLower() == normalized);

            // Always show the same message - never reveal whether the email exists
            if (user != null)
            {
                var rawToken = SecureTokenGenerator.GenerateResetToken();

                _db.PasswordResetTokens.Add(new PasswordResetToken
                {
                    UserId = user.Id,
                    TokenHash = SecureTokenGenerator.Hash(rawToken),
                    ExpiresAt = DateTime.UtcNow.AddHours(1)
                });
                await _db.SaveChangesAsync();

                var resetLink = Url.Action(nameof(ResetPassword), "Account",
                    new { userId = user.Id, token = rawToken }, Request.Scheme);

                try
                {
                    await _emailService.SendAsync(
                        user.Email,
                        "Reset your password",
                        $"<p>Click the link below to reset your password. This link expires in 1 hour.</p>" +
                        $"<p><a href=\"{resetLink}\">Reset Password</a></p>");
                }
                catch (Exception)
                {
                    TempData["LoginMessage"] = "We could not send the reset email right now. Please try again later.";
                    return RedirectToAction(nameof(Login));
                }
            }

            TempData["LoginMessage"] = "If an account with that email exists, a reset link has been sent.";
            return RedirectToAction(nameof(Login));
        }

        [HttpGet]
        public IActionResult ResetPassword(int userId, string token)
        {
            return View(new ResetPasswordViewModel { UserId = userId, Token = token });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var tokenHash = SecureTokenGenerator.Hash(model.Token);
            var resetToken = await _db.PasswordResetTokens
                .Include(t => t.User)
                .FirstOrDefaultAsync(t => t.UserId == model.UserId && t.TokenHash == tokenHash);

            if (resetToken == null || resetToken.IsUsed || resetToken.ExpiresAt < DateTime.UtcNow)
            {
                ModelState.AddModelError(string.Empty, "This reset link is invalid or has expired. Please request a new one.");
                return View(model);
            }

            resetToken.User.PasswordHash = _passwordHasher.HashPassword(resetToken.User, model.NewPassword);
            resetToken.User.LastPasswordChangeAt = DateTime.UtcNow;
            resetToken.User.MustChangePassword = false;
            resetToken.User.SecurityStamp = Models.User.NewSecurityStamp();
            resetToken.IsUsed = true;
            await _db.PasswordResetTokens
                .Where(t => t.UserId == model.UserId && t.Id != resetToken.Id && !t.IsUsed)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.IsUsed, true));

            await _db.SaveChangesAsync();

            TempData["LoginMessage"] = "Your password has been reset. You can now log in.";
            return RedirectToAction(nameof(Login));
        }

        private async Task SignInUserAsync(User user)
        {
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, $"{user.FirstName} {user.Surname}"),
                new Claim(ClaimTypes.Email, user.Email),
                new Claim(ClaimTypes.Role, user.Role.ToString()),
                new Claim(Models.User.SecurityStampClaim, user.SecurityStamp)
            };

            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(identity),
                new AuthenticationProperties { IsPersistent = true });

            HttpContext.Response.Cookies.Append(UserNotice.LoginCookie, "1", new CookieOptions
            {
                HttpOnly = true,
                IsEssential = true,
                SameSite = SameSiteMode.Lax,
                Secure = HttpContext.Request.IsHttps,
                MaxAge = TimeSpan.FromHours(12),
                Path = HttpContext.Request.PathBase.HasValue ? HttpContext.Request.PathBase.Value! : "/"
            });
        }
    }

    public class ResetPasswordViewModel
    {
        public int UserId { get; set; }
        public string Token { get; set; } = string.Empty;

        [System.ComponentModel.DataAnnotations.Required]
        [NMB_HlabSystem_Backend_.Validation.PasswordComplexity]
        public string NewPassword { get; set; } = string.Empty;

        [System.ComponentModel.DataAnnotations.Required]
        [System.ComponentModel.DataAnnotations.Compare(nameof(NewPassword))]
        public string ConfirmPassword { get; set; } = string.Empty;
    }
}