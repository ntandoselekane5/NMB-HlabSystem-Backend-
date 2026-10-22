// ============================================================
//  ViewModels.cs  -  NMB_HLabSys (VIEWS)
//  All view models for the LabTechnician subsystem.
//  No EF attributes. No model references.
// ============================================================
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Reflection;
using NMB_HlabSystem_Backend_.Models;
using NMB_HlabSystem_Backend_.Services;

namespace NMB_HlabSystem_Backend_.ViewModels
{
    /// <summary>
    /// Reference ranges are lab data, not localised text. Rendering them under the machine's
    /// en-ZA culture would print "4,5" and break the client-side range check that reads these
    /// values back with parseFloat.
    /// </summary>
    public static class NumericDisplay
    {
        public static string Invariant(double value) =>
            value.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    public class ChangePasswordViewModel
    {
        [Required(ErrorMessage = "Enter your current password.")]
        [DataType(DataType.Password)]
        [Display(Name = "Current password")]
        public string CurrentPassword { get; set; } = "";

        [Required(ErrorMessage = "Enter a new password.")]
        [StringLength(64, MinimumLength = 8, ErrorMessage = "Your new password must be at least 8 characters.")]
        [RegularExpression(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^A-Za-z0-9]).+$",
            ErrorMessage = "Include uppercase, lowercase, a number, and a special character.")]
        [DataType(DataType.Password)]
        [Display(Name = "New password")]
        public string NewPassword { get; set; } = "";

