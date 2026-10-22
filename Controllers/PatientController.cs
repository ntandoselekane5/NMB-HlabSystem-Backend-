using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NMB_HlabSystem_Backend_.Data;
using NMB_HlabSystem_Backend_.DTOs;
using NMB_HlabSystem_Backend_.Models;
using NMB_HlabSystem_Backend_.Services;
using NMB_HlabSystem_Backend_.ViewModels;
using System.Security.Claims;

namespace NMB_HlabSystem_Backend_.Controllers
{
    [Authorize(Roles = nameof(UserRole.Patient))]
    public class PatientController : BaseProfileController
    {
        private readonly ApplicationDbContext _db;
        private readonly IEmailService _email;

        public PatientController(ApplicationDbContext db, IEmailService email) : base(db)
        {
            _db = db;
            _email = email;
        }

        protected override string LayoutPath => "~/Views/Shared/_PatientLayout.cshtml";

        public IActionResult Index() => RedirectToAction(nameof(Dashboard));

        public async Task<IActionResult> Dashboard()
        {
            var items = await _db.LabRequestItems.AsNoTracking()
                .Where(i => i.TestRequest.PatientUserId == CurrentUserId && i.TestRequest.IsActive)
                .Select(i => new
                {
                    i.TestRequestId,
                    i.TestRequest.RequestDate,
                    i.TestRequest.RequestNumber,
                    i.TestRequest.RequestStatusId
                })
                .ToListAsync();

            var requests = items
                .GroupBy(i => i.TestRequestId)
                .Select(g =>
                {
                    var request = g.First();
                    return new
                    {
                        Date = request.RequestDate,
                        RequestNumber = request.RequestNumber,
                        TestCount = g.Count(),
                        Status = request.RequestStatusId switch
                        {
                            StatusMapper.RequestCancelled => "Cancelled",
                            StatusMapper.RequestReleased => "Released",
                            StatusMapper.RequestCompleted => "Completed",
                            StatusMapper.RequestPending => "Submitted",
                            StatusMapper.RequestSamplesReceived => "Samples received",
                            _ => "In progress"
                        }
                    };
                })
                .OrderByDescending(r => r.Date)
                .ThenByDescending(r => r.RequestNumber, StringComparer.OrdinalIgnoreCase)
                .ToList();

            ViewBag.RecentRequests = requests.Take(5).ToList();
            ViewBag.TotalCount = requests.Count;
            ViewBag.PendingCount = requests.Count(r => r.Status is "Submitted" or "Samples received" or "In progress" or "Completed");
            ViewBag.ReleasedCount = requests.Count(r => r.Status == "Released");

            ViewBag.Conditions = await _db.PatientConditions.AsNoTracking()
                .Where(c => c.UserId == CurrentUserId)
                .Select(c => c.Condition.Name)
                .OrderBy(n => n)
                .ToListAsync();
            ViewBag.Allergies = await _db.PatientAllergies.AsNoTracking()
                .Where(a => a.UserId == CurrentUserId)
                .Select(a => a.Allergy.Name)
                .OrderBy(n => n)
                .ToListAsync();
            ViewBag.Medications = await _db.PatientMedications.AsNoTracking()
                .Where(m => m.UserId == CurrentUserId)
                .Select(m => m.Medication.Name)
                .OrderBy(n => n)
                .ToListAsync();

            var me = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == CurrentUserId);
            ViewBag.DisplayName = me == null ? "Patient" : $"{me.FirstName} {me.Surname}".Trim();

            return View();
        }

        [HttpGet("/Patient/Profile")]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public override async Task<IActionResult> Profile()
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

            if (ModelState.IsValid && PasswordHasher.VerifyHashedPassword(patient, patient.PasswordHash, request.CurrentPassword)
                    == PasswordVerificationResult.Failed)
                ModelState.AddModelError(nameof(request.CurrentPassword), "Your current password is incorrect.");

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
        public async Task<IActionResult> TestRequests()
        {
            var items = await Db.LabRequestItems.AsNoTracking()
                .Include(i => i.TestRequest)
                .Include(i => i.TestType).ThenInclude(t => t.Category)
                .Include(i => i.TestResults)
                .Where(i => i.TestRequest.PatientUserId == CurrentUserId && i.TestRequest.IsActive)
                .ToListAsync();

            ViewBag.HasRealData = items.Count > 0;
            ViewBag.LabRequests = items.Select(i =>
            {
                var status = PatientLineStatus(i);
                var verified = i.TestResults.FirstOrDefault(r => r.ResultStatusId == StatusMapper.ResultVerified);
                return new
                {
                    Id = i.RequestItemId,
                    Date = i.TestRequest.RequestDate,
                    TestName = i.TestType?.TestName ?? "Test",
                    Category = i.TestType?.Category?.CategoryName ?? "",
                    Status = status,
                    // Only link a verified result on a request the doctor has released.
                    ResultId = status == "Released" ? verified?.TestResultId ?? 0 : 0,
                    RequestNumber = i.TestRequest.RequestNumber
                };
            }).OrderByDescending(r => r.Date)
                .ThenBy(r => r.RequestNumber, StringComparer.OrdinalIgnoreCase)
                .ThenBy(r => r.TestName, StringComparer.OrdinalIgnoreCase)
                .ToList();

            return View();
        }

