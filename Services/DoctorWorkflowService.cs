using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NMB_HlabSystem_Backend_.Data;
using NMB_HlabSystem_Backend_.Doctor;
using NMB_HlabSystem_Backend_.DTOs;
using NMB_HlabSystem_Backend_.Models;
using NMB_HlabSystem_Backend_.Models.LabWorkflow;
using DocRequestStatus = NMB_HlabSystem_Backend_.Doctor.RequestStatus;

namespace NMB_HlabSystem_Backend_.Services;

/// <summary>
/// EF-backed doctor workflow over shared LabTestRequest tables and User/PatientProfile.
/// Resolves the signed-in doctor from cookie claims (no demo-doctor).
/// </summary>
public class DoctorWorkflowService : IDoctorWorkflowService
{
    private readonly ApplicationDbContext _db;
    private readonly IHttpContextAccessor _http;
    private readonly IEmailService? _email;
    private readonly PasswordHasher<User> _hasher = new();

    private User? _doctorUser;
    private DoctorProfile? _doctorProfile;
    private List<DocTestCategory>? _categories;
    private List<DocTestType>? _testTypes;
    private List<string>? _conditionNames;
    private List<string>? _allergyNames;
    private List<string>? _medicationNames;
    private List<ClinicalCatalogueGroup>? _conditionCatalogue;
    private List<ClinicalCatalogueGroup>? _allergyCatalogue;
    private List<ClinicalCatalogueGroup>? _medicationCatalogue;
    private readonly Dictionary<int, List<DocRequest>> _requestsByDoctor = new();
    private readonly Dictionary<int, DocPatient> _patientsById = new();
    private readonly Dictionary<int, string> _patientNames = new();
    private int _eventSeq;

    public DoctorWorkflowService(
        ApplicationDbContext db,
        IHttpContextAccessor http,
        IEmailService? email = null)
    {
        _db = db;
        _http = http;
        _email = email;
    }

    public DocPatient Nobody { get; } = new() { PatientId = 0, Name = "Unknown", Surname = "" };

    // ── Profile ─────────────────────────────────────────────

