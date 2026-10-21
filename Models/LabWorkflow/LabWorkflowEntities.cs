using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NMB_HlabSystem_Backend_.Models.LabWorkflow
{
    [Table("TestRequests")]
    public class LabTestRequest
    {
        [Key]
        public int TestRequestId { get; set; }

        [Required, MaxLength(40)]
        public string RequestNumber { get; set; } = string.Empty;

        /// <summary>FK → Users / PatientProfiles.UserId</summary>
        public int PatientUserId { get; set; }

        /// <summary>FK → Users / DoctorProfiles.UserId</summary>
        public int DoctorUserId { get; set; }

        public DateTime RequestDate { get; set; }

        public DateTime UpdatedAt { get; set; }

        [Required, MaxLength(20)]
        public string Urgency { get; set; } = "Routine";

        [MaxLength(1000)]
        public string? ClinicalNotes { get; set; }

        public int RequestStatusId { get; set; }

        /// <summary>False once cancelled; an inactive request is read-only for every user.</summary>
        public bool IsActive { get; set; } = true;

        [MaxLength(500)]
        public string? CancellationReason { get; set; }

        public DateTime? CancelledAt { get; set; }

        [MaxLength(120)]
        public string? CancelledBy { get; set; }

        public DateTime? ReleasedAt { get; set; }

        /// <summary>When the laboratory first verified every remaining test on this request.</summary>
        public DateTime? LabCompletedAt { get; set; }

        /// <summary>When the doctor first e-mailed one or more result numbers. Not overwritten by a later send.</summary>
        public DateTime? ResultsReleasedAt { get; set; }

        /// <summary>When the doctor first asked the patient to come in. Distinct from the appointment slot.</summary>
        public DateTime? AppointmentRequestedAt { get; set; }

        /// <summary>When the doctor confirmed they discussed abnormal findings with the patient.</summary>
        public DateTime? ConsultationConfirmedAt { get; set; }

        /// <summary>Doctor user id recorded with <see cref="ConsultationConfirmedAt"/>.</summary>
        public int? ConsultationConfirmedByUserId { get; set; }

        /// <summary>When the doctor booked the patient in. Set only for an appointment release.</summary>
        public DateTime? AppointmentAt { get; set; }

        [MaxLength(500)]
        public string? ReleaseNote { get; set; }

        [MaxLength(40)]
        public string? ReleaseMode { get; set; }

        [ForeignKey(nameof(PatientUserId))]
        public User PatientUser { get; set; } = null!;

        [ForeignKey(nameof(DoctorUserId))]
        public User DoctorUser { get; set; } = null!;

        [ForeignKey(nameof(RequestStatusId))]
        public RequestStatus RequestStatus { get; set; } = null!;

        public ICollection<LabSample> Samples { get; set; } = new List<LabSample>();
        public ICollection<LabRequestItem> RequestItems { get; set; } = new List<LabRequestItem>();
        public ICollection<LabRequestTimelineEvent> TimelineEvents { get; set; } = new List<LabRequestTimelineEvent>();
        public ICollection<LabResultDelivery> ResultDeliveries { get; set; } = new List<LabResultDelivery>();
    }

    [Table("Samples")]
    public class LabSample
    {
        [Key]
        public int SampleId { get; set; }

        public int TestRequestId { get; set; }

        [MaxLength(80)]
        public string? Barcode { get; set; }

        [Required, MaxLength(80)]
        public string SampleTypeName { get; set; } = string.Empty;

        [MaxLength(40)]
        public string? TubeColour { get; set; }

        [MaxLength(120)]
        public string? StorageLocation { get; set; }

        public DateTime? ReceivedAt { get; set; }

        [MaxLength(120)]
        public string? ReceivedBy { get; set; }

        [ForeignKey(nameof(TestRequestId))]
        public LabTestRequest TestRequest { get; set; } = null!;

        public ICollection<LabRequestItem> RequestItems { get; set; } = new List<LabRequestItem>();
    }

    [Table("RequestItems")]
    public class LabRequestItem
    {
        [Key]
        public int RequestItemId { get; set; }

        public int TestRequestId { get; set; }

        public int TestTypeId { get; set; }

        public int? SampleId { get; set; }

        public int ProgressStatusId { get; set; }

        /// <summary>FK → LabTechnicianProfiles.UserId</summary>
        public int? AssignedLabTechnicianUserId { get; set; }

        public DateTime? DueDate { get; set; }

        public DateTime? SelectedAt { get; set; }

        public DateTime? CompletedAt { get; set; }

        [MaxLength(80)]
        public string? ResultValue { get; set; }

        public bool IsAbnormal { get; set; }

        [MaxLength(20)]
        public string? Flag { get; set; }

        [MaxLength(1000)]
        public string? TechnicianNotes { get; set; }

        [MaxLength(120)]
        public string? PerformedBy { get; set; }

        [MaxLength(120)]
        public string? VerifiedBy { get; set; }

        public DateTime? VerifiedAt { get; set; }

        /// <summary>When the ordering doctor e-mailed this result to the patient. Null until that test is sent.</summary>
        public DateTime? ReleasedToPatientAt { get; set; }

        [ForeignKey(nameof(TestRequestId))]
        public LabTestRequest TestRequest { get; set; } = null!;

        [ForeignKey(nameof(TestTypeId))]
        public TestType TestType { get; set; } = null!;

        [ForeignKey(nameof(SampleId))]
        public LabSample? Sample { get; set; }

        [ForeignKey(nameof(ProgressStatusId))]
        public ProgressStatus ProgressStatus { get; set; } = null!;

        [ForeignKey(nameof(AssignedLabTechnicianUserId))]
        public LabTechnicianProfile? AssignedLabTechnician { get; set; }

        public ICollection<LabTestResult> TestResults { get; set; } = new List<LabTestResult>();
    }

    /// <summary>Lab workflow result row. Distinct from patient-portal <see cref="PatientTestResult"/>.</summary>
    [Table("LabTestResults")]
    public class LabTestResult
    {
        [Key]
        public int TestResultId { get; set; }

        public int RequestItemId { get; set; }

        [Required, MaxLength(80)]
        public string ResultData { get; set; } = string.Empty;

        [MaxLength(1000)]
        public string? Notes { get; set; }

        [Required, MaxLength(120)]
        public string CapturedBy { get; set; } = string.Empty;

        public DateTime CapturedAt { get; set; }

        [MaxLength(120)]
        public string? VerifiedBy { get; set; }

        public DateTime? VerifiedAt { get; set; }

        public int ResultStatusId { get; set; }

        [MaxLength(1000)]
        public string? VerificationNotes { get; set; }

        public int AttemptNumber { get; set; } = 1;

        [MaxLength(1000)]
        public string? ContextClinicalNotes { get; set; }

        [MaxLength(1000)]
        public string? ContextConditions { get; set; }

        [MaxLength(1000)]
        public string? ContextAllergies { get; set; }

        [MaxLength(1000)]
        public string? ContextMedications { get; set; }

        [MaxLength(300)]
        public string? ContextPatientSummary { get; set; }

        [MaxLength(80)]
        public string? ContextSampleBarcode { get; set; }

        [MaxLength(80)]
        public string? ContextSampleType { get; set; }

        [ForeignKey(nameof(RequestItemId))]
        public LabRequestItem RequestItem { get; set; } = null!;

        [ForeignKey(nameof(ResultStatusId))]
        public ResultStatus ResultStatus { get; set; } = null!;

        public ICollection<LabRejectionLog> RejectionLogs { get; set; } = new List<LabRejectionLog>();
    }

    [Table("RejectionLogs")]
    public class LabRejectionLog
    {
        [Key]
        public int RejectionLogId { get; set; }

        public int TestResultId { get; set; }

        [Required, MaxLength(120)]
        public string RejectedBy { get; set; } = string.Empty;

        [Required, MaxLength(1000)]
        public string RejectionNotes { get; set; } = string.Empty;

        [MaxLength(80)]
        public string? PreviousResultData { get; set; }

        [MaxLength(1000)]
        public string? PreviousTechnicianNotes { get; set; }

        public DateTime RejectedAt { get; set; }

        [ForeignKey(nameof(TestResultId))]
        public LabTestResult TestResult { get; set; } = null!;
    }

    [Table("RequestTimelineEvents")]
    public class LabRequestTimelineEvent
    {
        [Key]
        public int EventId { get; set; }

        public int TestRequestId { get; set; }

        public DateTime At { get; set; }

        [Required, MaxLength(200)]
        public string Label { get; set; } = string.Empty;

        [Column("ByName"), MaxLength(120)]
        public string? ByName { get; set; }

        [MaxLength(1000)]
        public string? Detail { get; set; }

        [ForeignKey(nameof(TestRequestId))]
        public LabTestRequest TestRequest { get; set; } = null!;
    }

    [Table("LabTechnicianNotifications")]
    public class LabTechnicianNotification
    {
        [Key]
        public int NotificationId { get; set; }

        /// <summary>FK → LabTechnicianProfiles.UserId</summary>
        public int LabTechnicianUserId { get; set; }

        [Required, MaxLength(200)]
        public string Title { get; set; } = string.Empty;

        [Required, MaxLength(1000)]
        public string Message { get; set; } = string.Empty;

        [Required, MaxLength(40)]
        public string NotificationType { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; }

        public bool IsRead { get; set; }

        public int? RelatedRequestItemId { get; set; }

        public int? RelatedTestResultId { get; set; }

        [ForeignKey(nameof(LabTechnicianUserId))]
        public LabTechnicianProfile LabTechnician { get; set; } = null!;
    }

    /// <summary>A doctor notification the signed-in doctor has already checked.</summary>
    [Table("DoctorAlertReads")]
    public class DoctorAlertRead
    {
        [Key]
        public int Id { get; set; }

        public int DoctorUserId { get; set; }

        [Required, MaxLength(40)]
        public string AlertKey { get; set; } = string.Empty;

        public DateTime ReadAt { get; set; }
    }

    [Table("ResultDeliveries")]
    public class LabResultDelivery
    {
        [Key]
        public int ResultDeliveryId { get; set; }

        public int TestRequestId { get; set; }

        [Required, MaxLength(40)]
        public string RequestNumber { get; set; } = string.Empty;

        [Required, MaxLength(160)]
        public string PatientName { get; set; } = string.Empty;

        [Required, MaxLength(256)]
        public string Recipient { get; set; } = string.Empty;

        [Required, MaxLength(300)]
        public string Subject { get; set; } = string.Empty;

        public string? Body { get; set; }

        [MaxLength(200)]
        public string? AttachmentName { get; set; }

        public byte[]? Attachment { get; set; }

        public DateTime SentAt { get; set; }

        [Required, MaxLength(120)]
        public string SentBy { get; set; } = string.Empty;

        public int TestCount { get; set; }

        [ForeignKey(nameof(TestRequestId))]
        public LabTestRequest TestRequest { get; set; } = null!;
    }
}