        /// <summary>
        /// What the patient may see for one test line. Results stay hidden until the
        /// doctor releases the whole request.
        /// </summary>
        private static string PatientLineStatus(Models.LabWorkflow.LabRequestItem i)
        {
            var request = i.TestRequest;
            return request.RequestStatusId switch
            {
                StatusMapper.RequestCancelled => "Cancelled",
                StatusMapper.RequestReleased => "Released",
                StatusMapper.RequestCompleted => "Completed",
                StatusMapper.RequestPending => "Submitted",
                StatusMapper.RequestSamplesReceived => "Samples received",
                _ => "In progress"
            };
        }

        public async Task<IActionResult> ViewResult(int id)
        {
            ViewBag.ResultId = id;

            var anchorId = await Db.LabTestResults.AsNoTracking()
                .Where(r =>
                    r.TestResultId == id
                    && r.RequestItem.TestRequest.PatientUserId == CurrentUserId
                    && r.ResultStatusId == StatusMapper.ResultVerified
                    && (r.RequestItem.TestRequest.RequestStatusId == StatusMapper.RequestReleased
                        || r.RequestItem.TestRequest.ReleasedAt != null))
                .Select(r => r.RequestItem.TestRequestId)
                .FirstOrDefaultAsync();

            if (anchorId == 0)
            {
                ViewBag.HasRealResult = false;
                return View();
            }

            var lines = await LoadRequestResultsAsync(anchorId);
            if (lines.Count == 0)
            {
                ViewBag.HasRealResult = false;
                return View();
            }

            var header = lines[0];
            ViewBag.HasRealResult = true;
            ViewBag.ResultLines = lines;
            ViewBag.ResultName = header.TestName;
            ViewBag.ResultCategory = string.Join(", ", lines.Select(l => l.Category).Where(c => !string.IsNullOrWhiteSpace(c)).Distinct());
            ViewBag.ResultDate = header.Reported;
            ViewBag.ClinicalNote = header.ClinicalNote;
            ViewBag.ReleaseNote = header.ReleaseNote;
            ViewBag.DoctorName = header.DoctorName;
            ViewBag.RequestNumber = header.RequestNumber;
            ViewBag.VerifiedBy = string.Join(", ", lines.Select(l => l.VerifiedBy).Where(v => !string.IsNullOrWhiteSpace(v)).Distinct());
            await PopulateResultIdentityAsync();
            return View();
        }

