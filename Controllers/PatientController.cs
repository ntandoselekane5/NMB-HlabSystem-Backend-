using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NMB_HlabSystem_Backend_.Data;
using NMB_HlabSystem_Backend_.DTOs;
using NMB_HlabSystem_Backend_.Models;
using NMB_HlabSystem_Backend_.ViewModels;
using System.Security.Claims;

namespace NMB_HlabSystem_Backend_.Controllers
{
    [Authorize(Roles = nameof(UserRole.Patient))]
    public class PatientController : BaseProfileController
    {
        private readonly ApplicationDbContext _db;

        public PatientController(ApplicationDbContext db) : base(db)
        {
            _db = db;
        }

        protected override string LayoutPath => "~/Views/Shared/_PatientLayout.cshtml";

        public IActionResult Dashboard() => View();

        [HttpGet("/Patient/Profile")]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> Profile()
        {
            if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
                return Challenge();

            var patient = await _db.Users.AsNoTracking()
                .Include(u => u.PatientProfile)
                .SingleOrDefaultAsync(u => u.Id == userId &&
                    u.Role == UserRole.Patient && u.IsActive);

            if (patient == null)
                return NotFound();
            if (patient.PatientProfile == null)
                return StatusCode(500, "The patient profile for this account is missing.");

            PopulateProfile(patient);

            return View();
        }

        [HttpPost("/Patient/SaveProfile")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveProfile(PatientProfileUpdateRequest request)
        {
            if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
                return Challenge();

            var patient = await _db.Users.Include(u => u.PatientProfile)
                .SingleOrDefaultAsync(u => u.Id == userId && u.Role == UserRole.Patient && u.IsActive);
            if (patient == null) return NotFound();
            if (patient.PatientProfile == null)
                return StatusCode(500, "The patient profile for this account is missing.");

            var email = request.Email?.Trim() ?? string.Empty;
            var id = request.IdNumber?.Trim() ?? string.Empty;
            if (ModelState.IsValid && await _db.Users.AnyAsync(u => u.Id != userId && u.Email.ToLower() == email.ToLower()))
                ModelState.AddModelError(nameof(request.Email), "This email address is already in use.");
            if (ModelState.IsValid && await _db.Users.AnyAsync(u => u.Id != userId && u.SAIdNumber == id))
                ModelState.AddModelError(nameof(request.IdNumber), "This SA ID number is already in use.");

            var dob = patient.DateOfBirth;
            if (ModelState.IsValid && id != patient.SAIdNumber)
            {
                var yy = int.Parse(id.Substring(0, 2));
                var year = yy <= DateTime.Today.Year % 100 ? 2000 + yy : 1900 + yy;
                if (!DateTime.TryParseExact($"{year}{id.Substring(2, 4)}", "yyyyMMdd",
                    System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None, out dob) || dob > DateTime.Today)
                    ModelState.AddModelError(nameof(request.IdNumber), "The SA ID number contains an invalid birth date.");
            }

            if (!ModelState.IsValid)
            {
                PopulateProfile(patient, request);
                return View("Profile");
            }

            var refreshClaims = patient.Email != email || patient.FirstName != request.FirstName.Trim() ||
                                patient.Surname != request.Surname.Trim();
            patient.FirstName = request.FirstName.Trim();
            patient.Surname = request.Surname.Trim();
            patient.SAIdNumber = id;
            patient.DateOfBirth = dob;
            patient.Phone = request.Phone.Trim();
            patient.Email = email;
            patient.Address = request.Address.Trim();
            patient.PatientProfile.MedicalAidProvider = string.IsNullOrWhiteSpace(request.MedicalAidProvider) ? null : request.MedicalAidProvider.Trim();
            patient.PatientProfile.MedicalAidNumber = string.IsNullOrWhiteSpace(request.MedicalAidNumber) ? null : request.MedicalAidNumber.Trim();
            patient.PatientProfile.EmergencyContactName = request.EmergencyContactName.Trim();
            patient.PatientProfile.EmergencyContactPhone = request.EmergencyContactPhone.Trim();

            try { await _db.SaveChangesAsync(); }
            catch (DbUpdateException)
            {
                ModelState.AddModelError(string.Empty, "Could not save the profile. Check that your email and SA ID number are unique.");
                PopulateProfile(patient, request);
                return View("Profile");
            }

            if (refreshClaims)
            {
                var auth = await HttpContext.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                if (auth.Succeeded && auth.Principal != null)
                {
                    var claims = auth.Principal.Claims.Where(c => c.Type != ClaimTypes.Name && c.Type != ClaimTypes.Email).ToList();
                    claims.Add(new Claim(ClaimTypes.Name, $"{patient.FirstName} {patient.Surname}"));
                    claims.Add(new Claim(ClaimTypes.Email, patient.Email));
                    HttpContext.Items["AuditSkipLogin"] = true;
                    await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
                        new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)),
                        auth.Properties);
                }
            }

