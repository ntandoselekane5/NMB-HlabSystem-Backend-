using System;
using System.Collections.Generic;
using System.Linq;

namespace NMB_HlabSystem_Backend_.Data
{
    public class StubTestType
    {
        public int TestTypeId { get; set; }
        public string TestName { get; set; } = "";
        public string UnitOfMeasurement { get; set; } = "";
        public string MinNormalRange { get; set; } = "0";
        public string MaxNormalRange { get; set; } = "0";
        public StubTestCategory? TestCategory { get; set; }

        /// <summary>Bench time needed to run the assay ? used for shift planning.</summary>
        public int TurnaroundTimeMinutes { get; set; } = 60;

        public string SampleTypeName { get; set; } = "";
        public string StorageLocation { get; set; } = "";

        /// <summary>Resolved specimen viability for this test, in minutes.</summary>
        public int SpecimenViabilityMinutes { get; set; }

        /// <summary>Resolved refrigerated stability for this test, in minutes.</summary>
        public int RefrigeratedStabilityMinutes { get; set; }
    }

    public class StubTestCategory
    {
        public int TestCategoryId { get; set; }
        public string CategoryName { get; set; } = "";
    }

    public class StubRequestStatus
    {
        public int Id { get; set; }
        public string StatusName { get; set; } = "";
    }

    public class StubResultStatus
    {
        public int Id { get; set; }
        public string StatusName { get; set; } = "";
    }

    public class StubProgressStatus
    {
        public int Id { get; set; }
        public string StatusName { get; set; } = "";
    }

    /// <summary>
    /// One test line on a request. Several rows may share a RequestNumber ? that is how a
    /// doctor's single request carries multiple tests.
    /// </summary>
    public class StubTestRequest
    {
        public int TestRequestId { get; set; }
        public string RequestNumber { get; set; } = "";
        public string PatientName { get; set; } = "";
        public string Urgency { get; set; } = "Routine";
        public DateTime RequestDate { get; set; }
        public DateTime? DueDate { get; set; }
        public string ClinicalNotes { get; set; } = "";
        public string AssignedTechnicianUserId { get; set; } = "";
        public string RequestingDoctorEmail { get; set; } = "";
        public string PatientConditionsSnapshot { get; set; } = "";
        public string PatientAllergiesSnapshot { get; set; } = "";
        public string PatientMedicationsSnapshot { get; set; } = "";

        // Patient context shown to the technician before processing
        public string PatientNumber { get; set; } = "";
        public int PatientAge { get; set; }
        public string PatientGender { get; set; } = "";

        // Physical sample handling
        public string SampleBarcode { get; set; } = "";
        public string SampleTypeName { get; set; } = "";
        public string StorageLocation { get; set; } = "";
        public DateTime? SampleReceivedAt { get; set; }
        public string SampleReceivedBy { get; set; } = "";

        // Work timestamps for this individual test line
        public DateTime? SelectedAt { get; set; }
        public DateTime? CompletedAt { get; set; }

        public int TestTypeId { get; set; }
        public int? RequestStatusLookupId { get; set; }
        public int? TestProgressStatusLookupId { get; set; }

        // Navigation stubs
        public StubTestType? TestType { get; set; }
        public StubRequestStatus? RequestStatus { get; set; }
        public StubProgressStatus? TestProgressStatus { get; set; }

        public List<StubTestResult> TestResults { get; set; } = new();

        /// <summary>
        /// Still needs bench work: not yet captured (or sent back for re-capture) on a request
        /// that has not been released or cancelled.
        /// </summary>
        public bool IsOpen =>
            TestProgressStatusLookupId is 1 or 2 or 5
            && RequestStatusLookupId is not (6 or 7);

        public bool IsUrgent => Urgency is "STAT" or "Urgent";

        public bool IsOverdue => IsOpen && DueDate.HasValue && DueDate.Value < DateTime.Now;

        /// <summary>Falls back to the test type's default sample type when the request has none.</summary>
        public string EffectiveSampleType =>
            string.IsNullOrWhiteSpace(SampleTypeName) ? TestType?.SampleTypeName ?? "Whole Blood" : SampleTypeName;

        public string EffectiveStorageLocation =>
            string.IsNullOrWhiteSpace(StorageLocation) ? TestType?.StorageLocation ?? "Fridge A" : StorageLocation;