        private async Task<List<PatientRequestResultLine>> LoadRequestResultsAsync(int requestId)
        {
            var raw = await Db.LabTestResults.AsNoTracking()
                .Where(r =>
                    r.RequestItem.TestRequestId == requestId
                    && r.RequestItem.TestRequest.PatientUserId == CurrentUserId
                    && r.ResultStatusId == StatusMapper.ResultVerified
                    && (r.RequestItem.TestRequest.RequestStatusId == StatusMapper.RequestReleased
                        || r.RequestItem.TestRequest.ReleasedAt != null))
                .Select(r => new
                {
                    TestName = r.RequestItem.TestType.TestName,
                    Category = r.RequestItem.TestType.Category.CategoryName,
                    Unit = r.RequestItem.TestType.UnitOfMeasurement,
                    RangeMin = r.RequestItem.TestType.NormalRangeMin,
                    RangeMax = r.RequestItem.TestType.NormalRangeMax,
                    r.ResultData,
                    r.RequestItem.Flag,
                    r.Notes,
                    r.RequestItem.TechnicianNotes,
                    Sample = r.RequestItem.Sample != null ? r.RequestItem.Sample.SampleTypeName : r.RequestItem.TestType.SampleType.Name,
                    r.VerifiedBy,
                    Reported = r.VerifiedAt ?? r.CapturedAt,
                    r.RequestItem.TestRequest.ClinicalNotes,
                    r.RequestItem.TestRequest.ReleaseNote,
                    r.RequestItem.TestRequest.RequestNumber,
                    DoctorFirst = r.RequestItem.TestRequest.DoctorUser.FirstName,
                    DoctorLast = r.RequestItem.TestRequest.DoctorUser.Surname
                })
                .ToListAsync();

            return raw
                .OrderBy(r => r.Category, StringComparer.OrdinalIgnoreCase)
                .ThenBy(r => r.TestName, StringComparer.OrdinalIgnoreCase)
                .Select(r => new PatientRequestResultLine
                {
                    TestName = r.TestName,
                    Category = r.Category,
                    ResultData = r.ResultData,
                    Unit = r.Unit ?? "",
                    RangeMin = r.RangeMin,
                    RangeMax = r.RangeMax,
                    Flag = r.Flag,
                    TechnicianNote = JoinNotes(r.Notes, r.TechnicianNotes),
                    SampleType = r.Sample ?? "",
                    VerifiedBy = string.IsNullOrWhiteSpace(r.VerifiedBy) ? "Lab verification" : r.VerifiedBy,
                    Reported = r.Reported,
                    ClinicalNote = r.ClinicalNotes?.Trim() ?? "",
                    ReleaseNote = r.ReleaseNote?.Trim() ?? "",
                    RequestNumber = r.RequestNumber,
                    DoctorName = $"Dr {r.DoctorFirst} {r.DoctorLast}".Trim()
                })
                .ToList();
        }

