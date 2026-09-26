using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using NMB_HlabSystem_Backend_.Data;
using NMB_HlabSystem_Backend_.Models;
using NMB_HlabSystem_Backend_.Services;
using NMB_HlabSystem_Backend_.Utilities;
using NMB_HlabSystem_Backend_.ViewModels;

namespace NMB_HlabSystem_Backend_.Controllers
{
    [Authorize(Roles = nameof(UserRole.Admin))]
    public class StaffController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly PasswordHasher<User> _passwordHasher;
        private readonly IEmailService _emailService;

        public StaffController(ApplicationDbContext db, IEmailService emailService)
        {
            _db = db;
            _emailService = emailService;
            _passwordHasher = new PasswordHasher<User>();
        }

        [HttpGet]
        public IActionResult Create()
        {
            ViewBag.Roles = Enum.GetValues<UserRole>()
                .Where(r => r is not UserRole.Patient and not UserRole.Admin)
                .Select(r => new SelectListItem(r.ToString(), r.ToString()))
                .ToList();
            return View(new CreateStaffViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CreateStaffViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            if (model.Role == UserRole.Patient)
            {
                ModelState.AddModelError(nameof(model.Role), "Patients must self-register, not be created here.");
                return View(model);
            }

            bool emailTaken = await _db.Users.AnyAsync(u => u.Email.ToLower() == model.Email.ToLower());
            if (emailTaken)
            {
                ModelState.AddModelError(nameof(model.Email), "An account with this email already exists.");
                return View(model);
            }

            var tempPassword = SecureTokenGenerator.GenerateTemporaryPassword();

            var user = new User
            {
                Username = model.Email.Trim(),
                FirstName = model.FirstName.Trim(),
                Surname = model.Surname.Trim(),
                Phone = model.Phone.Trim(),
                Email = model.Email.Trim(),
                Role = model.Role,
                MustChangePassword = true,
                SAIdNumber = Guid.NewGuid().ToString("N")[..13],
                DateOfBirth = new DateTime(1985, 1, 1),
                Address = "NMB"
            };
            user.PasswordHash = _passwordHasher.HashPassword(user, tempPassword);

            _db.Users.Add(user);
            await _db.SaveChangesAsync();

            await _emailService.SendAsync(
                user.Email,
                "Your account has been created",
                $"<p>Hello {user.FirstName},</p>" +
                $"<p>An account has been created for you as a <b>{user.Role}</b>.</p>" +
                $"<p>Your username is your email address: <b>{user.Email}</b></p>" +
                $"<p>Your temporary password is: <b>{tempPassword}</b></p>" +
                $"<p>You will be required to change this password when you first log in.</p>");

            TempData["ProfileSuccess"] = $"{user.Role} account created for {user.Email}. Temporary credentials emailed.";
            return RedirectToAction(nameof(Create));
        }
    }
}
