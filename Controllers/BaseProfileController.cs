using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using NMB_HlabSystem_Backend_.Data;
using NMB_HlabSystem_Backend_.Models;
using NMB_HlabSystem_Backend_.ViewModels;

namespace NMB_HlabSystem_Backend_.Controllers
{
    [Authorize]
    public abstract class BaseProfileController : Controller
    {
        private const string SettingsView = "~/Views/Shared/ProfileSettings.cshtml";

        protected readonly ApplicationDbContext Db;
        protected readonly PasswordHasher<User> PasswordHasher;

        protected BaseProfileController(ApplicationDbContext db)
        {
            Db = db;
            PasswordHasher = new PasswordHasher<User>();
        }

        protected abstract string LayoutPath { get; }


        protected int CurrentUserId =>
            int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        // A user who does not need a password change stays that way for a short while,
        // so ordinary pages skip the extra user lookup. A required change is never cached.
        private async Task<bool> MustChangePasswordAsync(int userId)
        {
            var cache = HttpContext.RequestServices.GetService<IMemoryCache>();
            var key = "pwdchg:" + userId;
            if (cache != null && cache.TryGetValue(key, out bool mustChange) && !mustChange)
                return false;

            mustChange = await Db.Users.AsNoTracking().AnyAsync(u => u.Id == userId && u.MustChangePassword);
            if (!mustChange)
                cache?.Set(key, false, TimeSpan.FromSeconds(30));
            return mustChange;
        }

        private static readonly HashSet<string> ForcedChangeAllowedActions =
            new(StringComparer.OrdinalIgnoreCase) { nameof(UpdatePassword), nameof(ProfileSettings) };

        // A pending forced password change gates every portal page, not just the post-login redirect.
        public override async Task OnActionExecutionAsync(
            Microsoft.AspNetCore.Mvc.Filters.ActionExecutingContext context,
            Microsoft.AspNetCore.Mvc.Filters.ActionExecutionDelegate next)
        {
            var action = (context.ActionDescriptor as Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor)?.ActionName;
            if (User.Identity?.IsAuthenticated == true
                && action != null
                && !ForcedChangeAllowedActions.Contains(action)
                && int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)
                && await MustChangePasswordAsync(userId))
            {
                var isAjax = Request.Headers.XRequestedWith == "XMLHttpRequest"
                             || Request.Path.StartsWithSegments("/api");
                context.Result = isAjax
                    ? new ObjectResult(new { ok = false, message = "You must change your password before continuing." }) { StatusCode = StatusCodes.Status403Forbidden }
                    : RedirectToAction(nameof(UpdatePassword));
                return;
            }

            // Controller's implementation runs the derived OnActionExecuting/OnActionExecuted hooks.
            await base.OnActionExecutionAsync(context, next);
        }



        // One "Profile Settings" page per role: personal details + change password.
        [HttpGet]
        public virtual async Task<IActionResult> ProfileSettings()
        {
            var user = await Db.Users.FindAsync(CurrentUserId);

            if (user == null)
                return NotFound();

            return RenderSettings(user, forced: user.MustChangePassword);
        }

        [HttpGet]
        public virtual Task<IActionResult> Profile()
            => Task.FromResult<IActionResult>(RedirectToAction(nameof(ProfileSettings)));



        [HttpPost]
        [ValidateAntiForgeryToken]
        public virtual async Task<IActionResult> UpdateProfile(UpdateProfileViewModel model)
        {
            if (!ModelState.IsValid)
                return SettingsError("Your details were not saved.", ModelErrors());


            var user = await Db.Users.FindAsync(CurrentUserId);

            if (user == null)
                return NotFound();



            var verifyResult = PasswordHasher.VerifyHashedPassword(
                user,
                user.PasswordHash,
                model.CurrentPassword);

            if (verifyResult == PasswordVerificationResult.Failed)
                return SettingsError("Current password is incorrect. Your details were not updated.");



            var newEmail = model.Email.Trim();
            var newUsername = string.IsNullOrWhiteSpace(model.Username)
                ? newEmail
                : model.Username.Trim();

            bool emailChanged =
                !string.Equals(
                    user.Email,
                    newEmail,
                    StringComparison.OrdinalIgnoreCase);

            // Email = username policy: changing email also updates username.
            if (emailChanged)
                newUsername = newEmail;

            bool usernameChanged =
                !string.Equals(
                    user.Username,
                    newUsername,
                    StringComparison.OrdinalIgnoreCase);



            if (emailChanged)
            {
                bool emailTaken = await Db.Users.AnyAsync(u =>
                    u.Id != user.Id &&
                    (u.Email.ToLower() == newEmail.ToLower()
                     || u.Username.ToLower() == newEmail.ToLower()));

                if (emailTaken)
                    return SettingsError("That email address is already in use by another account.");
            }

            if (usernameChanged)
            {
                bool usernameTaken = await Db.Users.AnyAsync(u =>
                    u.Id != user.Id &&
                    (u.Username.ToLower() == newUsername.ToLower()
                     || u.Email.ToLower() == newUsername.ToLower()));

                if (usernameTaken)
                    return SettingsError("That username is already in use by another account.");
            }



            user.FirstName = model.FirstName.Trim();
            user.Surname = model.Surname.Trim();
            user.Phone = model.Phone.Trim();
            user.Email = newEmail;
            user.Username = newUsername;

            await Db.SaveChangesAsync();

            await RefreshUserClaimsAsync(user);

            Notice("Your profile was updated successfully.", "Profile saved");

            return RedirectToAction(nameof(ProfileSettings));
        }



