using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NMB_HlabSystem_Backend_.Doctor;
using NMB_HlabSystem_Backend_.DTOs;
using Microsoft.AspNetCore.Authorization;
using NMB_HlabSystem_Backend_.Data;
using NMB_HlabSystem_Backend_.Models;
using NMB_HlabSystem_Backend_.Services;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Mail;
using NMB_HlabSystem_Backend_.Validation;

namespace NMB_HlabSystem_Backend_.Controllers
{
    [Authorize(Roles = nameof(UserRole.Doctor))]
    public class DoctorController : BaseProfileController
    {
        private readonly ILogger<DoctorController> _logger;
        private readonly IDoctorWorkflowService _doctor;
        private readonly IEmailService _email;

        public DoctorController(
            ApplicationDbContext db,
            ILogger<DoctorController> logger,
            IDoctorWorkflowService doctor,
            IEmailService email)
            : base(db)
        {
            _logger = logger;
            _doctor = doctor;
            _email = email;
        }

        protected override string LayoutPath => "~/Views/Doctor/_DoctorLayout.cshtml";

        private bool IsAjax =>
            Request.Headers["X-Requested-With"] == "XMLHttpRequest";

        /// <summary>Shared chrome values every doctor view expects.</summary>
        public override void OnActionExecuting(Microsoft.AspNetCore.Mvc.Filters.ActionExecutingContext context)
        {
            ViewData["DoctorDisplayName"] = _doctor.DoctorName;
            ViewData["DoctorInitials"] = _doctor.DoctorInitials;
            ViewData["DoctorRoleSubtitle"] = _doctor.DoctorRole;

            var itemQuery = context.HttpContext.Request.Query["item"].ToString();
            if (int.TryParse(itemQuery, out var openedItem) && openedItem > 0)
                _doctor.AcknowledgeAlerts(new[] { "item-" + openedItem });

            var notices = _doctor.GetNotificationSnapshot();

            ViewData["AlertCount"] = notices.AbnormalUnreadCount;
            ViewData["UnreadNoticeCount"] = notices.UnreadCount;

            ViewData["ActionNeededCount"] = Db.LabTestRequests.AsNoTracking().Count(r =>
                r.DoctorUserId == _doctor.CurrentDoctorId
                && r.RequestStatusId == StatusMapper.RequestCompleted
                && r.RequestItems.All(i => i.ProgressStatusId == StatusMapper.ProgressVerified));

            ViewData["Notifications"] = notices.Notices;

            base.OnActionExecuting(context);
        }

        private JsonResult Envelope(bool ok, string message, object? extra = null)
        {
            var payload = new Dictionary<string, object?>
            {
                ["ok"] = ok,
                ["message"] = message,
                ["tone"] = ok ? "ok" : "error"
            };

            if (extra != null)
                foreach (var p in extra.GetType().GetProperties())
                    payload[p.Name] = p.GetValue(extra);

            return Json(payload);
        }

        private static string ReadOnlyMessage(DocRequest request) =>
            $"{request.RequestNumber} was cancelled and is kept as a read-only record. It can no longer be changed, notified or e-mailed.";

        // ════════════════════════════════════════════════════
        //  DASHBOARD
        // ════════════════════════════════════════════════════
        public IActionResult Index() => RedirectToAction(nameof(Dashboard));

        public IActionResult Dashboard(int? year = null, int? month = null)
        {
            var mine = _doctor.ForDoctor().ToList();
            var today = DateTime.Today;
            _doctor.PrefetchPatientNames(mine.Select(r => r.PatientId));

            ViewBag.SubmittedToday =
                mine.Count(r => r.Status == RequestStatus.Submitted);

            ViewBag.MyPatientCount =
                _doctor.AssignedPatients().Count();

            ViewBag.InLab =
                mine.Count(r =>
                    r.Status == RequestStatus.SamplesReceived ||
                    r.Status == RequestStatus.InProgress);

            // Same window and rules as Alerts(), counted from the requests already loaded.
            var alertFrom = DateTime.Now.AddDays(-5);
            var alertTo = DateTime.Now;
            ViewBag.AbnormalWindow = mine
                .Where(r => r.Status != RequestStatus.Cancelled)
                .SelectMany(r => r.Items.Where(i =>
                    i.IsAbnormal &&
                    i.HasResult &&
                    i.CompletedAt.HasValue &&
                    (i.VerifiedAt.HasValue ||
                     i.Flag == "Critical" ||
                     r.Status == RequestStatus.Completed ||
                     r.Status == RequestStatus.Released)))
                .Count(i => i.CompletedAt >= alertFrom && i.CompletedAt <= alertTo);

            // "Needs you" is the whole point of the dashboard: results the doctor
            // must review and release, urgent work first.
            ViewBag.NeedsYou = mine
                .Where(r => r.CanNotify)
                .OrderByDescending(r => r.HasAbnormal)
                .ThenBy(r =>
                    r.UrgencyLevel == Urgency.Stat ? 0 :
                    r.UrgencyLevel == Urgency.Urgent ? 1 : 2)
                .ThenByDescending(r => r.UpdatedAt)
                .ToList();

            var monthStart = new DateTime(today.Year, today.Month, 1);
            ViewBag.Trend = Enumerable.Range(0, 6).Select(i =>
            {
                var month = monthStart.AddMonths(i - 5);
                var rows = mine.Where(r => r.RequestDate.Year == month.Year && r.RequestDate.Month == month.Month).ToList();
                return new DashMonth
                {
                    Label = month.ToString("MMM"),
                    Submitted = rows.Count,
                    Flagged = rows.Count(r => r.HasAbnormal)
                };
            }).ToList();

            var calYear = year is >= 2000 and <= 2100 ? year.Value : today.Year;
            var calMonthNum = month is >= 1 and <= 12 ? month.Value : today.Month;
            ViewBag.CalendarMonth = new DateTime(calYear, calMonthNum, 1);

            ViewBag.Appointments = mine
                .Select(r => new
                {
                    Request = r,
                    When = r.AppointmentAt ?? (
                        string.Equals(r.ReleaseMode, "appointment", StringComparison.OrdinalIgnoreCase)
                            ? r.ReleasedAt
                            : null)
                })
                .Where(x => x.When.HasValue)
                .Select(x => new DashAppointment
                {
                    RequestId = x.Request.RequestId,
                    RequestNumber = x.Request.RequestNumber,
                    PatientName = _doctor.PatientNameOf(x.Request),
                    When = x.When!.Value,
                    BookedAt = x.Request.AppointmentRequestedAt ?? x.Request.ReleasedAt ?? x.When!.Value
                })
                .OrderBy(a => a.When)
                .ToList();

            var recent = mine
                .OrderByDescending(r => r.UpdatedAt)
                .Take(6)
                .ToList();

            return View(recent);
        }

        // ════════════════════════════════════════════════════
        //  PATIENTS
        // ════════════════════════════════════════════════════
        public IActionResult Patients(string? q = null)
        {
            ViewBag.Query = q;
            ViewBag.AccessApprovals = _doctor.PendingHistoryApprovals();
            return View(FilterPatients(q));
        }

