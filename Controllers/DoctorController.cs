// ============================================================
//  DoctorController.cs  —  NMB_HLabSys (VIEWS)
//  ------------------------------------------------------------
//  Two kinds of endpoint live here:
//    • Page actions      — full screens the doctor can bookmark.
//    • Fragment actions  — partials + JSON envelopes consumed by
//      doctor-ui.js so that ordinary actions happen in a modal
//      without a page change.
//  Every fragment action has a working full-page fallback, so the
//  portal still functions with JavaScript disabled.
// ============================================================
using Microsoft.AspNetCore.Mvc;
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

            var recentAlerts = _doctor.Alerts(DateTime.Now.AddDays(-5), DateTime.Now);
            var labCancels = _doctor.LabCancellations().ToList();

            ViewData["AlertCount"] = recentAlerts.Count;
            ViewData["LabCancelCount"] = labCancels.Count;

            ViewData["ActionNeededCount"] =
                _doctor.ForDoctor().Count(r => r.Status == RequestStatus.Completed);

            ViewData["Notifications"] = recentAlerts.Take(5).ToList();
            ViewData["LabCancellations"] = labCancels;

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

        // ════════════════════════════════════════════════════
        //  DASHBOARD
        // ════════════════════════════════════════════════════
        public IActionResult Index() => RedirectToAction(nameof(Dashboard));

        public IActionResult Dashboard()
        {
            var mine = _doctor.ForDoctor().ToList();
            var today = DateTime.Today;

            ViewBag.SubmittedToday =
                mine.Count(r => r.RequestDate.Date == today);

            ViewBag.AwaitingRelease =
                mine.Count(r => r.Status == RequestStatus.Completed);

            ViewBag.InLab =
                mine.Count(r =>
                    r.Status == RequestStatus.SamplesReceived ||
                    r.Status == RequestStatus.InProgress);

            // This remains because the dashboard's Abnormal results
            // statistic still uses this count.
            ViewBag.AlertCount =
                _doctor.Alerts(DateTime.Now.AddDays(-5), DateTime.Now).Count;

            // "Needs you" is the whole point of the dashboard: results the doctor
            // must review and release, urgent work first.
            ViewBag.NeedsYou = mine
                .Where(r => r.Status == RequestStatus.Completed)
                .OrderByDescending(r => r.HasAbnormal)
                .ThenBy(r =>
                    r.UrgencyLevel == Urgency.Stat ? 0 :
                    r.UrgencyLevel == Urgency.Urgent ? 1 : 2)
                .ThenByDescending(r => r.UpdatedAt)
                .ToList();

            // The old ViewBag.CriticalAlerts calculation has intentionally
            // been removed. The dashboard no longer renders the duplicate
            // "Recent abnormal results" panel. The actual Alerts page still
            // gets its data through Alerts() and AlertCards() below.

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
            return View(FilterPatients(q));
        }

        /// <summary>Table body only — re-rendered after a save, or as you type.</summary>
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

        /// <summary>Add / edit patient form, rendered inside a modal.</summary>
        public IActionResult PatientForm(int? id)
        {
            var patient = id.HasValue
                ? _doctor.PatientOf(id.Value)
                : null;

            if (patient != null && patient.PatientId <= 0)
                patient = null;

            ViewBag.IsNew = patient == null;

            return PartialView(
                "_PatientForm",
                patient ?? new DocPatient());
        }

        /// <summary>Read-only clinical summary + this patient's request history.</summary>
        public IActionResult PatientDetail(int id)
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

            ViewData["Title"] = patient.FullName;
            ViewData["ActiveNav"] = "patients";
            ViewData["Crumb"] = "Patients";
            ViewData["CrumbHref"] = Url.Action(nameof(Patients));
            ViewData["CrumbLeaf"] = patient.FullName;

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
            var errors = new Dictionary<string, string>();

            name = name?.Trim();
            surname = surname?.Trim();
            saIdNumber = saIdNumber?.Trim();
            cellphone = (cellphone ?? "").Trim().Replace(" ", "");
            email = email?.Trim();

            if (string.IsNullOrWhiteSpace(name))
                errors["name"] = "First name is required.";
            else if (!IsLettersName(name))
                errors["name"] = "First name may contain letters only — no numbers or symbols.";

            if (string.IsNullOrWhiteSpace(surname))
                errors["surname"] = "Surname is required.";
            else if (!IsLettersName(surname))
                errors["surname"] = "Surname may contain letters only — no numbers or symbols.";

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
            else if (_doctor.PatientSaIdInUse(saIdNumber!, patientId > 0 ? patientId : null))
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
                    "A valid e-mail address is required — it becomes the patient's username.";
            }
            else if (!IsValidEmail(email))
            {
                errors["email"] = "Enter a valid e-mail address.";
            }
            else if (_doctor.PatientEmailInUse(email!, patientId > 0 ? patientId : null))
            {
                errors["email"] = "That e-mail address is already in use.";
            }

            var existing = patientId > 0
                ? (_doctor.PatientOf(patientId) is { PatientId: > 0 } p ? p : null)
                : null;

            if (patientId > 0 && existing == null)
            {
                return Envelope(
                    false,
                    "That patient was not found.");
            }

            var conditionList = ParseCatalogueSelection(
                conditions,
                _doctor.ConditionNames,
                existing?.Conditions,
                "conditions",
                "Select at least one known medical condition, or None.",
                errors);

            var allergyList = ParseCatalogueSelection(
                allergies,
                _doctor.AllergyNames,
                existing?.Allergies,
                "allergies",
                "Select at least one allergy, or None.",
                errors);

            var medicationList = ParseCatalogueSelection(
                medications,
                _doctor.MedicationNames,
                existing?.Medications,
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

            var isNew = patientId == 0;

            var patient = isNew
                ? new DocPatient { PatientId = 0 }
                : existing!;

            if (!isNew && !patient.CanOpenRecord)
            {
                return Envelope(
                    false,
                    $"{patient.FullName}'s file is {AccessStatus.Label(patient.ConsentStatus).ToLowerInvariant()}. You cannot update the record until access is active.");
            }

            patient.Name = name!;
            patient.Surname = surname!;
            patient.SaIdNumber = saIdNumber!;
            patient.DateOfBirth = dateOfBirth!.Value;
            patient.Cellphone = cellphone;
            patient.Email = email!;
            patient.Conditions = conditionList!;
            patient.Allergies = allergyList!;
            patient.Medications = medicationList!;

            if (isNew)
            {
                // Registering a patient into this practice creates an active
                // treating relationship so tests can be ordered immediately.
                // Consent status still gates viewing past results for locked files.
                patient.AssignedDoctorId = _doctor.CurrentDoctorId;
                patient.TempPassword = GenerateTempPassword();
                patient.MustChangePassword = true;
                patient.ConsentStatus = AccessStatus.Active;
            }

            patient = _doctor.SavePatient(patient);

            var message = isNew
                ? $"{patient.FullName} was added. Temporary password {patient.TempPassword} was e-mailed to {patient.Email} (their username). They must change it at first sign-in."
                : $"{patient.FullName}'s record was updated.";

            var onRecordPage = (Request.Headers["Referer"].ToString() ?? "")
                .Contains("PatientDetail", StringComparison.OrdinalIgnoreCase);

            return Envelope(
                true,
                message,
                new
                {
                    close = true,
                    reload = onRecordPage,
                    refresh = new[]
                    {
                        new
                        {
                            url = Url.Action(nameof(PatientRows)),
                            target = "#patientRows"
                        }
                    }
                });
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
                // Century ambiguity for YY — also accept the other century if the day/month match.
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
        public IActionResult RequestConsent(int patientId)
        {
            var patient = _doctor.PatientOf(patientId);
            if (patient.PatientId <= 0)
                return Envelope(false, "That patient no longer exists.");

            var message = _doctor.RequestConsent(patientId)
                          ?? $"Ask {patient.FullName} to share results from the patient portal.";
            return Envelope(true, message, PatientGridRefresh());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult RetractConsent(int patientId)
        {
            var patient = _doctor.PatientOf(patientId);
            if (patient.PatientId <= 0)
                return Envelope(false, "That patient no longer exists.");

            var message = _doctor.RetractConsentRequest(patientId)
                          ?? "Result sharing is managed by the patient from their portal.";
            return Envelope(true, message, PatientGridRefresh());
        }

        private static bool IsLettersName(string value) =>
            value.Any(char.IsLetter) &&
            value.All(c => char.IsLetter(c) || c == ' ');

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
        //  TEST REQUESTS — create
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
                _doctor.RequiredSamples(ids));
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
                    .Select(p =>
                    {
                        p.ConsentStatus = AccessStatus.Active; // allow ordering
                        return new
                        {
                            id = p.PatientId,
                            name = p.FullName,
                            surname = p.Surname,
                            givenName = p.Name,
                            saId = p.SaIdNumber,
                            age = p.Age,
                            email = p.Email,
                            allergies = p.Allergies,
                            conditions = p.Conditions,
                            medications = p.Medications,
                            blockedTests = _doctor.RecentTestTypeIds(p.PatientId).ToList(),
                            suggestions = _doctor.SuggestTests(p)
                        };
                    })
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

            patient.ConsentStatus = AccessStatus.Active;

            return Json(new
            {
                ok = true,
                patient = new
                {
                    id = patient.PatientId,
                    name = patient.FullName,
                    surname = patient.Surname,
                    givenName = patient.Name,
                    saId = patient.SaIdNumber,
                    age = patient.Age,
                    email = patient.Email,
                    allergies = patient.Allergies,
                    conditions = patient.Conditions,
                    medications = patient.Medications,
                    blockedTests = _doctor.RecentTestTypeIds(patient.PatientId).ToList(),
                    suggestions = _doctor.SuggestTests(patient)
                }
            });
        }

        public IActionResult PreviousTests(int patientId)
        {
            var patient = _doctor.PatientOf(patientId);
            if (patient.PatientId <= 0)
                return NotFound();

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

            var required = tests.Any()
                ? _doctor.RequiredSamples(tests)
                : new List<(string SampleType, string TubeColour, List<string> Tests)>();

            var codes = required
                .Select(sample =>
                    (Request.Form[$"TubeBarcodes[{sample.TubeColour}]"].ToString() ?? "")
                        .Trim()
                        .ToUpperInvariant())
                .Where(code => code.Length > 0)
                .ToList();

            if (!codes.Any())
            {
                codes = SplitList(barcodes)
                    .Select(b => b.ToUpperInvariant())
                    .ToList();
            }

            var patient = _doctor.PatientOf(patientId);
            if (patient.PatientId <= 0)
                patient = null;

            if (patientId <= 0 || patient == null)
            {
                errors["patientId"] =
                    "Choose a registered patient (search by SA ID or pick from My Patients).";
            }
            // Ordering is allowed; ResultConsent gates shared portal results, not new orders.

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
                else if (patient != null)
                {
                    var blocked = _doctor.RecentTestTypeIds(patientId);
                    var repeats = tests.Where(blocked.Contains).ToList();
                    if (repeats.Any())
                    {
                        var names = string.Join(", ",
                            repeats.Select(id => _doctor.TestTypeOf(id)?.TestName ?? id.ToString()));
                        errors["testTypeIds"] =
                            $"These tests were on the last request and cannot be ordered again yet: {names}.";
                    }
                }
            }

            if (!codes.Any())
                errors["barcodes"] =
                    "A request must contain at least one sample barcode.";
            else if (required.Count > 0 && codes.Count < required.Count)
                errors["barcodes"] =
                    $"Record a barcode for each sample required ({required.Count} needed, {codes.Count} entered).";
            else if (codes.Distinct(StringComparer.OrdinalIgnoreCase).Count() != codes.Count)
                errors["barcodes"] =
                    "Each sample barcode on a request must be unique.";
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
                    .Select(id => new DocRequestItem
                    {
                        TestTypeId = id,
                        Status = ItemStatus.Submitted
                    })
                    .ToList(),
                Samples = codes
                    .Select((code, i) => new DocSample
                    {
                        Barcode = code,
                        SampleType =
                            i < required.Count
                                ? required[i].SampleType
                                : (
                                    required
                                        .FirstOrDefault()
                                        .SampleType
                                    ?? "EDTA whole blood"
                                ),
                        TubeColour =
                            i < required.Count
                                ? required[i].TubeColour
                                : ""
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
        //  TEST REQUESTS — track
        // ════════════════════════════════════════════════════

        /// <summary>The single workspace for everything request-shaped.</summary>
        public IActionResult Requests(
            string? status = "all",
            string? q = null)
        {
            ViewBag.Status = status ?? "all";
            ViewBag.Query = q;
            ViewBag.Counts = StatusCounts();

            return View(Filter(status, q));
        }

        // Old bookmark kept alive so nobody lands on a 404.
        public IActionResult TrackRequests(
            string? status = "all") =>
            RedirectToAction(
                nameof(Requests),
                new { status });

        public IActionResult RequestRows(
            string? status = "all",
            string? q = null)
        {
            ViewBag.Status = status ?? "all";

            return PartialView(
                "_RequestRows",
                Filter(status, q));
        }

        private Dictionary<string, int> StatusCounts()
        {
            var mine = _doctor.ForDoctor().ToList();

            // Completed / released live under Results — keep Track Requests to in-flight work.
            bool InFlight(DocRequest r) =>
                r.Status != RequestStatus.Completed &&
                r.Status != RequestStatus.Released;

            return new Dictionary<string, int>
            {
                ["all"] = mine.Count(InFlight),

                ["submitted"] =
                    mine.Count(r =>
                        r.Status == RequestStatus.Submitted),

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

        private List<DocRequest> Filter(
            string? status,
            string? q)
        {
            var all = _doctor.ForDoctor();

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
        /// Everything about one request — timeline, tests, results, actions.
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
                new
                {
                    closeAll = true,

                    refresh = new[]
                    {
                        new
                        {
                            url = Url.Action(
                                nameof(RequestRows),
                                new { status = "all" }),
                            target = "#requestRows"
                        }
                    }
                });
        }

        // ── Release ─────────────────────────────────────────
        public IActionResult ReleaseForm(int id)
        {
            var request = OwnedRequest(id);

            if (request == null)
                return NotFound();

            if (!RequestStatus.CanRelease(request.Status))
            {
                ViewBag.BlockedMessage =
                    $"{request.RequestNumber} is {RequestStatus.Label(request.Status).ToLowerInvariant()} and cannot be notified yet. Only completed requests that are waiting for release can be sent to the patient.";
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
            string? note)
        {
            var request = OwnedRequest(requestId);

            if (request == null)
                return Envelope(
                    false,
                    "That request no longer exists.");

            if (!RequestStatus.CanRelease(request.Status))
            {
                return Envelope(
                    false,
                    $"Only completed requests can be notified. {request.RequestNumber} is currently {RequestStatus.Label(request.Status).ToLowerInvariant()}.");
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

            request = _doctor.ReleaseResults(new ReleaseResultsDto
            {
                RequestId = requestId,
                ReleaseMode = releaseMode,
                Note = releaseNote
            });

            if (request == null)
                return Envelope(false, "That request no longer exists.");

            var patient =
                _doctor.PatientOf(request.PatientId);

            var message =
                request.ReleaseMode == "appointment"
                    ? $"{patient.FullName} has been e-mailed and asked to book a follow-up."
                    : $"Results for {request.RequestNumber} were e-mailed to {patient.Email}.";

            return Envelope(
                true,
                message,
                new
                {
                    closeAll = true,

                    refresh = new[]
                    {
                        new
                        {
                            url = Url.Action(
                                nameof(RequestRows),
                                new { status = "all" }),
                            target = "#requestRows"
                        }
                    }
                });
        }

        // ════════════════════════════════════════════════════
        //  RESULTS
        // ════════════════════════════════════════════════════
        public IActionResult Results(int? id)
        {
            var reviewable = _doctor
                .ForDoctor()
                .Where(r =>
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
        /// Print-friendly report — the browser's own print dialog
        /// saves it as a PDF.
        /// </summary>
        public IActionResult ResultReport(int id)
        {
            var request = OwnedRequest(id);

            if (request == null)
                return NotFound();

            return View(
                "ResultReport",
                request);
        }

        public IActionResult EmailForm(int id)
        {
            var request = OwnedRequest(id);

            if (request == null)
                return NotFound();

            if (!request.IsInterim)
            {
                ViewBag.BlockedMessage = request.Items.All(i => i.HasResult)
                    ? $"{request.RequestNumber} is fully resulted. Use Notify to send the report to the patient."
                    : $"{request.RequestNumber} has no captured results to e-mail yet.";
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

            if (!request.IsInterim)
            {
                return Envelope(
                    false,
                    request.Items.All(i => i.HasResult)
                        ? "All tests are complete. Use Notify to send the report to the patient."
                        : "There are no captured results to e-mail yet.");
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
                var subject = $"Interim lab results — {request.RequestNumber}";
                var body =
                    $"<p>Hello {patient.FullName},</p>" +
                    $"<p>{_doctor.DoctorName} shared an interim update for request <strong>{request.RequestNumber}</strong>.</p>" +
                    $"<p>{System.Net.WebUtility.HtmlEncode(message)}</p>" +
                    "<p>Please contact your doctor if you have questions.</p>";

                _email.SendAsync(patient.Email, subject, body).GetAwaiter().GetResult();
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

        /// <summary>Printable HTML report (browser print / save as PDF fallback).</summary>
        public IActionResult RequestReport(
            DateTime? from = null,
            DateTime? to = null)
        {
            var (start, end) = NormalizeRange(from, to, daysBack: 30);

            ViewBag.From = start;
            ViewBag.To = end;

            return View(
                "RequestReport",
                InRange(start, end));
        }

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
                $"{_doctor.DoctorName} · HPCSA {_doctor.DoctorHpcsa}  |  " +
                $"{start:dd MMM yyyy} to {end:dd MMM yyyy}  |  " +
                $"generated {DateTime.Now:dd MMM yyyy HH:mm}");

            pdf.Text(
                $"Requests: {requests.Count}   Tests: {requests.Sum(r => r.Items.Count)}   " +
                $"Practice: {_doctor.DoctorPractice}, {_doctor.DoctorCity}");

            if (requests.Count == 0)
            {
                pdf.Space();
                pdf.Text("No test requests were submitted in this date range.");
                return pdf.Build();
            }

            float[] widths = { 78, 110, 70, 40, 55, 75 };

            pdf.Heading("All requests in period");
            pdf.TableHeader(
                new[] { "Request", "Patient", "Date", "Tests", "Urgency", "Status" },
                widths);

            foreach (var r in requests)
            {
                pdf.Row(new[]
                {
                    r.RequestNumber,
                    _doctor.PatientNameOf(r),
                    r.RequestDate.ToString("dd MMM yyyy"),
                    r.Items.Count.ToString(),
                    Urgency.Label(r.UrgencyLevel),
                    RequestStatus.ShortLabel(r.Status)
                }, widths);
            }

            pdf.Rule();

            var byCategory = requests
                .SelectMany(r => r.Items.Select(i => _doctor.CategoryOfTest(i.TestTypeId)))
                .GroupBy(c => c)
                .OrderByDescending(g => g.Count())
                .ToList();

            if (byCategory.Any())
            {
                pdf.Heading("By test category");
                foreach (var g in byCategory)
                    pdf.Text($"{g.Key}: {g.Count()} test(s)");
            }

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
        [HttpGet]
        public IActionResult Settings() => View();

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult UpdateProfile(
            string? name,
            string? email,
            string? phone,
            string? practice,
            string? city,
            string? postalCode,
            string? address)
        {
            var errors =
                new Dictionary<string, string>();

            if (string.IsNullOrWhiteSpace(name))
                errors["name"] =
                    "Your display name is required.";

            if (string.IsNullOrWhiteSpace(email) ||
                !email.Contains('@'))
            {
                errors["email"] =
                    "A valid e-mail address is required.";
            }

            if (errors.Any())
            {
                return AjaxOrRedirect(
                    false,
                    "Please correct the highlighted fields.",
                    errors,
                    nameof(Settings));
            }

            _doctor.UpdateProfile(
                name!.Trim(),
                email!.Trim(),
                phone?.Trim() ?? _doctor.DoctorPhone,
                practice?.Trim() ?? _doctor.DoctorPractice,
                city?.Trim() ?? _doctor.DoctorCity,
                postalCode?.Trim() ?? _doctor.DoctorPostalCode);

            _ = address;

            return AjaxOrRedirect(
                true,
                "Your profile was updated.",
                null,
                nameof(Settings),
                reload: true);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult UpdatePassword(
            string? currentPassword,
            string? newPassword,
            string? confirmPassword)
        {
            var errors =
                new Dictionary<string, string>();

            if (string.IsNullOrWhiteSpace(currentPassword))
                errors["currentPassword"] =
                    "Enter your current password.";

            if (string.IsNullOrWhiteSpace(newPassword) ||
                !IsStrong(newPassword))
            {
                errors["newPassword"] =
                    "Use at least 8 characters with an uppercase letter, a number and a special character.";
            }

            if (newPassword != confirmPassword)
                errors["confirmPassword"] =
                    "The two passwords do not match.";

            if (errors.Any())
            {
                return AjaxOrRedirect(
                    false,
                    "Your password was not changed.",
                    errors,
                    nameof(Settings));
            }

            if (!_doctor.ChangePassword(currentPassword!, newPassword!))
            {
                return AjaxOrRedirect(
                    false,
                    "Current password is incorrect.",
                    new Dictionary<string, string>
                    {
                        ["currentPassword"] = "Current password is incorrect."
                    },
                    nameof(Settings));
            }

            if (IsAjax)
            {
                return Envelope(
                    true,
                    "Your password was changed.",
                    new { reset = true });
            }

            return AjaxOrRedirect(
                true,
                "Your password was changed.",
                null,
                nameof(Settings));
        }

        private static bool IsStrong(string pw) =>
            pw.Length >= 8 &&
            pw.Any(char.IsUpper) &&
            pw.Any(char.IsDigit) &&
            pw.Any(c => !char.IsLetterOrDigit(c));

        /// <summary>
        /// Answers AJAX callers with an envelope and everyone else
        /// with a redirect.
        /// </summary>
        private IActionResult AjaxOrRedirect(
            bool ok,
            string message,
            Dictionary<string, string>? errors,
            string action,
            bool reload = false)
        {
            if (IsAjax)
            {
                if (errors != null && errors.Any())
                {
                    return Json(new
                    {
                        ok = false,
                        message,
                        tone = "error",
                        errors
                    });
                }

                return Envelope(
                    ok,
                    message,
                    new
                    {
                        close = ok,
                        reload
                    });
            }

            TempData[
                ok ? "Flash" : "FlashError"] =
                message;

            return RedirectToAction(action);
        }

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
}