        [HttpGet]
        public virtual async Task<IActionResult> UpdatePassword()
        {
            var user = await Db.Users.FindAsync(CurrentUserId);

            if (user == null)
                return NotFound();

            if (user.MustChangePassword)
                return RenderSettings(user, forced: true);

            return RedirectToAction(nameof(ProfileSettings), null, null, "password");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public virtual async Task<IActionResult> UpdatePassword(UpdatePasswordViewModel model)
        {
            if (!ModelState.IsValid)
                return SettingsError("Your password was not changed.", ModelErrors(), "password");


            var user = await Db.Users.FindAsync(CurrentUserId);

            if (user == null)
                return NotFound();



            var verifyResult = PasswordHasher.VerifyHashedPassword(
                user,
                user.PasswordHash,
                model.CurrentPassword);

            if (verifyResult == PasswordVerificationResult.Failed)
                return SettingsError("Current password is incorrect. Your password was not changed.", null, "password");

            if (model.NewPassword == model.CurrentPassword)
                return SettingsError("Your new password must be different from your current password.", null, "password");



            bool wasForced = user.MustChangePassword;

            user.PasswordHash =
                PasswordHasher.HashPassword(user, model.NewPassword);

            user.LastPasswordChangeAt = DateTime.UtcNow;

            // Removes forced password change requirement
            user.MustChangePassword = false;
            user.SecurityStamp = Models.User.NewSecurityStamp();

            await Db.SaveChangesAsync();
            await RefreshUserClaimsAsync(user);



            Notice("Your password was updated successfully. Use the new password next time you sign in.", "Password changed");

            // A forced change was the gate into the portal, so continue to the dashboard.
            return wasForced
                ? RedirectAfterPasswordChange()
                : RedirectToAction(nameof(ProfileSettings));
        }




        private IActionResult RenderSettings(User user, bool forced)
        {
            ViewData["Layout"] = LayoutPath;
            ViewData["ActivePage"] = "ProfileSettings";
            ViewData["Title"] = forced ? "Change Password" : "Profile Settings";

            ViewBag.MustChangePassword = forced;
            ViewBag.Controller = ControllerContext.ActionDescriptor.ControllerName;

            var model = new UpdateProfileViewModel
            {
                FirstName = user.FirstName,
                Surname = user.Surname,
                Phone = user.Phone ?? string.Empty,
                Email = user.Email,
                Username = user.Username
            };

            ViewBag.Role = user.Role.ToString();
            ViewBag.LastPasswordChangeAt = user.LastPasswordChangeAt;

            return View(SettingsView, model);
        }

        private IActionResult SettingsError(string message, IEnumerable<string>? details = null, string? fragment = null)
        {
            var list = details?.Where(d => !string.IsNullOrWhiteSpace(d)).Distinct().ToList();

            Notice(
                list is { Count: > 0 } ? message + " " + string.Join(" ", list) : message,
                "Please check your details",
                "error");

            return RedirectToAction(nameof(ProfileSettings), null, null, fragment);
        }

        private IEnumerable<string> ModelErrors() =>
            ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage);

        protected void Notice(string message, string title, string tone = "success")
        {
            TempData["ShellNotice"] = message;
            TempData["ShellNoticeTitle"] = title;
            TempData["ShellNoticeTone"] = tone;
        }



        // Redirect users to their correct dashboard after password changes
        protected virtual IActionResult RedirectAfterPasswordChange()
        {
            var role = User.FindFirstValue(ClaimTypes.Role);

            return role switch
            {
                "Admin" => RedirectToAction("Dashboard", "Admin"),
                "Doctor" => RedirectToAction("Dashboard", "Doctor"),
                "LabTechnician" => RedirectToAction("Dashboard", "LabTechnician"),
                "LabManager" => RedirectToAction("Dashboard", "LabManager"),
                "Patient" => RedirectToAction("Dashboard", "Patient"),
                _ => RedirectToAction(nameof(ProfileSettings))
            };
        }




        protected async Task RefreshUserClaimsAsync(User user)
        {
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, $"{user.FirstName} {user.Surname}"),
                new Claim(ClaimTypes.Email, user.Email),
                new Claim(ClaimTypes.Role, user.Role.ToString()),
                new Claim(Models.User.SecurityStampClaim, user.SecurityStamp)
            };

            var identity = new ClaimsIdentity(
                claims,
                CookieAuthenticationDefaults.AuthenticationScheme);

            HttpContext.Items["AuditSkipLogin"] = true;
            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(identity),
                new AuthenticationProperties { IsPersistent = true });
        }
    }
}
