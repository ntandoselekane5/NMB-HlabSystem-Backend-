using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NMB_HlabSystem_Backend_.Data;
using NMB_HlabSystem_Backend_.DTOs;
using NMB_HlabSystem_Backend_.Models;
using NMB_HlabSystem_Backend_.Services;
using NMB_HlabSystem_Backend_.Utilities;
using NMB_HlabSystem_Backend_.ViewModels;
using System.Text.Encodings.Web;

namespace NMB_HlabSystem_Backend_.Controllers
{
    [Authorize(Roles = nameof(UserRole.Admin))]
    public class AdminController : BaseProfileController
    {
        private readonly ApplicationDbContext _db;
        private readonly PasswordHasher<User> _passwordHasher;
        private readonly IEmailService _emailService;
        private readonly ILogger<AdminController> _logger;

        public AdminController(ApplicationDbContext db, IEmailService emailService, ILogger<AdminController> logger) : base(db)
        {
            _db = db;
            _passwordHasher = new PasswordHasher<User>();
            _emailService = emailService;
            _logger = logger;
        }

        protected override string LayoutPath =>
            "~/Views/Shared/_AdminLayout.cshtml";

        // GET: /Admin/Dashboard
        public async Task<IActionResult> Dashboard()
        {
            var data = await LoadDashboard();
            ViewBag.TotalUsers = data.TotalUsers;
            ViewBag.PendingRequests = data.PendingRequests;
            ViewBag.CategoryCount = data.CategoryCount;
            ViewBag.MedicationCount = data.MedicationCount;
            ViewBag.ConditionCount = data.ConditionCount;
            ViewBag.AllergyCount = data.AllergyCount;
            ViewBag.RecentUsers = data.Users;
            ViewBag.RecentActivity = data.Activity;
            return View();
        }

        // Polled by the dashboard so counts, the user preview and recent activity follow the database.
        [HttpGet]
        public async Task<IActionResult> DashboardFeed()
        {
            Response.Headers.CacheControl = "no-store";
            var data = await LoadDashboard();
            return Json(new
            {
                totalUsers = data.TotalUsers,
                pendingRequests = data.PendingRequests,
                categoryCount = data.CategoryCount,
                medicationCount = data.MedicationCount,
                conditionCount = data.ConditionCount,
                allergyCount = data.AllergyCount,
                users = data.Users.Select(u => new
                {
                    name = u.FirstName + " " + u.Surname,
                    email = u.Email,
                    roleKey = RoleKey(u.Role),
                    roleLabel = RoleLabel(u.Role),
                    tone = StatusPills.Tone(RoleLabel(u.Role))
                }),
                activity = data.Activity.Select(a => new
                {
                    actor = a.Actor,
                    description = a.Description,
                    time = a.OccurredAtUtc.ToLocalTime().ToString("dd MMM yyyy HH:mm")
                })
            });
        }

        private async Task<DashboardSnapshot> LoadDashboard()
        {
            var activeUsers = _db.Users.AsNoTracking().Where(u => u.IsActive);
            return new DashboardSnapshot(
                await activeUsers.CountAsync(),
                await _db.LabTestRequests.AsNoTracking().CountAsync(r => r.RequestStatusId == StatusMapper.RequestPending),
                await _db.ConditionCategories.AsNoTracking().CountAsync(c => !c.IsArchived)
                    + await _db.AllergyCategories.AsNoTracking().CountAsync(c => !c.IsArchived)
                    + await _db.MedicationCategories.AsNoTracking().CountAsync(c => !c.IsArchived),
                await _db.Medications.AsNoTracking().CountAsync(m => !m.IsArchived),
                await _db.MedicalConditions.AsNoTracking().CountAsync(c => !c.IsArchived),
                await _db.Allergies.AsNoTracking().CountAsync(a => !a.IsArchived),
                await activeUsers.OrderBy(u => u.Surname).ThenBy(u => u.FirstName).Take(5).ToListAsync(),
                await _db.AuditEntries.AsNoTracking().OrderByDescending(a => a.OccurredAtUtc).Take(5).ToListAsync());
        }