        public int TurnaroundMinutes => TestType?.TurnaroundTimeMinutes ?? 60;
    }

    /// <summary>A verified-results e-mail queued for the requesting doctor, with its PDF attachment.</summary>
    public class StubResultDelivery
    {
        public string RequestNumber { get; set; } = "";
        public string PatientName { get; set; } = "";
        public string Recipient { get; set; } = "";
        public string Subject { get; set; } = "";
        public string Body { get; set; } = "";
        public string AttachmentName { get; set; } = "";
        public byte[] Attachment { get; set; } = Array.Empty<byte>();
        public DateTime SentAt { get; set; }
        public string SentBy { get; set; } = "";
        public int TestCount { get; set; }
    }

    public class StubTestResult
    {
        public int TestResultId { get; set; }
        public int TestRequestId { get; set; }
        public int TestTypeId { get; set; }
        public string ResultData { get; set; } = "";
        public string Notes { get; set; } = "";
        public string CapturedBy { get; set; } = "";
        public DateTime? CapturedAt { get; set; }
        public string VerifiedBy { get; set; } = "";
        public DateTime? VerifiedAt { get; set; }
        public int? ResultStatusLookupId { get; set; }

        /// <summary>Notes left by the verifying peer (approval or rejection reason).</summary>
        public string VerificationNotes { get; set; } = "";

        public int AttemptNumber { get; set; } = 1;

        // Context exactly as it stood when this result was captured, so a later
        // technician reviews the same picture the original capturer saw.
        public string ContextClinicalNotes { get; set; } = "";
        public string ContextConditions { get; set; } = "";
        public string ContextAllergies { get; set; } = "";
        public string ContextMedications { get; set; } = "";
        public string ContextPatientSummary { get; set; } = "";
        public string ContextSampleBarcode { get; set; } = "";
        public string ContextSampleType { get; set; } = "";

        // Navigation stubs
        public StubTestRequest? TestRequest { get; set; }
        public StubResultStatus? ResultStatus { get; set; }
    }

    public class StubRejectionLog
    {
        public int RejectionLogId { get; set; }
        public int TestResultId { get; set; }
        public string RejectedBy { get; set; } = "";
        public string RejectionNotes { get; set; } = "";
        public string PreviousResultData { get; set; } = "";
        public string PreviousTechnicianNotes { get; set; } = "";
        public DateTime RejectedAt { get; set; }
    }

    public class StubConsumable
    {
        public int ConsumableId { get; set; }
        public string ConsumableName { get; set; } = "";
        public string Unit { get; set; } = "";
        public int QuantityInStock { get; set; }
        public int MinimumThreshold { get; set; }
    }

    public class StubTestConsumableRequirement
    {
        public int RequirementId { get; set; }
        public int TestTypeId { get; set; }
        public int ConsumableId { get; set; }
        public int QuantityRequired { get; set; }

        public StubTestType? TestType { get; set; }
        public StubConsumable? Consumable { get; set; }
    }

    public class StubNotification
    {
        public int NotificationId { get; set; }
        public string TechnicianUserId { get; set; } = "";
        public string Title { get; set; } = "";
        public string Message { get; set; } = "";
        public string NotificationType { get; set; } = "";  // "Urgent", "TAT", "Overdue", "Rejection"
        public DateTime CreatedAt { get; set; }
        public bool IsRead { get; set; }
        public int? RelatedTestRequestId { get; set; }
        public int? RelatedTestResultId { get; set; }
    }

    // -- Status name constants ---------------------------------

    public static class StatusNames
    {
        public const string Pending = "Pending";
        public const string SamplesReceived = "Samples Received";
        public const string Selected = "Selected";
        public const string InProgress = "In Progress";
        public const string Completed = "Completed";

        public const string ProgressSubmitted = "Submitted";
        public const string ProgressInProgress = "In Progress";
        public const string ProgressCompleted = "Completed";
        public const string ProgressVerified = "Verified";
        public const string ProgressToBeReviewed = "To Be Reviewed";
        public const string ProgressCancelled = "Cancelled";

        public const string ResultCaptured = "Captured";
        public const string ResultVerified = "Verified";
        public const string ResultToBeReviewed = "To Be Reviewed";
    }
}