            TempData["ProfileSuccess"] = "Your profile and patient details were saved.";
            return RedirectToAction(nameof(Profile));
        }

        private void PopulateProfile(User patient, PatientProfileUpdateRequest? input = null)
        {
            ViewData["Layout"] = LayoutPath;
            ViewBag.FirstName = input?.FirstName ?? patient.FirstName;
            ViewBag.Surname = input?.Surname ?? patient.Surname;
            ViewBag.IdNumber = input?.IdNumber ?? patient.SAIdNumber;
            ViewBag.DateOfBirth = patient.DateOfBirth.ToString("yyyy-MM-dd");
            ViewBag.Phone = input?.Phone ?? patient.Phone;
            ViewBag.Email = input?.Email ?? patient.Email;
            ViewBag.Address = input?.Address ?? patient.Address;
            ViewBag.MustChangePassword = patient.MustChangePassword;
            ViewBag.MedicalAidProvider = input?.MedicalAidProvider ?? patient.PatientProfile?.MedicalAidProvider;
            ViewBag.MedicalAidNumber = input?.MedicalAidNumber ?? patient.PatientProfile?.MedicalAidNumber;
            ViewBag.EmergencyContactName = input?.EmergencyContactName ?? patient.PatientProfile?.EmergencyContactName;
            ViewBag.EmergencyContactPhone = input?.EmergencyContactPhone ?? patient.PatientProfile?.EmergencyContactPhone;
        }

        [HttpGet("/Patient/MedicalHistory")]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> MedicalHistory()
        {
            if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)) return Challenge();
            if (!await _db.PatientProfiles.AnyAsync(p => p.UserId == userId)) return NotFound();
            var model = new MedicalHistoryViewModel
            {
                ConditionIds = await _db.PatientConditions.Where(x => x.UserId == userId).Select(x => x.ConditionId).ToListAsync(),
                AllergyIds = await _db.PatientAllergies.Where(x => x.UserId == userId).Select(x => x.AllergyId).ToListAsync(),
                MedicationIds = await _db.PatientMedications.Where(x => x.UserId == userId).Select(x => x.MedicationId).ToListAsync()
            };
            await PopulateMedicalHistoryOptions(model);
            return View(model);
        }

        [HttpPost("/Patient/MedicalHistory")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MedicalHistory(MedicalHistoryViewModel model)
        {
            if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)) return Challenge();
            if (!await _db.PatientProfiles.AnyAsync(p => p.UserId == userId)) return NotFound();

            model.ConditionIds ??= new();
            model.AllergyIds ??= new();
            model.MedicationIds ??= new();
            var currentConditions = await _db.PatientConditions.Where(x => x.UserId == userId).ToListAsync();
            var currentAllergies = await _db.PatientAllergies.Where(x => x.UserId == userId).ToListAsync();
            var currentMedications = await _db.PatientMedications.Where(x => x.UserId == userId).ToListAsync();

            var conditionIds = model.ConditionIds.Distinct().ToHashSet();
            var allergyIds = model.AllergyIds.Distinct().ToHashSet();
            var medicationIds = model.MedicationIds.Distinct().ToHashSet();

            var allowedConditions = await _db.MedicalConditions.Where(x => !x.IsArchived && !x.Category.IsArchived)
                .Select(x => x.Id).ToListAsync();
            var allowedAllergies = await _db.Allergies.Where(x => !x.IsArchived && !x.Category.IsArchived)
                .Select(x => x.Id).ToListAsync();
            var allowedMedications = await _db.Medications.Where(x => !x.IsArchived && !x.Category.IsArchived)
                .Select(x => x.Id).ToListAsync();

            if (conditionIds.Except(allowedConditions.Concat(currentConditions.Select(x => x.ConditionId))).Any())
                ModelState.AddModelError(string.Empty, "One or more selected conditions are unavailable.");
            if (allergyIds.Except(allowedAllergies.Concat(currentAllergies.Select(x => x.AllergyId))).Any())
                ModelState.AddModelError(string.Empty, "One or more selected allergies are unavailable.");
            if (medicationIds.Except(allowedMedications.Concat(currentMedications.Select(x => x.MedicationId))).Any())
                ModelState.AddModelError(string.Empty, "One or more selected medications are unavailable.");

            if (!ModelState.IsValid)
            {
                await PopulateMedicalHistoryOptions(model);
                return View(model);
            }

            _db.PatientConditions.RemoveRange(currentConditions.Where(x => !conditionIds.Contains(x.ConditionId)));
            _db.PatientAllergies.RemoveRange(currentAllergies.Where(x => !allergyIds.Contains(x.AllergyId)));
            _db.PatientMedications.RemoveRange(currentMedications.Where(x => !medicationIds.Contains(x.MedicationId)));
            _db.PatientConditions.AddRange(conditionIds.Except(currentConditions.Select(x => x.ConditionId))
                .Select(id => new PatientCondition { UserId = userId, ConditionId = id }));
            _db.PatientAllergies.AddRange(allergyIds.Except(currentAllergies.Select(x => x.AllergyId))
                .Select(id => new PatientAllergy { UserId = userId, AllergyId = id }));
            _db.PatientMedications.AddRange(medicationIds.Except(currentMedications.Select(x => x.MedicationId))
                .Select(id => new PatientMedication { UserId = userId, MedicationId = id }));

            if (currentConditions.Any(x => !conditionIds.Contains(x.ConditionId)) ||
                currentAllergies.Any(x => !allergyIds.Contains(x.AllergyId)) ||
                currentMedications.Any(x => !medicationIds.Contains(x.MedicationId)) ||
                conditionIds.Except(currentConditions.Select(x => x.ConditionId)).Any() ||
                allergyIds.Except(currentAllergies.Select(x => x.AllergyId)).Any() ||
                medicationIds.Except(currentMedications.Select(x => x.MedicationId)).Any())
            {
                _db.AuditEntries.Add(new AuditEntry
                {
                    UserId = userId,
                    Actor = User.FindFirstValue(ClaimTypes.Email) ?? "Unknown",
                    Role = nameof(UserRole.Patient),
                    Action = "Update",
                    Description = "Updated own medical history",
                    IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString()
                });
            }
            await _db.SaveChangesAsync();
            TempData["MedicalHistorySuccess"] = "Your medical history was saved.";
            return RedirectToAction(nameof(MedicalHistory));
        }

        private async Task PopulateMedicalHistoryOptions(MedicalHistoryViewModel model)
        {
            model.Conditions = await _db.MedicalConditions.AsNoTracking()
                .Where(x => (!x.IsArchived && !x.Category.IsArchived) || model.ConditionIds.Contains(x.Id))
                .OrderBy(x => x.Name)
                .Select(x => new MedicalHistoryOption { Id = x.Id, Name = x.Name, Category = x.Category.Name,
                    Archived = x.IsArchived || x.Category.IsArchived }).ToListAsync();
            model.Allergies = await _db.Allergies.AsNoTracking()
                .Where(x => (!x.IsArchived && !x.Category.IsArchived) || model.AllergyIds.Contains(x.Id))
                .OrderBy(x => x.Name)
                .Select(x => new MedicalHistoryOption { Id = x.Id, Name = x.Name, Category = x.Category.Name,
                    Archived = x.IsArchived || x.Category.IsArchived }).ToListAsync();
            model.Medications = await _db.Medications.AsNoTracking()
                .Where(x => (!x.IsArchived && !x.Category.IsArchived) || model.MedicationIds.Contains(x.Id))
                .OrderBy(x => x.Name)
                .Select(x => new MedicalHistoryOption { Id = x.Id, Name = x.Name, Category = x.Category.Name,
                    Archived = x.IsArchived || x.Category.IsArchived }).ToListAsync();
        }
        public IActionResult TestRequests() => View();
        public IActionResult ViewResult(int id)
        {
            ViewBag.ResultId = id;
            return View();
        }
        public IActionResult Consent() => View();
        public IActionResult Reports() => View();
    }
}