        private sealed record DashboardSnapshot(
            int TotalUsers,
            int PendingRequests,
            int CategoryCount,
            int MedicationCount,
            int ConditionCount,
            int AllergyCount,
            List<User> Users,
            List<AuditEntry> Activity);
        public async Task<IActionResult> Users()
        {
            var users = await _db.Users
                .AsNoTracking()
                .OrderBy(u => u.Surname).ThenBy(u => u.FirstName)
                .ToListAsync();
            return View(users);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> ActivateUser(int id) => ChangeUserActive(id, true);

        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> DeactivateUser(int id) => ChangeUserActive(id, false);

        private async Task<IActionResult> ChangeUserActive(int id, bool isActive)
        {
            var user = await _db.Users.FindAsync(id);
            if (user == null) return NotFound();

            if (!isActive)
            {
                if (User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value == id.ToString())
                {
                    TempData["UserActionError"] = "You cannot deactivate your own account.";
                    return RedirectToAction(nameof(Users));
                }
                if (user.Role == UserRole.Admin &&
                    !await _db.Users.AnyAsync(u => u.Id != id && u.Role == UserRole.Admin && u.IsActive))
                {
                    TempData["UserActionError"] = "At least one admin account must remain active.";
                    return RedirectToAction(nameof(Users));
                }
            }

            if (user.IsActive == isActive)
            {
                TempData["UserUpdated"] = $"{user.FirstName} {user.Surname} is already {(isActive ? "active" : "inactive")}.";
                return RedirectToAction(nameof(Users));
            }

            user.IsActive = isActive;
            await _db.SaveChangesAsync();
            TempData["UserUpdated"] = $"{user.FirstName} {user.Surname} was {(isActive ? "activated" : "deactivated")}.";
            return RedirectToAction(nameof(Users));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SendUserPasswordReset(int id)
        {
            var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == id);
            if (user == null) return NotFound();
            if (!user.IsActive)
            {
                TempData["UserActionError"] = "Activate this account before sending a reset link.";
                return RedirectToAction(nameof(Users));
            }

            var rawToken = SecureTokenGenerator.GenerateResetToken();
            var resetToken = new PasswordResetToken
            {
                UserId = user.Id,
                TokenHash = SecureTokenGenerator.Hash(rawToken),
                ExpiresAt = DateTime.UtcNow.AddHours(1)
            };
            var link = Url.Action("ResetPassword", "Account",
                new { userId = user.Id, token = rawToken }, Request.Scheme);
            if (string.IsNullOrEmpty(link))
            {
                TempData["UserActionError"] = "Could not generate the reset link.";
                return RedirectToAction(nameof(Users));
            }

            _db.PasswordResetTokens.Add(resetToken);
            await _db.SaveChangesAsync();
            try
            {
                await _emailService.SendAsync(user.Email, "Reset your password",
                    "<p>An administrator requested a password reset for your account. " +
                    "If you did not expect this, you can ignore this email.</p>" +
                    "<p>This link expires in 1 hour.</p><p><a href=\"" +
                    HtmlEncoder.Default.Encode(link) + "\">Reset Password</a></p>");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send password reset email for user {UserId}", user.Id);
                _db.PasswordResetTokens.Remove(resetToken);
                await _db.SaveChangesAsync();
                TempData["UserActionError"] = "The reset email could not be sent. Check the mail settings and try again.";
                return RedirectToAction(nameof(Users));
            }

            TempData["UserUpdated"] = $"A password reset link was sent to {user.Email}.";
            return RedirectToAction(nameof(Users));
        }

        // GET: /Admin/CreateUser  (renders the create-user page/form)
        public async Task<IActionResult> CreateUser()
        {
            ViewBag.TestTypes = await _db.TestTypes.AsNoTracking()
                .Where(t => t.IsActive)
                .OrderBy(t => t.Category.CategoryName).ThenBy(t => t.TestName)
                .Select(t => new { t.Id, Name = t.TestName, Category = t.Category.CategoryName })
                .ToListAsync();
            return View();
        }

        // POST: /api/admin/users  (called by the CreateUser page's JS, or Postman/Swagger)
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Route("/api/admin/users")]
        public async Task<ActionResult<UserResponse>> CreateUserAccount([FromBody] CreateUserRequest request)
        {
            if (!ModelState.IsValid)
                return ValidationProblem(ModelState);

            if (!Enum.IsDefined(request.Role))
                return BadRequest(new { message = "Invalid role specified." });

            var email = request.Email.Trim();
            var emailLower = email.ToLower();

            // ---------- Uniqueness checks (fast, friendly errors) ----------
            if (await _db.Users.AnyAsync(u => u.Email.ToLower() == emailLower || u.Username.ToLower() == emailLower))
                return BadRequest(new { message = "Email is already in use." });

            if (await _db.Users.AnyAsync(u => u.SAIdNumber == request.SAIdNumber))
                return BadRequest(new { message = "A user with this SA ID Number already exists." });

            // Employee Number is checked across Admin/LabTechnician/LabManager so numbers
            // aren't reused across roles, in addition to the per-table DB unique index.
            if (request.Role is UserRole.Admin or UserRole.LabTechnician or UserRole.LabManager)
            {
                bool employeeNumberTaken =
                    await _db.AdminProfiles.AnyAsync(p => p.EmployeeNumber == request.EmployeeNumber) ||
                    await _db.LabTechnicianProfiles.AnyAsync(p => p.EmployeeNumber == request.EmployeeNumber) ||
                    await _db.LabManagerProfiles.AnyAsync(p => p.EmployeeNumber == request.EmployeeNumber);

                if (employeeNumberTaken)
                    return BadRequest(new { message = "Employee Number is already in use." });
            }

            if (request.Role == UserRole.Doctor &&
                await _db.DoctorProfiles.AnyAsync(p => p.HPCSANumber == request.HPCSANumber))
            {
                return BadRequest(new { message = "HPCSA Number is already in use." });
            }

            var testTypeIds = new List<int>();
            if (request.Role == UserRole.LabTechnician)
            {
                var requested = request.TestTypeIds!.Distinct().ToList();
                testTypeIds = await _db.TestTypes
                    .Where(t => t.IsActive && requested.Contains(t.Id))
                    .Select(t => t.Id)
                    .ToListAsync();
                if (testTypeIds.Count != requested.Count)
                    return BadRequest(new { message = "One or more of the selected test types are no longer available." });
            }

            var tempPassword = SecureTokenGenerator.GenerateTemporaryPassword();

            // ---------- Build the User + role profile ----------
            var user = new User
            {
                Username = email,
                Email = email,
                FirstName = request.FirstName.Trim(),
                Surname = request.Surname.Trim(),
                SAIdNumber = request.SAIdNumber.Trim(),
                DateOfBirth = request.DateOfBirth,
                Phone = request.Phone.Trim(),
                Address = request.Address.Trim(),
                Role = request.Role,
                IsActive = true,
                MustChangePassword = true
            };
            user.PasswordHash = _passwordHasher.HashPassword(user, tempPassword);

            switch (request.Role)
            {
                case UserRole.Admin:
                    user.AdminProfile = new AdminProfile
                    {
                        EmployeeNumber = request.EmployeeNumber!.Trim(),
                        AccessLevel = request.AccessLevel!.Value
                    };
                    break;

                case UserRole.Doctor:
                    user.DoctorProfile = new DoctorProfile
                    {
                        HPCSANumber = request.HPCSANumber!.Trim(),
                        Specialization = request.Specialization!.Trim(),
                        Qualification = string.IsNullOrWhiteSpace(request.Qualification) ? request.Specialization!.Trim() : request.Qualification.Trim(),
                        Department = string.IsNullOrWhiteSpace(request.Department) ? request.Specialization!.Trim() : request.Department.Trim()
                    };
                    break;

                case UserRole.Patient:
                    user.PatientProfile = new PatientProfile
                    {
                        MedicalAidProvider = string.IsNullOrWhiteSpace(request.MedicalAidProvider) ? null : request.MedicalAidProvider.Trim(),
                        MedicalAidNumber = string.IsNullOrWhiteSpace(request.MedicalAidNumber) ? null : request.MedicalAidNumber.Trim(),
                        EmergencyContactName = request.EmergencyContactName!.Trim(),
                        EmergencyContactPhone = request.EmergencyContactPhone!.Trim()
                    };
                    break;

                case UserRole.LabTechnician:
                    user.LabTechnicianProfile = new LabTechnicianProfile
                    {
                        EmployeeNumber = request.EmployeeNumber!.Trim(),
                        LabDepartment = request.LabDepartment!.Trim(),
                        Shift = request.Shift!.Value,
                        TestTypeId = testTypeIds[0]
                    };
                    foreach (var testTypeId in testTypeIds)
                        user.LabTechnicianProfile.Assignments.Add(new LabTechnicianTestAssignment { TestTypeId = testTypeId });
                    break;

                case UserRole.LabManager:
                    user.LabManagerProfile = new LabManagerProfile
                    {
                        EmployeeNumber = request.EmployeeNumber!.Trim(),
                        ManagedDepartment = request.ManagedDepartment!.Trim(),
                        YearsOfExperience = request.YearsOfExperience!.Value
                    };
                    break;

                default:
                    return BadRequest(new { message = "Invalid role specified." });
            }

            // ---------- Save atomically ----------
            await using var transaction = await _db.Database.BeginTransactionAsync();
            try
            {
                _db.Users.Add(user);
                await _db.SaveChangesAsync();
                await transaction.CommitAsync();
            }
            catch (DbUpdateException)
            {
                await transaction.RollbackAsync();
                return BadRequest(new
                {
                    message = "Could not create the user. One of the provided values (email, SA ID, employee number, or HPCSA number) is already in use."
                });
            }

            var loginUrl = Url.Action("Login", "Account", null, Request.Scheme);
            bool emailed = true;
            try
            {
                await _emailService.SendAsync(user.Email, "Your NMB Haematology Lab account",
                    $"<p>Hello {HtmlEncoder.Default.Encode(user.FirstName)},</p>" +
                    $"<p>An account has been created for you on the NMB Haematology Lab System as a <b>{RoleLabel(user.Role)}</b>.</p>" +
                    $"<p>Username (your e-mail address): <b>{HtmlEncoder.Default.Encode(user.Email)}</b><br/>" +
                    $"Temporary password: <b>{HtmlEncoder.Default.Encode(tempPassword)}</b></p>" +
                    "<p>You will be asked to choose a new password the first time you sign in.</p>" +
                    (string.IsNullOrEmpty(loginUrl) ? "" : $"<p><a href=\"{HtmlEncoder.Default.Encode(loginUrl)}\">Sign in</a></p>"));
            }
            catch (Exception ex)
            {
                emailed = false;
                _logger.LogError(ex, "Failed to send the welcome e-mail for user {UserId}", user.Id);
            }

            var response = new UserResponse
            {
                Id = user.Id,
                Username = user.Username,
                Email = user.Email,
                FirstName = user.FirstName,
                Surname = user.Surname,
                Role = user.Role.ToString(),
                IsActive = user.IsActive,
                MustChangePassword = user.MustChangePassword,
                CreatedAt = user.CreatedAt,
                CredentialsEmailed = emailed,
                TemporaryPassword = emailed ? null : tempPassword
            };

            return StatusCode(StatusCodes.Status201Created, response);
        }

        private static int ReportStatusRank(string label) => label switch
        {
            "Pending" => 0,
            "Samples Received" => 1,
            "In Progress" => 2,
            "Completed" => 3,
            "Released" => 4,
            "Cancelled" => 5,
            _ => 9
        };

        private static string RoleLabel(UserRole role) => role switch
        {
            UserRole.LabTechnician => "Lab Technician",
            UserRole.LabManager => "Lab Manager",
            _ => role.ToString()
        };

