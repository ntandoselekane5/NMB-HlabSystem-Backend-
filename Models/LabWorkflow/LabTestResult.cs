using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NMB_HlabSystem_Backend_.Models.LabWorkflow
{
    /// <summary>
    /// Represents a test result captured by a lab technician.
    /// Distinct from the patient-portal PatientTestResult.
    /// </summary>
    [Table("LabTestResults")]
    public class LabTestResult
    {
        /// <summary>Primary key.</summary>
        [Key]
        public int TestResultId { get; set; }

        /// <summary>Foreign key to the request item.</summary>
        public int RequestItemId { get; set; }

        /// <summary>The captured result data/value.</summary>
        [Required, MaxLength(80)]
        public string ResultData { get; set; } = string.Empty;

        /// <summary>Technician notes accompanying the result.</summary>
        [MaxLength(1000)]
        public string? Notes { get; set; }

        /// <summary>Name of the technician who captured the result.</summary>
        [Required, MaxLength(120)]
        public string CapturedBy { get; set; } = string.Empty;

        /// <summary>Timestamp when the result was captured.</summary>
        public DateTime CapturedAt { get; set; }

        /// <summary>Name of the person who verified the result.</summary>
        [MaxLength(120)]
        public string? VerifiedBy { get; set; }

        /// <summary>Timestamp when the result was verified.</summary>
        public DateTime? VerifiedAt { get; set; }

        /// <summary>Foreign key to the result status (e.g., Pending, Verified, Rejected).</summary>
        public int ResultStatusId { get; set; }

        /// <summary>Notes from the verification/review process.</summary>
        [MaxLength(1000)]
        public string? VerificationNotes { get; set; }

        /// <summary>Attempt number if result was recaptured.</summary>
        public int AttemptNumber { get; set; } = 1;

        // ========= Context Data (Snapshot at time of capture) =========

        /// <summary>Copy of clinical notes from the request at time of capture.</summary>
        [MaxLength(1000)]
        public string? ContextClinicalNotes { get; set; }

        /// <summary>Copy of patient conditions at time of capture.</summary>
        [MaxLength(1000)]
        public string? ContextConditions { get; set; }

        /// <summary>Copy of patient allergies at time of capture.</summary>
        [MaxLength(1000)]
        public string? ContextAllergies { get; set; }

        /// <summary>Copy of patient medications at time of capture.</summary>
        [MaxLength(1000)]
        public string? ContextMedications { get; set; }

        /// <summary>Copy of patient summary at time of capture.</summary>
        [MaxLength(300)]
        public string? ContextPatientSummary { get; set; }

        /// <summary>Copy of sample barcode at time of capture.</summary>
        [MaxLength(80)]
        public string? ContextSampleBarcode { get; set; }

        /// <summary>Copy of sample type at time of capture.</summary>
        [MaxLength(80)]
        public string? ContextSampleType { get; set; }

        // ========= Navigation Properties =========

        /// <summary>Parent request item.</summary>
        [ForeignKey(nameof(RequestItemId))]
        public LabRequestItem RequestItem { get; set; } = null!;

        /// <summary>Result status.</summary>
        [ForeignKey(nameof(ResultStatusId))]
        public ResultStatus ResultStatus { get; set; } = null!;

        /// <summary>Rejection logs if result was rejected.</summary>
        public ICollection<LabRejectionLog> RejectionLogs { get; set; } = new List<LabRejectionLog>();
    }
}