        [Required(ErrorMessage = "Re-type your new password.")]
        [Compare(nameof(NewPassword), ErrorMessage = "The two passwords do not match.")]
        [DataType(DataType.Password)]
        [Display(Name = "Confirm new password")]
        public string ConfirmPassword { get; set; } = "";
    }

    /// <summary>A photograph of a piece of bench equipment or a reagent the technician must lay out.</summary>
    public class EquipmentImageViewModel
    {
        public string FileName { get; set; } = "";
        public string Name { get; set; } = "";
        public string Purpose { get; set; } = "";
        public string Url => "~/pic/" + FileName;
    }

    /// <summary>
    /// Maps the reference photographs in wwwroot/pic onto the test categories they apply to, so a
    /// technician setting up the bench can see the actual reagents and consumables to fetch.
    /// </summary>
    public static class TestEquipment
    {
        private static readonly EquipmentImageViewModel SampleCups = new()
        {
            FileName = "900020_full.webp",
            Name = "Analyser sample cups",
            Purpose = "Load the aliquot for the analyser"
        };

        private static readonly EquipmentImageViewModel FieldStain = new()
        {
            FileName = "HAE101-A-Field-Stain-A.jpg",
            Name = "Field Stain A",
            Purpose = "Stain the blood film before microscopy"
        };

        private static readonly EquipmentImageViewModel Controls = new()
        {
            FileName = "Streck-Para-Extend-2.png",
            Name = "Streck Para 12 controls",
            Purpose = "Run the control set before patient samples"
        };

        private static readonly EquipmentImageViewModel CoverGlass = new()
        {
            FileName = "yyd2ex2mpxlkdqrvla9p_2400x2400.webp",
            Name = "Cover glass 24×24mm",
            Purpose = "Mount the slide for the microscope"
        };

        private static readonly EquipmentImageViewModel Diluent = new()
        {
            FileName = "BioThema_Diluent-C-scaled-1.avif",
            Name = "Diluent C",
            Purpose = "Dilute the sample to the working concentration"
        };

        /// <summary>The bench setup for a test, keyed on its category.</summary>
        public static List<EquipmentImageViewModel> ForCategory(string? category) =>
            (category ?? "").ToLowerInvariant() switch
            {
                "haematology" => new() { SampleCups, Controls, FieldStain, CoverGlass },
                "coagulation" => new() { SampleCups, Controls, Diluent },
                "biochemistry" => new() { SampleCups, Diluent, Controls },
                "microbiology" => new() { SampleCups, CoverGlass, FieldStain },
                _ => new() { SampleCups, Controls }
            };
    }

    public class LabDashboardViewModel
    {
        public int SelectedByTechnician { get; set; }
        public int WaitingToBeSelected { get; set; }
        public int AwaitingSampleReceipt { get; set; }
        public int AwaitingSelection { get; set; }
        public int BlockedByStock { get; set; }
        public List<string> QualifiedTestTypes { get; set; } = new();
        public int WaitingToBeVerified { get; set; }
        public int WaitingToBeReviewed { get; set; }
        public int UrgentTests { get; set; }
        public int OverdueTests { get; set; }
        public int NearingLimit { get; set; }

        // Notifications
        public List<NotificationViewModel> RecentNotifications { get; set; } = new();
        public int UnreadNotificationCount { get; set; }

        // Consumables
        public List<ConsumableInventoryViewModel> CriticalConsumables { get; set; } = new();

        // Chart series
        public List<ChartSliceViewModel> PipelineBreakdown { get; set; } = new();
        public List<ChartSliceViewModel> UrgencyMix { get; set; } = new();
        public List<ChartSliceViewModel> WorkloadByTestType { get; set; } = new();
        public List<ChartSliceViewModel> WeeklyThroughput { get; set; } = new();
    }

    /// <summary>One labelled data point on a dashboard chart.</summary>
    public class ChartSliceViewModel
    {
        public string Label { get; set; } = "";
        public int Value { get; set; }
    }

    #region Technician reports

    /// <summary>Tests a technician completed inside a date range, grouped by test category.</summary>
    public class ProductivityReportViewModel
    {
        public string TechnicianName { get; set; } = "";
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public List<ReportCategoryViewModel> Categories { get; set; } = new();

        public int TotalTests => Categories.Sum(c => c.Tests.Count);
        public int VerifiedCount => Categories.Sum(c => c.Tests.Count(t => t.Status == "Verified"));
        public int AwaitingVerificationCount => Categories.Sum(c => c.Tests.Count(t => t.Status == "Captured"));
        public int ToBeReviewedCount => Categories.Sum(c => c.Tests.Count(t => t.Status == "To Be Reviewed"));
    }

    public class ReportCategoryViewModel
    {
        public string CategoryName { get; set; } = "";
        public List<ReportLineViewModel> Tests { get; set; } = new();
    }

    public class ReportLineViewModel
    {
        public string RequestNumber { get; set; } = "";
        public string PatientName { get; set; } = "";
        public string TestName { get; set; } = "";
        public string ResultValue { get; set; } = "";
        public DateTime? CompletedAt { get; set; }
        public string Status { get; set; } = "";
        public string Urgency { get; set; } = "";
        public string VerifiedBy { get; set; } = "";
    }

    #endregion

    public class ResultCaptureViewModel
    {
        public int TestRequestId { get; set; }
        public string RequestNumber { get; set; } = "";
        public string PatientName { get; set; } = "";
        public string TestName { get; set; } = "";
        public string UnitOfMeasurement { get; set; } = "";
        public double MinNormalRange { get; set; }
        public double MaxNormalRange { get; set; }
        public string MinNormalDisplay => NumericDisplay.Invariant(MinNormalRange);
        public string MaxNormalDisplay => NumericDisplay.Invariant(MaxNormalRange);
        public string ClinicalNotes { get; set; } = "";
        public bool IsOverdue { get; set; }

        public List<string> MedicalConditions { get; set; } = new();
        public List<string> Allergies { get; set; } = new();
        public List<string> CurrentMedications { get; set; } = new();

        public PatientContextViewModel Patient { get; set; } = new();
        public string Category { get; set; } = "";
        public int TurnaroundMinutes { get; set; }
        public string TurnaroundDisplay => RequestTestLineViewModel.FormatMinutes(TurnaroundMinutes);
        public System.DateTime? DueDate { get; set; }

        // Required consumables for this test
        public List<ConsumableRequirementViewModel> RequiredConsumables { get; set; } = new();

        /// <summary>Bench setup defined by the lab manager for this test.</summary>
        public List<EquipmentImageViewModel> Equipment { get; set; } = new();

        // Previous data for recapture
        public string? PreviousResultData { get; set; }
        public string? PreviousTechnicianNotes { get; set; }
        public bool IsRecapture { get; set; }

        [Required(ErrorMessage = "Result value is required.")]
        [RegularExpression(@"^-?\d+([.,]\d+)?$", ErrorMessage = "Enter a numeric result value.")]
        public string? ResultData { get; set; }
        [MaxLength(500, ErrorMessage = "Technician notes cannot be longer than 500 characters.")]
        public string? TechnicianNotes { get; set; }
    }

    public class ResultVerificationViewModel
    {
        public int TestResultId { get; set; }
        public string? RequestNumber { get; set; }
        public string? PatientName { get; set; }
        public string? TestName { get; set; }
        public string? CapturedByTechnician { get; set; }
        public string? ResultData { get; set; }
        public double MinNormalRange { get; set; }
        public double MaxNormalRange { get; set; }
        public string MinNormalDisplay => NumericDisplay.Invariant(MinNormalRange);
        public string MaxNormalDisplay => NumericDisplay.Invariant(MaxNormalRange);
        public string? UnitOfMeasurement { get; set; }
        public bool IsOutOfRange { get; set; }

        public string TechnicianNotes { get; set; } = "";
        public System.DateTime? CapturedAt { get; set; }
        public int AttemptNumber { get; set; } = 1;
        public bool IsOwnResult { get; set; }

        /// <summary>The clinical picture the capturing technician worked from.</summary>
        public PatientContextViewModel CapturedContext { get; set; } = new();
        public List<ResultAttemptViewModel> AttemptHistory { get; set; } = new();
    }

    // ── Notification ViewModels ────────────────────────────

    public class NotificationViewModel
    {
        public int NotificationId { get; set; }
        public string Title { get; set; } = "";
        public string Message { get; set; } = "";
        public string NotificationType { get; set; } = "";  // "Urgent", "TAT", "Overdue", "Rejection"
        public System.DateTime CreatedAt { get; set; }
        public bool IsRead { get; set; }
        public int? RelatedTestRequestId { get; set; }
        public int? RelatedTestResultId { get; set; }

        public string TypeBadgeClass
        {
            get => NotificationType switch
            {
                "Urgent" => "badge bg-danger",
                "TAT" => "badge bg-warning text-dark",
                "Overdue" => "badge bg-danger",
                "Rejection" => "badge bg-warning text-dark",
                _ => "badge bg-secondary"
            };
        }
    }

    public class NotificationCenterViewModel
    {
        public List<NotificationViewModel> Notifications { get; set; } = new();
        public int UnreadCount { get; set; }
    }

    // ── Consumable ViewModels ──────────────────────────────

    public class ConsumableInventoryViewModel
    {
        public int ConsumableId { get; set; }
        public string ConsumableName { get; set; } = "";
        public string Unit { get; set; } = "";
        public int QuantityInStock { get; set; }
        public int MinimumThreshold { get; set; }
        public bool IsLow => QuantityInStock <= MinimumThreshold;
    }

    public class ConsumableRequirementViewModel
    {
        public int RequirementId { get; set; }
        public int TestTypeId { get; set; }
        public string TestName { get; set; } = "";
        public int ConsumableId { get; set; }
        public string ConsumableName { get; set; } = "";
        public int QuantityRequired { get; set; }
        public string Unit { get; set; } = "";
        public int AvailableQuantity { get; set; }
        public bool IsSufficientStock => AvailableQuantity >= QuantityRequired;
    }

    public class ConsumableTrackingViewModel
    {
        public int TestTypeId { get; set; }
        public string TestName { get; set; } = "";
        public List<ConsumableRequirementViewModel> Requirements { get; set; } = new();
        public bool AllConsumablesAvailable { get; set; }
    }

    // ── Filtering & Recapture ViewModels ───────────────────

    public class RejectionHistoryViewModel
    {
        public int RejectionLogId { get; set; }
        public int TestResultId { get; set; }
        public int TestRequestId { get; set; }
        public string RequestNumber { get; set; } = "";
        public string PatientName { get; set; } = "";
        public string TestName { get; set; } = "";
        public string RejectedBy { get; set; } = "";
        public string RejectionNotes { get; set; } = "";
        public string PreviousResultData { get; set; } = "";
        public string PreviousTechnicianNotes { get; set; } = "";
        public System.DateTime RejectedAt { get; set; }
        public bool CanRecapture { get; set; } = true;

        // Full context so the recapture queue can be reviewed without opening the form
        public PatientContextViewModel Patient { get; set; } = new();
        public string Category { get; set; } = "";
        public string Urgency { get; set; } = "";
        public System.DateTime? DueDate { get; set; }
        public bool IsOverdue => DueDate.HasValue && DueDate.Value < System.DateTime.Now;
        public string OriginalCapturedBy { get; set; } = "";
        public System.DateTime? OriginalCapturedAt { get; set; }
        public string VerificationNotes { get; set; } = "";
        public string OriginalResultData { get; set; } = "";
        public string OriginalTechnicianNotes { get; set; } = "";
        public string NormalRange { get; set; } = "";
        public int TurnaroundMinutes { get; set; }
        public string TurnaroundDisplay => RequestTestLineViewModel.FormatMinutes(TurnaroundMinutes);
        public List<ResultAttemptViewModel> AttemptHistory { get; set; } = new();
        public List<ConsumableRequirementViewModel> Consumables { get; set; } = new();
        public bool ConsumablesAvailable => Consumables.TrueForAll(c => c.IsSufficientStock);
    }

    public class RecaptureFormViewModel
    {
        public int TestResultId { get; set; }
        public int TestRequestId { get; set; }
        public string RequestNumber { get; set; } = "";
        public string PatientName { get; set; } = "";
        public string TestName { get; set; } = "";
        public string UnitOfMeasurement { get; set; } = "";
        public double MinNormalRange { get; set; }
        public double MaxNormalRange { get; set; }
        public string MinNormalDisplay => NumericDisplay.Invariant(MinNormalRange);
        public string MaxNormalDisplay => NumericDisplay.Invariant(MaxNormalRange);
        public string ClinicalNotes { get; set; } = "";

        // Previous rejection context
        public string RejectedBy { get; set; } = "";
        public string RejectionNotes { get; set; } = "";
        public System.DateTime? RejectedAt { get; set; }
        public string PreviousResultData { get; set; } = "";
        public string PreviousTechnicianNotes { get; set; } = "";
        public string PreviousCapturedBy { get; set; } = "";
        public System.DateTime? PreviousCapturedAt { get; set; }

        // New capture data
        [Required(ErrorMessage = "New result value is required.")]
        [RegularExpression(@"^-?\d+([.,]\d+)?$", ErrorMessage = "Enter a numeric result value.")]
        public string? NewResultData { get; set; }
        [MaxLength(500, ErrorMessage = "Technician notes cannot be longer than 500 characters.")]
        public string? NewTechnicianNotes { get; set; }

        public List<string> MedicalConditions { get; set; } = new();
        public List<string> Allergies { get; set; } = new();
        public List<string> CurrentMedications { get; set; } = new();

        /// <summary>Patient picture exactly as the original capturing technician saw it.</summary>
        public PatientContextViewModel OriginalContext { get; set; } = new();
        public List<ResultAttemptViewModel> AttemptHistory { get; set; } = new();
        public List<ConsumableRequirementViewModel> RequiredConsumables { get; set; } = new();
        public string SampleBarcode { get; set; } = "";
        public string SampleType { get; set; } = "";
        public string StorageLocation { get; set; } = "";
        public string Urgency { get; set; } = "";
        public string Category { get; set; } = "";
        public System.DateTime? DueDate { get; set; }
        public int TurnaroundMinutes { get; set; }
        public string TurnaroundDisplay => RequestTestLineViewModel.FormatMinutes(TurnaroundMinutes);

        /// <summary>Bench setup defined by the lab manager for this test.</summary>
        public List<EquipmentImageViewModel> Equipment { get; set; } = new();
    }

    public class TableFilterViewModel
    {
        public string? SearchTerm { get; set; }
        public string? UrgencyFilter { get; set; }  // "STAT", "Urgent", "Routine"
        public string? StatusFilter { get; set; }
        public string? CategoryFilter { get; set; }

        /// <summary>Exact request number, for looking up one request rather than searching.</summary>
        public string? RequestNumberFilter { get; set; }

        /// <summary>Due-time window: overdue, nearing, 2h, today or 48h.</summary>
        public string? DueWindowFilter { get; set; }

        public System.DateTime? FromDate { get; set; }
        public System.DateTime? ToDate { get; set; }
        public string? SortBy { get; set; } = "CreatedDate";
        public string? SortOrder { get; set; } = "desc";

        public List<string> AvailableUrgencies { get; } = new() { "STAT", "Urgent", "Routine" };
        public List<string> AvailableStatuses { get; set; } = new();
        public List<string> AvailableCategories { get; set; } = new();
        public List<string> AvailableRequestNumbers { get; set; } = new();
    }

    public class FilteredTestListViewModel
    {
        public List<TestListItemViewModel> Tests { get; set; } = new();
        public TableFilterViewModel CurrentFilter { get; set; } = new();
        public int TotalCount { get; set; }
        public int FilteredCount { get; set; }
    }

    public class TestListItemViewModel
    {
        public int TestRequestId { get; set; }
        public string RequestNumber { get; set; } = "";
        public string PatientName { get; set; } = "";
        public string TestName { get; set; } = "";
        public string Urgency { get; set; } = "";
        public string Status { get; set; } = "";
        public string Category { get; set; } = "";
        public System.DateTime? DueDate { get; set; }
        public System.DateTime RequestDate { get; set; }
        public bool IsOverdue { get; set; }
        public string ItemStatus { get; set; } = "";
        /// <summary>Receive, Select, Capture, Recapture, Verify, or None.</summary>
        public string Action { get; set; } = "None";
        public int? ResultId { get; set; }
        public string? LockReason { get; set; }
    }
    // ── Technician queue ViewModels ────────────────────────

    /// <summary>Patient picture shown to a technician before and during processing.</summary>
    public class PatientContextViewModel
    {
        public string PatientName { get; set; } = "";
        public string PatientNumber { get; set; } = "";
        public int Age { get; set; }
        public string Gender { get; set; } = "";
        public string RequestingDoctor { get; set; } = "";
        public string ClinicalNotes { get; set; } = "";
        public List<string> Allergies { get; set; } = new();
        public List<string> CurrentMedications { get; set; } = new();
        public List<string> MedicalConditions { get; set; } = new();

        public string SampleType { get; set; } = "";
        public string SampleBarcode { get; set; } = "";
        public string StorageLocation { get; set; } = "";

        /// <summary>Set when this is the frozen context from an earlier capture rather than live data.</summary>
        public bool IsHistorical { get; set; }
        public string HistoricalLabel { get; set; } = "";
    }

    /// <summary>A single test line inside a request.</summary>
    public class RequestTestLineViewModel
    {
        public int TestRequestId { get; set; }
        public int TestTypeId { get; set; }
        public string TestName { get; set; } = "";
        public string Category { get; set; } = "";
        public string Urgency { get; set; } = "";
        public string Status { get; set; } = "";
        public string ProgressStatus { get; set; } = "";
        public System.DateTime? DueDate { get; set; }
        public bool IsOverdue { get; set; }
        public int TurnaroundMinutes { get; set; }
        public int ViabilityMinutes { get; set; }
        public int RefrigeratedMinutes { get; set; }
        public string StabilityDisplay => SpecimenStability.Describe(ViabilityMinutes, RefrigeratedMinutes);

        public string SampleType { get; set; } = "";
        public string SampleBarcode { get; set; } = "";
        public string StorageLocation { get; set; } = "";
        public System.DateTime? SampleReceivedAt { get; set; }
        public string SampleReceivedBy { get; set; } = "";

        public bool IsQualified { get; set; } = true;
        public bool IsAssignedToMe { get; set; }
        public List<ConsumableRequirementViewModel> Consumables { get; set; } = new();

        public bool ConsumablesAvailable => Consumables.TrueForAll(c => c.IsSufficientStock);
        public List<ConsumableRequirementViewModel> ShortStocked =>
            Consumables.FindAll(c => !c.IsSufficientStock);

        /// <summary>Blocked when the technician is unqualified or stock is short.</summary>
        public bool CanBeSelected => IsQualified && ConsumablesAvailable;

        public string BlockedReason =>
            !IsQualified ? "You are not assigned to this test type."
            : !ConsumablesAvailable ? "Required consumables are out of stock."
            : "";

        public string TurnaroundDisplay => FormatMinutes(TurnaroundMinutes);

        public double? HoursRemaining =>
            DueDate.HasValue ? (DueDate.Value - System.DateTime.Now).TotalHours : null;

        public string TimeRemainingDisplay
        {
            get
            {
                if (!DueDate.HasValue) return "No deadline";
                var span = DueDate.Value - System.DateTime.Now;
                if (span.TotalMinutes < 0) return $"{FormatMinutes((int)-span.TotalMinutes)} overdue";
                return $"{FormatMinutes((int)span.TotalMinutes)} left";
            }
        }

        internal static string FormatMinutes(int minutes)
        {
            if (minutes < 60) return $"{minutes} min";
            if (minutes < 60 * 24) return minutes % 60 == 0 ? $"{minutes / 60} hr" : $"{minutes / 60} hr {minutes % 60} min";
            var hours = (minutes % (60 * 24)) / 60;
            return hours == 0 ? $"{minutes / (60 * 24)} d" : $"{minutes / (60 * 24)} d {hours} hr";
        }
    }

    /// <summary>All the test lines a doctor ordered under one request number.</summary>
    public class RequestGroupViewModel
    {
        public string RequestNumber { get; set; } = "";
        public string PatientName { get; set; } = "";
        public string PatientNumber { get; set; } = "";
        public int PatientAge { get; set; }
        public string PatientGender { get; set; } = "";
        public string RequestingDoctor { get; set; } = "";
        public string Urgency { get; set; } = "";
        public System.DateTime RequestDate { get; set; }
        public System.DateTime? EarliestDue { get; set; }
        public string ClinicalNotes { get; set; } = "";
        public List<RequestTestLineViewModel> Tests { get; set; } = new();

        public int TestCount => Tests.Count;
        public bool IsOverdue => EarliestDue.HasValue && EarliestDue.Value < System.DateTime.Now;
        public bool HasBlockedTest => Tests.Exists(t => !t.CanBeSelected);
        public int TotalTurnaroundMinutes => Tests.Sum(t => t.TurnaroundMinutes);
        public string TotalTurnaroundDisplay => RequestTestLineViewModel.FormatMinutes(TotalTurnaroundMinutes);
        public List<string> SampleBarcodes =>
            Tests.Select(t => t.SampleBarcode).Distinct().ToList();

        public string UrgencyRank => Urgency switch { "STAT" => "0", "Urgent" => "1", _ => "2" };

        public string TimeRemainingDisplay
        {
            get
            {
                if (!EarliestDue.HasValue) return "No deadline";
                var span = EarliestDue.Value - System.DateTime.Now;
                if (span.TotalMinutes < 0) return $"{RequestTestLineViewModel.FormatMinutes((int)-span.TotalMinutes)} overdue";
                return $"{RequestTestLineViewModel.FormatMinutes((int)span.TotalMinutes)} left";
            }
        }
    }

    /// <summary>Filter state shared by the receive and selection queues.</summary>
    public class QueueFilterViewModel
    {
        public string? SearchTerm { get; set; }
        public string? UrgencyFilter { get; set; }
        public string? CategoryFilter { get; set; }
        public string? TestTypeFilter { get; set; }
        /// <summary>"overdue", "2h", "8h", "today", "48h" or null for any.</summary>
        public string? DueWindow { get; set; }
        public string? SortBy { get; set; } = "Priority";
        public string? SortOrder { get; set; } = "asc";
        public bool ShowUnqualified { get; set; }
        public bool InStockOnly { get; set; }

        public List<string> AvailableUrgencies { get; } = new() { "STAT", "Urgent", "Routine" };
        public List<string> AvailableCategories { get; set; } = new();
        public List<string> AvailableTestTypes { get; set; } = new();

        public bool HasActiveFilters =>
            !string.IsNullOrWhiteSpace(SearchTerm) || !string.IsNullOrWhiteSpace(UrgencyFilter) ||
            !string.IsNullOrWhiteSpace(CategoryFilter) || !string.IsNullOrWhiteSpace(TestTypeFilter) ||
            !string.IsNullOrWhiteSpace(DueWindow) || ShowUnqualified || InStockOnly;
    }

    /// <summary>Backing model for the Receive Samples and Waiting Selection queues.</summary>
    public class TechnicianQueueViewModel
    {
        public string QueueKey { get; set; } = "";
        public string Title { get; set; } = "";
        public string Description { get; set; } = "";
        public List<RequestGroupViewModel> Groups { get; set; } = new();
        public QueueFilterViewModel Filter { get; set; } = new();

        public int TotalTests { get; set; }
        public int FilteredTests => Groups.Sum(g => g.TestCount);
        public int UrgentCount => Groups.Sum(g => g.Tests.Count(t => t.Urgency == "STAT" || t.Urgency == "Urgent"));
        public int OverdueCount => Groups.Sum(g => g.Tests.Count(t => t.IsOverdue));
        public int BlockedCount => Groups.Sum(g => g.Tests.Count(t => !t.CanBeSelected));
        public List<string> QualifiedTestTypes { get; set; } = new();
    }

    /// <summary>Detail screen a technician lands on after choosing to receive a request's samples.</summary>
    public class ReceiveSampleDetailViewModel
    {
        public string RequestNumber { get; set; } = "";
        public PatientContextViewModel Patient { get; set; } = new();
        public string Urgency { get; set; } = "";
        public System.DateTime RequestDate { get; set; }
        public System.DateTime? EarliestDue { get; set; }
        public List<SampleLineViewModel> Samples { get; set; } = new();
        public List<RequestTestLineViewModel> Tests { get; set; } = new();
        public bool AlreadyReceived { get; set; }
    }

    /// <summary>One physical container to fetch, with its editable barcode.</summary>
    public class SampleLineViewModel
    {
        public string SampleType { get; set; } = "";
        public string StorageLocation { get; set; } = "";
        public string Barcode { get; set; } = "";
        public List<string> TestNames { get; set; } = new();
        public List<int> TestRequestIds { get; set; } = new();
        public bool Received { get; set; }
        public System.DateTime? ReceivedAt { get; set; }
        public string ReceivedBy { get; set; } = "";
    }

    /// <summary>Summary shown before a technician commits to running a test.</summary>
    public class SelectTestConfirmViewModel
    {
        public int TestRequestId { get; set; }
        public string RequestNumber { get; set; } = "";
        public string TestName { get; set; } = "";
        public string Category { get; set; } = "";
        public string Urgency { get; set; } = "";
        public string Status { get; set; } = "";
        public System.DateTime? DueDate { get; set; }
        public bool IsOverdue { get; set; }
        public int TurnaroundMinutes { get; set; }
        public string TurnaroundDisplay => RequestTestLineViewModel.FormatMinutes(TurnaroundMinutes);
        public int ViabilityMinutes { get; set; }
        public int RefrigeratedMinutes { get; set; }
        public string DueBasis => SpecimenStability.Describe(ViabilityMinutes, RefrigeratedMinutes);
        public List<EquipmentImageViewModel> Equipment { get; set; } = new();
        public System.DateTime EstimatedCompletion => System.DateTime.Now.AddMinutes(TurnaroundMinutes);
        public bool FinishesBeforeDue => !DueDate.HasValue || EstimatedCompletion <= DueDate.Value;

        public PatientContextViewModel Patient { get; set; } = new();
        public List<ConsumableRequirementViewModel> Consumables { get; set; } = new();
        public bool IsQualified { get; set; } = true;
        public bool ConsumablesAvailable => Consumables.TrueForAll(c => c.IsSufficientStock);
        public bool CanSelect => IsQualified && ConsumablesAvailable && SampleReceived;
        public bool SampleReceived { get; set; }
        public int MyCurrentWorkload { get; set; }
        public int MyCurrentWorkloadMinutes { get; set; }
        public string MyCurrentWorkloadDisplay => RequestTestLineViewModel.FormatMinutes(MyCurrentWorkloadMinutes);

        public List<string> OtherTestsOnRequest { get; set; } = new();
    }

    /// <summary>One prior attempt at a result, shown in the recapture history.</summary>
    public class ResultAttemptViewModel
    {
        public int AttemptNumber { get; set; }
        public string ResultData { get; set; } = "";
        public string TechnicianNotes { get; set; } = "";
        public string CapturedBy { get; set; } = "";
        public System.DateTime? CapturedAt { get; set; }
        public string VerifiedBy { get; set; } = "";
        public System.DateTime? VerifiedAt { get; set; }
        public string VerificationNotes { get; set; } = "";
        public string Outcome { get; set; } = "";
    }
}

