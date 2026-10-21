using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NMB_HlabSystem_Backend_.Models.LabWorkflow
{
    /// <summary>
    /// Represents the rejection/review log for a test result.
    /// </summary>
    [Table("RejectionLogs")]
    public class LabRejectionLog
    {
        /// <summary>Primary key.</summary>
        [Key]
        public int RejectionLogId { get; set; }

        /// <summary>Foreign key to the test result that was rejected.</summary>
        public int TestResultId { get; set; }

        /// <summary>Name of the person who rejected the result.</summary>
        [Required, MaxLength(120)]
        public string RejectedBy { get; set; } = string.Empty;

        /// <summary>Reason for rejection.</summary>
        [Required, MaxLength(1000)]
        public string RejectionNotes { get; set; } = string.Empty;

        /// <summary>The previous result data that was rejected.</summary>
        [MaxLength(80)]
        public string? PreviousResultData { get; set; }

        /// <summary>The previous technician notes.</summary>
        [MaxLength(1000)]
        public string? PreviousTechnicianNotes { get; set; }

        /// <summary>Timestamp when the rejection occurred.</summary>
        public DateTime RejectedAt { get; set; }

        // ========= Navigation Properties =========

        /// <summary>The test result that was rejected.</summary>
        [ForeignKey(nameof(TestResultId))]
        public LabTestResult TestResult { get; set; } = null!;
    }
}
