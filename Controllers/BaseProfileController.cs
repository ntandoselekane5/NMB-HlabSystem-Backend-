using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NMB_HlabSystem_Backend_.Data;
using NMB_HlabSystem_Backend_.Models;
using NMB_HlabSystem_Backend_.ViewModels;

namespace NMB_HlabSystem_Backend_.Controllers
{
    [Authorize]
    public abstract class BaseProfileController : Controller
    {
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



        [HttpGet]
        public virtual async Task<IActionResult> Profile()
        {
            var user = await Db.Users.FindAsync(CurrentUserId);

            if (user == null)
                return NotFound();


            ViewData["Layout"] = LayoutPath;

            ViewBag.FirstName = user.FirstName;
            ViewBag.Surname = user.Surname;
            ViewBag.Phone = user.Phone;
            ViewBag.Email = user.Email;
            ViewBag.Username = user.Username;
            ViewBag.Role = user.Role.ToString();


            return View("~/Views/Shared/Profile.cshtml");
        }



        [HttpPost]
        [ValidateAntiForgeryToken]
        public virtual async Task<IActionResult> UpdateProfile(UpdateProfileViewModel model)
        {
            if (!ModelState.IsValid)
            {
                TempData["ProfileError"] =
                    "Please correct the highlighted fields and try again.";

                return RedirectToAction(nameof(Profile));
            }


            var user = await Db.Users.FindAsync(CurrentUserId);

            if (user == null)
                return NotFound();



            var verifyResult = PasswordHasher.VerifyHashedPassword(
                user,
                user.PasswordHash,
                model.CurrentPassword);



            if (verifyResult == PasswordVerificationResult.Failed)
            {
                TempData["ProfileError"] =
                    "Current password is incorrect. Your details were not updated.";

                return RedirectToAction(nameof(Profile));
            }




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
                {
                    TempData["ProfileError"] =
                        "That email address is already in use by another account.";

                    return RedirectToAction(nameof(Profile));
                }
            }

            if (usernameChanged)
            {
                bool usernameTaken = await Db.Users.AnyAsync(u =>
                    u.Id != user.Id &&
                    (u.Username.ToLower() == newUsername.ToLower()
                     || u.Email.ToLower() == newUsername.ToLower()));

                if (usernameTaken)
                {
                    TempData["ProfileError"] =
                        "That username is already in use by another account.";

                    return RedirectToAction(nameof(Profile));
                }
            }




            user.FirstName = model.FirstName.Trim();
            user.Surname = model.Surname.Trim();
            user.Phone = model.Phone.Trim();
            user.Email = newEmail;
            user.Username = newUsername;



            await Db.SaveChangesAsync();

            await RefreshUserClaimsAsync(user);



            TempData["ProfileSuccess"] =
                "Your profile was updated successfully.";


            return RedirectToAction(nameof(Profile));
        }



        [HttpGet]
        public virtual async Task<IActionResult> UpdatePassword()
        {
            var user = await Db.Users.FindAsync(CurrentUserId);

            if (user == null)
                return NotFound();

            ViewData["Layout"] = LayoutPath;
            ViewBag.MustChangePassword = user.MustChangePassword;

            // One shared view for every role - see Views/Shared/UpdatePassword.cshtml
            return View("~/Views/Shared/UpdatePassword.cshtml");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public virtual async Task<IActionResult> UpdatePassword(UpdatePasswordViewModel model)
        {
            if (!ModelState.IsValid)
            {
                TempData["ProfileError"] =
                    "Please correct the highlighted fields and try again.";

                return RedirectToAction(nameof(Profile));
            }



            var user = await Db.Users.FindAsync(CurrentUserId);


            if (user == null)
                return NotFound();




            var verifyResult = PasswordHasher.VerifyHashedPassword(
                user,
                user.PasswordHash,
                model.CurrentPassword);




            if (verifyResult == PasswordVerificationResult.Failed)
            {
                TempData["ProfileError"] =
                    "Current password is incorrect. Your password was not changed.";

                return RedirectToAction(nameof(Profile));
            }





            user.PasswordHash =
                PasswordHasher.HashPassword(user, model.NewPassword);


            user.LastPasswordChangeAt = DateTime.UtcNow;


            // Removes forced password change requirement
            user.MustChangePassword = false;



            await Db.SaveChangesAsync();



            TempData["ProfileSuccess"] =
                "Your password was updated successfully.";



            // Redirect user to their role dashboard
            return RedirectAfterPasswordChange();
        }





        // Redirect users to their correct dashboard after password changes
        protected virtual IActionResult RedirectAfterPasswordChange()
        {
            var role = User.FindFirstValue(ClaimTypes.Role);


            return role switch
            {
                "Admin" =>
                    RedirectToAction("Dashboard", "Admin"),


                "Doctor" =>
                    RedirectToAction("Dashboard", "Doctor"),


                "LabTechnician" =>
                    RedirectToAction("Dashboard", "LabTechnician"),


                "LabManager" =>
                    RedirectToAction("Dashboard", "LabManager"),


                "Patient" =>
                    RedirectToAction("Dashboard", "Patient"),


                _ =>
                    RedirectToAction(nameof(Profile))
            };
        }




        protected async Task RefreshUserClaimsAsync(User user)
        {
            var claims = new List<Claim>
            {
                new Claim(
                    ClaimTypes.NameIdentifier,
                    user.Id.ToString()),


                new Claim(
                    ClaimTypes.Name,
                    $"{user.FirstName} {user.Surname}"),


                new Claim(
                    ClaimTypes.Email,
                    user.Email),


                new Claim(
                    ClaimTypes.Role,
                    user.Role.ToString())
            };



            var identity =
                new ClaimsIdentity(
                    claims,
                    CookieAuthenticationDefaults.AuthenticationScheme);



            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(identity));
        }
    }
}
