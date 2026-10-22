using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NMB_HlabSystem_Backend_.Models.LabWorkflow
{
    /// <summary>
    /// Represents a test request initiated by a doctor for a patient.
    /// </summary>
    [Table("TestRequests")]
    public class LabTestRequest
    {
        /// <summary>Primary key.</summary>
        [Key]
        public int TestRequestId { get; set; }

        /// <summary>Unique request identifier for tracking.</summary>
        [Required, MaxLength(40)]
        public string RequestNumber { get; set; } = string.Empty;

        /// <summary>Foreign key to the patient (User ID).</summary>
        public int PatientUserId { get; set; }

        /// <summary>Foreign key to the ordering doctor (User ID).</summary>
        public int DoctorUserId { get; set; }

        /// <summary>Date and time when the request was created.</summary>
        public DateTime RequestDate { get; set; }

        /// <summary>Last update timestamp.</summary>
        public DateTime UpdatedAt { get; set; }

        /// <summary>Urgency level (e.g., Routine, Urgent).</summary>
        [Required, MaxLength(20)]
        public string Urgency { get; set; } = "Routine";

        /// <summary>Clinical notes or indications from the requesting doctor.</summary>
        [MaxLength(1000)]
        public string? ClinicalNotes { get; set; }

        /// <summary>Foreign key to the request status.</summary>
        public int RequestStatusId { get; set; }

        /// <summary>Indicates if the request is active (not cancelled).</summary>
        public bool IsActive { get; set; } = true;

        /// <summary>Reason for cancellation, if cancelled.</summary>
        [MaxLength(500)]
        public string? CancellationReason { get; set; }

        /// <summary>Timestamp when the request was cancelled.</summary>
        public DateTime? CancelledAt { get; set; }

        /// <summary>Name of user who cancelled the request.</summary>
        [MaxLength(120)]
        public string? CancelledBy { get; set; }

        /// <summary>Timestamp when the request was released to the lab.</summary>
        public DateTime? ReleasedAt { get; set; }

        /// <summary>When all remaining tests were verified by the lab.</summary>
        public DateTime? LabCompletedAt { get; set; }

        /// <summary>When results were first released to the patient.</summary>
        public DateTime? ResultsReleasedAt { get; set; }

        /// <summary>When the patient was first asked to come in for consultation.</summary>
        public DateTime? AppointmentRequestedAt { get; set; }

        /// <summary>When the doctor confirmed discussion of abnormal findings with patient.</summary>
        public DateTime? ConsultationConfirmedAt { get; set; }

        /// <summary>User ID of the doctor who confirmed consultation.</summary>
        public int? ConsultationConfirmedByUserId { get; set; }

        /// <summary>Appointment date if an appointment-based release.</summary>
        public DateTime? AppointmentAt { get; set; }

        /// <summary>Release note or message to accompany results.</summary>
        [MaxLength(500)]
        public string? ReleaseNote { get; set; }

        /// <summary>Mode of release (e.g., Email, Appointment, Portal).</summary>
        [MaxLength(40)]
        public string? ReleaseMode { get; set; }

        // ========= Navigation Properties =========

        /// <summary>Patient user associated with this request.</summary>
        [ForeignKey(nameof(PatientUserId))]
        public User PatientUser { get; set; } = null!;

        /// <summary>Doctor user who ordered this request.</summary>
        [ForeignKey(nameof(DoctorUserId))]
        public User DoctorUser { get; set; } = null!;

        /// <summary>Request status.</summary>
        [ForeignKey(nameof(RequestStatusId))]
        public RequestStatus RequestStatus { get; set; } = null!;

        /// <summary>Samples collected for this request.</summary>
        public ICollection<LabSample> Samples { get; set; } = new List<LabSample>();

        /// <summary>Test items/line items within this request.</summary>
        public ICollection<LabRequestItem> RequestItems { get; set; } = new List<LabRequestItem>();

        /// <summary>Timeline events tracking workflow progress.</summary>
        public ICollection<LabRequestTimelineEvent> TimelineEvents { get; set; } = new List<LabRequestTimelineEvent>();

        /// <summary>Result delivery records (emails, etc.) for this request.</summary>
        public ICollection<LabResultDelivery> ResultDeliveries { get; set; } = new List<LabResultDelivery>();
    }
}