        private static string RoleKey(UserRole role) => role switch
        {
            UserRole.Doctor => "doctor",
            UserRole.LabTechnician => "technician",
            UserRole.Patient => "patient",
            UserRole.LabManager => "manager",
            _ => "admin"
        };

        [HttpGet]
        public async Task<IActionResult> EditUser(int id)
        {
            var user = await FindUserForEdit(id);
            return user == null ? NotFound() : View(user);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditUser(int id, [FromForm] UpdateUserRequest request)
        {
            var user = await FindUserForEdit(id);
            if (user == null) return NotFound();

            if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Email) ||
                string.IsNullOrWhiteSpace(request.FirstName) || string.IsNullOrWhiteSpace(request.Surname) ||
                string.IsNullOrWhiteSpace(request.Phone) || string.IsNullOrWhiteSpace(request.Address))
                ModelState.AddModelError(string.Empty, "Required fields cannot be blank.");

            if (request.DateOfBirth == default || request.DateOfBirth.Date > DateTime.Today)
                ModelState.AddModelError(nameof(request.DateOfBirth), "Enter a valid date of birth.");
            if (request.SAIdNumber?.Length == 13 && request.DateOfBirth != default)
            {
                var digits = request.SAIdNumber.Substring(0, 6);
                var birth = request.DateOfBirth.ToString("yyMMdd");
                if (digits != birth) ModelState.AddModelError(nameof(request.SAIdNumber), "SA ID and date of birth do not match.");
            }

            void Require(string? value, string field)
            {
                if (string.IsNullOrWhiteSpace(value)) ModelState.AddModelError(field, $"{field} is required.");
            }
            switch (user.Role)
            {
                case UserRole.Admin:
                    Require(request.AdminEmployeeNumber, nameof(request.AdminEmployeeNumber));
                    if (request.AccessLevel == null || !Enum.IsDefined(request.AccessLevel.Value)) ModelState.AddModelError(nameof(request.AccessLevel), "Select a valid access level.");
                    break;
                case UserRole.Doctor:
                    Require(request.HPCSANumber, nameof(request.HPCSANumber));
                    Require(request.Specialization, nameof(request.Specialization));
                    Require(request.Qualification, nameof(request.Qualification));
                    Require(request.Department, nameof(request.Department));
                    break;
                case UserRole.Patient:
                    Require(request.EmergencyContactName, nameof(request.EmergencyContactName));
                    Require(request.EmergencyContactPhone, nameof(request.EmergencyContactPhone));
                    break;
                case UserRole.LabTechnician:
                    Require(request.TechnicianEmployeeNumber, nameof(request.TechnicianEmployeeNumber));
                    Require(request.LabDepartment, nameof(request.LabDepartment));
                    if (request.Shift == null || !Enum.IsDefined(request.Shift.Value)) ModelState.AddModelError(nameof(request.Shift), "Select a valid shift.");
                    break;
                case UserRole.LabManager:
                    Require(request.ManagerEmployeeNumber, nameof(request.ManagerEmployeeNumber));
                    Require(request.ManagedDepartment, nameof(request.ManagedDepartment));
                    if (request.YearsOfExperience == null || request.YearsOfExperience < 0 || request.YearsOfExperience > 60)
                        ModelState.AddModelError(nameof(request.YearsOfExperience), "Enter 0 to 60 years.");
                    break;
            }

            var username = request.Username?.Trim() ?? string.Empty;
            var email = request.Email?.Trim() ?? string.Empty;
            var saId = request.SAIdNumber?.Trim() ?? string.Empty;
            if (await _db.Users.AnyAsync(u => u.Id != id && u.Username.ToLower() == username.ToLower())) ModelState.AddModelError(nameof(request.Username), "Username is already taken.");
            if (await _db.Users.AnyAsync(u => u.Id != id && u.Email.ToLower() == email.ToLower())) ModelState.AddModelError(nameof(request.Email), "Email is already in use.");
            if (await _db.Users.AnyAsync(u => u.Id != id && u.SAIdNumber == saId)) ModelState.AddModelError(nameof(request.SAIdNumber), "SA ID is already in use.");

            string? employee = user.Role switch
            {
                UserRole.Admin => request.AdminEmployeeNumber?.Trim(),
                UserRole.LabTechnician => request.TechnicianEmployeeNumber?.Trim(),
                UserRole.LabManager => request.ManagerEmployeeNumber?.Trim(),
                _ => null
            };
            if (employee != null &&
                (await _db.AdminProfiles.AnyAsync(p => p.UserId != id && p.EmployeeNumber == employee) ||
                 await _db.LabTechnicianProfiles.AnyAsync(p => p.UserId != id && p.EmployeeNumber == employee) ||
                 await _db.LabManagerProfiles.AnyAsync(p => p.UserId != id && p.EmployeeNumber == employee)))
                ModelState.AddModelError("EmployeeNumber", "Employee number is already in use.");
            if (user.Role == UserRole.Doctor && await _db.DoctorProfiles.AnyAsync(p => p.UserId != id && p.HPCSANumber == request.HPCSANumber))
                ModelState.AddModelError(nameof(request.HPCSANumber), "HPCSA number is already in use.");

            if (!ModelState.IsValid) return View(user);

            user.Username = username;
            user.Email = email;
            user.FirstName = request.FirstName.Trim();
            user.Surname = request.Surname.Trim();
            user.SAIdNumber = saId;
            user.DateOfBirth = request.DateOfBirth;
            user.Phone = request.Phone.Trim();
            user.Address = request.Address.Trim();
            switch (user.Role)
            {
                case UserRole.Admin:
                    user.AdminProfile ??= new AdminProfile();
                    user.AdminProfile.EmployeeNumber = employee!;
                    user.AdminProfile.AccessLevel = request.AccessLevel!.Value;
                    break;
                case UserRole.Doctor:
                    user.DoctorProfile ??= new DoctorProfile();
                    user.DoctorProfile.HPCSANumber = request.HPCSANumber!.Trim();
                    user.DoctorProfile.Specialization = request.Specialization!.Trim();
                    user.DoctorProfile.Qualification = request.Qualification!.Trim();
                    user.DoctorProfile.Department = request.Department!.Trim();
                    break;
                case UserRole.Patient:
                    user.PatientProfile ??= new PatientProfile();
                    user.PatientProfile.MedicalAidProvider = string.IsNullOrWhiteSpace(request.MedicalAidProvider) ? null : request.MedicalAidProvider.Trim();
                    user.PatientProfile.MedicalAidNumber = string.IsNullOrWhiteSpace(request.MedicalAidNumber) ? null : request.MedicalAidNumber.Trim();
                    user.PatientProfile.EmergencyContactName = request.EmergencyContactName!.Trim();
                    user.PatientProfile.EmergencyContactPhone = request.EmergencyContactPhone!.Trim();
                    break;
                case UserRole.LabTechnician:
                    user.LabTechnicianProfile ??= new LabTechnicianProfile();
                    user.LabTechnicianProfile.EmployeeNumber = employee!;
                    user.LabTechnicianProfile.LabDepartment = request.LabDepartment!.Trim();
                    user.LabTechnicianProfile.Shift = request.Shift!.Value;
                    break;
                case UserRole.LabManager:
                    user.LabManagerProfile ??= new LabManagerProfile();
                    user.LabManagerProfile.EmployeeNumber = employee!;
                    user.LabManagerProfile.ManagedDepartment = request.ManagedDepartment!.Trim();
                    user.LabManagerProfile.YearsOfExperience = request.YearsOfExperience!.Value;
                    break;
            }
            try
            {
                await _db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                ModelState.AddModelError(string.Empty, "Could not save changes. A unique value may already be in use.");
                return View(user);
            }
            TempData["UserUpdated"] = $"{user.FirstName} {user.Surname} was updated.";
            return RedirectToAction(nameof(Users));
        }

        private Task<User?> FindUserForEdit(int id) => _db.Users
            .Include(u => u.AdminProfile).Include(u => u.DoctorProfile)
            .Include(u => u.PatientProfile).Include(u => u.LabTechnicianProfile)
            .Include(u => u.LabManagerProfile)
            .FirstOrDefaultAsync(u => u.Id == id);