    public string DoctorName
    {
        get
        {
            EnsureDoctor();
            var u = _doctorUser!;
            var full = $"{u.FirstName} {u.Surname}".Trim();
            return full.StartsWith("Dr", StringComparison.OrdinalIgnoreCase) ? full : $"Dr. {full}";
        }
        set
        {
            EnsureDoctor();
            var cleaned = (value ?? "").Replace("Dr.", "", StringComparison.OrdinalIgnoreCase).Trim();
            var parts = cleaned.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 1) _doctorUser!.FirstName = parts[0];
            if (parts.Length >= 2) _doctorUser!.Surname = parts[1];
            _db.SaveChanges();
        }
    }

    public string DoctorRole
    {
        get { EnsureDoctor(); return _doctorProfile!.Specialization ?? ""; }
        set { EnsureDoctor(); _doctorProfile!.Specialization = value?.Trim() ?? _doctorProfile.Specialization; _db.SaveChanges(); }
    }

    public string DoctorEmail
    {
        get { EnsureDoctor(); return _doctorUser!.Email; }
        set { EnsureDoctor(); _doctorUser!.Email = value?.Trim() ?? _doctorUser.Email; _db.SaveChanges(); }
    }

    public string DoctorPhone
    {
        get { EnsureDoctor(); return _doctorUser!.Phone ?? ""; }
        set { EnsureDoctor(); _doctorUser!.Phone = value?.Trim() ?? _doctorUser.Phone; _db.SaveChanges(); }
    }

    public string DoctorHpcsa
    {
        get { EnsureDoctor(); return _doctorProfile!.HPCSANumber ?? ""; }
        set { /* HPCSA is identity - keep read-only from portal */ }
    }

    public string DoctorPractice
    {
        get { EnsureDoctor(); return _doctorProfile!.Department ?? ""; }
        set { EnsureDoctor(); _doctorProfile!.Department = value?.Trim() ?? _doctorProfile.Department; _db.SaveChanges(); }
    }

    public string DoctorCity
    {
        get { EnsureDoctor(); return _doctorProfile!.City ?? ""; }
        set { EnsureDoctor(); _doctorProfile!.City = value?.Trim(); _db.SaveChanges(); }
    }

    public string DoctorPostalCode
    {
        get { EnsureDoctor(); return _doctorProfile!.PostalCode ?? ""; }
        set { EnsureDoctor(); _doctorProfile!.PostalCode = value?.Trim(); _db.SaveChanges(); }
    }

    public string DoctorInitials =>
        string.Concat(
            DoctorName.Replace("Dr.", "", StringComparison.OrdinalIgnoreCase).Trim()
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Take(2)
                .Select(p => p[0]))
        .ToUpperInvariant();

    public int CurrentDoctorId
    {
        get
        {
            EnsureDoctor();
            return _doctorUser!.Id;
        }
    }

    public bool ChangePassword(string currentPassword, string newPassword)
    {
        EnsureDoctor();
        var user = _doctorUser!;
        var verify = _hasher.VerifyHashedPassword(user, user.PasswordHash, currentPassword);
        if (verify == PasswordVerificationResult.Failed)
            return false;

        user.PasswordHash = _hasher.HashPassword(user, newPassword);
        user.LastPasswordChangeAt = DateTime.UtcNow;
        user.MustChangePassword = false;
        _db.SaveChanges();
        return true;
    }

    // ── Catalogue ───────────────────────────────────────────

    public List<DocTestCategory> Categories
    {
        get
        {
            if (_categories != null) return _categories;
            _categories = _db.TestCategories
                .AsNoTracking()
                .Where(c => c.IsActive)
                .OrderBy(c => c.Id)
                .Select(c => new DocTestCategory
                {
                    CategoryId = c.Id,
                    Name = c.CategoryName,
                    Description = c.Description ?? ""
                })
                .ToList();
            return _categories;
        }
    }

    public List<DocTestType> TestTypes
    {
        get
        {
            if (_testTypes != null) return _testTypes;
            _testTypes = _db.TestTypes
                .AsNoTracking()
                .Include(t => t.SampleType)
                .Where(t => t.IsActive)
                .OrderBy(t => t.Id)
                .Select(t => new DocTestType
                {
                    TestTypeId = t.Id,
                    CategoryId = t.CategoryId,
                    TestName = t.TestName,
                    SampleType = t.SampleType != null ? t.SampleType.Name : "",
                    TubeColour = t.SampleType != null ? (t.SampleType.TubeColour ?? "") : "",
                    Unit = t.UnitOfMeasurement,
                    RefLow = (double)t.NormalRangeMin,
                    RefHigh = (double)t.NormalRangeMax,
                    TurnaroundMinutes = t.TurnaroundTimeMinutes
                })
                .ToList();
            return _testTypes;
        }
    }

    public IReadOnlyList<string> ConditionNames =>
        _conditionNames ??= _db.MedicalConditions.AsNoTracking()
            .Where(c => !c.IsArchived)
            .OrderBy(c => c.Name)
            .Select(c => c.Name)
            .ToList();

    public IReadOnlyList<string> AllergyNames =>
        _allergyNames ??= _db.Allergies.AsNoTracking()
            .Where(a => !a.IsArchived)
            .OrderBy(a => a.Name)
            .Select(a => a.Name)
            .ToList();

    public IReadOnlyList<string> MedicationNames =>
        _medicationNames ??= _db.Medications.AsNoTracking()
            .Where(m => !m.IsArchived)
            .OrderBy(m => m.Name)
            .Select(m => m.Name)
            .ToList();

    public IReadOnlyList<ClinicalCatalogueGroup> ConditionCatalogue =>
        _conditionCatalogue ??= GroupCatalogue(
            _db.MedicalConditions.AsNoTracking()
                .Where(c => !c.IsArchived && !c.Category.IsArchived)
                .OrderBy(c => c.Category.Name).ThenBy(c => c.Name)
                .Select(c => new { Category = c.Category.Name, c.Name })
                .ToList()
                .Select(c => (c.Category, c.Name)));

    public IReadOnlyList<ClinicalCatalogueGroup> AllergyCatalogue =>
        _allergyCatalogue ??= GroupCatalogue(
            _db.Allergies.AsNoTracking()
                .Where(a => !a.IsArchived && !a.Category.IsArchived)
                .OrderBy(a => a.Category.Name).ThenBy(a => a.Name)
                .Select(a => new { Category = a.Category.Name, a.Name })
                .ToList()
                .Select(a => (a.Category, a.Name)));

    public IReadOnlyList<ClinicalCatalogueGroup> MedicationCatalogue =>
        _medicationCatalogue ??= GroupCatalogue(
            _db.Medications.AsNoTracking()
                .Where(m => !m.IsArchived && !m.Category.IsArchived)
                .OrderBy(m => m.Category.Name).ThenBy(m => m.Name)
                .Select(m => new { Category = m.Category.Name, m.Name })
                .ToList()
                .Select(m => (m.Category, m.Name)));

    private static List<ClinicalCatalogueGroup> GroupCatalogue(IEnumerable<(string Category, string Name)> rows) =>
        rows.GroupBy(r => r.Category, StringComparer.OrdinalIgnoreCase)
            .OrderBy(g => g.Key)
            .Select(g => new ClinicalCatalogueGroup
            {
                Category = g.Key,
                Items = g.Select(x => x.Name).Distinct(StringComparer.OrdinalIgnoreCase).ToList()
            })
            .ToList();

    // ── Patients ────────────────────────────────────────────

    public DocPatient PatientOf(int id)
    {
        if (id <= 0) return Nobody;
        if (_patientsById.TryGetValue(id, out var cached)) return cached;
        var patient = MapPatient(LoadPatientUser(id)) ?? Nobody;
        _patientsById[id] = patient;
        if (patient.PatientId > 0)
            _patientNames[id] = patient.FullName;
        return patient;
    }

    public DocPatient? PatientOf(DocRequest r) =>
        r == null ? null : PatientOf(r.PatientId) is { PatientId: > 0 } p ? p : null;

    public string PatientNameOf(DocRequest r) =>
        r == null ? "Unknown" : NameOf(r.PatientId);

    public void PrefetchPatientNames(IEnumerable<int> patientIds)
    {
        var missing = patientIds
            .Where(id => id > 0 && !_patientNames.ContainsKey(id) && !_patientsById.ContainsKey(id))
            .Distinct()
            .ToList();
        if (missing.Count == 0) return;

        var rows = _db.Users.AsNoTracking()
            .Where(u => missing.Contains(u.Id))
            .Select(u => new { u.Id, u.FirstName, u.Surname })
            .ToList();
        foreach (var row in rows)
        {
            var name = $"{row.FirstName} {row.Surname}".Trim();
            _patientNames[row.Id] = name.Length == 0 ? "Unknown" : name;
        }
        foreach (var id in missing)
            _patientNames.TryAdd(id, "Unknown");
    }

    private string NameOf(int id)
    {
        if (id <= 0) return "Unknown";
        if (_patientNames.TryGetValue(id, out var name)) return name;
        if (_patientsById.TryGetValue(id, out var patient) && patient.PatientId > 0)
            return _patientNames[id] = patient.FullName;

        var row = _db.Users.AsNoTracking()
            .Where(u => u.Id == id)
            .Select(u => new { u.FirstName, u.Surname })
            .FirstOrDefault();
        name = row == null ? "Unknown" : $"{row.FirstName} {row.Surname}".Trim();
        if (name.Length == 0) name = "Unknown";
        _patientNames[id] = name;
        return name;
    }

    public IEnumerable<DocPatient> AssignedPatients(int? doctorId = null)
    {
        var id = doctorId ?? CurrentDoctorId;

        // Prefer explicit care assignments; also include historical order patients (backfill).
        var assignedIds = _db.DoctorPatientCares.AsNoTracking()
            .Where(c => c.DoctorUserId == id)
            .Select(c => c.PatientUserId);

        var orderedIds = _db.LabTestRequests.AsNoTracking()
            .Where(r => r.DoctorUserId == id)
            .Select(r => r.PatientUserId);

        var patientIds = assignedIds.Union(orderedIds).Distinct().ToList();

        if (patientIds.Count == 0)
            return Enumerable.Empty<DocPatient>();

        var careIds = _db.DoctorPatientCares.AsNoTracking()
            .Where(c => c.DoctorUserId == id && patientIds.Contains(c.PatientUserId))
            .Select(c => c.PatientUserId)
            .ToHashSet();
        var grantedIds = _db.ConsentAccessRequests.AsNoTracking()
            .Where(c => c.DoctorUserId == id && patientIds.Contains(c.PatientUserId) && c.Status == "Granted")
            .Select(c => c.PatientUserId)
            .ToHashSet();
        var sharedIds = _db.ResultConsents.AsNoTracking()
            .Where(c => c.DoctorUserId == id && patientIds.Contains(c.PatientUserId) && c.RevokedAtUtc == null)
            .Select(c => c.PatientUserId)
            .ToHashSet();

        // Keep an existing treating relationship, but do not turn a new order
        // for an unassigned patient into history access.
        foreach (var pid in patientIds)
        {
            if (!careIds.Contains(pid) && (grantedIds.Contains(pid) || sharedIds.Contains(pid)))
                EnsureCareAssignment(id, pid, save: false);
        }
        if (_db.ChangeTracker.HasChanges())
            _db.SaveChanges();

        var users = _db.Users.AsNoTracking()
            .Include(u => u.PatientProfile)
            .Where(u => patientIds.Contains(u.Id) && u.Role == UserRole.Patient && u.IsActive)
            .OrderBy(u => u.Surname)
            .ThenBy(u => u.FirstName)
            .ToList();

        return MapPatients(users);
    }

    public IEnumerable<DocPatient> SearchPatients(string query, int take = 20)
    {
        var q = (query ?? "").Trim();
        if (q.Length == 0) return Enumerable.Empty<DocPatient>();

        var lower = q.ToLowerInvariant();
        var users = _db.Users.AsNoTracking()
            .Include(u => u.PatientProfile)
            .Where(u => u.Role == UserRole.Patient && u.IsActive &&
                        (u.SAIdNumber.StartsWith(q) ||
                         u.FirstName.ToLower().Contains(lower) ||
                         u.Surname.ToLower().Contains(lower) ||
                         u.Email.ToLower().Contains(lower)))
            .OrderBy(u => u.Surname)
            .ThenBy(u => u.FirstName)
            .Take(take)
            .ToList();

        return users
            .Select(MapPatient)
            .Where(p => p != null)!;
    }

    public DocPatient? FindPatientBySaId(string saIdOrPrefix)
    {
        var q = (saIdOrPrefix ?? "").Trim();
        if (q.Length == 0) return null;

        var user = _db.Users.AsNoTracking()
            .Include(u => u.PatientProfile)
            .Where(u => u.Role == UserRole.Patient && u.IsActive && u.SAIdNumber.StartsWith(q))
            .OrderBy(u => u.SAIdNumber.Length)
            .ThenBy(u => u.SAIdNumber)
            .FirstOrDefault();

        return MapPatient(user);
    }

    public bool PatientEmailInUse(string email, int? exceptPatientId = null)
    {
        var e = (email ?? "").Trim().ToLowerInvariant();
        return _db.Users.Any(u =>
            u.Email.ToLower() == e &&
            (exceptPatientId == null || u.Id != exceptPatientId));
    }

    public bool PatientSaIdInUse(string saId, int? exceptPatientId = null)
    {
        var s = (saId ?? "").Trim();
        return _db.Users.Any(u =>
            u.SAIdNumber == s &&
            (exceptPatientId == null || u.Id != exceptPatientId));
    }

    public int NextPatientId() => 0; // IDs come from identity insert

    public DocPatient SavePatient(DocPatient patient)
    {
        if (patient == null) throw new ArgumentNullException(nameof(patient));

        User entity;
        var isNew = patient.PatientId <= 0;

        if (isNew)
        {
            var tempPassword = string.IsNullOrWhiteSpace(patient.TempPassword)
                ? GenerateTempPassword()
                : patient.TempPassword!;

            entity = new User
            {
                Username = string.IsNullOrWhiteSpace(patient.Email)
                    ? DeriveUsername(patient.Email, patient.Name, patient.Surname)
                    : patient.Email.Trim(),
                FirstName = patient.Name?.Trim() ?? "",
                Surname = patient.Surname?.Trim() ?? "",
                SAIdNumber = patient.SaIdNumber?.Trim() ?? "",
                DateOfBirth = patient.DateOfBirth,
                Phone = patient.Cellphone?.Trim() ?? "",
                Address = "Not provided",
                Email = patient.Email?.Trim() ?? "",
                Role = UserRole.Patient,
                IsActive = true,
                MustChangePassword = true,
                CreatedAt = DateTime.UtcNow,
                PatientProfile = new PatientProfile
                {
                    EmergencyContactName = "",
                    EmergencyContactPhone = patient.Cellphone?.Trim() ?? ""
                }
            };
            entity.PasswordHash = _hasher.HashPassword(entity, tempPassword);
            patient.TempPassword = tempPassword;
            patient.MustChangePassword = true;
            _db.Users.Add(entity);
        }
        else
        {
            entity = _db.Users
                .Include(u => u.PatientProfile)
                .FirstOrDefault(u => u.Id == patient.PatientId && u.Role == UserRole.Patient)
                ?? throw new InvalidOperationException($"Patient {patient.PatientId} was not found.");

            entity.FirstName = patient.Name?.Trim() ?? "";
            entity.Surname = patient.Surname?.Trim() ?? "";
            entity.SAIdNumber = patient.SaIdNumber?.Trim() ?? "";
            entity.DateOfBirth = patient.DateOfBirth;
            entity.Phone = patient.Cellphone?.Trim() ?? "";
            var newEmail = patient.Email?.Trim() ?? "";
            if (!string.IsNullOrWhiteSpace(newEmail)
                && !string.Equals(entity.Email, newEmail, StringComparison.OrdinalIgnoreCase))
            {
                entity.Email = newEmail;
                entity.Username = newEmail;
            }
            else if (!string.IsNullOrWhiteSpace(newEmail))
            {
                entity.Email = newEmail;
            }

            if (entity.PatientProfile == null)
            {
                entity.PatientProfile = new PatientProfile
                {
                    EmergencyContactName = "",
                    EmergencyContactPhone = entity.Phone
                };
            }
        }

        _db.SaveChanges();

        SyncMedicalHistory(entity.Id, patient.Conditions, patient.Allergies, patient.Medications);
        EnsureCareAssignment(CurrentDoctorId, entity.Id, save: false);
        _db.SaveChanges();

        // Email temp password for new patients (best-effort).
        if (isNew && !string.IsNullOrWhiteSpace(patient.TempPassword) && _email != null)
        {
            try
            {
                _email.SendAsync(
                    entity.Email,
                    "Your NMB H-Lab patient account",
                    $"<p>Hello {entity.FirstName},</p>" +
                    $"<p>Dr. {_doctorUser!.Surname} registered you on the Haematology Lab System.</p>" +
                    $"<p>Username: <strong>{entity.Email}</strong><br/>Temporary password: <strong>{patient.TempPassword}</strong></p>" +
                    "<p>Please sign in and change your password immediately.</p>").GetAwaiter().GetResult();
            }
            catch
            {
                // SMTP may be unavailable in local/dev - registration still succeeds.
            }
        }

        var mapped = MapPatient(LoadPatientUser(entity.Id))!;
        mapped.TempPassword = patient.TempPassword;
        mapped.MustChangePassword = patient.MustChangePassword || entity.MustChangePassword;
        return mapped;
    }

    public string? RequestConsent(int patientId)
    {
        EnsureDoctor();
        var patient = PatientOf(patientId);
        if (patient.PatientId <= 0) return "Patient not found.";

        if (HasResultConsent(patientId))
            return $"{patient.FullName} has already shared one or more results with you.";

        var pending = _db.ConsentAccessRequests
            .FirstOrDefault(r => r.DoctorUserId == CurrentDoctorId
                                 && r.PatientUserId == patientId
                                 && r.Status == "Pending");

        if (pending == null)
        {
            pending = new ConsentAccessRequest
            {
                DoctorUserId = CurrentDoctorId,
                PatientUserId = patientId,
                RequestedAtUtc = DateTime.UtcNow,
                Status = "Pending",
                Message = $"{DoctorName} requested access to your published lab results."
            };
            _db.ConsentAccessRequests.Add(pending);
            _db.SaveChanges();
            RaisePatientNotice(patientId, "consent-" + pending.Id);
        }

        if (_email != null)
        {
            try
            {
                _email.SendAsync(
                    patient.Email,
                    "Lab result sharing request",
                    $"<p>Hello {patient.Name},</p>" +
                    $"<p><strong>{DoctorName}</strong> asked you to share your published lab results.</p>" +
                    "<p>Sign in to the patient portal and open <strong>Consent</strong> to approve or decline.</p>").GetAwaiter().GetResult();
            }
            catch
            {
                // Non-fatal if mail is not configured.
            }
        }

        return $"Consent request sent to {patient.FullName}. They can approve sharing from the patient portal.";
    }

    public string? PrimaryDoctorName(int patientId)
    {
        var primary = PrimaryDoctorContact(patientId);
        if (primary == null || primary.Value.Id == CurrentDoctorId) return null;
        return primary.Value.Name;
    }

    public string RequestHistoryAccess(int patientId)
    {
        EnsureDoctor();
        var patient = PatientOf(patientId);
        if (patient.PatientId <= 0) return "Patient not found.";
        if (patient.CanOpenRecord)
            return $"{patient.FullName}'s medical history is already available to you.";

        var already = HasPendingConsentRequest(patientId);
        RequestConsent(patientId);

        var primary = PrimaryDoctorContact(patientId);
        if (primary is { } doctor && doctor.Id != CurrentDoctorId && _email != null)
        {
            try
            {
                _email.SendAsync(
                    doctor.Email,
                    "History access approval needed",
                    $"<p>Hello {doctor.Name},</p>" +
                    $"<p><strong>{DoctorName}</strong> is creating a test request for <strong>{patient.FullName}</strong> " +
                    "and needs approval to view their medical history.</p>" +
                    "<p>You are recorded as the primary doctor. Open <strong>My Patients</strong> to approve or decline. " +
                    "The patient can also approve from their portal.</p>").GetAwaiter().GetResult();
            }
            catch
            {
                // The request is stored even when mail cannot be sent.
            }
        }

        if (already)
            return $"A request for {patient.FullName} is already waiting. Their history stays hidden until they or their primary doctor approves.";

        var approver = primary is { } named && named.Id != CurrentDoctorId
            ? $"{patient.FullName} or {named.Name}"
            : patient.FullName;
        return $"Access request sent. {patient.FullName}'s medical history stays hidden until {approver} approves.";
    }

    public List<DocAccessRequest> PendingHistoryApprovals()
    {
        EnsureDoctor();
        var primaryIds = PrimaryPatientIds();
        if (primaryIds.Count == 0) return new List<DocAccessRequest>();

        var rows = _db.ConsentAccessRequests.AsNoTracking()
            .Where(r => primaryIds.Contains(r.PatientUserId)
                        && r.Status == "Pending"
                        && r.DoctorUserId != CurrentDoctorId)
            .OrderByDescending(r => r.RequestedAtUtc)
            .ToList();
        if (rows.Count == 0) return new List<DocAccessRequest>();

        var doctorIds = rows.Select(r => r.DoctorUserId).Distinct().ToList();
        var patientIds = rows.Select(r => r.PatientUserId).Distinct().ToList();
        var users = _db.Users.AsNoTracking()
            .Where(u => doctorIds.Contains(u.Id) || patientIds.Contains(u.Id))
            .ToDictionary(u => u.Id);

        return rows.Select(r =>
        {
            users.TryGetValue(r.DoctorUserId, out var doctor);
            users.TryGetValue(r.PatientUserId, out var patient);
            return new DocAccessRequest
            {
                RequestId = r.Id,
                PatientId = r.PatientUserId,
                PatientName = patient == null ? "Patient" : $"{patient.FirstName} {patient.Surname}".Trim(),
                RequestingDoctor = doctor == null ? "A doctor" : $"Dr. {doctor.FirstName} {doctor.Surname}".Trim(),
                RequestedAt = r.RequestedAtUtc
            };
        }).ToList();
    }

    public string DecideHistoryAccess(int requestId, bool grant)
    {
        EnsureDoctor();
        var row = _db.ConsentAccessRequests
            .FirstOrDefault(r => r.Id == requestId && r.Status == "Pending");
        if (row == null) return "That request is no longer pending.";
        if (!PrimaryPatientIds().Contains(row.PatientUserId))
            return "Only the patient's primary doctor can approve this request.";

        var requester = _db.Users.AsNoTracking().FirstOrDefault(u => u.Id == row.DoctorUserId);
        var patient = _db.Users.AsNoTracking().FirstOrDefault(u => u.Id == row.PatientUserId);
        var patientName = patient == null ? "the patient" : $"{patient.FirstName} {patient.Surname}".Trim();

        if (grant)
        {
            row.Status = "Granted";
            EnsureCareAssignment(row.DoctorUserId, row.PatientUserId, save: false);
            _db.SaveChanges();
            NotifyRequester(requester, patientName, approved: true);
            return $"Access approved. That doctor can now view {patientName}'s history.";
        }

        row.Status = "Declined";
        _db.SaveChanges();
        NotifyRequester(requester, patientName, approved: false);
        return $"Access request declined. {patientName}'s history stays hidden from that doctor.";
    }

    private void NotifyRequester(User? requester, string patientName, bool approved)
    {
        if (requester == null || _email == null) return;
        try
        {
            _email.SendAsync(
                requester.Email,
                approved ? "History access approved" : "History access declined",
                $"<p>Hello Dr. {requester.Surname},</p>" +
                (approved
                    ? $"<p>{DoctorName} approved your request to view {patientName}'s medical history.</p>"
                    : $"<p>{DoctorName} declined your request to view {patientName}'s medical history.</p>")).GetAwaiter().GetResult();
        }
        catch
        {
            // The decision is saved even when mail cannot be sent.
        }
    }

    private List<int> PrimaryPatientIds()
    {
        var cares = _db.DoctorPatientCares.AsNoTracking()
            .Select(c => new { c.PatientUserId, c.DoctorUserId, c.AssignedAtUtc })
            .ToList();

        return cares
            .GroupBy(c => c.PatientUserId)
            .Where(g => g.OrderBy(x => x.AssignedAtUtc).ThenBy(x => x.DoctorUserId).First().DoctorUserId == CurrentDoctorId)
            .Select(g => g.Key)
            .ToList();
    }

    private (int Id, string Name, string Email)? PrimaryDoctorContact(int patientUserId)
    {
        var firstId = _db.DoctorPatientCares.AsNoTracking()
            .Where(c => c.PatientUserId == patientUserId)
            .OrderBy(c => c.AssignedAtUtc)
            .ThenBy(c => c.DoctorUserId)
            .Select(c => c.DoctorUserId)
            .FirstOrDefault();
        if (firstId <= 0) return null;

        var user = _db.Users.AsNoTracking()
            .FirstOrDefault(u => u.Id == firstId && u.Role == UserRole.Doctor && u.IsActive);
        if (user == null) return null;
        return (user.Id, $"Dr. {user.FirstName} {user.Surname}".Trim(), user.Email);
    }

    public string? RetractConsentRequest(int patientId)
    {
        EnsureDoctor();
        var patient = PatientOf(patientId);
        if (patient.PatientId <= 0) return "Patient not found.";

        var pending = _db.ConsentAccessRequests
            .Where(r => r.DoctorUserId == CurrentDoctorId
                        && r.PatientUserId == patientId
                        && r.Status == "Pending")
            .ToList();

        if (pending.Count == 0)
            return "There is no pending consent request to retract. Existing shared results are managed by the patient.";

        foreach (var row in pending)
            row.Status = "Cancelled";
        _db.SaveChanges();
        return $"Pending consent request for {patient.FullName} was cancelled.";
    }

    public List<DocSharedResult> SharedResults(int patientId)
    {
        EnsureDoctor();
        OrderingConsent.SyncReleased(_db, patientId);
        var shared = ResultAccessService.VisibleToDoctor(_db, CurrentDoctorId)
            .Where(r => r.PatientUserId == patientId)
            .Select(r => new
            {
                r.Id, r.Name, r.Category, r.ResultDateUtc,
                SharedAt = _db.ResultConsents
                    .Where(c => c.ResultId == r.Id && c.DoctorUserId == CurrentDoctorId && c.RevokedAtUtc == null)
                    .Select(c => c.GrantedAtUtc).FirstOrDefault()
            })
            .OrderByDescending(r => r.ResultDateUtc)
            .ToList();
        if (shared.Count == 0) return new List<DocSharedResult>();

        var names = shared.Select(s => s.Name).Distinct().ToList();
        var released = _db.LabTestResults.AsNoTracking()
            .Where(r => r.ResultStatusId == StatusMapper.ResultVerified
                        && r.RequestItem.TestRequest.PatientUserId == patientId
                        && r.RequestItem.TestRequest.RequestStatusId == StatusMapper.RequestReleased
                        && r.RequestItem.TestType != null
                        && names.Contains(r.RequestItem.TestType.TestName))
            .Select(r => new
            {
                r.RequestItem.TestType!.TestName,
                r.ResultData,
                r.RequestItem.IsAbnormal,
                At = r.VerifiedAt ?? r.CapturedAt,
                r.RequestItem.TestType.UnitOfMeasurement,
                r.RequestItem.TestType.NormalRangeMin,
                r.RequestItem.TestType.NormalRangeMax,
                r.RequestItem.TestRequest.RequestNumber,
                DoctorFirst = r.RequestItem.TestRequest.DoctorUser!.FirstName,
                DoctorLast = r.RequestItem.TestRequest.DoctorUser!.Surname
            })
            .ToList();

        return shared.Select(s =>
        {
            var lab = released.Where(r => r.TestName == s.Name).OrderByDescending(r => r.At).FirstOrDefault();
            return new DocSharedResult
            {
                ResultId = s.Id,
                TestName = s.Name,
                Category = s.Category,
                ResultDate = s.ResultDateUtc.ToLocalTime(),
                SharedAt = s.SharedAt.ToLocalTime(),
                Value = lab?.ResultData,
                Unit = lab?.UnitOfMeasurement ?? "",
                RefRange = lab == null ? "" :
                    $"{lab.NormalRangeMin.ToString("0.##", CultureInfo.InvariantCulture)} - {lab.NormalRangeMax.ToString("0.##", CultureInfo.InvariantCulture)}",
                IsAbnormal = lab?.IsAbnormal ?? false,
                RequestNumber = lab?.RequestNumber,
                OrderedBy = lab == null ? null : $"Dr {lab.DoctorFirst} {lab.DoctorLast}".Trim()
            };
        }).ToList();
    }

    public List<DocRestrictedResult> RestrictedResults(int patientId)
    {
        EnsureDoctor();
        var withheld = _db.PatientTestResults.AsNoTracking()
            .Where(r => r.PatientUserId == patientId && r.IsPublished)
            .Where(r => !_db.ResultConsents.Any(c =>
                c.ResultId == r.Id &&
                c.PatientUserId == patientId &&
                c.DoctorUserId == CurrentDoctorId &&
                c.RevokedAtUtc == null))
            .OrderByDescending(r => r.ResultDateUtc)
            .Select(r => new { r.Id, r.Name, r.Category, r.ResultDateUtc })
            .ToList();
        if (withheld.Count == 0) return new List<DocRestrictedResult>();

        var names = withheld.Select(r => r.Name).Distinct().ToList();
        var orders = _db.LabRequestItems.AsNoTracking()
            .Where(i => i.TestRequest.PatientUserId == patientId
                        && i.ProgressStatusId == StatusMapper.ProgressVerified
                        && i.TestType != null
                        && names.Contains(i.TestType.TestName))
            .Select(i => new
            {
                Name = i.TestType!.TestName,
                i.TestRequest.RequestNumber,
                i.TestRequest.DoctorUserId,
                At = i.VerifiedAt
            })
            .ToList();

        var list = new List<DocRestrictedResult>();
        foreach (var row in withheld)
        {
            var match = orders
                .Where(o => o.Name == row.Name)
                .OrderBy(o => o.At.HasValue
                    ? Math.Abs((o.At.Value - row.ResultDateUtc.ToLocalTime()).TotalMinutes)
                    : double.MaxValue)
                .FirstOrDefault();

            list.Add(new DocRestrictedResult
            {
                ResultId = row.Id,
                TestName = row.Name,
                Category = row.Category,
                ResultDate = row.ResultDateUtc.ToLocalTime(),
                RequestNumber = match?.RequestNumber
            });
        }

        return list;
    }

    // ── Catalogue helpers ───────────────────────────────────

    public DocTestType? TestTypeOf(int id) =>
        TestTypes.FirstOrDefault(t => t.TestTypeId == id);

    public string CategoryNameOf(int categoryId) =>
        Categories.FirstOrDefault(c => c.CategoryId == categoryId)?.Name ?? "Uncategorised";

    public string CategoryOfTest(int testTypeId) =>
        CategoryNameOf(TestTypeOf(testTypeId)?.CategoryId ?? 0);

    public bool IsKnownTestType(int testTypeId) =>
        TestTypes.Any(t => t.TestTypeId == testTypeId);

    public bool IsKnownUrgency(string? urgency) =>
        urgency is Urgency.Routine or Urgency.Urgent or Urgency.Stat;

    public string TubeColourLabel(string? colour) => colour switch
    {
        "Blue" => "Light Blue",
        "Gold" => "Gold / Yellow",
        _ => colour ?? ""
    };

    public List<(string SampleType, string TubeColour, List<string> Tests)> RequiredSamples(
        IEnumerable<int> testTypeIds)
    {
        return AllocateSpecimens(testTypeIds)
            .Select(a => (a.SampleType, a.TubeColour, a.TestNames))
            .ToList();
    }

    public List<SpecimenAllocation> AllocateSpecimens(IEnumerable<int> testTypeIds)
    {
        // One specimen per selected test. Sharing a category, tube, or zone
        // does not merge them onto a single sample.
        return testTypeIds
            .Distinct()
            .Select(TestTypeOf)
            .Where(t => t != null)
            .Select(t => new SpecimenAllocation
            {
                StorageZone = SpecimenStorage.ZoneFor(t!.TestName, CategoryNameOf(t.CategoryId)),
                SampleType = t.SampleType,
                TubeColour = t.TubeColour,
                TestTypeIds = new List<int> { t.TestTypeId },
                TestNames = new List<string> { t.TestName }
            })
            .OrderBy(a => a.TestNames.FirstOrDefault())
            .ThenBy(a => a.StorageZone)
            .ToList();
    }

    public List<(int TestTypeId, string TestName, string Category, string SampleType, string TubeColour)> SamplesPerTest(
        IEnumerable<int> testTypeIds)
    {
        var rows = new List<(int TestTypeId, string TestName, string Category, string SampleType, string TubeColour)>();
        foreach (var id in testTypeIds.Distinct())
        {
            var test = TestTypeOf(id);
            if (test == null) continue;
            rows.Add((test.TestTypeId, test.TestName, CategoryNameOf(test.CategoryId), test.SampleType, test.TubeColour));
        }
        return rows;
    }

    public List<string> SuggestTests(DocPatient patient)
    {
        var tips = new List<string>();
        var text = string.Join(" ",
                patient.Conditions.Concat(patient.Medications).Concat(patient.Allergies))
            .ToLowerInvariant();

        if (text.Contains("iron") || text.Contains("anaemia") || text.Contains("anemia") ||
            text.Contains("ferrous"))
            tips.Add("Consider Haemoglobin, MCV and Serum Ferritin for the anaemia / iron picture.");

        if (text.Contains("warfarin") || text.Contains("atrial") || text.Contains("inr"))
            tips.Add("On anticoagulation - PT and INR are usually indicated.");

        if (text.Contains("kidney") || text.Contains("ckd") || text.Contains("renal"))
            tips.Add("Kidney disease - a Full Blood Count (Hb, WCC, platelets) helps monitor anaemia and infection risk.");

        if (text.Contains("diabetes"))
            tips.Add("Diabetes with infection risk - Full Blood Count and differential can be useful.");

        if (text.Contains("pregnant") || text.Contains("pregnancy"))
            tips.Add("Antenatal screen - FBC (Hb, platelets) is commonly requested.");

        if (text.Contains("asthma") || text.Contains("rash") || text.Contains("eosinophil"))
            tips.Add("Allergy / atopic background - consider eosinophil count or a peripheral film if indicated.");

        if (patient.Allergies.Any())
            tips.Add("Note recorded allergies before requesting contrast-related or drug-linked assays.");

        if (!tips.Any())
            tips.Add("No specific flags on file - choose tests that match the clinical question in your notes.");

        return tips;
    }

    // ── Requests ────────────────────────────────────────────

    public IEnumerable<DocRequest> ForDoctor(int? doctorId = null)
    {
        var id = doctorId ?? CurrentDoctorId;
        if (_requestsByDoctor.TryGetValue(id, out var cached)) return cached;

        var list = LoadRequestQuery()
            .Where(r => r.DoctorUserId == id)
            .OrderByDescending(r => r.RequestDate)
            .AsEnumerable()
            .Select(MapRequest)
            .ToList();
        _requestsByDoctor[id] = list;
        return list;
    }

    private void ForgetDoctorRequests() => _requestsByDoctor.Clear();

    public DocRequest? RequestOf(int id)
    {
        var entity = LoadRequestQuery().FirstOrDefault(r => r.TestRequestId == id);
        return entity == null ? null : MapRequest(entity);
    }

    public DocRequest? RequestOfForDoctor(int id, int? doctorId = null)
    {
        var docId = doctorId ?? CurrentDoctorId;
        var entity = LoadRequestQuery()
            .FirstOrDefault(r => r.TestRequestId == id && r.DoctorUserId == docId);
        return entity == null ? null : MapRequest(entity);
    }

    public IEnumerable<DocRequest> RequestsForPatient(int patientId) =>
        ForDoctor().Where(r => r.PatientId == patientId).OrderByDescending(r => r.RequestDate);

    public DocRequest? LatestRequestForPatient(int patientId) =>
        RequestsForPatient(patientId)
            .FirstOrDefault(r => r.Status != DocRequestStatus.Cancelled);

    public HashSet<int> RecentTestTypeIds(int patientId)
    {
        var latest = LatestRequestForPatient(patientId);
        return latest == null
            ? new HashSet<int>()
            : latest.Items.Select(i => i.TestTypeId).ToHashSet();
    }

    public bool BarcodeInUse(string barcode, int? exceptRequestId = null)
    {
        var code = (barcode ?? "").Trim();
        if (code.Length == 0) return false;

        var upper = code.ToUpperInvariant();
        return _db.LabSamples.Any(s =>
            s.Barcode != null &&
            s.Barcode.ToUpper() == upper &&
            (exceptRequestId == null || s.TestRequestId != exceptRequestId));
    }

    public string NextRequestNumber()
    {
        var numbers = _db.LabTestRequests
            .AsNoTracking()
            .Select(r => r.RequestNumber)
            .ToList();

        var maxSeq = 1000;
        foreach (var n in numbers)
        {
            if (string.IsNullOrEmpty(n) || n.Length <= 3) continue;
            if (!n.StartsWith("REQ", StringComparison.OrdinalIgnoreCase)) continue;
            if (int.TryParse(n.Substring(3), out var seq) && seq > maxSeq)
                maxSeq = seq;
        }

        return "REQ" + (maxSeq + 1).ToString("00000");
    }

    public string RequestingDoctorName(DocRequest r) =>
        r.DoctorId == CurrentDoctorId
            ? DoctorName
            : $"Doctor #{r.DoctorId}";

    public void WireRequestGraph(DocRequest r)
    {
        if (r.DoctorId <= 0) r.DoctorId = CurrentDoctorId;

        var sampleSeq = r.Samples.Where(s => s.SampleId > 0).Select(s => s.SampleId).DefaultIfEmpty(0).Max();
        var itemSeq = r.Items.Where(i => i.RequestItemId > 0).Select(i => i.RequestItemId).DefaultIfEmpty(0).Max();
        var eventSeq = r.Timeline.Where(e => e.EventId > 0).Select(e => e.EventId).DefaultIfEmpty(0).Max();

        foreach (var s in r.Samples)
        {
            if (s.SampleId <= 0) s.SampleId = ++sampleSeq;
            s.RequestId = r.RequestId;
            if (string.IsNullOrWhiteSpace(s.TubeColour))
            {
                s.TubeColour = TestTypes
                    .FirstOrDefault(t => t.SampleType == s.SampleType)
                    ?.TubeColour ?? "";
            }
        }

        foreach (var i in r.Items)
        {
            if (i.RequestItemId <= 0) i.RequestItemId = ++itemSeq;
            i.RequestId = r.RequestId;
            if (i.SampleId == null || i.SampleId <= 0)
            {
                var tt = TestTypeOf(i.TestTypeId);
                var zone = tt == null
                    ? SpecimenStorage.Ambient
                    : SpecimenStorage.ZoneFor(tt.TestName, CategoryNameOf(tt.CategoryId));
                var sample = r.Samples.FirstOrDefault(s =>
                    tt != null &&
                    s.SampleType == tt.SampleType &&
                    (string.IsNullOrWhiteSpace(s.StorageZone) || s.StorageZone == zone))
                    ?? r.Samples.FirstOrDefault(s => tt != null && s.SampleType == tt.SampleType);
                i.SampleId = sample?.SampleId;
            }
        }

        foreach (var e in r.Timeline)
        {
            if (e.EventId <= 0) e.EventId = ++eventSeq;
            e.RequestId = r.RequestId;
        }

        _eventSeq = Math.Max(_eventSeq, eventSeq);
    }

    public DocRequest RegisterRequest(SubmitRequestDto dto)
    {
        if (dto == null) throw new ArgumentNullException(nameof(dto));

        var tests = (dto.TestTypeIds ?? new List<int>())
            .Where(IsKnownTestType)
            .Distinct()
            .ToList();
        var codes = (dto.SampleBarcodes ?? new List<string>())
            .Select(c => (c ?? "").Trim().ToUpperInvariant())
            .Where(c => c.Length > 0)
            .ToList();
        var allocations = AllocateSpecimens(tests);
        var urgency = IsKnownUrgency(dto.Urgency) ? dto.Urgency! : Urgency.Routine;

        var request = new DocRequest
        {
            PatientId = dto.PatientId,
            DoctorId = CurrentDoctorId,
            RequestDate = DateTime.Now,
            UpdatedAt = DateTime.Now,
            Status = DocRequestStatus.Submitted,
            UrgencyLevel = urgency,
            ClinicalNotes = string.IsNullOrWhiteSpace(dto.Notes) ? null : dto.Notes.Trim(),
            RequestNumber = NextRequestNumber(),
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
            Samples = codes
                .Select((code, i) =>
                {
                    var alloc = i < allocations.Count ? allocations[i] : null;
                    return new DocSample
                    {
                        SampleId = i + 1,
                        Barcode = code,
                        SampleType = alloc?.SampleType
                            ?? allocations.FirstOrDefault()?.SampleType
                            ?? "EDTA whole blood",
                        TubeColour = alloc?.TubeColour ?? "",
                        StorageZone = alloc?.StorageZone ?? SpecimenStorage.Ambient
                    };
                })
                .ToList()
        };

        Log(request,
            "Request submitted",
            DoctorName,
            $"{tests.Count} test(s), {codes.Count} sample(s), {Urgency.Label(request.UrgencyLevel)} priority.");

        return RegisterRequest(request);
    }

    public DocRequest RegisterRequest(DocRequest r)
    {
        if (r == null) throw new ArgumentNullException(nameof(r));

        if (r.DoctorId <= 0) r.DoctorId = CurrentDoctorId;
        if (string.IsNullOrWhiteSpace(r.RequestNumber))
            r.RequestNumber = NextRequestNumber();
        if (r.UpdatedAt == default) r.UpdatedAt = r.RequestDate == default ? DateTime.Now : r.RequestDate;
        if (r.RequestDate == default) r.RequestDate = DateTime.Now;
        if (string.IsNullOrWhiteSpace(r.Status))
            r.Status = DocRequestStatus.Submitted;

        WireRequestGraph(r);

        var now = DateTime.Now;
        var entity = new LabTestRequest
        {
            RequestNumber = r.RequestNumber,
            PatientUserId = r.PatientId,
            DoctorUserId = r.DoctorId,
            RequestDate = r.RequestDate,
            UpdatedAt = r.UpdatedAt,
            Urgency = r.UrgencyLevel,
            ClinicalNotes = r.ClinicalNotes,
            RequestStatusId = FromDoctorRequestStatus(r.Status),
            IsActive = r.Status != DocRequestStatus.Cancelled,
            CancellationReason = r.CancellationReason,
            CancelledAt = r.CancelledAt,
            CancelledBy = r.CancelledBy,
            ReleasedAt = r.ReleasedAt,
            AppointmentAt = r.AppointmentAt,
            ReleaseNote = r.ReleaseNote,
            ReleaseMode = r.ReleaseMode
        };

        var sampleMap = new Dictionary<int, LabSample>();
        foreach (var s in r.Samples)
        {
            var sampleEntity = new LabSample
            {
                Barcode = string.IsNullOrWhiteSpace(s.Barcode) ? null : s.Barcode.Trim().ToUpperInvariant(),
                SampleTypeName = s.SampleType,
                TubeColour = s.TubeColour,
                StorageLocation = string.IsNullOrWhiteSpace(s.StorageZone) ? SpecimenStorage.Ambient : s.StorageZone,
                ReceivedAt = s.ReceivedAt
            };
            entity.Samples.Add(sampleEntity);
            sampleMap[s.SampleId] = sampleEntity;
        }

        foreach (var i in r.Items)
        {
            LabSample? linked = null;
            if (i.SampleId is int sid && sampleMap.TryGetValue(sid, out var mapped))
                linked = mapped;

            entity.RequestItems.Add(new LabRequestItem
            {
                TestTypeId = i.TestTypeId,
                Sample = linked,
                ProgressStatusId = FromDoctorItemStatus(i.Status),
                DueDate = null,
                ResultValue = i.ResultValue,
                IsAbnormal = i.IsAbnormal,
                Flag = i.Flag,
                TechnicianNotes = i.TechnicianNotes,
                PerformedBy = i.PerformedBy,
                VerifiedBy = i.VerifiedBy,
                CompletedAt = i.CompletedAt,
                VerifiedAt = i.VerifiedAt
            });
        }

        foreach (var e in r.Timeline.OrderBy(t => t.At))
        {
            entity.TimelineEvents.Add(new LabRequestTimelineEvent
            {
                At = e.At == default ? now : e.At,
                Label = e.Label,
                ByName = e.By,
                Detail = e.Detail
            });
        }

        _db.LabTestRequests.Add(entity);
        _db.SaveChanges();
        ForgetDoctorRequests();

        // Filing a request for someone else's patient does not open their history.
        // Care is created only when this doctor already treats them or access was granted.
        if (HasCareAssignment(entity.PatientUserId)
            || HasResultConsent(entity.PatientUserId)
            || HasGrantedHistoryAccess(entity.PatientUserId))
        {
            EnsureCareAssignment(entity.DoctorUserId, entity.PatientUserId);
        }

        var patient = _db.Users.AsNoTracking().FirstOrDefault(u => u.Id == entity.PatientUserId);
        if (patient != null && _email != null)
        {
            _ = _email.SendAsync(
                patient.Email,
                $"Test request {entity.RequestNumber} submitted",
                $"<p>Hello {patient.FirstName},</p>" +
                $"<p>Dr. {_doctorUser?.Surname} has submitted laboratory test request " +
                $"<b>{entity.RequestNumber}</b> on {entity.RequestDate:dd MMM yyyy}.</p>" +
                "<p>You can track its status in the patient portal.</p>");
        }

        var saved = LoadRequestQuery().First(x => x.TestRequestId == entity.TestRequestId);
        return MapRequest(saved);
    }

    public void Log(DocRequest r, string label, string? by = null, string? detail = null)
    {
        var evt = new DocEvent
        {
            EventId = ++_eventSeq,
            RequestId = r.RequestId,
            At = DateTime.Now,
            Label = label,
            By = by,
            Detail = detail
        };
        r.Timeline.Add(evt);
        r.UpdatedAt = evt.At;

        if (r.RequestId > 0)
        {
            var entity = _db.LabTestRequests.FirstOrDefault(x => x.TestRequestId == r.RequestId);
            if (entity != null)
            {
                entity.UpdatedAt = evt.At;
                _db.LabRequestTimelineEvents.Add(new LabRequestTimelineEvent
                {
                    TestRequestId = r.RequestId,
                    At = evt.At,
                    Label = label,
                    ByName = by,
                    Detail = detail
                });
                _db.SaveChanges();
                evt.EventId = _db.LabRequestTimelineEvents
                    .Where(e => e.TestRequestId == r.RequestId)
                    .OrderByDescending(e => e.EventId)
                    .Select(e => e.EventId)
                    .First();
            }
        }
    }

    public void CancelItems(DocRequest r)
    {
        foreach (var item in r.Items)
        {
            if (item.Status != ItemStatus.Cancelled)
                item.Status = ItemStatus.Cancelled;
        }
    }

    public DocRequest? CancelRequest(CancelRequestDto dto)
    {
        if (dto == null) throw new ArgumentNullException(nameof(dto));

        var entity = _db.LabTestRequests
            .Include(r => r.RequestItems)
            .FirstOrDefault(r => r.TestRequestId == dto.RequestId && r.DoctorUserId == CurrentDoctorId);
        if (entity == null) return null;

        var currentStatus = ToDoctorRequestStatus(entity.RequestStatusId);
        if (!DocRequestStatus.CanCancel(currentStatus))
            return RequestOfForDoctor(entity.TestRequestId);

        var now = DateTime.Now;
        entity.RequestStatusId = StatusMapper.RequestCancelled;
        entity.IsActive = false;
        entity.CancellationReason = (dto.CancellationReason ?? "").Trim();
        entity.CancelledAt = now;
        entity.CancelledBy = DoctorName;
        entity.UpdatedAt = now;

        _db.LabRequestTimelineEvents.Add(new LabRequestTimelineEvent
        {
            TestRequestId = entity.TestRequestId,
            At = now,
            Label = "Request cancelled",
            ByName = DoctorName,
            Detail = entity.CancellationReason
        });

        _db.SaveChanges();
        ForgetDoctorRequests();
        return RequestOfForDoctor(entity.TestRequestId);
    }

    public DocRequest? ReleaseResults(ReleaseResultsDto dto)
    {
        if (dto == null) throw new ArgumentNullException(nameof(dto));

        var entity = _db.LabTestRequests
            .Include(r => r.RequestItems)
            .ThenInclude(i => i.TestType)
            .ThenInclude(t => t!.Category)
            .FirstOrDefault(r => r.TestRequestId == dto.RequestId && r.DoctorUserId == CurrentDoctorId);
        if (entity == null) return null;

        if (ToDoctorRequestStatus(entity.RequestStatusId) == DocRequestStatus.Cancelled)
            return RequestOfForDoctor(entity.TestRequestId);

        var ready = entity.RequestItems
            .Where(i => i.ProgressStatusId == StatusMapper.ProgressVerified
                        && !string.IsNullOrWhiteSpace(i.ResultValue)
                        && i.ReleasedToPatientAt == null)
            .ToList();
        var wanted = dto.RequestItemIds ?? new List<int>();
        var chosen = wanted.Count == 0
            ? ready
            : ready.Where(i => wanted.Contains(i.RequestItemId)).ToList();
        if (chosen.Count == 0)
            return RequestOfForDoctor(entity.TestRequestId);

        var now = DateTime.Now;
        var mode = string.Equals(dto.ReleaseMode, "appointment", StringComparison.OrdinalIgnoreCase)
            ? "appointment"
            : "results";
        var selectionHasAbnormal = chosen.Any(i => i.IsAbnormal);
        if (mode == "results" && selectionHasAbnormal && !dto.ConsultationConfirmed)
            return RequestOfForDoctor(entity.TestRequestId);

        var note = string.IsNullOrWhiteSpace(dto.Note) ? null : dto.Note.Trim();
        var names = string.Join(", ", chosen.Select(i => i.TestType?.TestName ?? "Test"));

        entity.ReleaseNote = note;
        entity.UpdatedAt = now;

        EnsurePatientProfile(entity.PatientUserId);

        if (selectionHasAbnormal && dto.ConsultationConfirmed && entity.ConsultationConfirmedAt == null)
        {
            entity.ConsultationConfirmedAt = now;
            entity.ConsultationConfirmedByUserId = CurrentDoctorId;
            _db.LabRequestTimelineEvents.Add(new LabRequestTimelineEvent
            {
                TestRequestId = entity.TestRequestId,
                At = now,
                Label = "Direct discussion confirmed",
                ByName = DoctorName,
                Detail = $"Doctor user id {CurrentDoctorId} confirmed a direct discussion with the patient at {now:yyyy-MM-dd HH:mm}."
            });
        }

        if (mode == "appointment")
        {
            entity.ReleaseMode = "appointment";
            entity.AppointmentAt = dto.AppointmentAt ?? now;
            entity.AppointmentRequestedAt ??= now;
        }
        else
        {
            if (entity.ReleaseMode != "appointment")
                entity.ReleaseMode = "results";
            entity.ResultsReleasedAt ??= now;
            foreach (var item in chosen)
            {
                item.ReleasedToPatientAt = now;
                var testName = item.TestType?.TestName ?? "Lab result";
                var category = item.TestType?.Category?.CategoryName ?? "General";
                var published = _db.PatientTestResults
                    .Where(p => p.PatientUserId == entity.PatientUserId && p.Name == testName)
                    .OrderByDescending(p => p.ResultDateUtc)
                    .FirstOrDefault();

                if (published == null)
                {
                    _db.PatientTestResults.Add(new PatientTestResult
                    {
                        PatientUserId = entity.PatientUserId,
                        Name = testName,
                        Category = category,
                        ResultDateUtc = DateTime.UtcNow,
                        IsPublished = true
                    });
                }
                else
                {
                    published.IsPublished = true;
                    published.Category = category;
                    published.ResultDateUtc = DateTime.UtcNow;
                }
            }
        }

        var stillOpen = entity.RequestItems.Any(i =>
            i.ProgressStatusId != StatusMapper.ProgressCancelled && i.ReleasedToPatientAt == null);
        var openItems = entity.RequestItems
            .Where(i => i.ProgressStatusId != StatusMapper.ProgressCancelled)
            .ToList();
        var everyVerified = openItems.Count > 0
            && openItems.All(i => i.ProgressStatusId == StatusMapper.ProgressVerified);
        if (everyVerified)
        {
            entity.LabCompletedAt ??= openItems
                .Select(i => i.VerifiedAt)
                .Where(v => v.HasValue)
                .Select(v => v!.Value)
                .DefaultIfEmpty(now)
                .Max();
        }
        if (!stillOpen || (mode == "appointment" && everyVerified))
        {
            entity.RequestStatusId = StatusMapper.RequestReleased;
            entity.ReleasedAt ??= now;
        }

        _db.LabRequestTimelineEvents.Add(new LabRequestTimelineEvent
        {
            TestRequestId = entity.TestRequestId,
            At = now,
            Label = mode == "appointment"
                ? "Appointment booked"
                : "Patient notified of results",
            ByName = DoctorName,
            Detail = mode == "appointment"
                ? $"Appointment booked for {entity.AppointmentAt:dd MMM yyyy, HH:mm}. Result numbers were not included."
                : $"Sent to the patient: {names}."
        });

        _db.SaveChanges();
        ForgetDoctorRequests();
        if (entity.RequestStatusId == StatusMapper.RequestReleased)
        {
            OrderingConsent.SyncReleased(_db, entity.PatientUserId);
            RaisePatientNotice(
                entity.PatientUserId,
                (mode == "appointment" ? "appointment-" : "result-") + entity.TestRequestId);
        }

        AcknowledgeAlerts(chosen.Select(i => "item-" + i.RequestItemId));

        var patient = _db.Users.AsNoTracking().FirstOrDefault(u => u.Id == entity.PatientUserId);
        var releasedView = RequestOfForDoctor(entity.TestRequestId);
        if (patient != null && _email != null && releasedView != null)
        {
            var sentIds = chosen.Select(i => i.RequestItemId).ToHashSet();
            var mailed = mode == "results"
                ? CloneForMail(releasedView, sentIds)
                : releasedView;
            var body = mode == "appointment"
                ? $"<p>Hello {patient.FirstName},</p><p>Your doctor has booked an appointment with you on <b>{entity.AppointmentAt:dddd d MMMM yyyy}</b> at <b>{entity.AppointmentAt:HH:mm}</b> to discuss your laboratory results for request <b>{entity.RequestNumber}</b>.</p>"
                  + (string.IsNullOrWhiteSpace(note) ? "" : $"<p>Note: {System.Net.WebUtility.HtmlEncode(note)}</p>")
                : $"<p>Hello {patient.FirstName},</p><p>Laboratory results for <b>{System.Net.WebUtility.HtmlEncode(names)}</b> on request <b>{entity.RequestNumber}</b> are attached and are also available in the patient portal.</p>"
                  + (string.IsNullOrWhiteSpace(note) ? "" : $"<p>Note from your doctor: {System.Net.WebUtility.HtmlEncode(note)}</p>");

            byte[]? pdf = null;
            if (mode == "results")
                pdf = DoctorResultPdf.Build(mailed, PatientOf(mailed.PatientId), DoctorName, TestTypeOf, note);

            _ = _email.SendAsync(
                patient.Email,
                mode == "appointment"
                    ? $"Appointment booked - {entity.RequestNumber}"
                    : $"Results available - {entity.RequestNumber}",
                body,
                pdf == null ? null : DoctorResultPdf.FileName(mailed),
                pdf);
        }

        return releasedView;
    }

    private static DocRequest CloneForMail(DocRequest source, HashSet<int> itemIds)
    {
        return new DocRequest
        {
            RequestId = source.RequestId,
            RequestNumber = source.RequestNumber,
            PatientId = source.PatientId,
            DoctorId = source.DoctorId,
            RequestDate = source.RequestDate,
            UpdatedAt = source.UpdatedAt,
            Status = source.Status,
            UrgencyLevel = source.UrgencyLevel,
            ClinicalNotes = source.ClinicalNotes,
            ReleasedAt = source.ReleasedAt,
            AppointmentAt = source.AppointmentAt,
            ReleaseNote = source.ReleaseNote,
            ReleaseMode = source.ReleaseMode,
            Samples = source.Samples,
            Timeline = source.Timeline,
            Items = source.Items.Where(i => itemIds.Contains(i.RequestItemId)).ToList()
        };
    }

    public void ApplyFlag(DocRequestItem item)
    {
        var tt = TestTypeOf(item.TestTypeId);
        if (tt == null || tt.RefHigh == 0 && tt.RefLow == 0) return;
        if (!double.TryParse(item.ResultValue, NumberStyles.Any, CultureInfo.InvariantCulture, out var v))
            return;

        if (v < tt.RefLow)
        {
            item.IsAbnormal = true;
            item.Flag = v < tt.RefLow * 0.6 ? "Critical" : "L";
        }
        else if (v > tt.RefHigh)
        {
            item.IsAbnormal = true;
            item.Flag = v > tt.RefHigh * 1.6 ? "Critical" : "H";
        }
        else
        {
            item.IsAbnormal = false;
            item.Flag = null;
        }
    }

    public List<DocAlert> Alerts(DateTime from, DateTime to, int? doctorId = null)
    {
        return ForDoctor(doctorId)
            .Where(r => r.Status != DocRequestStatus.Cancelled)
            .SelectMany(r => r.Items
                .Where(i =>
                    i.IsAbnormal &&
                    i.HasResult &&
                    i.CompletedAt.HasValue &&
                    (i.VerifiedAt.HasValue ||
                     i.Flag == "Critical" ||
                     r.Status == DocRequestStatus.Completed ||
                     r.Status == DocRequestStatus.Released))
                .Select(i =>
                {
                    var tt = TestTypeOf(i.TestTypeId);
                    var patient = PatientOf(r.PatientId);
                    return new DocAlert
                    {
                        RequestId = r.RequestId,
                        RequestItemId = i.RequestItemId,
                        TestTypeId = i.TestTypeId,
                        RequestNumber = r.RequestNumber,
                        PatientId = r.PatientId,
                        PatientName = patient.FullName,
                        PatientSaId = patient.SaIdNumber,
                        TestName = tt?.TestName ?? "Unknown test",
                        Value = i.ResultValue ?? "",
                        Unit = tt?.Unit ?? "",
                        RefRange = tt?.RefRange ?? "",
                        Flag = i.Flag ?? "H",
                        CategoryName = CategoryNameOf(tt?.CategoryId ?? 0),
                        UrgencyLevel = r.UrgencyLevel,
                        RequestStatusKey = r.Status,
                        CanNotify = r.CanNotify,
                        AllTestsEmailed = r.AllTestsEmailed,
                        TechnicianNotes = string.IsNullOrWhiteSpace(i.TechnicianNotes)
                            ? "-"
                            : i.TechnicianNotes,
                        At = i.CompletedAt!.Value
                    };
                }))
            .Where(a => a.At >= from && a.At <= to)
            .OrderByDescending(a => a.At)
            .ToList();
    }

    public IEnumerable<DocRequest> LabCancellations(int? doctorId = null) =>
        ForDoctor(doctorId).Where(r =>
            r.Status == DocRequestStatus.Cancelled &&
            !string.IsNullOrWhiteSpace(r.CancelledBy) &&
            !string.Equals(r.CancelledBy, DoctorName, StringComparison.OrdinalIgnoreCase));

    public DocNotificationSnapshot GetNotificationSnapshot(DateTime? from = null, DateTime? to = null)
    {
        var start = from ?? DateTime.Now.AddDays(-5);
        var end = to ?? DateTime.Now;
        var doctorId = CurrentDoctorId;
        var read = _db.DoctorAlertReads.AsNoTracking()
            .Where(r => r.DoctorUserId == doctorId)
            .Select(r => r.AlertKey)
            .ToHashSet(StringComparer.Ordinal);

        var notices = new List<DocNotice>();
        var cancels = _db.LabTestRequests.AsNoTracking()
            .Where(r => r.DoctorUserId == doctorId
                && r.RequestStatusId == StatusMapper.RequestCancelled
                && r.CancelledAt >= start && r.CancelledAt <= end
                && r.CancelledBy != null)
            .Select(r => new
            {
                r.TestRequestId,
                r.RequestNumber,
                r.CancelledAt,
                r.CancelledBy,
                Name = (r.PatientUser.FirstName + " " + r.PatientUser.Surname).Trim()
            })
            .ToList();
        foreach (var request in cancels)
        {
            if (string.IsNullOrWhiteSpace(request.CancelledBy) ||
                string.Equals(request.CancelledBy, DoctorName, StringComparison.OrdinalIgnoreCase) ||
                request.CancelledAt is not DateTime cancelledAt)
                continue;

            var key = "cancel-" + request.TestRequestId;
            notices.Add(new DocNotice
            {
                Key = key,
                Title = $"{request.RequestNumber} cancelled by the lab",
                Meta = $"{request.Name} · {request.CancelledBy} · {cancelledAt:dd MMM, HH:mm}",
                RequestId = request.TestRequestId,
                IsRead = read.Contains(key),
                At = cancelledAt
            });
        }

        var ready = _db.LabRequestItems.AsNoTracking()
            .Where(i => i.TestRequest.DoctorUserId == doctorId
                && i.TestRequest.RequestStatusId != StatusMapper.RequestCancelled
                && i.ProgressStatusId == StatusMapper.ProgressVerified
                && i.ResultValue != null && i.ResultValue != ""
                && ((i.VerifiedAt >= start && i.VerifiedAt <= end)
                    || (i.VerifiedAt == null && i.CompletedAt >= start && i.CompletedAt <= end)))
            .Select(i => new
            {
                i.RequestItemId,
                i.TestRequestId,
                i.TestTypeId,
                i.ResultValue,
                i.IsAbnormal,
                i.Flag,
                i.VerifiedAt,
                i.CompletedAt,
                Name = (i.TestRequest.PatientUser.FirstName + " " + i.TestRequest.PatientUser.Surname).Trim()
            })
            .ToList();
        foreach (var item in ready)
        {
            var at = item.VerifiedAt ?? item.CompletedAt;
            if (at == null || at < start || at > end)
                continue;

            var tt = TestTypeOf(item.TestTypeId);
            var key = "item-" + item.RequestItemId;
            var testName = tt?.TestName ?? "Result";
            notices.Add(new DocNotice
            {
                Key = key,
                Title = item.IsAbnormal
                    ? $"{testName} {(item.Flag == "Critical" ? "- critical" : "- abnormal")}"
                    : $"{testName} ready",
                Meta = $"{item.Name} · {item.ResultValue} {tt?.Unit} · {at:dd MMM, HH:mm}",
                RequestId = item.TestRequestId,
                RequestItemId = item.RequestItemId,
                IsAbnormal = item.IsAbnormal,
                IsRead = read.Contains(key),
                At = at.Value
            });
        }

        var ordered = notices.OrderByDescending(n => n.At).ToList();
        return new DocNotificationSnapshot
        {
            Notices = ordered,
            UnreadCount = ordered.Count(n => !n.IsRead),
            AbnormalUnreadCount = ordered.Count(n => n.IsAbnormal && !n.IsRead)
        };
    }

    public void AcknowledgeAlerts(IEnumerable<string>? keys)
    {
        var wanted = (keys ?? Array.Empty<string>())
            .Where(k => !string.IsNullOrWhiteSpace(k))
            .Select(k => k.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (wanted.Count == 0)
            return;

        var doctorId = CurrentDoctorId;
        var existing = _db.DoctorAlertReads
            .Where(r => r.DoctorUserId == doctorId && wanted.Contains(r.AlertKey))
            .Select(r => r.AlertKey)
            .ToHashSet(StringComparer.Ordinal);

        var now = DateTime.Now;
        foreach (var key in wanted)
        {
            if (existing.Contains(key))
                continue;
            _db.DoctorAlertReads.Add(new DoctorAlertRead
            {
                DoctorUserId = doctorId,
                AlertKey = key,
                ReadAt = now
            });
        }

        if (wanted.Any(k => !existing.Contains(k)))
            _db.SaveChanges();
    }

    public DashboardStatsDto GetDashboardStats()
    {
        var mine = ForDoctor().ToList();
        var today = DateTime.Today;
        return new DashboardStatsDto
        {
            SubmittedToday = mine.Count(r => r.RequestDate.Date == today),
            AwaitingRelease = mine.Count(r => r.CanNotify),
            InLab = mine.Count(r =>
                r.Status == DocRequestStatus.SamplesReceived ||
                r.Status == DocRequestStatus.InProgress),
            AlertCount = Alerts(DateTime.Now.AddDays(-5), DateTime.Now).Count
        };
    }

    // ── Status mapping ──────────────────────────────────────

    public static string ToDoctorRequestStatus(int id) => id switch
    {
        StatusMapper.RequestPending => DocRequestStatus.Submitted,
        StatusMapper.RequestSamplesReceived => DocRequestStatus.SamplesReceived,
        StatusMapper.RequestSelected => DocRequestStatus.InProgress,
        StatusMapper.RequestInProgress => DocRequestStatus.InProgress,
        StatusMapper.RequestCompleted => DocRequestStatus.Completed,
        StatusMapper.RequestReleased => DocRequestStatus.Released,
        StatusMapper.RequestCancelled => DocRequestStatus.Cancelled,
        _ => DocRequestStatus.Submitted
    };

    public static int FromDoctorRequestStatus(string? status) => status switch
    {
        DocRequestStatus.Submitted => StatusMapper.RequestPending,
        DocRequestStatus.SamplesReceived => StatusMapper.RequestSamplesReceived,
        DocRequestStatus.InProgress => StatusMapper.RequestInProgress,
        DocRequestStatus.Completed => StatusMapper.RequestCompleted,
        DocRequestStatus.Released => StatusMapper.RequestReleased,
        DocRequestStatus.Cancelled => StatusMapper.RequestCancelled,
        _ => StatusMapper.RequestPending
    };

    public static string ToDoctorItemStatus(int id) => id switch
    {
        StatusMapper.ProgressSubmitted => ItemStatus.Submitted,
        StatusMapper.ProgressInProgress => ItemStatus.InProgress,
        StatusMapper.ProgressCompleted => ItemStatus.Completed,
        StatusMapper.ProgressVerified => ItemStatus.Verified,
        StatusMapper.ProgressToBeReviewed => ItemStatus.ToBeReviewed,
        StatusMapper.ProgressCancelled => ItemStatus.Cancelled,
        _ => ItemStatus.Submitted
    };

    public static int FromDoctorItemStatus(string? status) => status switch
    {
        ItemStatus.Submitted => StatusMapper.ProgressSubmitted,
        ItemStatus.InProgress => StatusMapper.ProgressInProgress,
        ItemStatus.Completed => StatusMapper.ProgressCompleted,
        ItemStatus.Verified => StatusMapper.ProgressVerified,
        ItemStatus.ToBeReviewed => StatusMapper.ProgressToBeReviewed,
        ItemStatus.Cancelled => StatusMapper.ProgressCancelled,
        _ => StatusMapper.ProgressSubmitted
    };

    // ── Internals ───────────────────────────────────────────

    private void EnsureDoctor()
    {
        if (_doctorUser != null && _doctorProfile != null) return;

        var idValue = _http.HttpContext?.User?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(idValue, out var userId))
            throw new InvalidOperationException("Doctor is not authenticated.");

        _doctorUser = _db.Users
            .Include(u => u.DoctorProfile)
            .FirstOrDefault(u => u.Id == userId && u.Role == UserRole.Doctor && u.IsActive)
            ?? throw new InvalidOperationException("Doctor profile was not found for the signed-in user.");

        _doctorProfile = _doctorUser.DoctorProfile
            ?? throw new InvalidOperationException("DoctorProfile row is missing for the signed-in user.");
    }

    private void EnsureCareAssignment(int doctorUserId, int patientUserId, bool save = true)
    {
        if (doctorUserId <= 0 || patientUserId <= 0) return;

        EnsurePatientProfile(patientUserId);

        var exists = _db.DoctorPatientCares.Any(c =>
            c.DoctorUserId == doctorUserId && c.PatientUserId == patientUserId);
        if (exists) return;

        if (!_db.DoctorProfiles.Any(d => d.UserId == doctorUserId)) return;

        _db.DoctorPatientCares.Add(new DoctorPatientCare
        {
            DoctorUserId = doctorUserId,
            PatientUserId = patientUserId,
            AssignedAtUtc = DateTime.UtcNow
        });
        if (save) _db.SaveChanges();
    }

    /// <summary>
    /// PatientTestResults / consents / care links require a PatientProfiles row.
    /// Older users may exist without one - create a minimal profile when missing.
    /// </summary>
    private void EnsurePatientProfile(int patientUserId)
    {
        if (patientUserId <= 0) return;
        if (_db.PatientProfiles.Any(p => p.UserId == patientUserId)) return;

        var user = _db.Users.FirstOrDefault(u => u.Id == patientUserId && u.Role == UserRole.Patient);
        if (user == null) return;

        _db.PatientProfiles.Add(new PatientProfile
        {
            UserId = patientUserId,
            EmergencyContactName = "",
            EmergencyContactPhone = user.Phone ?? ""
        });
        _db.SaveChanges();
    }

    private IQueryable<LabTestRequest> LoadRequestQuery() =>
        _db.LabTestRequests
            .AsNoTracking()
            .AsSplitQuery()
            .Include(r => r.Samples)
            .Include(r => r.RequestItems)
            .Include(r => r.TimelineEvents);

    private User? LoadPatientUser(int id) =>
        _db.Users.AsNoTracking()
            .Include(u => u.PatientProfile)
            .FirstOrDefault(u => u.Id == id && u.Role == UserRole.Patient);

    private bool HasCareAssignment(int patientUserId) =>
        _db.DoctorPatientCares.AsNoTracking()
            .Any(c => c.PatientUserId == patientUserId && c.DoctorUserId == CurrentDoctorId);

    private bool HasResultConsent(int patientUserId) =>
        _db.ResultConsents.AsNoTracking()
            .Any(c => c.PatientUserId == patientUserId && c.DoctorUserId == CurrentDoctorId && c.RevokedAtUtc == null);

    private bool HasGrantedHistoryAccess(int patientUserId) =>
        _db.ConsentAccessRequests.AsNoTracking()
            .Any(c => c.PatientUserId == patientUserId
                      && c.DoctorUserId == CurrentDoctorId
                      && c.Status == "Granted");

    private bool HasPendingConsentRequest(int patientUserId) =>
        _db.ConsentAccessRequests.AsNoTracking()
            .Any(c => c.PatientUserId == patientUserId
                      && c.DoctorUserId == CurrentDoctorId
                      && c.Status == "Pending");

    private bool HasPublishedResults(int patientUserId) =>
        _db.PatientTestResults.AsNoTracking()
            .Any(r => r.PatientUserId == patientUserId && r.IsPublished);

    private List<DocPatient> MapPatients(List<User> users)
    {
        if (users.Count == 0) return new List<DocPatient>();

        var ids = users.Select(u => u.Id).ToList();
        var conditionRows = _db.PatientConditions.AsNoTracking()
            .Where(pc => ids.Contains(pc.UserId))
            .Select(pc => new { pc.UserId, pc.Condition.Name })
            .ToList()
            .GroupBy(x => x.UserId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.Name).ToList());
        var allergyRows = _db.PatientAllergies.AsNoTracking()
            .Where(pa => ids.Contains(pa.UserId))
            .Select(pa => new { pa.UserId, pa.Allergy.Name })
            .ToList()
            .GroupBy(x => x.UserId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.Name).ToList());
        var medicationRows = _db.PatientMedications.AsNoTracking()
            .Where(pm => ids.Contains(pm.UserId))
            .Select(pm => new { pm.UserId, pm.Medication.Name })
            .ToList()
            .GroupBy(x => x.UserId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.Name).ToList());
        var care = _db.DoctorPatientCares.AsNoTracking()
            .Where(c => c.DoctorUserId == CurrentDoctorId && ids.Contains(c.PatientUserId))
            .Select(c => c.PatientUserId).ToHashSet();
        var shared = _db.ResultConsents.AsNoTracking()
            .Where(c => c.DoctorUserId == CurrentDoctorId && ids.Contains(c.PatientUserId) && c.RevokedAtUtc == null)
            .Select(c => c.PatientUserId).ToHashSet();
        var granted = _db.ConsentAccessRequests.AsNoTracking()
            .Where(c => c.DoctorUserId == CurrentDoctorId && ids.Contains(c.PatientUserId) && c.Status == "Granted")
            .Select(c => c.PatientUserId).ToHashSet();
        var pending = _db.ConsentAccessRequests.AsNoTracking()
            .Where(c => c.DoctorUserId == CurrentDoctorId && ids.Contains(c.PatientUserId) && c.Status == "Pending")
            .Select(c => c.PatientUserId).ToHashSet();
        var published = _db.PatientTestResults.AsNoTracking()
            .Where(r => ids.Contains(r.PatientUserId) && r.IsPublished)
            .Select(r => r.PatientUserId).ToHashSet();

        return users.Select(u => BuildPatient(
            u,
            conditionRows.GetValueOrDefault(u.Id) ?? new List<string>(),
            allergyRows.GetValueOrDefault(u.Id) ?? new List<string>(),
            medicationRows.GetValueOrDefault(u.Id) ?? new List<string>(),
            care.Contains(u.Id),
            shared.Contains(u.Id),
            granted.Contains(u.Id),
            pending.Contains(u.Id),
            published.Contains(u.Id))).ToList();
    }

    private DocPatient? MapPatient(User? u)
    {
        if (u == null || u.Role != UserRole.Patient) return null;

        var conditions = _db.PatientConditions.AsNoTracking()
            .Where(pc => pc.UserId == u.Id)
            .Select(pc => pc.Condition.Name)
            .ToList();
        var allergies = _db.PatientAllergies.AsNoTracking()
            .Where(pa => pa.UserId == u.Id)
            .Select(pa => pa.Allergy.Name)
            .ToList();
        var medications = _db.PatientMedications.AsNoTracking()
            .Where(pm => pm.UserId == u.Id)
            .Select(pm => pm.Medication.Name)
            .ToList();

        return BuildPatient(
            u,
            conditions,
            allergies,
            medications,
            HasCareAssignment(u.Id),
            HasResultConsent(u.Id),
            HasGrantedHistoryAccess(u.Id),
            HasPendingConsentRequest(u.Id),
            HasPublishedResults(u.Id));
    }

    private DocPatient BuildPatient(
        User u,
        List<string> conditions,
        List<string> allergies,
        List<string> medications,
        bool hasCare,
        bool hasShared,
        bool historyGranted,
        bool pending,
        bool hasPublished)
    {
        var isMine = hasCare || historyGranted;
        var canOpen = isMine || hasShared;

        string consentStatus;
        if (hasShared)
            consentStatus = AccessStatus.Active;
        else if (pending)
            consentStatus = AccessStatus.Awaiting;
        else if (isMine && !hasPublished)
            consentStatus = AccessStatus.Active; // treating relationship; nothing to share yet
        else if (isMine)
            consentStatus = AccessStatus.Locked; // published results exist but not shared
        else
            consentStatus = AccessStatus.Locked;

        return new DocPatient
        {
            PatientId = u.Id,
            AssignedDoctorId = isMine ? CurrentDoctorId : 0,
            Name = u.FirstName,
            Surname = u.Surname,
            SaIdNumber = u.SAIdNumber,
            DateOfBirth = u.DateOfBirth,
            Cellphone = u.Phone,
            Email = u.Email,
            ConsentStatus = consentStatus,
            CanOpenRecord = canOpen,
            CreatedAt = u.CreatedAt,
            MustChangePassword = u.MustChangePassword,
            Conditions = canOpen ? conditions : new List<string>(),
            Allergies = canOpen ? allergies : new List<string>(),
            Medications = canOpen ? medications : new List<string>()
        };
    }

    private DocRequest MapRequest(LabTestRequest e)
    {
        var status = ToDoctorRequestStatus(e.RequestStatusId);
        var requestCancelled = status == DocRequestStatus.Cancelled;
        var items = e.RequestItems
            .OrderBy(i => i.RequestItemId)
            .Select(i => MapItem(i, e.TestRequestId, requestCancelled))
            .ToList();

        // Captured values stay hidden until a second technician verifies them.
        if (status == DocRequestStatus.Completed && items.Any(i => i.Status != ItemStatus.Verified))
            status = DocRequestStatus.InProgress;

        return new DocRequest
        {
            RequestId = e.TestRequestId,
            RequestNumber = e.RequestNumber,
            PatientId = e.PatientUserId,
            DoctorId = e.DoctorUserId,
            RequestDate = e.RequestDate,
            UpdatedAt = e.UpdatedAt,
            Status = status,
            IsActive = e.IsActive && !requestCancelled,
            UrgencyLevel = e.Urgency,
            ClinicalNotes = e.ClinicalNotes,
            CancellationReason = e.CancellationReason,
            CancelledAt = e.CancelledAt,
            CancelledBy = e.CancelledBy,
            ReleasedAt = e.ReleasedAt,
            LabCompletedAt = e.LabCompletedAt,
            ResultsReleasedAt = e.ResultsReleasedAt,
            AppointmentRequestedAt = e.AppointmentRequestedAt,
            AppointmentAt = e.AppointmentAt,
            ReleaseNote = e.ReleaseNote,
            ReleaseMode = e.ReleaseMode,
            Samples = e.Samples
                .OrderBy(s => s.SampleId)
                .Select(s => new DocSample
                {
                    SampleId = s.SampleId,
                    RequestId = e.TestRequestId,
                    Barcode = s.Barcode ?? "",
                    SampleType = s.SampleTypeName,
                    TubeColour = s.TubeColour ?? "",
                    StorageZone = ZoneForSample(e, s),
                    ReceivedAt = s.ReceivedAt
                })
                .ToList(),
            Items = items,
            Timeline = e.TimelineEvents
                .OrderBy(t => t.At)
                .ThenBy(t => t.EventId)
                .Select(t => new DocEvent
                {
                    EventId = t.EventId,
                    RequestId = e.TestRequestId,
                    At = t.At,
                    Label = t.Label,
                    By = t.ByName,
                    Detail = t.Detail
                })
                .ToList()
        };
    }

    private string ZoneForSample(LabTestRequest request, LabSample sample)
    {
        if (SpecimenStorage.IsKnown(sample.StorageLocation))
            return sample.StorageLocation!;

        var item = request.RequestItems.FirstOrDefault(i => i.SampleId == sample.SampleId);
        var test = item == null ? null : TestTypeOf(item.TestTypeId);
        return SpecimenStorage.ZoneFor(test?.TestName, test == null ? null : CategoryNameOf(test.CategoryId));
    }

    private static DocRequestItem MapItem(LabRequestItem i, int requestId, bool requestCancelled)
    {
        // Doctors (and anything they send to patients) only ever see peer-verified values.
        var verified = i.ProgressStatusId == StatusMapper.ProgressVerified;
        return new DocRequestItem
        {
            RequestItemId = i.RequestItemId,
            RequestId = requestId,
            TestTypeId = i.TestTypeId,
            SampleId = i.SampleId,
            Status = requestCancelled
                ? ItemStatus.Cancelled
                : ToDoctorItemStatus(i.ProgressStatusId),
            ResultValue = verified ? i.ResultValue : null,
            IsAbnormal = verified && i.IsAbnormal,
            Flag = verified ? i.Flag : null,
            TechnicianNotes = verified ? i.TechnicianNotes : null,
            PerformedBy = i.PerformedBy,
            VerifiedBy = i.VerifiedBy,
            CompletedAt = i.CompletedAt,
            VerifiedAt = i.VerifiedAt,
            ReleasedToPatientAt = i.ReleasedToPatientAt
        };
    }

    private void SyncMedicalHistory(
        int userId,
        List<string> conditions,
        List<string> allergies,
        List<string> medications)
    {
        var conditionNames = NormalizeCatalogue(conditions);
        var allergyNames = NormalizeCatalogue(allergies);
        var medicationNames = NormalizeCatalogue(medications);

        var existingConditions = _db.PatientConditions.Where(x => x.UserId == userId).ToList();
        _db.PatientConditions.RemoveRange(existingConditions);
        foreach (var name in conditionNames)
        {
            var id = _db.MedicalConditions
                .Where(c => !c.IsArchived && c.Name == name)
                .Select(c => c.Id)
                .FirstOrDefault();
            if (id > 0)
                _db.PatientConditions.Add(new PatientCondition { UserId = userId, ConditionId = id });
        }

        var existingAllergies = _db.PatientAllergies.Where(x => x.UserId == userId).ToList();
        _db.PatientAllergies.RemoveRange(existingAllergies);
        foreach (var name in allergyNames)
        {
            var id = _db.Allergies
                .Where(a => !a.IsArchived && a.Name == name)
                .Select(a => a.Id)
                .FirstOrDefault();
            if (id > 0)
                _db.PatientAllergies.Add(new PatientAllergy { UserId = userId, AllergyId = id });
        }

        var existingMeds = _db.PatientMedications.Where(x => x.UserId == userId).ToList();
        _db.PatientMedications.RemoveRange(existingMeds);
        foreach (var name in medicationNames)
        {
            var id = _db.Medications
                .Where(m => !m.IsArchived && m.Name == name)
                .Select(m => m.Id)
                .FirstOrDefault();
            if (id > 0)
                _db.PatientMedications.Add(new PatientMedication { UserId = userId, MedicationId = id });
        }
    }

    private static List<string> NormalizeCatalogue(IEnumerable<string>? values) =>
        (values ?? Enumerable.Empty<string>())
            .Select(v => (v ?? "").Trim())
            .Where(v => v.Length > 0 &&
                        !v.Equals(AdminCatalogues.None, StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    private static string DeriveUsername(string? email, string? name, string? surname)
    {
        var baseName = (email ?? "").Split('@')[0].Trim();
        if (string.IsNullOrWhiteSpace(baseName))
            baseName = $"{name}{surname}".Replace(" ", "");
        if (string.IsNullOrWhiteSpace(baseName))
            baseName = "patient";
        if (baseName.Length > 40) baseName = baseName[..40];
        return baseName + DateTime.UtcNow.ToString("HHmmss");
    }

    private static string GenerateTempPassword()
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789!@#$";
        var rng = Random.Shared;
        return new string(Enumerable.Range(0, 12).Select(_ => chars[rng.Next(chars.Length)]).ToArray()) + "A1!";
    }

    /// <summary>
    /// Records one patient notice for a release or consent request. A later
    /// sign-in shows it once; repeating the same event does not add another.
    /// </summary>
    private void RaisePatientNotice(int userId, string sourceKey)
    {
        if (userId <= 0 || string.IsNullOrWhiteSpace(sourceKey))
            return;
        if (_db.UserNotices.Any(n => n.UserId == userId && n.SourceKey == sourceKey))
            return;

        _db.UserNotices.Add(new UserNotice
        {
            UserId = userId,
            SourceKey = sourceKey,
            CreatedAtUtc = DateTime.UtcNow
        });
        try
        {
            _db.SaveChanges();
        }
        catch (DbUpdateException)
        {
            foreach (var entry in _db.ChangeTracker.Entries<UserNotice>()
                         .Where(e => e.State == EntityState.Added))
                entry.State = EntityState.Detached;
        }
    }
}
