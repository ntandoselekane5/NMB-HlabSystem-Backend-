// ============================================================
//  DoctorData.cs  -  Doctor domain models + status vocabulary.
//  Persistence is IDoctorWorkflowService / EF Core (shared lab tables).
// ============================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace NMB_HlabSystem_Backend_.Doctor
{
    public static class RequestStatus
    {
        public const string Submitted = "Submitted";
        public const string SamplesReceived = "SamplesReceived";
        public const string InProgress = "InProgress";
        public const string Completed = "Completed";
        public const string Released = "Released";
        public const string Cancelled = "Cancelled";

        public static readonly string[] Lifecycle =
        {
            Submitted, SamplesReceived, InProgress, Completed, Released
        };

        public static string Label(string? status) => status switch
        {
            Submitted => "Submitted",
            SamplesReceived => "Samples Received",
            InProgress => "In Progress",
            Completed => "Completed",
            Released => "Released by Doctor",
            Cancelled => "Cancelled",
            _ => status ?? "Unknown"
        };

        public static string ShortLabel(string? status) => status switch
        {
            SamplesReceived => "Samples Received",
            InProgress => "In Progress",
            Released => "Released",
            _ => Label(status)
        };

        /// <summary>Row label. An appointment request is not a release of the result numbers.</summary>
        public static string Outcome(string? status, string? releaseMode) =>
            status == Released && string.Equals(releaseMode, "appointment", StringComparison.OrdinalIgnoreCase)
                ? "Appointment Requested"
                : ShortLabel(status);

        /// <summary>
        /// Completed is only the state when results have just arrived from the technician.
        /// After a clinical action the chip lists those actions in the order they happened,
        /// and Completed is not combined with them.
        /// </summary>
        public static string ActionHistory(
            string? status,
            DateTime? labCompletedAt,
            DateTime? resultsReleasedAt,
            DateTime? appointmentRequestedAt)
        {
            _ = labCompletedAt;
            var marks = new List<(DateTime At, int Tie, string Label)>();
            if (resultsReleasedAt.HasValue)
                marks.Add((resultsReleasedAt.Value, 1, "Released"));
            if (appointmentRequestedAt.HasValue)
                marks.Add((appointmentRequestedAt.Value, 2, "Appointment Requested"));

            if (marks.Count == 0)
                return ShortLabel(status);

            return string.Join(" / ", marks
                .OrderBy(m => m.At)
                .ThenBy(m => m.Tie)
                .Select(m => m.Label));
        }

        public static string Tone(string? status) => status switch
        {
            Submitted => "pending",
            SamplesReceived => "info",
            InProgress => "progress",
            Completed => "ready",
            Released => "ok",
            Cancelled => "danger",
            _ => "muted"
        };

        public static string Meaning(string? status) => status switch
        {
            Submitted => "Waiting for the laboratory to receive your samples.",
            SamplesReceived => "The lab has logged your samples and they are queued for testing.",
            InProgress => "A technician is running one or more of the requested tests.",
            Completed => "All results are captured and verified - ready for you to review and release.",
            Released => "Results have been made available to the patient.",
            Cancelled => "This request was cancelled and will not be processed.",
            _ => ""
        };

        public static bool CanCancel(string? status) =>
            status == Submitted || status == SamplesReceived;

        public static bool CanRelease(string? status) => status == Completed;
    }

    public static class ItemStatus
    {
        public const string Submitted = "Submitted";
        public const string InProgress = "InProgress";
        public const string Completed = "Completed";
        public const string Verified = "Verified";
        public const string ToBeReviewed = "ToBeReviewed";
        public const string Cancelled = "Cancelled";

        public static string Label(string? s) => s switch
        {
            InProgress => "In Progress",
            ToBeReviewed => "To Be Reviewed",
            Cancelled => "Cancelled",
            _ => s ?? "Unknown"
        };

        public static string Tone(string? s) => s switch
        {
            Submitted => "pending",
            InProgress => "progress",
            Completed => "ready",
            Verified => "ok",
            ToBeReviewed => "warn",
            Cancelled => "danger",
            _ => "muted"
        };
    }

    public static class AccessStatus
    {
        public const string Active = "Active";
        public const string Awaiting = "Awaiting";
        public const string Locked = "Locked";

        public static string Label(string? s) => s switch
        {
            Active => "Access Active",
            Awaiting => "Awaiting Consent",
            Locked => "Locked File",
            _ => "Unknown"
        };

        public static string Tone(string? s) => s switch
        {
            Active => "ok",
            Awaiting => "warn",
            Locked => "muted",
            _ => "muted"
        };
    }

    public static class Urgency
    {
        public const string Routine = "Routine";
        public const string Urgent = "Urgent";
        public const string Stat = "Stat";

        public static string Label(string? u) => u == Stat ? "STAT" : (u ?? Routine);
        public static string Tone(string? u) => u switch
        {
            Stat => "danger",
            Urgent => "warn",
            _ => "muted"
        };
    }

    public class DocPatient
    {
        public int PatientId { get; set; }
        public int AssignedDoctorId { get; set; }
        public string Name { get; set; } = "";
        public string Surname { get; set; } = "";
        public string SaIdNumber { get; set; } = "";
        public DateTime DateOfBirth { get; set; }
        public string Cellphone { get; set; } = "";
        public string Email { get; set; } = "";
        public List<string> Conditions { get; set; } = new();
        public List<string> Allergies { get; set; } = new();
        public List<string> Medications { get; set; } = new();
        public DateTime CreatedAt { get; set; } = DateTime.Now;

        /// <summary>
        /// Derived from ResultConsent + doctor order history (not a patient-file column).
        /// </summary>
        public string ConsentStatus { get; set; } = AccessStatus.Active;
        public bool MustChangePassword { get; set; }
        public string? TempPassword { get; set; }

        /// <summary>
        /// Clinical file + ordering. Shared portal results still require ResultConsent
        /// (see ResultAccessService); own LabTestRequest results are always visible.
        /// </summary>
        public bool CanOpenRecord { get; set; } = true;

        public string FullName => $"{Name} {Surname}".Trim();
        public string Initials =>
            $"{(Name.Length > 0 ? Name[0] : ' ')}{(Surname.Length > 0 ? Surname[0] : ' ')}".Trim().ToUpperInvariant();

        public int Age
        {
            get
            {
                var today = DateTime.Today;
                var age = today.Year - DateOfBirth.Year;
                if (DateOfBirth.Date > today.AddYears(-age)) age--;
                return age < 0 ? 0 : age;
            }
        }

        public bool HasClinicalFlags => Conditions.Any() || Allergies.Any() || Medications.Any();
    }

    /// <summary>One clinical catalogue heading and the items a doctor can record under it.</summary>
    public class ClinicalCatalogueGroup
    {
        public string Category { get; set; } = "";
        public List<string> Items { get; set; } = new();
    }

    /// <summary>View model for the hierarchical clinical-background picker.</summary>
    public class ClinicalPicker
    {
        public string Field { get; set; } = "";
        public string Label { get; set; } = "";
        public string Placeholder { get; set; } = "Add…";
        public string EmptyText { get; set; } = "Nothing selected yet.";
        public string Help { get; set; } = "";
        public IReadOnlyList<ClinicalCatalogueGroup> Groups { get; set; } = Array.Empty<ClinicalCatalogueGroup>();
        public IReadOnlyList<string> Selected { get; set; } = Array.Empty<string>();

        /// <summary>Search box, category tabs, and checkbox rows instead of one long dropdown.</summary>
        public bool Searchable { get; set; }

        public string AllLabel { get; set; } = "All";
        public string CountLabel { get; set; } = "Selected";
        public string NoMatchText { get; set; } = "No matches.";
    }

    public class DocTestCategory
    {
        public int CategoryId { get; set; }
        public string Name { get; set; } = "";
        public string Description { get; set; } = "";
    }

    public class DocTestType
    {
        public int TestTypeId { get; set; }
        public int CategoryId { get; set; }
        public string TestName { get; set; } = "";
        public string SampleType { get; set; } = "";
        public string TubeColour { get; set; } = "";
        public string Unit { get; set; } = "";
        public double RefLow { get; set; }
        public double RefHigh { get; set; }
        public int TurnaroundMinutes { get; set; }

        public string RefRange =>
            $"{RefLow.ToString("0.##", CultureInfo.InvariantCulture)} – {RefHigh.ToString("0.##", CultureInfo.InvariantCulture)}";

        public string Turnaround => TurnaroundMinutes >= 60
            ? $"{TurnaroundMinutes / 60}h {(TurnaroundMinutes % 60 == 0 ? "" : (TurnaroundMinutes % 60) + "m")}".Trim()
            : $"{TurnaroundMinutes}m";
    }

    public class DocSample
    {
        public int SampleId { get; set; }
        public int RequestId { get; set; }
        public string Barcode { get; set; } = "";
        public string SampleType { get; set; } = "";
        public string TubeColour { get; set; } = "";
        public string StorageZone { get; set; } = "";
        public DateTime? ReceivedAt { get; set; }
    }

    public class DocRequestItem
    {
        public int RequestItemId { get; set; }
        public int RequestId { get; set; }
        public int TestTypeId { get; set; }
        public int? SampleId { get; set; }
        public string Status { get; set; } = ItemStatus.Submitted;
        public string? ResultValue { get; set; }
        public bool IsAbnormal { get; set; }
        public string? Flag { get; set; }
        public string? TechnicianNotes { get; set; }
        public string? PerformedBy { get; set; }
        public string? VerifiedBy { get; set; }
        public DateTime? CompletedAt { get; set; }
        public DateTime? VerifiedAt { get; set; }
        public DateTime? ReleasedToPatientAt { get; set; }

        public bool HasResult => !string.IsNullOrWhiteSpace(ResultValue);
        public bool ReleasedToPatient => ReleasedToPatientAt.HasValue;

        /// <summary>A verified result the doctor has not e-mailed yet.</summary>
        public bool CanSend => HasResult && !ReleasedToPatient;
    }

    /// <summary>A published result the patient has shared with the current doctor.</summary>
    public class DocSharedResult
    {
        public int ResultId { get; set; }
        public string TestName { get; set; } = "";
        public string Category { get; set; } = "";
        public DateTime ResultDate { get; set; }
        public DateTime SharedAt { get; set; }
        public string? Value { get; set; }
        public string Unit { get; set; } = "";
        public string RefRange { get; set; } = "";
        public bool IsAbnormal { get; set; }
        public string? RequestNumber { get; set; }
        public string? OrderedBy { get; set; }
    }

    /// <summary>A published result this doctor is not allowed to open. Values are never loaded.</summary>
    public class DocRestrictedResult
    {
        public int ResultId { get; set; }
        public string TestName { get; set; } = "";
        public string Category { get; set; } = "";
        public DateTime ResultDate { get; set; }
        public string? RequestNumber { get; set; }
    }

    public class DocEvent
    {
        public int EventId { get; set; }
        public int RequestId { get; set; }
        public DateTime At { get; set; }
        public string Label { get; set; } = "";
        public string? By { get; set; }
        public string? Detail { get; set; }
    }

    public class DocRequest
    {
        public int RequestId { get; set; }
        public string RequestNumber { get; set; } = "";
        public int PatientId { get; set; }
        public int DoctorId { get; set; }
        public DateTime RequestDate { get; set; }
        public DateTime UpdatedAt { get; set; }
        public string Status { get; set; } = RequestStatus.Submitted;
        public string UrgencyLevel { get; set; } = Urgency.Routine;
        public string? ClinicalNotes { get; set; }
        public List<DocSample> Samples { get; set; } = new();
        public List<DocRequestItem> Items { get; set; } = new();
        public List<DocEvent> Timeline { get; set; } = new();

        public string? CancellationReason { get; set; }
        public DateTime? CancelledAt { get; set; }
        public string? CancelledBy { get; set; }

        public DateTime? ReleasedAt { get; set; }
        public DateTime? LabCompletedAt { get; set; }
        public DateTime? ResultsReleasedAt { get; set; }
        public DateTime? AppointmentRequestedAt { get; set; }
        public DateTime? AppointmentAt { get; set; }
        public string? ReleaseNote { get; set; }
        public string? ReleaseMode { get; set; }

        /// <summary>Status chip that keeps the order of completion, release, and appointment.</summary>
        public string ActionStatus => RequestStatus.ActionHistory(Status, LabCompletedAt, ResultsReleasedAt, AppointmentRequestedAt);

        public bool IsActive { get; set; } = true;

        /// <summary>Cancelled requests are historical reference only: nothing on them can be changed or sent.</summary>
        public bool IsReadOnly => !IsActive || Status == RequestStatus.Cancelled;

        public int AbnormalCount => Items.Count(i => i.IsAbnormal);
        public bool HasAbnormal => AbnormalCount > 0;
        public int ResultedCount => Items.Count(i => i.HasResult);
        public bool IsInterim => !IsReadOnly && ResultedCount > 0 && ResultedCount < Items.Count;

        /// <summary>Every test still on the request has already been e-mailed to the patient.</summary>
        public bool AllTestsEmailed
        {
            get
            {
                var open = Items.Where(i => i.Status != ItemStatus.Cancelled).ToList();
                return open.Count > 0 && open.All(i => i.ReleasedToPatient);
            }
        }

        /// <summary>
        /// At least one verified test can still be e-mailed.
        /// Hidden once the doctor has e-mailed every test on the request.
        /// </summary>
        public bool CanNotify => !IsReadOnly && !AllTestsEmailed && Items.Any(i => i.CanSend);
    }

    public class DocAlert
    {
        public int RequestId { get; set; }
        public int RequestItemId { get; set; }
        public int TestTypeId { get; set; }
        public string RequestNumber { get; set; } = "";
        public int PatientId { get; set; }
        public string PatientName { get; set; } = "";
        public string TestName { get; set; } = "";
        public string Value { get; set; } = "";
        public string Unit { get; set; } = "";
        public string RefRange { get; set; } = "";
        public string Flag { get; set; } = "";
        public string CategoryName { get; set; } = "";
        public string UrgencyLevel { get; set; } = Urgency.Routine;
        public string RequestStatusKey { get; set; } = "";
        public bool CanNotify { get; set; }
        public bool AllTestsEmailed { get; set; }
        public DateTime At { get; set; }
        public string PatientSaId { get; set; } = "";
        public string TechnicianNotes { get; set; } = "";
        public bool IsCritical => Flag == "Critical";
    }

    /// <summary>A colleague asked the primary doctor for medical-history access.</summary>
    public class DocAccessRequest
    {
        public int RequestId { get; set; }
        public int PatientId { get; set; }
        public string PatientName { get; set; } = "";
        public string RequestingDoctor { get; set; } = "";
        public DateTime RequestedAt { get; set; }
    }

    /// <summary>One row in the doctor notification bell. Unread abnormal rows drive the badge.</summary>
    public class DocNotice
    {
        public string Key { get; set; } = "";
        public string Title { get; set; } = "";
        public string Meta { get; set; } = "";
        public int RequestId { get; set; }
        public int? RequestItemId { get; set; }
        public bool IsAbnormal { get; set; }
        public bool IsRead { get; set; }
        public DateTime At { get; set; }
    }

    public class DocNotificationSnapshot
    {
        public List<DocNotice> Notices { get; set; } = new();
        public int UnreadCount { get; set; }
        public int AbnormalUnreadCount { get; set; }
    }
}
