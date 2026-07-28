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
    // Every role controller (Admin/Doctor/LabTechnician/LabManager/Patient)
    // inherits this instead of re-implementing Profile/UpdateProfile/UpdatePassword.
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


        // Each derived controller points this at its own layout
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




            bool emailChanged =
                !string.Equals(
                    user.Email,
                    model.Email,
                    StringComparison.OrdinalIgnoreCase);



            if (emailChanged)
            {
                bool emailTaken = await Db.Users.AnyAsync(u =>
                    u.Id != user.Id &&
                    u.Email.ToLower() == model.Email.ToLower());


                if (emailTaken)
                {
                    TempData["ProfileError"] =
                        "That email address is already in use by another account.";

                    return RedirectToAction(nameof(Profile));
                }
            }




            user.FirstName = model.FirstName.Trim();
            user.Surname = model.Surname.Trim();
            user.Phone = model.Phone.Trim();
            user.Email = model.Email.Trim();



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