        // The test catalogue is maintained by the Lab Manager; Admin gets a read-only view.
        public IActionResult EditTestCategory(int id) => RedirectToAction(nameof(TestCategories));

        [HttpGet]
        public async Task<IActionResult> TestRequests(string? status, string? q)
        {
            // Cancelled requests are inactive and kept for the requesting doctor only.
            var query = _db.LabTestRequests.AsNoTracking().Where(r => r.IsActive);
            if (!string.IsNullOrWhiteSpace(status))
                query = query.Where(r => r.RequestStatus.StatusName == status);
            if (!string.IsNullOrWhiteSpace(q))
            {
                var term = q.Trim();
                query = query.Where(r => r.RequestNumber.Contains(term)
                    || (r.PatientUser.FirstName + " " + r.PatientUser.Surname).Contains(term)
                    || (r.DoctorUser.FirstName + " " + r.DoctorUser.Surname).Contains(term));
            }

            var rows = await query
                .OrderBy(r => r.PatientUser.Surname).ThenBy(r => r.PatientUser.FirstName)
                .ThenBy(r => r.RequestNumber)
                .Select(r => new AdminRequestRow(
                    r.TestRequestId,
                    r.RequestNumber,
                    r.RequestDate,
                    r.Urgency,
                    r.RequestStatus.StatusName,
                    r.PatientUser.FirstName + " " + r.PatientUser.Surname,
                    "Dr " + r.DoctorUser.FirstName + " " + r.DoctorUser.Surname,
                    r.RequestItems.Count,
                    r.RequestItems.Count(i => i.ProgressStatusId == StatusMapper.ProgressVerified)))
                .ToListAsync();

            MarkLive("requests", await RequestLiveStamp());
            return View(new AdminTestRequestsViewModel
            {
                Status = status,
                Search = q,
                Statuses = await _db.RequestStatuses.AsNoTracking()
                    .Where(s => s.Id != StatusMapper.RequestCancelled)
                    .OrderBy(s => s.StatusName).Select(s => s.StatusName).ToListAsync(),
                Rows = rows
            });
        }

        [HttpGet]
        public async Task<IActionResult> Categories()
        {
            var conditionCategories = await _db.ConditionCategories.AsNoTracking()
                .Select(c => new CategoryListItem { Id = c.Id, Type = "MedicalCondition", Name = c.Name, Code = c.Code, IsArchived = c.IsArchived }).ToListAsync();
            var allergyCategories = await _db.AllergyCategories.AsNoTracking()
                .Select(c => new CategoryListItem { Id = c.Id, Type = "Allergy", Name = c.Name, Code = c.Code, IsArchived = c.IsArchived }).ToListAsync();
            var medicationCategories = await _db.MedicationCategories.AsNoTracking()
                .Select(c => new CategoryListItem { Id = c.Id, Type = "Medication", Name = c.Name, Code = c.Code, IsArchived = c.IsArchived }).ToListAsync();
            var categories = conditionCategories.Concat(allergyCategories).Concat(medicationCategories)
                .OrderBy(c => c.Name).ThenBy(c => c.Type).ToList();
            return View(categories);
        }