        /// <summary>Table body only - re-rendered after a save, or as you type.</summary>
        public IActionResult PatientRows(string? q = null)
            => PartialView("_PatientRows", FilterPatients(q));

        private List<DocPatient> FilterPatients(string? q)
        {
            var all = _doctor.AssignedPatients()
                .OrderBy(p => p.Surname, StringComparer.OrdinalIgnoreCase)
                .ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                .AsEnumerable();

            if (!string.IsNullOrWhiteSpace(q))
            {
                var t = q.Trim().ToLowerInvariant();

                all = all.Where(p =>
                    p.FullName.ToLowerInvariant().Contains(t) ||
                    p.SaIdNumber.Contains(t) ||
                    p.Email.ToLowerInvariant().Contains(t) ||
                    p.Cellphone.Replace(" ", "").Contains(t.Replace(" ", "")));
            }

            return all.ToList();
        }

        /// <summary>Add-patient form only (doctors cannot edit an existing patient record).</summary>
        public IActionResult PatientForm(int? id)
        {
            if (id.HasValue && id.Value > 0)
            {
                return BadRequest("Doctors cannot edit an existing patient's personal details. Open a new registration instead.");
            }

            ViewBag.IsNew = true;
            return View(new DocPatient());
        }

        /// <summary>Read-only clinical summary + this patient's request history.</summary>
        public IActionResult PatientDetail(int id, string? from = null)
        {
            var patient = _doctor.PatientOf(id);
            if (patient.PatientId <= 0)
                return NotFound();

            if (!patient.CanOpenRecord)
            {
                TempData["FlashError"] =
                    $"{patient.FullName}'s shared results are locked. They must grant ResultConsent from the patient portal before you can view results they shared.";
                return RedirectToAction(nameof(Patients));
            }

            ViewBag.Requests =
                _doctor.RequestsForPatient(id).ToList();
            ViewBag.SharedResults = _doctor.SharedResults(id);
            ViewBag.RestrictedResults = _doctor.RestrictedResults(id);

            ViewData["Title"] = patient.FullName;
            ViewData["ActiveNav"] = "patients";
            ViewData["CrumbLeaf"] = patient.FullName;
            if (string.Equals(from, "request", StringComparison.OrdinalIgnoreCase))
            {
                var requestUrl = Url.Action(nameof(CreateRequest), new { patientId = id });
                ViewData["Crumb"] = "Test Requests";
                ViewData["CrumbHref"] = Url.Action(nameof(Requests));
                ViewData["CrumbMid"] = "New request";
                ViewData["CrumbMidHref"] = requestUrl;
                ViewData["ReturnToRequest"] = requestUrl;
            }
            else
            {
                ViewData["Crumb"] = "Patients";
                ViewData["CrumbHref"] = Url.Action(nameof(Patients));
            }

            if (IsAjax)
                return PartialView("_PatientDetail", patient);

            return View(patient);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult SavePatient(
            int patientId,
            string? name,
            string? surname,
            string? saIdNumber,
            DateTime? dateOfBirth,
            string? cellphone,
            string? email,
            string[]? conditions,
            string[]? allergies,
            string[]? medications)
        {
            // Doctors may register a new patient; they cannot change identity or clinical
            // background on an existing record (patients update that from their portal).
            if (patientId > 0)
            {
                return Envelope(
                    false,
                    "Doctors cannot change a patient's personal details after registration. The patient can update their own profile from the portal.");
            }

            var errors = new Dictionary<string, string>();

            name = name?.Trim();
            surname = surname?.Trim();
            saIdNumber = saIdNumber?.Trim();
            cellphone = (cellphone ?? "").Trim().Replace(" ", "");
            email = email?.Trim();

            if (string.IsNullOrWhiteSpace(name))
                errors["name"] = "First name is required.";
            else if (!IsLettersName(name))
                errors["name"] = "First name may contain letters only. Spaces, hyphens and apostrophes are allowed.";

            if (string.IsNullOrWhiteSpace(surname))
                errors["surname"] = "Surname is required.";
            else if (!IsLettersName(surname))
                errors["surname"] = "Surname may contain letters only. Spaces, hyphens and apostrophes are allowed.";

            if (dateOfBirth == null || dateOfBirth.Value.Year < 1900)
                errors["dateOfBirth"] = "Date of birth is required.";
            else if (dateOfBirth > DateTime.Today)
                errors["dateOfBirth"] = "Date of birth cannot be in the future.";

            if (string.IsNullOrWhiteSpace(saIdNumber))
            {
                errors["saIdNumber"] = "SA ID number is required.";
            }
            else if (saIdNumber.Length != 13 || !saIdNumber.All(char.IsDigit))
            {
                errors["saIdNumber"] = "An SA ID number must be exactly 13 digits.";
            }
            else if (!IsValidSaIdChecksum(saIdNumber))
            {
                errors["saIdNumber"] = "That SA ID number fails the official checksum check.";
            }
            else if (_doctor.PatientSaIdInUse(saIdNumber!, null))
            {
                errors["saIdNumber"] =
                    "Another patient is already registered with this ID number.";
            }
            else if (dateOfBirth.HasValue &&
                     !DobMatchesSaId(saIdNumber, dateOfBirth.Value))
            {
                errors["dateOfBirth"] =
                    "Date of birth must match the first six digits of the SA ID number.";
            }

            if (string.IsNullOrEmpty(cellphone))
            {
                errors["cellphone"] = "A cellphone number is required.";
            }
            else if (!IsValidSaCellphone(cellphone))
            {
                errors["cellphone"] =
                    "Enter a 10-digit SA number starting with 07, 08 or 04.";
            }

            if (string.IsNullOrEmpty(email))
            {
                errors["email"] =
                    "A valid e-mail address is required - it becomes the patient's username.";
            }
            else if (!IsValidEmail(email))
            {
                errors["email"] = "Enter a valid e-mail address.";
            }
            else if (_doctor.PatientEmailInUse(email!, null))
            {
                errors["email"] = "That e-mail address is already in use.";
            }

            var conditionList = ParseCatalogueSelection(
                conditions,
                _doctor.ConditionNames,
                null,
                "conditions",
                "Select at least one known medical condition, or None.",
                errors);

            var allergyList = ParseCatalogueSelection(
                allergies,
                _doctor.AllergyNames,
                null,
                "allergies",
                "Select at least one allergy, or None.",
                errors);

            var medicationList = ParseCatalogueSelection(
                medications,
                _doctor.MedicationNames,
                null,
                "medications",
                "Select at least one current medication, or None.",
                errors);

            if (errors.Any())
            {
                return Json(new
                {
                    ok = false,
                    message = "Please correct the highlighted fields.",
                    tone = "error",
                    errors
                });
            }

            var patient = new DocPatient
            {
                PatientId = 0,
                Name = name!,
                Surname = surname!,
                SaIdNumber = saIdNumber!,
                DateOfBirth = dateOfBirth!.Value,
                Cellphone = cellphone,
                Email = email!,
                Conditions = conditionList!,
                Allergies = allergyList!,
                Medications = medicationList!,
                AssignedDoctorId = _doctor.CurrentDoctorId,
                TempPassword = GenerateTempPassword(),
                MustChangePassword = true,
                ConsentStatus = AccessStatus.Active
            };

            patient = _doctor.SavePatient(patient);

            var notice =
                $"{patient.FullName} was added. Temporary password {patient.TempPassword} was e-mailed to {patient.Email} (their username). They must change it at first sign-in.";
            TempData["Flash"] = notice;
            return Envelope(true, "", new { redirect = Url.Action(nameof(Patients)) });
        }

        private static List<string>? ParseCatalogueSelection(
            string[]? raw,
            IReadOnlyList<string> catalogue,
            IEnumerable<string>? alreadyOnRecord,
            string fieldKey,
            string emptyMessage,
            Dictionary<string, string> errors)
        {
            if (raw == null || raw.Length == 0 ||
                raw.All(string.IsNullOrWhiteSpace))
            {
                errors[fieldKey] = emptyMessage;
                return null;
            }

            var picked = raw
                .Select(s => (s ?? "").Trim())
                .Where(s => s.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (picked.Any(s => s.Equals("None", StringComparison.OrdinalIgnoreCase)))
                return new List<string>();

            foreach (var value in picked)
            {
                if (!AdminCatalogues.IsAllowed(value, catalogue, alreadyOnRecord))
                {
                    errors[fieldKey] =
                        $"'{value}' is not in the laboratory catalogue. Choose from the list, or None.";
                    return null;
                }
            }

            return picked;
        }

        private static List<string> SplitList(string? raw) =>
            string.IsNullOrWhiteSpace(raw)
                ? new List<string>()
                : raw.Split(
                        new[] { ',', '\n', ';' },
                        StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => s.Trim())
                    .Where(s => s.Length > 0 &&
                                !s.Equals("None", StringComparison.OrdinalIgnoreCase))
                    .ToList();

        /// <summary>Official SA ID Luhn-style checksum on the 13th digit.</summary>
        private static bool IsValidSaIdChecksum(string id)
        {
            if (id.Length != 13 || !id.All(char.IsDigit))
                return false;

            var sum = 0;
            for (var i = 0; i < 12; i++)
            {
                var digit = id[i] - '0';
                if (i % 2 == 0)
                {
                    sum += digit;
                }
                else
                {
                    var doubled = digit * 2;
                    sum += (doubled / 10) + (doubled % 10);
                }
            }

            var check = (10 - (sum % 10)) % 10;
            return check == (id[12] - '0');
        }

        /// <summary>SA ID YYMMDD prefix must agree with the stated date of birth.</summary>
        private static bool DobMatchesSaId(string saId, DateTime dob)
        {
            if (saId.Length < 6 || !saId.Take(6).All(char.IsDigit))
                return false;

            var yy = int.Parse(saId[..2]);
            var mm = int.Parse(saId.Substring(2, 2));
            var dd = int.Parse(saId.Substring(4, 2));
            if (mm < 1 || mm > 12 || dd < 1 || dd > 31)
                return false;

            var century = dob.Year >= 2000 ? 2000 : 1900;
            try
            {
                var fromId = new DateTime(century + yy, mm, dd);
                if (fromId.Date == dob.Date) return true;
                // Century ambiguity for YY - also accept the other century if the day/month match.
                var alt = new DateTime((century == 2000 ? 1900 : 2000) + yy, mm, dd);
                return alt.Date == dob.Date;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>Request belonging to the signed-in doctor, or null.</summary>
        private DocRequest? OwnedRequest(int id) =>
            _doctor.RequestOfForDoctor(id);

        private static string GenerateTempPassword() =>
            "Tmp-" + Guid.NewGuid().ToString("N")[..8];

        private object PatientGridRefresh() => new
        {
            refresh = new[]
            {
                new
                {
                    url = Url.Action(nameof(PatientRows)),
                    target = "#patientRows"
                }
            }
        };

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult RequestConsent(int patientId, bool fromDetail = false)
        {
            var patient = _doctor.PatientOf(patientId);
            if (patient.PatientId <= 0)
                return Envelope(false, "That patient no longer exists.");

            var message = _doctor.RequestConsent(patientId)
                          ?? $"Ask {patient.FullName} to share results from the patient portal.";
            return Envelope(true, message, fromDetail ? new { reload = true } : PatientGridRefresh());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult RetractConsent(int patientId, bool fromDetail = false)
        {
            var patient = _doctor.PatientOf(patientId);
            if (patient.PatientId <= 0)
                return Envelope(false, "That patient no longer exists.");

            var message = _doctor.RetractConsentRequest(patientId)
                          ?? "Result sharing is managed by the patient from their portal.";
            return Envelope(true, message, fromDetail ? new { reload = true } : PatientGridRefresh());
        }

        private static bool IsLettersName(string value) =>
            FieldRules.IsPersonName(value);

        /// <summary>10-digit SA cellphone: must start with 07, 08 or 04.</summary>
        private static bool IsValidSaCellphone(string phone) =>
            phone.Length == 10 &&
            phone.All(char.IsDigit) &&
            (phone.StartsWith("07", StringComparison.Ordinal) ||
             phone.StartsWith("08", StringComparison.Ordinal) ||
             phone.StartsWith("04", StringComparison.Ordinal));

        private static bool IsValidEmail(string mail)
        {
            if (mail.Length > 254)
                return false;

            if (!MailAddress.TryCreate(mail, out var parsed) ||
                !string.Equals(parsed.Address, mail, StringComparison.Ordinal))
                return false;

            var at = mail.LastIndexOf('@');
            if (at < 1 || at == mail.Length - 1)
                return false;

            var domain = mail[(at + 1)..];
            return domain.Contains('.') &&
                   !domain.StartsWith('.') &&
                   !domain.EndsWith('.');
        }

        // ════════════════════════════════════════════════════
        //  TEST REQUESTS - create
        // ════════════════════════════════════════════════════

        /// <summary>Full-page fallback for the request builder.</summary>
        [HttpGet]
        public IActionResult CreateRequest(int? patientId)
        {
            if (patientId is int id &&
                _doctor.AssignedPatients().Any(p => p.PatientId == id && p.CanOpenRecord))
            {
                ViewBag.PresetPatientId = id;
            }

            return View();
        }

        [HttpGet]
        public IActionResult NewRequest(int? patientId) => RedirectToAction(nameof(CreateRequest), new { patientId });

        /// <summary>
        /// The request builder partial. Kept so existing modal URLs still resolve.
        /// New requests go through CreateRequest as a full page.
        /// </summary>
        public IActionResult RequestForm(int? patientId)
        {
            if (patientId is int id &&
                _doctor.AssignedPatients().Any(p => p.PatientId == id && p.CanOpenRecord))
            {
                ViewBag.PresetPatientId = id;
            }

            return PartialView("_RequestForm");
        }

        /// <summary>
        /// Live sample checklist. As tests are ticked the builder asks the server
        /// which tubes must actually be drawn, so the doctor never guesses.
        /// </summary>
        public IActionResult SampleChecklist(string? testTypeIds)
        {
            var ids = ParseIds(testTypeIds);
            return PartialView(
                "_SampleChecklist",
                _doctor.AllocateSpecimens(ids));
        }

        /// <summary>Lookup any patient by SA ID (practice panel + hospital registry).</summary>
        [HttpGet]
        public IActionResult FindPatientBySaId(string? saId)
        {
            saId = new string((saId ?? "").Where(char.IsDigit).ToArray());

            if (saId.Length == 0)
            {
                return Json(new
                {
                    ok = false,
                    message = "Enter a 13-digit SA ID number."
                });
            }

            if (saId.Length > 13)
                saId = saId[..13];

            // Live typeahead while the doctor is still typing.
            if (saId.Length < 13)
            {
                if (saId.Length < 3)
                {
                    return Json(new
                    {
                        ok = false,
                        partial = true,
                        matches = Array.Empty<object>(),
                        message = "Keep typing the SA ID…"
                    });
                }

                var matches = _doctor.SearchPatients(saId, 8)
                    .Where(p => p.SaIdNumber.StartsWith(saId, StringComparison.Ordinal))
                    .Select(PatientLookup)
                    .ToList();

                return Json(new
                {
                    ok = matches.Count > 0,
                    partial = true,
                    matches,
                    message = matches.Count == 0
                        ? "No patients match those digits yet."
                        : null
                });
            }

            var patient = _doctor.FindPatientBySaId(saId);

            if (patient == null)
            {
                return Json(new
                {
                    ok = false,
                    notFound = true,
                    message = "No patient with that ID was found. Register them under My Patients first."
                });
            }

            return Json(new
            {
                ok = true,
                patient = PatientLookup(patient)
            });
        }

        /// <summary>
        /// Identity is always returned so a request can be filed. Clinical history
        /// is omitted until this doctor is assigned or access has been approved.
        /// </summary>
        private object PatientLookup(DocPatient patient)
        {
            var locked = !patient.CanOpenRecord;
            return new
            {
                id = patient.PatientId,
                name = patient.FullName,
                surname = patient.Surname,
                givenName = patient.Name,
                saId = patient.SaIdNumber,
                age = patient.Age,
                email = locked ? "" : patient.Email,
                historyLocked = locked,
                accessPending = patient.ConsentStatus == AccessStatus.Awaiting,
                primaryDoctor = locked ? _doctor.PrimaryDoctorName(patient.PatientId) : null,
                allergies = locked ? new List<string>() : patient.Allergies,
                conditions = locked ? new List<string>() : patient.Conditions,
                medications = locked ? new List<string>() : patient.Medications,
                blockedTests = locked
                    ? new List<int>()
                    : _doctor.RecentTestTypeIds(patient.PatientId).ToList(),
                suggestions = locked
                    ? new List<string>()
                    : _doctor.SuggestTests(patient)
            };
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult RequestHistoryAccess(int patientId)
        {
            var message = _doctor.RequestHistoryAccess(patientId);
            var ok = !message.Contains("not found", StringComparison.OrdinalIgnoreCase);
            return Envelope(ok, message);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult DecideHistoryAccess(int requestId, string? decision)
        {
            var grant = string.Equals(decision, "grant", StringComparison.OrdinalIgnoreCase);
            var message = _doctor.DecideHistoryAccess(requestId, grant);
            var ok = message.StartsWith("Access approved", StringComparison.Ordinal)
                     || message.StartsWith("Access request declined", StringComparison.Ordinal);
            return Envelope(ok, message, ok ? new { reload = true } : null);
        }

        public IActionResult PreviousTests(int patientId)
        {
            var patient = _doctor.PatientOf(patientId);
            if (patient.PatientId <= 0)
                return NotFound();

            if (!patient.CanOpenRecord)
            {
                return Content(
                    "<div class=\"dc-empty dc-empty--sm\"><p style=\"margin-bottom:0\">Medical history is hidden until the patient or their primary doctor approves access.</p></div>",
                    "text/html");
            }

            ViewBag.PatientName = patient.FullName;
            return PartialView(
                "_PreviousTests",
                _doctor.RequestsForPatient(patientId).ToList());
        }

        private static List<int> ParseIds(string? csv) =>
            string.IsNullOrWhiteSpace(csv)
                ? new List<int>()
                : csv.Split(
                        ',',
                        StringSplitOptions.RemoveEmptyEntries)
                    .Select(s =>
                        int.TryParse(s.Trim(), out var n) ? n : 0)
                    .Where(n => n > 0)
                    .Distinct()
                    .ToList();

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult SubmitRequest(
            int patientId,
            string? urgency,
            string? clinicalNotes,
            string? testTypeIds,
            string? barcodes)
        {
            var errors = new Dictionary<string, string>();

            var tests = ParseIds(testTypeIds);
            var allocations = tests.Any()
                ? _doctor.AllocateSpecimens(tests)
                : new List<SpecimenAllocation>();

            var postedKeys = Request.Form["specimenKey"];
            var postedCodes = Request.Form["specimenBarcode"];
            var byKey = new Dictionary<string, string>(StringComparer.Ordinal);
            var pairCount = Math.Min(postedKeys.Count, postedCodes.Count);
            for (var i = 0; i < pairCount; i++)
            {
                var key = postedKeys[i]?.Trim() ?? "";
                var code = (postedCodes[i] ?? "").Trim().ToUpperInvariant();
                if (key.Length > 0 && code.Length > 0)
                    byKey[key] = code;
            }

            if (byKey.Count == 0)
            {
                var fallback = SplitList(barcodes).Select(b => b.ToUpperInvariant()).ToList();
                for (var i = 0; i < allocations.Count && i < fallback.Count; i++)
                    byKey[allocations[i].Key] = fallback[i];
            }

            var codes = allocations
                .Select(a => byKey.TryGetValue(a.Key, out var code) ? code : "")
                .Where(c => c.Length > 0)
                .ToList();

            var patient = _doctor.PatientOf(patientId);
            if (patient.PatientId <= 0)
                patient = null;

            if (patientId <= 0 || patient == null)
            {
                errors["patientId"] =
                    "Choose a registered patient (search by SA ID or pick from My Patients).";
            }
            // Ordering is allowed; ResultConsent gates shared portal results, not new orders.

            if (!string.IsNullOrWhiteSpace(clinicalNotes) && clinicalNotes.Trim().Length > FieldRules.NotesMax)
                errors["clinicalNotes"] = "Clinical notes cannot be longer than 500 characters.";

            if (string.IsNullOrWhiteSpace(urgency))
                urgency = Urgency.Routine;
            else if (!_doctor.IsKnownUrgency(urgency))
                errors["urgency"] = "Choose Routine, Urgent, or STAT.";

            if (!tests.Any())
                errors["testTypeIds"] =
                    "A request must contain at least one test type.";
            else
            {
                var unknown = tests.Where(id => !_doctor.IsKnownTestType(id)).ToList();
                if (unknown.Any())
                {
                    errors["testTypeIds"] =
                        "One or more selected tests are not in the laboratory catalogue.";
                }
            }

            if (!codes.Any())
                errors["barcodes"] =
                    "A request must contain at least one sample barcode.";
            else if (allocations.Count > 0 && codes.Count < allocations.Count)
                errors["barcodes"] =
                    $"Record a barcode for each specimen ({allocations.Count} needed, {codes.Count} entered).";
            else if (codes.Distinct(StringComparer.OrdinalIgnoreCase).Count() != codes.Count)
                errors["barcodes"] =
                    "Each sample barcode on a request must be unique.";
            else if (codes.Any(c => !FieldRules.IsBarcode(c)))
                errors["barcodes"] =
                    "A barcode must be 4 to 40 letters, digits or hyphens, for example NMB000241.";
            else
            {
                var clash = codes.FirstOrDefault(c => _doctor.BarcodeInUse(c));
                if (clash != null)
                    errors["barcodes"] =
                        $"Barcode {clash} is already linked to another request.";
            }

            if (errors.Any())
            {
                return Json(new
                {
                    ok = false,
                    message =
                        "The request is not ready to submit yet.",
                    tone = "error",
                    errors
                });
            }

            var request = new DocRequest
            {
                RequestId = 0,
                RequestNumber = _doctor.NextRequestNumber(),
                PatientId = patientId,
                DoctorId = _doctor.CurrentDoctorId,
                RequestDate = DateTime.Now,
                UpdatedAt = DateTime.Now,
                Status = RequestStatus.Submitted,
                UrgencyLevel = urgency!,
                ClinicalNotes =
                    string.IsNullOrWhiteSpace(clinicalNotes)
                        ? null
                        : clinicalNotes.Trim(),
                Items = tests
                    .Select(id =>
                    {
                        var index = allocations.FindIndex(a => a.TestTypeIds.Contains(id));
                        return new DocRequestItem
                        {
                            TestTypeId = id,
                            SampleId = index >= 0 ? index + 1 : null,
                            Status = ItemStatus.Submitted
                        };
                    })
                    .ToList(),
                Samples = allocations
                    .Select((row, i) => new DocSample
                    {
                        SampleId = i + 1,
                        Barcode = byKey.TryGetValue(row.Key, out var code) ? code : "",
                        SampleType = string.IsNullOrWhiteSpace(row.SampleType) ? "EDTA whole blood" : row.SampleType,
                        TubeColour = row.TubeColour,
                        StorageZone = row.StorageZone
                    })
                    .ToList()
            };

            _doctor.Log(
                request,
                "Request submitted",
                _doctor.DoctorName,
                $"{tests.Count} test(s), {codes.Count} sample(s), {Urgency.Label(request.UrgencyLevel)} priority.");

            request = _doctor.RegisterRequest(request);

            _logger.LogInformation(
                "Doctor {Doctor} submitted {Request} for patient {Patient}",
                _doctor.DoctorName,
                request.RequestNumber,
                patient!.FullName);

            var submitted =
                $"{request.RequestNumber} submitted. {patient.FullName} has been e-mailed a confirmation.";
            TempData["Flash"] = submitted;

            return Envelope(
                true,
                submitted,
                new
                {
                    redirect = Url.Action(nameof(Requests))
                });
        }

        // ════════════════════════════════════════════════════
        //  TEST REQUESTS - track
        // ════════════════════════════════════════════════════

        /// <summary>The single workspace for everything request-shaped.</summary>
        public IActionResult Requests(
            string? status = "all",
            string? q = null,
            string? when = null)
        {
            ViewBag.Status = status ?? "all";
            ViewBag.Query = q;
            ViewBag.When = when;
            ViewBag.Counts = StatusCounts(when);

            return View(Filter(status, q, when));
        }

        // Old bookmark kept alive so nobody lands on a 404.
        public IActionResult TrackRequests(
            string? status = "all") =>
            RedirectToAction(
                nameof(Requests),
                new { status });

        public IActionResult RequestRows(
            string? status = "all",
            string? q = null,
            string? when = null)
        {
            ViewBag.Status = status ?? "all";

            return PartialView(
                "_RequestRows",
                Filter(status, q, when));
        }

        private Dictionary<string, int> StatusCounts(string? when = null)
        {
            var mine = ScopedRequests(when);

            // Completed / released live under Results - keep Track Requests to in-flight work.
            bool InFlight(DocRequest r) =>
                r.Status != RequestStatus.Completed &&
                r.Status != RequestStatus.Released;

            return new Dictionary<string, int>
            {
                ["all"] = mine.Count(InFlight),

                ["submitted"] =
                    mine.Count(r =>
                        r.Status == RequestStatus.Submitted),

                ["inlab"] =
                    mine.Count(r =>
                        r.Status == RequestStatus.SamplesReceived ||
                        r.Status == RequestStatus.InProgress),

                ["received"] =
                    mine.Count(r =>
                        r.Status == RequestStatus.SamplesReceived),

                ["inprogress"] =
                    mine.Count(r =>
                        r.Status == RequestStatus.InProgress),

                ["cancelled"] =
                    mine.Count(r =>
                        r.Status == RequestStatus.Cancelled),
            };
        }

        private List<DocRequest> ScopedRequests(string? when)
        {
            var mine = _doctor.ForDoctor().ToList();
            if (string.Equals(when, "today", StringComparison.OrdinalIgnoreCase))
                mine = mine.Where(r => r.RequestDate.Date == DateTime.Today).ToList();
            return mine;
        }

        private List<DocRequest> Filter(
            string? status,
            string? q,
            string? when = null)
        {
            var all = ScopedRequests(when).AsEnumerable();

            all = (status ?? "all").ToLowerInvariant() switch
            {
                "submitted" =>
                    all.Where(r =>
                        r.Status == RequestStatus.Submitted),

                "received" =>
                    all.Where(r =>
                        r.Status == RequestStatus.SamplesReceived),

                "inprogress" =>
                    all.Where(r =>
                        r.Status == RequestStatus.InProgress),

                // Kept so old bookmarks for "In the lab" still resolve.
                "inlab" =>
                    all.Where(r =>
                        r.Status == RequestStatus.SamplesReceived ||
                        r.Status == RequestStatus.InProgress),

                "cancelled" =>
                    all.Where(r =>
                        r.Status == RequestStatus.Cancelled),

                "abnormal" =>
                    all.Where(r => r.HasAbnormal),

                // Ready-to-release / released are reviewed on Results, not here.
                _ => all.Where(r =>
                    r.Status != RequestStatus.Completed &&
                    r.Status != RequestStatus.Released)
            };

            if (!string.IsNullOrWhiteSpace(q))
            {
                var t = q.Trim().ToLowerInvariant();

                all = all.Where(r =>
                    r.RequestNumber
                        .ToLowerInvariant()
                        .Contains(t) ||

                    _doctor
                        .PatientNameOf(r)
                        .ToLowerInvariant()
                        .Contains(t) ||

                    r.Samples.Any(s =>
                        s.Barcode
                            .ToLowerInvariant()
                            .Contains(t)));
            }

            return all
                .OrderByDescending(r => r.RequestDate)
                .ThenByDescending(r => r.RequestId)
                .ToList();
        }

        /// <summary>
        /// Everything about one request - timeline, tests, results, actions.
        /// </summary>
        public IActionResult RequestDetail(int id)
        {
            var request = OwnedRequest(id);

            if (request == null)
                return NotFound();

            return PartialView(
                "_RequestDetail",
                request);
        }

        // ── Cancel ──────────────────────────────────────────
        public IActionResult CancelForm(int id)
        {
            var request = OwnedRequest(id);

            if (request == null)
                return NotFound();

            if (!RequestStatus.CanCancel(request.Status))
            {
                ViewBag.BlockedMessage =
                    $"{request.RequestNumber} is {RequestStatus.Label(request.Status).ToLowerInvariant()} and can no longer be cancelled. Cancellation is only allowed while the request is Submitted or Samples Received.";
            }

            return PartialView(
                "_CancelForm",
                request);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult CancelRequest(
            int requestId,
            string? cancellationReason)
        {
            var request = OwnedRequest(requestId);

            if (request == null)
                return Envelope(
                    false,
                    "That request no longer exists.");

            if (!RequestStatus.CanCancel(request.Status))
            {
                return Envelope(
                    false,
                    $"{request.RequestNumber} is already {RequestStatus.Label(request.Status).ToLowerInvariant()} and can no longer be cancelled.");
            }

            if (string.IsNullOrWhiteSpace(cancellationReason) ||
                cancellationReason.Trim().Length < 5)
            {
                return Json(new
                {
                    ok = false,
                    message =
                        "A reason is required before a request can be cancelled.",
                    tone = "error",

                    errors =
                        new Dictionary<string, string>
                        {
                            ["cancellationReason"] =
                                "Please give a short reason (at least 5 characters)."
                        }
                });
            }

            request = _doctor.CancelRequest(new CancelRequestDto
            {
                RequestId = requestId,
                CancellationReason = cancellationReason.Trim()
            });

            if (request == null)
                return Envelope(false, "That request no longer exists.");

            return Envelope(
                true,
                $"{request.RequestNumber} was cancelled. The laboratory has been notified.",
                new { closeAll = true, reload = true });
        }

        // ── Release ─────────────────────────────────────────
        public IActionResult ReleaseForm(int id)
        {
            var request = OwnedRequest(id);

            if (request == null)
                return NotFound();

            if (request.IsReadOnly)
            {
                ViewBag.BlockedMessage = ReadOnlyMessage(request);
            }
            else if (!request.CanNotify)
            {
                ViewBag.BlockedMessage = request.Status == RequestStatus.Released
                    ? $"{request.RequestNumber} was already sent to the patient on {request.ReleasedAt:dd MMM yyyy, HH:mm}."
                    : $"{request.RequestNumber} has no verified results to send yet. Each test can be e-mailed once the laboratory has verified it.";
            }

            return PartialView(
                "_ReleaseForm",
                request);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult ReleaseResults(
            int requestId,
            string? releaseMode,
            string? note,
            string? appointmentAt,
            List<int>? requestItemIds,
            bool consultationConfirmed = false)
        {
            var request = OwnedRequest(requestId);

            if (request == null)
                return Envelope(
                    false,
                    "That request no longer exists.");

            if (request.IsReadOnly)
                return Envelope(false, ReadOnlyMessage(request));

            if (!request.CanNotify)
            {
                return Envelope(
                    false,
                    $"{request.RequestNumber} has no verified results left to send.");
            }

            var picked = (requestItemIds ?? new List<int>())
                .Where(id => request.Items.Any(i => i.RequestItemId == id && i.CanSend))
                .Distinct()
                .ToList();
            if (picked.Count == 0)
            {
                return Envelope(
                    false,
                    "Choose at least one test that has a result.");
            }

            var releaseNote =
                string.IsNullOrWhiteSpace(note)
                    ? null
                    : note.Trim();

            if (string.IsNullOrWhiteSpace(releaseNote) ||
                releaseNote.Length < 5)
            {
                return Json(new
                {
                    ok = false,
                    message = "Add a short note for the patient e-mail before notifying.",
                    tone = "error",
                    errors = new Dictionary<string, string>
                    {
                        ["note"] = "A note to the patient is required (at least 5 characters)."
                    }
                });
            }

            var chosenItems = request.Items.Where(i => picked.Contains(i.RequestItemId)).ToList();
            var hasAbnormal = chosenItems.Any(i => i.IsAbnormal);
            var booksAppointment = string.Equals(releaseMode, "appointment", StringComparison.OrdinalIgnoreCase);
            if (!booksAppointment && hasAbnormal && !consultationConfirmed)
            {
                return Envelope(
                    false,
                    "Confirm that you discussed these out-of-range results directly with the patient before sending the e-mail.");
            }
            DateTime? bookedFor = null;
            if (booksAppointment)
            {
                if (!DateTime.TryParse(appointmentAt, CultureInfo.CurrentCulture, DateTimeStyles.None, out var when)
                    && !DateTime.TryParse(appointmentAt, CultureInfo.InvariantCulture, DateTimeStyles.None, out when))
                {
                    return Json(new
                    {
                        ok = false,
                        message = "Choose a date and time for the appointment.",
                        tone = "error",
                        errors = new Dictionary<string, string>
                        {
                            ["appointmentAt"] = "Choose a date and time for the appointment."
                        }
                    });
                }

                bookedFor = when;
            }

            request = _doctor.ReleaseResults(new ReleaseResultsDto
            {
                RequestId = requestId,
                ReleaseMode = booksAppointment ? "appointment" : "results",
                Note = releaseNote,
                AppointmentAt = bookedFor,
                ConsultationConfirmed = consultationConfirmed,
                RequestItemIds = picked
            });

            if (request == null)
                return Envelope(false, "That request no longer exists.");

            var patient =
                _doctor.PatientOf(request.PatientId);
            var sent = request.Items
                .Where(i => picked.Contains(i.RequestItemId) && i.ReleasedToPatient)
                .Select(i => _doctor.TestTypeOf(i.TestTypeId)?.TestName ?? "Test")
                .ToList();

            if (booksAppointment)
            {
                if (request.AppointmentAt == null)
                    return Envelope(false, "The appointment could not be saved.");
            }
            else if (sent.Count == 0)
            {
                return Envelope(false, "Choose at least one test that has a result.");
            }

            var message = booksAppointment
                ? $"{patient.FullName} is booked for {request.AppointmentAt:ddd d MMM yyyy, HH:mm}. The result numbers were not sent."
                : $"E-mailed {string.Join(", ", sent)} on {request.RequestNumber} to {patient.Email}.";

            return Envelope(
                true,
                message,
                new { closeAll = true, reload = true });
        }

        // ════════════════════════════════════════════════════
        //  RESULTS
        // ════════════════════════════════════════════════════
        public IActionResult Results(int? id)
        {
            var reviewable = _doctor
                .ForDoctor()
                .Where(r =>
                    r.CanNotify ||
                    r.Status == RequestStatus.Completed ||
                    r.Status == RequestStatus.Released)
                .OrderByDescending(r => r.UpdatedAt)
                .ToList();

            ViewBag.Reviewable = reviewable;

            DocRequest? selected = null;
            if (id.HasValue && id.Value > 0)
            {
                selected = reviewable.FirstOrDefault(r => r.RequestId == id.Value);
            }
            selected ??= reviewable.FirstOrDefault();

            ViewBag.SelectedId =
                selected?.RequestId ?? 0;

            return View(selected);
        }

        /// <summary>
        /// The result table on its own, so choosing a request never
        /// reloads the page.
        /// </summary>
        public IActionResult ResultsPanel(int id)
        {
            var request = OwnedRequest(id);

            if (request == null ||
                (request.Status != RequestStatus.Completed &&
                 request.Status != RequestStatus.Released &&
                 !request.CanNotify &&
                 !request.IsInterim))
            {
                return PartialView(
                    "_ResultsPanel",
                    null);
            }

            return PartialView(
                "_ResultsPanel",
                request);
        }

        /// <summary>
        /// Print-friendly report - the browser's own print dialog
        /// saves it as a PDF.
        /// </summary>
        public IActionResult ResultReport(int id)
        {
            var request = OwnedRequest(id);

            if (request == null)
                return NotFound();

            if (string.Equals(Request.Headers.XRequestedWith, "XMLHttpRequest", StringComparison.OrdinalIgnoreCase))
            {
                ViewData["Embed"] = true;
                return PartialView("ResultReport", request);
            }

            return View(
                "ResultReport",
                request);
        }

        public IActionResult ResultPdf(int id)
        {
            var request = OwnedRequest(id);

            if (request == null || request.ResultedCount == 0)
                return NotFound();

            var bytes = DoctorResultPdf.Build(
                request, _doctor.PatientOf(request.PatientId), _doctor.DoctorName, _doctor.TestTypeOf);
            var name = DoctorResultPdf.FileName(request);
            // Inline so the doctor portal can show the file. The Download button
            // still saves it under this name.
            Response.Headers.ContentDisposition =
                "inline; filename=\"" + name + "\"; filename*=UTF-8''" + Uri.EscapeDataString(name);
            return File(bytes, "application/pdf");
        }

        public IActionResult EmailForm(int id)
        {
            var request = OwnedRequest(id);

            if (request == null)
                return NotFound();

            if (request.IsReadOnly)
            {
                ViewBag.BlockedMessage = ReadOnlyMessage(request);
            }
            else if (!request.IsInterim)
            {
                ViewBag.BlockedMessage = request.Items.All(i => i.HasResult)
                    ? $"{request.RequestNumber} is fully verified. Use Notify to send the report to the patient."
                    : $"{request.RequestNumber} has no verified results to e-mail yet.";
            }

            return PartialView("_EmailForm", request);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult EmailResults(int requestId, string? note)
        {
            var request = OwnedRequest(requestId);

            if (request == null)
                return Envelope(false, "That request no longer exists.");

            if (request.IsReadOnly)
                return Envelope(false, ReadOnlyMessage(request));

            if (!request.IsInterim)
            {
                return Envelope(
                    false,
                    request.Items.All(i => i.HasResult)
                        ? "All tests are verified. Use Notify to send the report to the patient."
                        : "There are no verified results to e-mail yet.");
            }

            var message =
                string.IsNullOrWhiteSpace(note)
                    ? null
                    : note.Trim();

            if (string.IsNullOrWhiteSpace(message) || message.Length < 5)
            {
                return Json(new
                {
                    ok = false,
                    message = "Add a short message to the patient before sending.",
                    tone = "error",
                    errors = new Dictionary<string, string>
                    {
                        ["note"] = "A message is required (at least 5 characters)."
                    }
                });
            }

            var patient = _doctor.PatientOf(request.PatientId);

            try
            {
                var subject = $"Interim lab results - {request.RequestNumber}";
                var body =
                    $"<p>Hello {patient.FullName},</p>" +
                    $"<p>{_doctor.DoctorName} shared an interim update for request <strong>{request.RequestNumber}</strong>.</p>" +
                    $"<p>{System.Net.WebUtility.HtmlEncode(message)}</p>" +
                    "<p>The verified results so far are attached as a PDF. Please contact your doctor if you have questions.</p>";
                var pdf = DoctorResultPdf.Build(request, patient, _doctor.DoctorName, _doctor.TestTypeOf, message);

                _email.SendAsync(patient.Email, subject, body, DoctorResultPdf.FileName(request), pdf).GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to e-mail interim results for {Request}", request.RequestNumber);
                return Envelope(false, "The e-mail could not be sent. Check SMTP settings and try again.");
            }

            _doctor.Log(
                request,
                "Result PDF e-mailed",
                _doctor.DoctorName,
                message);

            return Envelope(
                true,
                $"The result update for {request.RequestNumber} was e-mailed to {patient.Email}.",
                new { close = true });
        }

        // ════════════════════════════════════════════════════
        //  NOTIFICATIONS
        // ════════════════════════════════════════════════════
        [HttpGet]
        public IActionResult NotificationCounts()
        {
            var snap = _doctor.GetNotificationSnapshot();
            return Json(new { unread = snap.UnreadCount, abnormalUnread = snap.AbnormalUnreadCount });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult AcknowledgeAlerts(List<string>? keys)
        {
            _doctor.AcknowledgeAlerts(keys);
            var snap = _doctor.GetNotificationSnapshot();
            return Json(new { ok = true, unread = snap.UnreadCount, abnormalUnread = snap.AbnormalUnreadCount });
        }

        // ════════════════════════════════════════════════════
        //  ALERTS
        // ════════════════════════════════════════════════════
        public IActionResult Alerts(
            int days = 5,
            DateTime? from = null,
            DateTime? to = null,
            string? q = null)
        {
            var (start, end) =
                Window(days, from, to);

            ViewBag.Days = days;
            ViewBag.From = start;
            ViewBag.To = end;
            ViewBag.Query = q ?? "";

            return View(
                FilterAlerts(_doctor.Alerts(start, end), q));
        }

        public IActionResult AlertCards(
            int days = 5,
            DateTime? from = null,
            DateTime? to = null,
            string? severity = null,
            string? q = null)
        {
            var (start, end) =
                Window(days, from, to);

            var alerts =
                FilterAlerts(_doctor.Alerts(start, end), q);

            if (severity == "critical")
                alerts =
                    alerts
                        .Where(a => a.IsCritical)
                        .ToList();

            ViewBag.From = start;
            ViewBag.To = end;
            ViewBag.Query = q ?? "";

            return PartialView(
                "_AlertCards",
                alerts);
        }

        private static List<DocAlert> FilterAlerts(List<DocAlert> alerts, string? q)
        {
            if (string.IsNullOrWhiteSpace(q))
                return alerts;

            var t = q.Trim();
            var lower = t.ToLowerInvariant();
            var digits = new string(t.Where(char.IsDigit).ToArray());

            return alerts
                .Where(a =>
                    a.PatientName.ToLowerInvariant().Contains(lower) ||
                    a.RequestNumber.ToLowerInvariant().Contains(lower) ||
                    (!string.IsNullOrEmpty(digits) && a.PatientSaId.Contains(digits)))
                .ToList();
        }

        private static (DateTime start, DateTime end) Window(
            int days,
            DateTime? from,
            DateTime? to)
        {
            if (from.HasValue || to.HasValue)
            {
                var s =
                    from?.Date ??
                    DateTime.Now.AddDays(-days).Date;

                var e =
                    to?.Date
                        .AddDays(1)
                        .AddTicks(-1)
                    ?? DateTime.Now;

                return (s, e);
            }

            return (
                DateTime.Now.AddDays(-Math.Max(days, 1)),
                DateTime.Now);
        }

        // ════════════════════════════════════════════════════
        //  REPORTS
        // ════════════════════════════════════════════════════
        public IActionResult Reports(
            DateTime? from = null,
            DateTime? to = null)
        {
            var (start, end) = NormalizeRange(from, to, daysBack: 30);

            ViewBag.From = start;
            ViewBag.To = end;

            return View(
                InRange(start, end));
        }

        public IActionResult ReportPreview(
            DateTime? from = null,
            DateTime? to = null)
        {
            var (start, end) = NormalizeRange(from, to, daysBack: 30);

            ViewBag.From = start;
            ViewBag.To = end;

            return PartialView(
                "_ReportPreview",
                InRange(start, end));
        }

        /// <summary>The formatted report. A browser print of the page is not the report.</summary>
        public IActionResult RequestReport(
            DateTime? from = null,
            DateTime? to = null) =>
            DownloadRequestReport(from, to);

        /// <summary>Downloadable PDF of every request this doctor submitted in the range.</summary>
        [HttpGet]
        public IActionResult DownloadRequestReport(
            DateTime? from = null,
            DateTime? to = null)
        {
            var (start, end) = NormalizeRange(from, to, daysBack: 30);

            var requests = InRange(start, end);
            var bytes = BuildDoctorRequestPdf(requests, start, end);
            var fileName =
                $"doctor-requests-{start:yyyyMMdd}-{end:yyyyMMdd}.pdf";

            return File(bytes, "application/pdf", fileName);
        }

        private byte[] BuildDoctorRequestPdf(
            List<DocRequest> requests,
            DateTime start,
            DateTime end)
        {
            var pdf = new PdfBuilder(
                "Doctor Test Request Report",
                $"{_doctor.DoctorName}  |  HPCSA {_doctor.DoctorHpcsa}");

            var ordered = requests
                .OrderByDescending(r => r.RequestDate)
                .ThenBy(r => r.RequestNumber, StringComparer.OrdinalIgnoreCase)
                .ToList();

            pdf.SubHeading("Report details");
            pdf.Text($"Doctor: {_doctor.DoctorName}");
            pdf.Text($"Practice: {_doctor.DoctorPractice}, {_doctor.DoctorCity}");
            pdf.Text($"HPCSA: {_doctor.DoctorHpcsa}");
            pdf.Text($"Period: {start:d MMMM yyyy} - {end:d MMMM yyyy}");
            pdf.Text($"Generated: {DateTime.Now:d MMMM yyyy HH:mm}");
            pdf.Text("Filter: test requests submitted by this doctor during the period above.");
            pdf.Text("Requests are sorted by request date, newest first, then by request number.");

            pdf.Heading("Summary");
            pdf.Text($"Requests: {ordered.Count}");
            pdf.Text($"Tests ordered: {ordered.Sum(r => r.Items.Count)}");
            pdf.Text($"Abnormal results: {ordered.Sum(r => r.AbnormalCount)}");
            pdf.Text($"Cancelled requests: {ordered.Count(r => r.Status == RequestStatus.Cancelled)}");

            if (ordered.Count == 0)
            {
                pdf.Space();
                pdf.Text("No records found for the selected date range.");
                return pdf.Build();
            }

            var byCategory = ordered
                .SelectMany(r => r.Items.Select(i => _doctor.CategoryOfTest(i.TestTypeId)))
                .GroupBy(c => string.IsNullOrWhiteSpace(c) ? "Uncategorised" : c)
                .OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
                .ToList();

            float[] categoryWidths = { 360, 139 };
            pdf.Heading("Tests ordered by category");
            pdf.TableHeader(new[] { "Category", "Tests ordered" }, categoryWidths);
            foreach (var group in byCategory)
                pdf.Row(new[] { group.Key, group.Count().ToString("N0") }, categoryWidths);
            pdf.Text($"Total: {byCategory.Sum(g => g.Count()):N0}", bold: true);

            float[] widths = { 72, 108, 72, 40, 58, 149 };
            pdf.Heading("Requests in this period");
            pdf.TableHeader(
                new[] { "Request", "Patient", "Requested", "Tests", "Urgency", "Status" },
                widths);

            foreach (var r in ordered)
            {
                pdf.Row(new[]
                {
                    r.RequestNumber,
                    _doctor.PatientNameOf(r),
                    r.RequestDate.ToString("dd MMM yyyy"),
                    r.Items.Count.ToString("N0"),
                    Urgency.Label(r.UrgencyLevel),
                    r.ActionStatus
                }, widths, size: 8f);
            }

            pdf.Text($"Total: {ordered.Count:N0} request(s), {ordered.Sum(r => r.Items.Count):N0} test(s)", bold: true);

            return pdf.Build();
        }

        private static (DateTime start, DateTime end) NormalizeRange(
            DateTime? from,
            DateTime? to,
            int daysBack)
        {
            var start =
                from?.Date ??
                DateTime.Today.AddDays(-daysBack);

            var end =
                to?.Date ??
                DateTime.Today;

            if (start > end)
                (start, end) = (end, start);

            return (start, end);
        }

        private List<DocRequest> InRange(
            DateTime start,
            DateTime end)
        {
            var endOfDay =
                end.Date
                    .AddDays(1)
                    .AddTicks(-1);

            return _doctor
                .ForDoctor()
                .Where(r =>
                    r.RequestDate >= start.Date &&
                    r.RequestDate <= endOfDay)
                .OrderByDescending(r => r.RequestDate)
                .ToList();
        }

        // ════════════════════════════════════════════════════
        //  ACCOUNT
        // ════════════════════════════════════════════════════
        public IActionResult Settings() => RedirectToAction(nameof(ProfileSettings));

        // ════════════════════════════════════════════════════
        //  Helpers used by views
        // ════════════════════════════════════════════════════
        public static string Ago(DateTime when)
        {
            var span = DateTime.Now - when;

            if (span.TotalMinutes < 1)
                return "just now";

            if (span.TotalMinutes < 60)
                return $"{(int)span.TotalMinutes} min ago";

            if (span.TotalHours < 24)
                return $"{(int)span.TotalHours} h ago";

            if (span.TotalDays < 7)
                return $"{(int)span.TotalDays} d ago";

            return when.ToString(
                "dd MMM yyyy",
                CultureInfo.InvariantCulture);
        }
    }

    /// <summary>One month on the doctor dashboard trend chart.</summary>
    public sealed class DashMonth
    {
        public string Label { get; init; } = "";
        public int Submitted { get; init; }
        public int Flagged { get; init; }
    }

    /// <summary>A patient appointment shown on the doctor dashboard calendar.</summary>
    public sealed class DashAppointment
    {
        public int RequestId { get; init; }
        public string RequestNumber { get; init; } = "";
        public string PatientName { get; init; } = "";
        public DateTime When { get; init; }
        public DateTime BookedAt { get; init; }
    }
}