        private async Task PopulateResultIdentityAsync()
        {
            var user = await Db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == CurrentUserId);
            if (user == null) return;
            ViewBag.PatientName = $"{user.FirstName} {user.Surname}".Trim();
            ViewBag.PatientIdNumber = user.SAIdNumber;
            ViewBag.PatientDob = user.DateOfBirth;
            ViewBag.PatientAge = DateTime.Today.Year - user.DateOfBirth.Year
                - (user.DateOfBirth.Date > DateTime.Today.AddYears(-(DateTime.Today.Year - user.DateOfBirth.Year)) ? 1 : 0);
            ViewBag.PatientGender = user.SAIdNumber.Length >= 7 && char.IsDigit(user.SAIdNumber[6])
                ? (user.SAIdNumber[6] >= '5' ? "Male" : "Female")
                : "";
        }

        [HttpGet("/Patient/Consent")]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> Consent()
        {
            if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var patientId)) return Challenge();
            if (!await _db.PatientProfiles.AnyAsync(p => p.UserId == patientId)) return NotFound();

            OrderingConsent.SyncReleased(_db, patientId);

            var doctors = await _db.DoctorProfiles.AsNoTracking()
                .Where(p => p.User.IsActive && p.User.Role == UserRole.Doctor)
                .OrderBy(p => p.User.Surname).ThenBy(p => p.User.FirstName)
                .Select(p => new { p.UserId, p.User.FirstName, p.User.Surname, p.Specialization })
                .ToListAsync();
            var results = await _db.PatientTestResults.AsNoTracking()
                .Where(r => r.PatientUserId == patientId && r.IsPublished)
                .OrderBy(r => r.Name).ThenByDescending(r => r.ResultDateUtc)
                .Select(r => new { r.Id, r.Name, r.Category, r.ResultDateUtc })
                .ToListAsync();
            var grants = await _db.ResultConsents.AsNoTracking()
                .Where(c => c.PatientUserId == patientId && c.RevokedAtUtc == null && c.Result.IsPublished &&
                    c.DoctorProfile.User.IsActive && c.DoctorProfile.User.Role == UserRole.Doctor)
                .Select(c => new { c.DoctorUserId, c.ResultId }).ToListAsync();

            var ordered = await _db.LabRequestItems.AsNoTracking()
                .Where(i => i.TestRequest.PatientUserId == patientId
                    && i.TestRequest.RequestStatusId == StatusMapper.RequestReleased
                    && i.TestType != null)
                .Select(i => new { i.TestRequest.DoctorUserId, Name = i.TestType!.TestName })
                .Distinct()
                .ToListAsync();

            var pending = await _db.ConsentAccessRequests.AsNoTracking()
                .Where(r => r.PatientUserId == patientId && r.Status == "Pending"
                    && r.DoctorProfile.User.IsActive && r.DoctorProfile.User.Role == UserRole.Doctor)
                .OrderBy(r => r.DoctorProfile.User.Surname).ThenBy(r => r.DoctorProfile.User.FirstName)
                .Select(r => new ConsentPendingRequestOption
                {
                    RequestId = r.Id,
                    DoctorUserId = r.DoctorUserId,
                    DoctorName = "Dr. " + r.DoctorProfile.User.FirstName + " " + r.DoctorProfile.User.Surname,
                    Specialty = r.DoctorProfile.Specialization,
                    Message = r.Message ?? "",
                    RequestedAtUtc = r.RequestedAtUtc
                })
                .ToListAsync();

            return View(new ConsentViewModel
            {
                Doctors = doctors.Select(d => new ConsentDoctorOption
                    { Id = d.UserId, Name = $"Dr. {d.FirstName} {d.Surname}", Specialty = d.Specialization }).ToList(),
                Results = results.Select(r => new ConsentResultOption
                {
                    Id = r.Id,
                    Name = r.Name,
                    Type = r.Category,
                    Date = r.ResultDateUtc.ToString("dd MMM yyyy"),
                    OrderingDoctorIds = ordered
                        .Where(o => string.Equals(o.Name, r.Name, StringComparison.OrdinalIgnoreCase))
                        .Select(o => o.DoctorUserId)
                        .Distinct()
                        .ToList()
                }).ToList(),
                GrantedResultIds = grants.GroupBy(c => c.DoctorUserId)
                    .ToDictionary(g => g.Key, g => g.Select(c => c.ResultId).ToList()),
                PendingRequests = pending
            });
        }

        [HttpPost("/Patient/SaveConsent")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveConsent(SaveConsentRequest request)
        {
            if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var patientId)) return Challenge();
            if (!await _db.PatientProfiles.AnyAsync(p => p.UserId == patientId)) return NotFound();
            if (!await _db.DoctorProfiles.AnyAsync(p => p.UserId == request.DoctorUserId &&
                p.User.Role == UserRole.Doctor && p.User.IsActive)) return BadRequest("Choose an active doctor.");

            var ids = (request.ResultIds ?? new()).Distinct().ToHashSet();
            var validIds = await _db.PatientTestResults
                .Where(r => r.PatientUserId == patientId && r.IsPublished && ids.Contains(r.Id))
                .Select(r => r.Id).ToListAsync();
            if (ids.Count != validIds.Count) return BadRequest("You can only share your published results.");

            var existing = await _db.ResultConsents
                .Where(c => c.PatientUserId == patientId && c.DoctorUserId == request.DoctorUserId)
                .ToListAsync();
            var changed = false;
            foreach (var row in existing)
            {
                if (ids.Contains(row.ResultId))
                {
                    if (row.RevokedAtUtc != null)
                    {
                        row.RevokedAtUtc = null;
                        row.GrantedAtUtc = DateTime.UtcNow;
                        changed = true;
                    }
                }
                else if (row.RevokedAtUtc == null)
                {
                    row.RevokedAtUtc = DateTime.UtcNow;
                    changed = true;
                }
            }

            var known = existing.Select(c => c.ResultId).ToHashSet();
            foreach (var id in ids.Except(known))
            {
                _db.ResultConsents.Add(new ResultConsent
                {
                    PatientUserId = patientId,
                    DoctorUserId = request.DoctorUserId,
                    ResultId = id,
                    GrantedAtUtc = DateTime.UtcNow
                });
                changed = true;
            }

            // Any pending access request from this doctor is resolved.
            var pending = await _db.ConsentAccessRequests
                .Where(r => r.PatientUserId == patientId && r.DoctorUserId == request.DoctorUserId && r.Status == "Pending")
                .ToListAsync();
            foreach (var row in pending)
                row.Status = ids.Count > 0 ? "Granted" : "Declined";
            if (ids.Count > 0)
                await EnsureCareLinkAsync(request.DoctorUserId, patientId);

            if (changed)
            {
                _db.AuditEntries.Add(new AuditEntry
                {
                    UserId = patientId, Actor = User.FindFirstValue(ClaimTypes.Email) ?? "Unknown",
                    Role = nameof(UserRole.Patient), Action = "Update",
                    Description = "Changed result sharing consent",
                    IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString()
                });
            }
            await _db.SaveChangesAsync();
            return Ok();
        }

        /// <summary>One-click approve/decline for a doctor's pending ResultConsent request.</summary>
        [HttpPost("/Patient/RespondConsentRequest")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RespondConsentRequest(RespondConsentRequest request)
        {
            if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var patientId)) return Challenge();

            var pending = await _db.ConsentAccessRequests
                .FirstOrDefaultAsync(r => r.Id == request.RequestId
                    && r.PatientUserId == patientId
                    && r.Status == "Pending");
            if (pending == null)
            {
                TempData["ConsentError"] = "That consent request is no longer pending.";
                return RedirectToAction(nameof(Consent));
            }

            var grant = string.Equals(request.Decision, "grant", StringComparison.OrdinalIgnoreCase);
            if (grant)
            {
                var publishedIds = await _db.PatientTestResults
                    .Where(r => r.PatientUserId == patientId && r.IsPublished)
                    .Select(r => r.Id)
                    .ToListAsync();

                var existing = await _db.ResultConsents
                    .Where(c => c.PatientUserId == patientId && c.DoctorUserId == pending.DoctorUserId)
                    .ToListAsync();

                foreach (var resultId in publishedIds)
                {
                    var row = existing.FirstOrDefault(c => c.ResultId == resultId);
                    if (row == null)
                    {
                        _db.ResultConsents.Add(new ResultConsent
                        {
                            PatientUserId = patientId,
                            DoctorUserId = pending.DoctorUserId,
                            ResultId = resultId,
                            GrantedAtUtc = DateTime.UtcNow
                        });
                    }
                    else if (row.RevokedAtUtc != null)
                    {
                        row.RevokedAtUtc = null;
                        row.GrantedAtUtc = DateTime.UtcNow;
                    }
                }

                pending.Status = "Granted";
                await EnsureCareLinkAsync(pending.DoctorUserId, patientId);
                TempData["ConsentSuccess"] = publishedIds.Count == 0
                    ? "Request approved. When results are published, share them from this page."
                    : "Request approved. Published results are now shared with that doctor.";
            }
            else
            {
                pending.Status = "Declined";
                TempData["ConsentSuccess"] = "Consent request declined.";
            }

            _db.AuditEntries.Add(new AuditEntry
            {
                UserId = patientId,
                Actor = User.FindFirstValue(ClaimTypes.Email) ?? "Unknown",
                Role = nameof(UserRole.Patient),
                Action = "Update",
                Description = grant ? "Granted doctor result-sharing request" : "Declined doctor result-sharing request",
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString()
            });

            await _db.SaveChangesAsync();

            if (grant)
            {
                var doctor = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == pending.DoctorUserId);
                var patient = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == patientId);
                if (doctor != null && patient != null)
                {
                    try
                    {
                        await _email.SendAsync(
                            doctor.Email,
                            "Patient granted access to previous test results",
                            $"<p>Hello Dr. {doctor.Surname},</p>" +
                            $"<p>{patient.FirstName} {patient.Surname} approved your request to view previous test results.</p>");
                    }
                    catch
                    {
                        // Consent stands even if the notification cannot be sent.
                    }
                }
            }

            return RedirectToAction(nameof(Consent));
        }

        private async Task EnsureCareLinkAsync(int doctorUserId, int patientUserId)
        {
            if (!await _db.DoctorPatientCares.AnyAsync(c => c.DoctorUserId == doctorUserId && c.PatientUserId == patientUserId))
                _db.DoctorPatientCares.Add(new DoctorPatientCare { DoctorUserId = doctorUserId, PatientUserId = patientUserId });
        }

        [HttpPost("/Patient/RevokeConsent")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RevokeConsent(int doctorUserId)
        {
            if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var patientId)) return Challenge();
            if (!await _db.PatientProfiles.AnyAsync(p => p.UserId == patientId)) return NotFound();
            var grants = await _db.ResultConsents.Where(c => c.PatientUserId == patientId &&
                c.DoctorUserId == doctorUserId && c.RevokedAtUtc == null).ToListAsync();
            if (grants.Count != 0)
            {
                foreach (var row in grants)
                    row.RevokedAtUtc = DateTime.UtcNow;
                _db.AuditEntries.Add(new AuditEntry
                {
                    UserId = patientId, Actor = User.FindFirstValue(ClaimTypes.Email) ?? "Unknown",
                    Role = nameof(UserRole.Patient), Action = "Update",
                    Description = "Revoked result sharing consent",
                    IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString()
                });
                await _db.SaveChangesAsync();

                var doctor = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == doctorUserId);
                var patient = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == patientId);
                if (doctor != null && patient != null)
                {
                    try
                    {
                        await _email.SendAsync(
                            doctor.Email,
                            "Patient revoked access to shared test results",
                            $"<p>Hello Dr. {doctor.Surname},</p>" +
                            $"<p>{patient.FirstName} {patient.Surname} has revoked your access to the test results they previously shared with you.</p>");
                    }
                    catch
                    {
                        // Revocation stands even if the notification cannot be sent.
                    }
                }
            }
            return Ok();
        }
        public async Task<IActionResult> Reports(DateTime? from = null, DateTime? to = null, int[]? testTypeIds = null, bool picked = false)
        {
            var (start, end) = ReportRange(from, to);
            var rows = await ReleasedResultsAsync(start, end);

            ViewBag.From = start;
            ViewBag.To = end;
            ViewBag.Reports = rows;

            var numeric = rows.Where(r => r.Value.HasValue).ToList();
            var testOptions = numeric
                .GroupBy(r => r.TestTypeId)
                .Select(g =>
                {
                    var first = g.OrderBy(r => r.TestName, StringComparer.OrdinalIgnoreCase).First();
                    return new { first.TestTypeId, first.TestName, first.Category, first.Unit };
                })
                .OrderBy(o => o.Category, StringComparer.OrdinalIgnoreCase)
                .ThenBy(o => o.TestName, StringComparer.OrdinalIgnoreCase)
                .ToList();
            var wanted = new HashSet<int>(testTypeIds ?? Array.Empty<int>());
            var chosen = testOptions.Where(o => wanted.Contains(o.TestTypeId)).Take(8).ToList();
            if (!picked && chosen.Count == 0 && testOptions.Count > 0)
                chosen.Add(testOptions[0]);

            var series = chosen.Select(option =>
            {
                var points = numeric.Where(r => r.TestTypeId == option.TestTypeId).OrderBy(r => r.Date).ToList();
                var first = points[0];
                return new TrendSeriesInput
                {
                    TestName = option.TestName,
                    Unit = first.Unit,
                    RangeMin = first.RangeMin,
                    RangeMax = first.RangeMax,
                    Points = points.Select(p => new TrendPointInput
                    {
                        Date = p.Date,
                        Value = p.Value!.Value,
                        ResultData = p.ResultData,
                        Flag = p.Flag
                    }).ToList()
                };
            }).ToList();

            ViewBag.TrendOptions = testOptions;
            ViewBag.TrendOptionsJson = System.Text.Json.JsonSerializer.Serialize(testOptions.Select(o => new
            {
                id = o.TestTypeId,
                name = o.TestName,
                category = o.Category,
                unit = o.Unit
            }));
            ViewBag.TrendTestTypeIds = chosen.Select(o => o.TestTypeId).ToList();
            ViewBag.TrendChart = series.Count == 0 ? null : TrendChart.Build(series, start, end);

            return View();
        }

        [HttpGet]
        public async Task<IActionResult> ReportPdf(DateTime? from = null, DateTime? to = null)
        {
            var (start, end) = ReportRange(from, to);
            var rows = await ReleasedResultsAsync(start, end);
            var me = await _db.Users.AsNoTracking().FirstAsync(u => u.Id == CurrentUserId);

            var pdf = new PdfBuilder(
                "Patient Test Results Report",
                $"NMB Health Laboratory  |  {me.FirstName} {me.Surname}");

            pdf.SubHeading("Report details");
            pdf.Text($"Patient: {me.FirstName} {me.Surname}");
            pdf.Text($"SA ID: {me.SAIdNumber}");
            pdf.Text($"Period: {start:d MMMM yyyy} - {end:d MMMM yyyy}");
            pdf.Text($"Generated: {DateTime.Now:d MMMM yyyy HH:mm}");
            pdf.Text("Filter: released laboratory results in the period above, grouped by category.");

            if (rows.Count == 0)
            {
                pdf.Space();
                pdf.Text("No records found for the selected date range.");
            }
            else
            {
                var abnormal = rows.Count(r => !string.IsNullOrWhiteSpace(r.Flag));
                pdf.SubHeading("Summary");
                pdf.Text($"Results: {rows.Count}");
                pdf.Text($"Outside the reference range: {abnormal}");
                pdf.Text($"Within the reference range: {rows.Count - abnormal}");

                float[] widths = { 78, 78, 130, 78, 135 };
                foreach (var group in rows.GroupBy(r => r.Category).OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase))
                {
                    pdf.Heading(group.Key);
                    pdf.TableHeader(new[] { "Date", "Request", "Test", "Result", "Reference range" }, widths);
                    foreach (var r in group.OrderBy(r => r.TestName, StringComparer.OrdinalIgnoreCase).ThenBy(r => r.Date))
                    {
                        var flag = string.IsNullOrWhiteSpace(r.Flag) ? "" : $" ({r.Flag})";
                        pdf.Row(new[]
                        {
                            r.Date.ToString("dd MMM yyyy"),
                            r.RequestNumber,
                            r.TestName,
                            $"{r.ResultData} {r.Unit}{flag}".Trim(),
                            $"{r.RangeMin:0.##} - {r.RangeMax:0.##} {r.Unit}".Trim()
                        }, widths);
                        if (!string.IsNullOrWhiteSpace(r.TechnicianNote))
                            pdf.Text($"Technician note: {r.TechnicianNote}", size: 8f);
                        if (!string.IsNullOrWhiteSpace(r.ClinicalNote))
                            pdf.Text($"Doctor note (clinical): {r.ClinicalNote}", size: 8f);
                        if (!string.IsNullOrWhiteSpace(r.ReleaseNote))
                            pdf.Text($"Doctor note: {r.ReleaseNote}", size: 8f);
                    }
                }
            }

            return File(pdf.Build(), "application/pdf", $"my-results-{start:yyyyMMdd}-{end:yyyyMMdd}.pdf");
        }

        private static (DateTime start, DateTime end) ReportRange(DateTime? from, DateTime? to)
        {
            var end = (to ?? DateTime.Today).Date;
            var start = (from ?? end.AddYears(-1)).Date;
            if (start > end) (start, end) = (end, start);
            return (start, end);
        }

        /// <summary>Verified results on requests the doctor has released, within the date range.</summary>
        private async Task<List<PatientResultRow>> ReleasedResultsAsync(DateTime start, DateTime end)
        {
            var endExclusive = end == DateTime.MaxValue ? end : end.AddDays(1);
            var raw = await _db.LabTestResults.AsNoTracking()
                .Where(r =>
                    r.RequestItem.TestRequest.PatientUserId == CurrentUserId
                    && r.ResultStatusId == StatusMapper.ResultVerified
                    && r.RequestItem.TestRequest.RequestStatusId == StatusMapper.RequestReleased
                    && r.RequestItem.TestRequest.RequestDate >= start
                    && r.RequestItem.TestRequest.RequestDate < endExclusive)
                .Select(r => new
                {
                    r.TestResultId,
                    r.RequestItem.TestTypeId,
                    TestName = r.RequestItem.TestType.TestName,
                    Category = r.RequestItem.TestType.Category.CategoryName,
                    Unit = r.RequestItem.TestType.UnitOfMeasurement,
                    RangeMin = r.RequestItem.TestType.NormalRangeMin,
                    RangeMax = r.RequestItem.TestType.NormalRangeMax,
                    r.ResultData,
                    r.RequestItem.Flag,
                    r.RequestItem.TechnicianNotes,
                    ResultNotes = r.Notes,
                    r.RequestItem.TestRequest.ClinicalNotes,
                    r.RequestItem.TestRequest.ReleaseNote,
                    r.RequestItem.TestRequest.RequestNumber,
                    Date = r.RequestItem.TestRequest.RequestDate
                })
                .ToListAsync();

            return raw
                .Select(r => new PatientResultRow
                {
                    Id = r.TestResultId,
                    TestTypeId = r.TestTypeId,
                    TestName = r.TestName,
                    Category = r.Category,
                    Unit = r.Unit,
                    RangeMin = r.RangeMin,
                    RangeMax = r.RangeMax,
                    ResultData = r.ResultData,
                    Value = decimal.TryParse(r.ResultData, System.Globalization.NumberStyles.Any,
                        System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : null,
                    Flag = r.Flag,
                    TechnicianNote = JoinNotes(r.ResultNotes, r.TechnicianNotes),
                    ClinicalNote = r.ClinicalNotes?.Trim() ?? "",
                    ReleaseNote = r.ReleaseNote?.Trim() ?? "",
                    RequestNumber = r.RequestNumber,
                    Date = r.Date
                })
                .OrderBy(r => r.Category, StringComparer.OrdinalIgnoreCase)
                .ThenBy(r => r.TestName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(r => r.Date)
                .ToList();
        }

        private static string JoinNotes(params string?[] parts)
        {
            var seen = new List<string>();
            foreach (var part in parts)
            {
                var text = part?.Trim();
                if (string.IsNullOrEmpty(text)) continue;
                if (seen.Any(s => string.Equals(s, text, StringComparison.OrdinalIgnoreCase))) continue;
                seen.Add(text);
            }
            return string.Join(" ", seen);
        }

        [HttpGet]
        public async Task<IActionResult> ResultPdf(int id)
        {
            var requestId = await _db.LabTestResults.AsNoTracking()
                .Where(r =>
                    r.TestResultId == id
                    && r.RequestItem.TestRequest.PatientUserId == CurrentUserId
                    && r.ResultStatusId == StatusMapper.ResultVerified
                    && (r.RequestItem.TestRequest.RequestStatusId == StatusMapper.RequestReleased
                        || r.RequestItem.TestRequest.ReleasedAt != null))
                .Select(r => r.RequestItem.TestRequestId)
                .FirstOrDefaultAsync();
            if (requestId == 0) return NotFound();

            var lines = await LoadRequestResultsAsync(requestId);
            if (lines.Count == 0) return NotFound();

            var me = await _db.Users.AsNoTracking().FirstAsync(u => u.Id == CurrentUserId);
            var header = lines[0];
            var pdf = new PdfBuilder(
                "Laboratory Result Report",
                $"NMB Health Laboratory  |  {header.RequestNumber}");

            pdf.SubHeading("Report details");
            pdf.Text($"Patient: {me.FirstName} {me.Surname}");
            pdf.Text($"SA ID: {me.SAIdNumber}");
            pdf.Text($"Request: {header.RequestNumber}");
            pdf.Text($"Requested by: {(string.IsNullOrWhiteSpace(header.DoctorName) ? "Not recorded" : header.DoctorName)}");
            pdf.Text($"Reported: {header.Reported:d MMMM yyyy HH:mm}");
            pdf.Text($"Generated: {DateTime.Now:d MMMM yyyy HH:mm}");

            pdf.Heading("Results");
            float[] widths = { 150, 90, 140, 119 };
            pdf.TableHeader(new[] { "Test", "Result", "Reference range", "Flag" }, widths);
            foreach (var line in lines)
            {
                var range = $"{line.RangeMin:0.##} - {line.RangeMax:0.##} {line.Unit}".Trim();
                pdf.Row(new[]
                {
                    line.TestName,
                    $"{line.ResultData} {line.Unit}".Trim(),
                    range,
                    string.IsNullOrWhiteSpace(line.Flag) ? "Normal" : line.Flag
                }, widths);
            }

            pdf.Heading("Notes");
            foreach (var line in lines.Where(l => !string.IsNullOrWhiteSpace(l.TechnicianNote)))
            {
                pdf.SubHeading(line.TestName);
                pdf.Text(line.TechnicianNote);
            }
            pdf.SubHeading("Doctor");
            var doctorNotes = new List<string>();
            if (!string.IsNullOrWhiteSpace(header.ClinicalNote))
                doctorNotes.Add("Clinical note: " + header.ClinicalNote);
            if (!string.IsNullOrWhiteSpace(header.ReleaseNote))
                doctorNotes.Add("Note on release: " + header.ReleaseNote);
            pdf.Text(doctorNotes.Count == 0
                ? "No doctor note was recorded."
                : string.Join(" ", doctorNotes));

            pdf.Space();
            pdf.Text($"Verified by {string.Join(", ", lines.Select(l => l.VerifiedBy).Distinct())}.", size: 8f);

            return File(pdf.Build(), "application/pdf", $"{header.RequestNumber}-results.pdf");
        }

        public sealed class PatientRequestResultLine
        {
            public string TestName { get; set; } = "";
            public string Category { get; set; } = "";
            public string ResultData { get; set; } = "";
            public string Unit { get; set; } = "";
            public decimal RangeMin { get; set; }
            public decimal RangeMax { get; set; }
            public string? Flag { get; set; }
            public string TechnicianNote { get; set; } = "";
            public string SampleType { get; set; } = "";
            public string VerifiedBy { get; set; } = "";
            public DateTime Reported { get; set; }
            public string ClinicalNote { get; set; } = "";
            public string ReleaseNote { get; set; } = "";
            public string RequestNumber { get; set; } = "";
            public string DoctorName { get; set; } = "";
        }

        public sealed class PatientResultRow
        {
            public int Id { get; set; }
            public int TestTypeId { get; set; }
            public string TestName { get; set; } = "";
            public string Category { get; set; } = "";
            public string Unit { get; set; } = "";
            public decimal RangeMin { get; set; }
            public decimal RangeMax { get; set; }
            public string ResultData { get; set; } = "";
            public decimal? Value { get; set; }
            public string? Flag { get; set; }
            public string TechnicianNote { get; set; } = "";
            public string ClinicalNote { get; set; } = "";
            public string ReleaseNote { get; set; } = "";
            public string RequestNumber { get; set; } = "";
            public DateTime Date { get; set; }
        }

        [HttpGet("/Patient/TrackResults")]
        public IActionResult TrackResults() => Redirect(Url.Content("~/Patient/Reports"));
    }
}