        [HttpGet]
        public IActionResult CreateCategory(string? type)
        {
            return View(new CreateCategoryRequest
            {
                Type = type is "Allergy" or "Medication" or "MedicalCondition" ? type : "MedicalCondition"
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateCategory(CreateCategoryRequest request)
        {
            if (request.Type is not ("MedicalCondition" or "Allergy" or "Medication"))
                ModelState.AddModelError(nameof(request.Type), "Select a valid category type.");

            var name = request.Name?.Trim() ?? string.Empty;
            var code = request.Code?.Trim().ToUpperInvariant() ?? string.Empty;
            if (name.Length == 0) ModelState.AddModelError(nameof(request.Name), "Category name is required.");
            if (code.Length == 0) ModelState.AddModelError(nameof(request.Code), "Category code is required.");
            if (await _db.ConditionCategories.AnyAsync(c => c.Code == code) ||
                await _db.AllergyCategories.AnyAsync(c => c.Code == code) ||
                await _db.MedicationCategories.AnyAsync(c => c.Code == code))
                ModelState.AddModelError(nameof(request.Code), "That code is already in use.");
            if (name.Length > 0 && await CategoryNameTaken(request.Type, name, 0))
                ModelState.AddModelError(nameof(request.Name), "A category with that name already exists for this type.");
            if (!ModelState.IsValid) return View(request);

            switch (request.Type)
            {
                case "MedicalCondition":
                    _db.ConditionCategories.Add(new ConditionCategory { Name = name, Code = code });
                    break;
                case "Allergy":
                    _db.AllergyCategories.Add(new AllergyCategory { Name = name, Code = code });
                    break;
                case "Medication":
                    _db.MedicationCategories.Add(new MedicationCategory { Name = name, Code = code });
                    break;
            }
            try
            {
                await _db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                ModelState.AddModelError(nameof(request.Code), "Could not save this category. The code may already exist.");
                return View(request);
            }
            TempData["CategoryCreated"] = $"{name} was added.";
            return RedirectToAction(nameof(Categories));
        }

        [HttpGet]
        public async Task<IActionResult> EditCategory(int id, string type)
        {
            if (id < 1 || type is not ("MedicalCondition" or "Allergy" or "Medication"))
                return BadRequest();

            var condition = type == "MedicalCondition" ? await _db.ConditionCategories.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id) : null;
            var allergy = type == "Allergy" ? await _db.AllergyCategories.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id) : null;
            var medication = type == "Medication" ? await _db.MedicationCategories.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id) : null;
            if (condition == null && allergy == null && medication == null) return NotFound();

            return View(new UpdateCategoryRequest
            {
                Id = id,
                Type = type,
                Name = condition?.Name ?? allergy?.Name ?? medication!.Name,
                Code = condition?.Code ?? allergy?.Code ?? medication!.Code
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditCategory(UpdateCategoryRequest request)
        {
            var name = request.Name?.Trim() ?? string.Empty;
            var code = request.Code?.Trim().ToUpperInvariant() ?? string.Empty;
            if (request.Type is not ("MedicalCondition" or "Allergy" or "Medication") || request.Id < 1)
                return BadRequest();
            if (name.Length == 0 || name.Length > 100 ||
                code.Length < 2 || code.Length > 10 || !System.Text.RegularExpressions.Regex.IsMatch(code, @"^[A-Z0-9-]+$"))
            {
                ModelState.AddModelError(string.Empty, "Enter a name and a code of 2 to 10 letters, numbers, or hyphens.");
                return View(request);
            }

            var condition = request.Type == "MedicalCondition"
                ? await _db.ConditionCategories.FindAsync(request.Id) : null;
            var allergy = request.Type == "Allergy"
                ? await _db.AllergyCategories.FindAsync(request.Id) : null;
            var medication = request.Type == "Medication"
                ? await _db.MedicationCategories.FindAsync(request.Id) : null;
            if (condition == null && allergy == null && medication == null) return NotFound();

            // Codes are unique across all three types, excluding only this record.
            if (await _db.ConditionCategories.AnyAsync(c => c.Code == code &&
                    !(request.Type == "MedicalCondition" && c.Id == request.Id)) ||
                await _db.AllergyCategories.AnyAsync(c => c.Code == code &&
                    !(request.Type == "Allergy" && c.Id == request.Id)) ||
                await _db.MedicationCategories.AnyAsync(c => c.Code == code &&
                    !(request.Type == "Medication" && c.Id == request.Id)))
            {
                ModelState.AddModelError(nameof(request.Code), "That category code is already in use.");
                return View(request);
            }
            if (await CategoryNameTaken(request.Type, name, request.Id))
            {
                ModelState.AddModelError(nameof(request.Name), "A category with that name already exists for this type.");
                return View(request);
            }

            if (condition != null) { condition.Name = name; condition.Code = code; }
            if (allergy != null) { allergy.Name = name; allergy.Code = code; }
            if (medication != null) { medication.Name = name; medication.Code = code; }
            try { await _db.SaveChangesAsync(); }
            catch (DbUpdateException)
            {
                ModelState.AddModelError(string.Empty, "Could not save the category. Its code may already be in use.");
                return View(request);
            }
            TempData["CategoryUpdated"] = $"{name} was updated.";
            return RedirectToAction(nameof(Categories));
        }

        private async Task<bool> CategoryNameTaken(string? type, string name, int excludeId)
        {
            var lowered = name.ToLower();
            return type switch
            {
                "MedicalCondition" => await _db.ConditionCategories.AnyAsync(c => c.Id != excludeId && c.Name.ToLower() == lowered),
                "Allergy" => await _db.AllergyCategories.AnyAsync(c => c.Id != excludeId && c.Name.ToLower() == lowered),
                "Medication" => await _db.MedicationCategories.AnyAsync(c => c.Id != excludeId && c.Name.ToLower() == lowered),
                _ => false
            };
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> ArchiveCategory(int id, string type) => SetCategoryArchived(id, type, true);

        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> RestoreCategory(int id, string type) => SetCategoryArchived(id, type, false);

        private async Task<IActionResult> SetCategoryArchived(int id, string type, bool archived)
        {
            if (id < 1 || type is not ("MedicalCondition" or "Allergy" or "Medication"))
                return BadRequest();

            var condition = type == "MedicalCondition" ? await _db.ConditionCategories.FindAsync(id) : null;
            var allergy = type == "Allergy" ? await _db.AllergyCategories.FindAsync(id) : null;
            var medication = type == "Medication" ? await _db.MedicationCategories.FindAsync(id) : null;
            if (condition == null && allergy == null && medication == null) return NotFound();
            var name = condition?.Name ?? allergy?.Name ?? medication!.Name;
            if (condition != null) condition.IsArchived = archived;
            if (allergy != null) allergy.IsArchived = archived;
            if (medication != null) medication.IsArchived = archived;
            await _db.SaveChangesAsync();
            TempData["CategoryUpdated"] = $"{name} was {(archived ? "archived" : "restored")}.";
            return RedirectToAction(nameof(Categories));
        }

        [HttpGet]
        public async Task<IActionResult> TestCategories()
        {
            var categories = await _db.TestCategories.AsNoTracking()
                .OrderBy(c => c.CategoryName)
                .Select(c => new AdminCatalogueCategory(
                    c.CategoryName,
                    c.Description,
                    c.IsActive,
                    c.TestTypes
                        .OrderBy(t => t.TestName)
                        .Select(t => new AdminCatalogueTest(
                            t.TestName,
                            t.SampleType.Name,
                            t.UnitOfMeasurement,
                            t.NormalRangeMin,
                            t.NormalRangeMax,
                            t.TurnaroundTimeMinutes,
                            _db.LabTechnicianTestAssignments.Count(a => a.TestTypeId == t.Id && a.Technician.User.IsActive),
                            t.IsActive))
                        .ToList()))
                .ToListAsync();
            MarkLive("catalogue", await CatalogueLiveStamp());
            return View(categories);
        }

        public IActionResult TestTypes() => RedirectToAction(nameof(TestCategories));

        public async Task<IActionResult> Medications()
        {
            var medications = await _db.Medications.AsNoTracking()
                .Include(m => m.Category).OrderBy(m => m.Name).ToListAsync();
            return View(medications);
        }

        private async Task PopulateMedicationCategories(MedicationForm form)
        {
            form.Categories = await _db.MedicationCategories.AsNoTracking()
                .Where(c => !c.IsArchived || c.Id == form.CategoryId)
                .OrderBy(c => c.Name)
                .Select(c => new Microsoft.AspNetCore.Mvc.Rendering.SelectListItem
                {
                    Value = c.Id.ToString(),
                    Text = c.Name
                }).ToListAsync();
        }

        private static readonly string[] MedicationForms =
            { "Tablet", "Capsule", "Syrup", "Injection", "Cream", "Drops", "Inhaler" };

        private async Task ValidateMedicationForm(MedicationForm form)
        {
            if (!MedicationForms.Contains(form.DosageForm))
                ModelState.AddModelError(nameof(form.DosageForm), "Select a valid dosage form.");
            var category = form.CategoryId is > 0
                ? await _db.MedicationCategories.AsNoTracking().FirstOrDefaultAsync(c => c.Id == form.CategoryId)
                : null;
            var retainedCategory = form.Id > 0 && category != null &&
                await _db.Medications.AnyAsync(m => m.Id == form.Id && m.CategoryId == category.Id);
            if (category == null || (category.IsArchived && !retainedCategory))
                ModelState.AddModelError(nameof(form.CategoryId), "Select an available category.");
            var name = form.Name?.Trim().ToLower() ?? "";
            if (name.Length > 0 && await _db.Medications.AnyAsync(m => m.Id != form.Id && m.Name.ToLower() == name))
                ModelState.AddModelError(nameof(form.Name), "A medication with that name already exists.");
        }

        [HttpGet]
        public async Task<IActionResult> CreateMedication()
        {
            var form = new MedicationForm();
            await PopulateMedicationCategories(form);
            return View(form);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateMedication(MedicationForm form)
        {
            await ValidateMedicationForm(form);
            if (!ModelState.IsValid)
            {
                await PopulateMedicationCategories(form);
                return View(form);
            }
            var medication = new Medication
            {
                Name = form.Name.Trim(),
                GenericName = form.GenericName?.Trim(),
                CategoryId = form.CategoryId!.Value,
                DosageForm = form.DosageForm,
                Strength = form.Strength?.Trim(),
                Notes = form.Notes?.Trim()
            };
            _db.Medications.Add(medication);
            await _db.SaveChangesAsync();
            TempData["MedicationUpdated"] = "Medication added.";
            return RedirectToAction(nameof(Medications));
        }

        [HttpGet]
        public async Task<IActionResult> EditMedication(int id)
        {
            var m = await _db.Medications.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (m == null) return NotFound();
            var form = new MedicationForm
            {
                Id = m.Id,
                Name = m.Name,
                GenericName = m.GenericName,
                CategoryId = m.CategoryId,
                DosageForm = m.DosageForm,
                Strength = m.Strength,
                Notes = m.Notes
            };
            await PopulateMedicationCategories(form);
            return View(form);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> EditMedication(int id, MedicationForm form)
        {
            if (id != form.Id) return BadRequest();
            var m = await _db.Medications.FindAsync(id);
            if (m == null) return NotFound();
            await ValidateMedicationForm(form);
            if (!ModelState.IsValid)
            {
                await PopulateMedicationCategories(form);
                return View(form);
            }
            m.Name = form.Name.Trim();
            m.GenericName = form.GenericName?.Trim();
            m.CategoryId = form.CategoryId!.Value;
            m.DosageForm = form.DosageForm;
            m.Strength = form.Strength?.Trim();
            m.Notes = form.Notes?.Trim();
            await _db.SaveChangesAsync();
            TempData["MedicationUpdated"] = "Medication updated.";
            return RedirectToAction(nameof(Medications));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> SetMedicationArchived(int id, bool archived)
        {
            var m = await _db.Medications.FindAsync(id);
            if (m == null) return NotFound();
            m.IsArchived = archived;
            await _db.SaveChangesAsync();
            TempData["MedicationUpdated"] = archived ? "Medication archived." : "Medication restored.";
            return RedirectToAction(nameof(Medications));
        }
        public IActionResult EditTestType(int id) => RedirectToAction(nameof(TestCategories));
        public async Task<IActionResult> Conditions()
        {
            var conditions = await _db.MedicalConditions.AsNoTracking()
                .Include(c => c.Category).OrderBy(c => c.Name).ToListAsync();
            return View(conditions);
        }

        private async Task PopulateConditionCategories(ConditionForm form)
        {
            form.Categories = await _db.ConditionCategories.AsNoTracking()
                .Where(c => !c.IsArchived || c.Id == form.CategoryId)
                .OrderBy(c => c.Name)
                .Select(c => new Microsoft.AspNetCore.Mvc.Rendering.SelectListItem
                {
                    Value = c.Id.ToString(),
                    Text = c.Name
                }).ToListAsync();
        }

        private async Task ValidateConditionForm(ConditionForm form, MedicalCondition? existing = null)
        {
            var category = form.CategoryId is > 0
                ? await _db.ConditionCategories.AsNoTracking().FirstOrDefaultAsync(c => c.Id == form.CategoryId)
                : null;
            if (category == null || (category.IsArchived && existing?.CategoryId != category.Id))
                ModelState.AddModelError(nameof(form.CategoryId), "Select an available category.");
            if (!string.IsNullOrWhiteSpace(form.Severity) &&
                form.Severity is not ("Mild" or "Moderate" or "Chronic" or "Critical"))
                ModelState.AddModelError(nameof(form.Severity), "Select a valid severity.");
            var code = form.ICDCode?.Trim().ToUpperInvariant();
            if (!string.IsNullOrEmpty(code) &&
                !System.Text.RegularExpressions.Regex.IsMatch(code, @"^[A-Z0-9.\-]{1,20}$"))
                ModelState.AddModelError(nameof(form.ICDCode), "Use letters, numbers, dots, or hyphens for the code.");
            var name = form.Name?.Trim().ToLower() ?? "";
            var selfId = existing?.Id ?? 0;
            if (name.Length > 0 && await _db.MedicalConditions.AnyAsync(c => c.Id != selfId && c.Name.ToLower() == name))
                ModelState.AddModelError(nameof(form.Name), "A condition with that name already exists.");
        }

        [HttpGet]
        public async Task<IActionResult> CreateCondition()
        {
            var form = new ConditionForm();
            await PopulateConditionCategories(form);
            return View(form);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateCondition(ConditionForm form)
        {
            await ValidateConditionForm(form);
            if (!ModelState.IsValid)
            {
                await PopulateConditionCategories(form);
                return View(form);
            }
            _db.MedicalConditions.Add(new MedicalCondition
            {
                Name = form.Name.Trim(),
                CategoryId = form.CategoryId!.Value,
                ICDCode = string.IsNullOrWhiteSpace(form.ICDCode) ? null : form.ICDCode.Trim().ToUpperInvariant(),
                Description = form.Description?.Trim(),
                Severity = form.Severity
            });
            await _db.SaveChangesAsync();
            TempData["ConditionUpdated"] = "Condition added.";
            return RedirectToAction(nameof(Conditions));
        }

        [HttpGet]
        public async Task<IActionResult> EditCondition(int id)
        {
            var c = await _db.MedicalConditions.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (c == null) return NotFound();
            var form = new ConditionForm
            {
                Id = c.Id,
                Name = c.Name,
                CategoryId = c.CategoryId,
                ICDCode = c.ICDCode,
                Description = c.Description,
                Severity = c.Severity
            };
            await PopulateConditionCategories(form);
            return View(form);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> EditCondition(int id, ConditionForm form)
        {
            if (id != form.Id) return BadRequest();
            var c = await _db.MedicalConditions.FindAsync(id);
            if (c == null) return NotFound();
            await ValidateConditionForm(form, c);
            if (!ModelState.IsValid)
            {
                await PopulateConditionCategories(form);
                return View(form);
            }
            c.Name = form.Name.Trim();
            c.CategoryId = form.CategoryId!.Value;
            c.ICDCode = string.IsNullOrWhiteSpace(form.ICDCode) ? null : form.ICDCode.Trim().ToUpperInvariant();
            c.Description = form.Description?.Trim();
            c.Severity = form.Severity;
            await _db.SaveChangesAsync();
            TempData["ConditionUpdated"] = "Condition updated.";
            return RedirectToAction(nameof(Conditions));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> SetConditionArchived(int id, bool archived)
        {
            var c = await _db.MedicalConditions.FindAsync(id);
            if (c == null) return NotFound();
            c.IsArchived = archived;
            await _db.SaveChangesAsync();
            TempData["ConditionUpdated"] = archived ? "Condition archived." : "Condition restored.";
            return RedirectToAction(nameof(Conditions));
        }

        public async Task<IActionResult> Allergies()
        {
            var allergies = await _db.Allergies.AsNoTracking()
                .Include(a => a.Category).OrderBy(a => a.Name).ToListAsync();
            return View(allergies);
        }

        private async Task PopulateAllergyCategories(AllergyForm form)
        {
            form.Categories = await _db.AllergyCategories.AsNoTracking()
                .Where(c => !c.IsArchived || c.Id == form.CategoryId)
                .OrderBy(c => c.Name)
                .Select(c => new Microsoft.AspNetCore.Mvc.Rendering.SelectListItem
                {
                    Value = c.Id.ToString(),
                    Text = c.Name
                }).ToListAsync();
        }

        private async Task ValidateAllergyForm(AllergyForm form, Allergy? existing = null)
        {
            var category = form.CategoryId is > 0
                ? await _db.AllergyCategories.AsNoTracking().FirstOrDefaultAsync(c => c.Id == form.CategoryId)
                : null;
            if (category == null || (category.IsArchived && existing?.CategoryId != category.Id))
                ModelState.AddModelError(nameof(form.CategoryId), "Select an available category.");
            if (form.Severity is not ("Mild" or "Moderate" or "Severe"))
                ModelState.AddModelError(nameof(form.Severity), "Select a valid severity.");
            var name = form.Name?.Trim().ToLower() ?? "";
            var selfId = existing?.Id ?? 0;
            if (name.Length > 0 && await _db.Allergies.AnyAsync(a => a.Id != selfId && a.Name.ToLower() == name))
                ModelState.AddModelError(nameof(form.Name), "An allergy with that name already exists.");
        }

        [HttpGet]
        public async Task<IActionResult> CreateAllergy()
        {
            var form = new AllergyForm();
            await PopulateAllergyCategories(form);
            return View(form);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateAllergy(AllergyForm form)
        {
            await ValidateAllergyForm(form);
            if (!ModelState.IsValid)
            {
                await PopulateAllergyCategories(form);
                return View(form);
            }
            _db.Allergies.Add(new Allergy
            {
                Name = form.Name.Trim(),
                CategoryId = form.CategoryId!.Value,
                Severity = form.Severity,
                CommonReaction = form.CommonReaction?.Trim()
            });
            await _db.SaveChangesAsync();
            TempData["AllergyUpdated"] = "Allergy added.";
            return RedirectToAction(nameof(Allergies));
        }

        [HttpGet]
        public async Task<IActionResult> EditAllergy(int id)
        {
            var a = await _db.Allergies.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (a == null) return NotFound();
            var form = new AllergyForm
            {
                Id = a.Id,
                Name = a.Name,
                CategoryId = a.CategoryId,
                Severity = a.Severity,
                CommonReaction = a.CommonReaction
            };
            await PopulateAllergyCategories(form);
            return View(form);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> EditAllergy(int id, AllergyForm form)
        {
            if (id != form.Id) return BadRequest();
            var a = await _db.Allergies.FindAsync(id);
            if (a == null) return NotFound();
            await ValidateAllergyForm(form, a);
            if (!ModelState.IsValid)
            {
                await PopulateAllergyCategories(form);
                return View(form);
            }
            a.Name = form.Name.Trim();
            a.CategoryId = form.CategoryId!.Value;
            a.Severity = form.Severity;
            a.CommonReaction = form.CommonReaction?.Trim();
            await _db.SaveChangesAsync();
            TempData["AllergyUpdated"] = "Allergy updated.";
            return RedirectToAction(nameof(Allergies));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> SetAllergyArchived(int id, bool archived)
        {
            var a = await _db.Allergies.FindAsync(id);
            if (a == null) return NotFound();
            a.IsArchived = archived;
            await _db.SaveChangesAsync();
            TempData["AllergyUpdated"] = archived ? "Allergy archived." : "Allergy restored.";
            return RedirectToAction(nameof(Allergies));
        }

        [HttpGet]
        public async Task<IActionResult> Notifications()
        {
            var model = await BuildNotificationModel();
            MarkLive("notifications", await NotificationLiveStamp(model));
            return View(model);
        }

        // There are no system-wide settings persisted; account settings live on Profile Settings.
        public IActionResult Settings() => RedirectToAction(nameof(ProfileSettings));

        [HttpGet]
        public async Task<IActionResult> Reports(DateTime? from, DateTime? to)
        {
            var model = await BuildActivityReport(from, to);
            MarkLive("reports", FingerprintReport(model), model.From, model.To);
            return View(model);
        }

        // Lets the laboratory pages and system reports refresh themselves while they are open.
        [HttpGet]
        public async Task<IActionResult> LiveStamp(string? page, DateTime? from, DateTime? to)
        {
            Response.Headers.CacheControl = "no-store";
            var stamp = page switch
            {
                "requests" => await RequestLiveStamp(),
                "catalogue" => await CatalogueLiveStamp(),
                "reports" => FingerprintReport(await BuildActivityReport(from, to)),
                "notifications" => await NotificationLiveStamp(null),
                _ => ""
            };
            return Json(new { stamp });
        }

        [HttpGet]
        public async Task<IActionResult> ReportPdf(DateTime? from, DateTime? to)
        {
            var model = await BuildActivityReport(from, to);
            var pdf = new PdfBuilder(
                "Laboratory Activity Report",
                $"NMB Health Laboratory  |  {model.From:d MMMM yyyy} - {model.To:d MMMM yyyy}");

            pdf.SubHeading("Report details");
            pdf.Text($"Period: {model.From:d MMMM yyyy} - {model.To:d MMMM yyyy}");
            pdf.Text($"Generated: {DateTime.Now:d MMMM yyyy HH:mm}");
            pdf.Text("Filters: requests created in this period; tests verified in this period; releases, cancellations and rejections dated in this period; audit entries recorded in this period.");
            pdf.Text("Active users are the accounts that are active now. That section is not limited to the date range.");
            pdf.Text("Request statuses follow the laboratory workflow. Categories and roles are alphabetical. Audit activity is sorted by count, highest first.");

            var activity = model.RequestsCreated + model.TestsVerified + model.ResultsReleased
                + model.RequestsCancelled + model.Rejections;
            if (activity == 0 && model.ActivityByAction.Count == 0)
            {
                pdf.Space();
                pdf.Text("No records found for the selected date range.");
            }
            else
            {
                pdf.Heading("Summary");
                pdf.Text($"Requests created: {model.RequestsCreated}");
                pdf.Text($"Tests verified: {model.TestsVerified}");
                pdf.Text($"Requests released: {model.ResultsReleased}");
                pdf.Text($"Requests cancelled: {model.RequestsCancelled}");
                pdf.Text($"Results returned for review: {model.Rejections}");
                pdf.Text(model.AverageTurnaroundHours == null
                    ? "Average hours from request to release: not available"
                    : $"Average hours from request to release: {model.AverageTurnaroundHours:0.0}");

                CountSection(pdf, "Requests by status", model.RequestsByStatus);
                CountSection(pdf, "Verified tests by category", model.TestsByCategory);
                CountSection(pdf, "Audit activity", model.ActivityByAction);
            }

            if (model.ActiveUsersByRole.Count > 0)
                CountSection(pdf, "Active users by role", model.ActiveUsersByRole);

            return File(pdf.Build(), "application/pdf",
                $"laboratory-activity-{model.From:yyyyMMdd}-{model.To:yyyyMMdd}.pdf");
        }

        private static void CountSection(PdfBuilder pdf, string title, IReadOnlyList<AdminCountRow> rows)
        {
            pdf.Heading(title);
            if (rows.Count == 0)
            {
                pdf.Text("No records in this section for the selected date range.");
                return;
            }

            float[] widths = { 360, 139 };
            pdf.TableHeader(new[] { "Item", "Count" }, widths);
            foreach (var row in rows)
                pdf.Row(new[] { row.Label, row.Count.ToString("N0") }, widths);
            pdf.Text($"Total: {rows.Sum(r => r.Count):N0}", bold: true);
        }

        private async Task<AdminReportsViewModel> BuildActivityReport(DateTime? from, DateTime? to)
        {
            var end = (to ?? DateTime.Today).Date;
            var start = (from ?? end.AddDays(-30)).Date;
            if (start > end) (start, end) = (end, start);
            var endExclusive = end.AddDays(1);

            var requests = _db.LabTestRequests.AsNoTracking()
                .Where(r => r.RequestDate >= start && r.RequestDate < endExclusive);
            var verifiedItems = _db.LabRequestItems.AsNoTracking()
                .Where(i => i.VerifiedAt >= start && i.VerifiedAt < endExclusive);

            var turnaround = await _db.LabTestRequests.AsNoTracking()
                .Where(r => r.ReleasedAt >= start && r.ReleasedAt < endExclusive)
                .Select(r => new { r.RequestDate, Released = r.ReleasedAt!.Value })
                .ToListAsync();

            var fromUtc = start.ToUniversalTime();
            var toUtc = endExclusive.ToUniversalTime();

            return new AdminReportsViewModel
            {
                From = start,
                To = end,
                RequestsCreated = await requests.CountAsync(),
                RequestsCancelled = await _db.LabTestRequests.AsNoTracking().CountAsync(r => r.CancelledAt >= start && r.CancelledAt < endExclusive),
                TestsVerified = await verifiedItems.CountAsync(),
                ResultsReleased = turnaround.Count,
                Rejections = await _db.LabRejectionLogs.AsNoTracking().CountAsync(l => l.RejectedAt >= start && l.RejectedAt < endExclusive),
                AverageTurnaroundHours = turnaround.Count == 0 ? null
                    : Math.Round(turnaround.Average(t => (t.Released - t.RequestDate).TotalHours), 1),
                RequestsByStatus = (await requests
                    .GroupBy(r => r.RequestStatus.StatusName)
                    .Select(g => new AdminCountRow(g.Key, g.Count())).ToListAsync())
                    .OrderBy(r => ReportStatusRank(r.Label))
                    .ThenBy(r => r.Label, StringComparer.OrdinalIgnoreCase)
                    .ToList(),
                TestsByCategory = await verifiedItems
                    .GroupBy(i => i.TestType.Category.CategoryName)
                    .OrderBy(g => g.Key)
                    .Select(g => new AdminCountRow(g.Key, g.Count())).ToListAsync(),
                ActiveUsersByRole = (await _db.Users.AsNoTracking().Where(u => u.IsActive)
                    .GroupBy(u => u.Role).Select(g => new { g.Key, Count = g.Count() }).ToListAsync())
                    .Select(g => new AdminCountRow(RoleLabel(g.Key), g.Count))
                    .OrderBy(r => r.Label, StringComparer.OrdinalIgnoreCase).ToList(),
                ActivityByAction = (await _db.AuditEntries.AsNoTracking()
                    .Where(a => a.OccurredAtUtc >= fromUtc && a.OccurredAtUtc < toUtc)
                    .GroupBy(a => a.Action)
                    .Select(g => new AdminCountRow(g.Key, g.Count()))
                    .ToListAsync())
                    .OrderByDescending(r => r.Count)
                    .ThenBy(r => r.Label, StringComparer.OrdinalIgnoreCase)
                    .ToList()
            };
        }

        [HttpGet]
        public async Task<IActionResult> AuditLog(string? search, string? activity, string? role, string? onDate, int page = 1)
        {
            const int pageSize = 50;
            var query = _db.AuditEntries.AsNoTracking().AsQueryable();
            var term = search?.Trim();
            if (!string.IsNullOrEmpty(term))
            {
                if (term.Length > 100) term = term[..100];
                query = query.Where(x => x.Actor.Contains(term) || x.Description.Contains(term));
            }
            if (!string.IsNullOrWhiteSpace(activity))
                query = query.Where(x => x.Action == activity);
            if (!string.IsNullOrWhiteSpace(role))
                query = query.Where(x => x.Role == role);
            DateTime? day = DateTime.TryParseExact(onDate, "yyyy-MM-dd",
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out var parsed) ? parsed : null;
            if (day != null)
            {
                var from = day.Value.ToUniversalTime();
                var to = day.Value.AddDays(1).ToUniversalTime();
                query = query.Where(x => x.OccurredAtUtc >= from && x.OccurredAtUtc < to);
            }

            var total = await query.CountAsync();
            var pages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
            page = Math.Clamp(page, 1, pages);
            var rows = await query.OrderByDescending(x => x.OccurredAtUtc).ThenByDescending(x => x.Id)
                .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

            return View(new AdminAuditLogViewModel
            {
                Search = term,
                Action = activity,
                Role = role,
                OnDate = day,
                Page = page,
                PageCount = pages,
                TotalCount = total,
                Actions = await _db.AuditEntries.AsNoTracking().Select(x => x.Action).Distinct().OrderBy(x => x).ToListAsync(),
                Roles = await _db.AuditEntries.AsNoTracking().Select(x => x.Role).Distinct().OrderBy(x => x).ToListAsync(),
                Rows = rows
            });
        }

        private void MarkLive(string page, string stamp, DateTime? from = null, DateTime? to = null)
        {
            ViewBag.LivePage = page;
            ViewBag.LiveStamp = stamp;
            ViewBag.LiveFrom = from?.ToString("yyyy-MM-dd");
            ViewBag.LiveTo = to?.ToString("yyyy-MM-dd");
        }

        private async Task<string> RequestLiveStamp()
        {
            var rows = await _db.LabTestRequests.AsNoTracking()
                .Where(r => r.IsActive)
                .OrderBy(r => r.TestRequestId)
                .Select(r => new
                {
                    r.TestRequestId,
                    r.RequestStatusId,
                    r.Urgency,
                    r.UpdatedAt,
                    Tests = r.RequestItems.Count(),
                    Verified = r.RequestItems.Count(i => i.ProgressStatusId == StatusMapper.ProgressVerified)
                })
                .ToListAsync();
            var payload = string.Join(";", rows.Select(r =>
                $"{r.TestRequestId}:{r.RequestStatusId}:{r.Urgency}:{r.UpdatedAt.Ticks}:{r.Tests}:{r.Verified}"));
            return Fingerprint(payload + "|" + await LatestAuditId());
        }

        private async Task<string> CatalogueLiveStamp()
        {
            var categories = await _db.TestCategories.AsNoTracking()
                .OrderBy(c => c.Id)
                .Select(c => new { c.Id, c.CategoryName, c.IsActive, c.Description })
                .ToListAsync();
            var tests = await _db.TestTypes.AsNoTracking()
                .OrderBy(t => t.Id)
                .Select(t => new
                {
                    t.Id,
                    t.TestName,
                    t.IsActive,
                    t.CategoryId,
                    t.SampleTypeId,
                    t.TurnaroundTimeMinutes,
                    t.NormalRangeMin,
                    t.NormalRangeMax
                })
                .ToListAsync();
            var assigned = await _db.LabTechnicianTestAssignments.AsNoTracking()
                .CountAsync(a => a.Technician.User.IsActive);
            var payload = string.Join(";", categories.Select(c => $"{c.Id}:{c.CategoryName}:{c.IsActive}:{c.Description}"))
                + "|" + string.Join(";", tests.Select(t => $"{t.Id}:{t.TestName}:{t.IsActive}:{t.CategoryId}:{t.SampleTypeId}:{t.TurnaroundTimeMinutes}:{t.NormalRangeMin}:{t.NormalRangeMax}"))
                + "|" + assigned;
            return Fingerprint(payload + "|" + await LatestAuditId());
        }

        private static string FingerprintReport(AdminReportsViewModel model)
        {
            static string Rows(IReadOnlyList<AdminCountRow> rows) =>
                string.Join(",", rows.Select(r => r.Label + ":" + r.Count));
            return Fingerprint(string.Join("|",
                model.From.ToString("yyyy-MM-dd"),
                model.To.ToString("yyyy-MM-dd"),
                model.RequestsCreated,
                model.TestsVerified,
                model.ResultsReleased,
                model.RequestsCancelled,
                model.Rejections,
                model.AverageTurnaroundHours,
                Rows(model.RequestsByStatus),
                Rows(model.TestsByCategory),
                Rows(model.ActiveUsersByRole),
                Rows(model.ActivityByAction)));
        }

        private async Task<string> NotificationLiveStamp(AdminNotificationsViewModel? model)
        {
            model ??= await BuildNotificationModel();
            var alerts = string.Join(";", model.Alerts.Select(a => a.Title));
            var activity = string.Join(";", model.Activity.Select(a => a.At.Ticks + a.Action + a.Description));
            return Fingerprint(alerts + "|" + activity + "|" + await LatestAuditId());
        }

        private async Task<AdminNotificationsViewModel> BuildNotificationModel()
        {
            var now = DateTime.Now;
            var alerts = new List<AdminAlert>();
            var overdue = await _db.LabRequestItems.AsNoTracking().CountAsync(i =>
                i.DueDate != null && i.DueDate < now
                && i.ProgressStatusId != StatusMapper.ProgressVerified
                && i.TestRequest.RequestStatusId != StatusMapper.RequestCancelled);
            if (overdue > 0)
                alerts.Add(new AdminAlert("danger", "bi-alarm", $"{overdue} test(s) past their turnaround time",
                    "Unverified tests whose due time has passed. The lab team has been notified in their queues.", nameof(TestRequests)));
            var lowStock = await _db.Consumables.AsNoTracking().CountAsync(c => c.IsActive && c.QuantityOnHand <= c.ReorderLevel);
            if (lowStock > 0)
                alerts.Add(new AdminAlert("warning", "bi-box-seam", $"{lowStock} consumable(s) at or below reorder level",
                    "The Lab Manager should place a supplier order.", null));
            var awaitingRelease = await _db.LabTestRequests.AsNoTracking().CountAsync(r =>
                r.RequestStatusId == StatusMapper.RequestCompleted
                && r.RequestItems.All(i => i.ProgressStatusId == StatusMapper.ProgressVerified));
            if (awaitingRelease > 0)
                alerts.Add(new AdminAlert("info", "bi-send-check", $"{awaitingRelease} verified request(s) awaiting doctor release",
                    "Results are verified but not yet released to patients.", nameof(TestRequests)));
            var pendingPasswords = await _db.Users.AsNoTracking().CountAsync(u => u.IsActive && u.MustChangePassword);
            if (pendingPasswords > 0)
                alerts.Add(new AdminAlert("info", "bi-key", $"{pendingPasswords} account(s) have not set their own password yet",
                    "These users must change their temporary password at next sign-in.", nameof(Users)));
            var pendingConsent = await _db.ConsentAccessRequests.AsNoTracking().CountAsync(c => c.Status == "Pending");
            if (pendingConsent > 0)
                alerts.Add(new AdminAlert("info", "bi-shield-lock", $"{pendingConsent} consent request(s) awaiting a patient response",
                    "Doctors have asked patients for access to their results.", null));
            var since = DateTime.UtcNow.AddDays(-14);
            var activity = await _db.AuditEntries.AsNoTracking()
                .Where(a => a.OccurredAtUtc >= since && a.Action != "Login" && a.Action != "Logout")
                .OrderByDescending(a => a.OccurredAtUtc)
                .Take(40)
                .Select(a => new AdminActivity(a.OccurredAtUtc, a.Actor, a.Role, a.Action, a.Description))
                .ToListAsync();
            return new AdminNotificationsViewModel { Alerts = alerts, Activity = activity };
        }

        private async Task<long> LatestAuditId() =>
            await _db.AuditEntries.AsNoTracking().MaxAsync(a => (long?)a.Id) ?? 0;

        private static string Fingerprint(string payload)
        {
            var hash = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(payload));
            return Convert.ToHexString(hash)[..16];
        }
    }
}
