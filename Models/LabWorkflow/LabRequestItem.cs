using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NMB_HlabSystem_Backend_.Models.LabWorkflow
{
    /// <summary>
    /// Represents a single test item within a test request.
    /// </summary>
    [Table("RequestItems")]
    public class LabRequestItem
    {
        /// <summary>Primary key.</summary>
        [Key]
        public int RequestItemId { get; set; }

        /// <summary>Foreign key to the parent test request.</summary>
        public int TestRequestId { get; set; }

        /// <summary>Foreign key to the test type being performed.</summary>
        public int TestTypeId { get; set; }

        /// <summary>Foreign key to the sample used for this test.</summary>
        public int? SampleId { get; set; }

        /// <summary>Foreign key to the progress status of this test item.</summary>
        public int ProgressStatusId { get; set; }

        /// <summary>Foreign key to the lab technician assigned to perform this test.</summary>
        public int? AssignedLabTechnicianUserId { get; set; }

        /// <summary>Expected completion date for this test.</summary>
        public DateTime? DueDate { get; set; }

        /// <summary>When the test was picked/selected for processing.</summary>
        public DateTime? SelectedAt { get; set; }

        /// <summary>When the test was completed (result captured).</summary>
        public DateTime? CompletedAt { get; set; }

        /// <summary>The result value/data (may differ from final verified result).</summary>
        [MaxLength(80)]
        public string? ResultValue { get; set; }

        /// <summary>Indicates if the result is abnormal.</summary>
        public bool IsAbnormal { get; set; }

        /// <summary>Flag indicating type of abnormality (e.g., H for High, L for Low).</summary>
        [MaxLength(20)]
        public string? Flag { get; set; }

        /// <summary>Notes from the performing technician.</summary>
        [MaxLength(1000)]
        public string? TechnicianNotes { get; set; }

        /// <summary>Name of technician who performed the test.</summary>
        [MaxLength(120)]
        public string? PerformedBy { get; set; }

        /// <summary>Name of person who verified the result.</summary>
        [MaxLength(120)]
        public string? VerifiedBy { get; set; }

        /// <summary>Timestamp when the result was verified.</summary>
        public DateTime? VerifiedAt { get; set; }

        /// <summary>When the result was released/sent to the patient.</summary>
        public DateTime? ReleasedToPatientAt { get; set; }

        // ========= Navigation Properties =========

        /// <summary>Parent test request.</summary>
        [ForeignKey(nameof(TestRequestId))]
        public LabTestRequest TestRequest { get; set; } = null!;

        /// <summary>Test type specification.</summary>
        [ForeignKey(nameof(TestTypeId))]
        public TestType TestType { get; set; } = null!;

        /// <summary>Sample used for this test.</summary>
        [ForeignKey(nameof(SampleId))]
        public LabSample? Sample { get; set; }

        /// <summary>Current progress status.</summary>
        [ForeignKey(nameof(ProgressStatusId))]
        public ProgressStatus ProgressStatus { get; set; } = null!;

        /// <summary>Assigned lab technician.</summary>
        [ForeignKey(nameof(AssignedLabTechnicianUserId))]
        public LabTechnicianProfile? AssignedLabTechnician { get; set; }

        /// <summary>Test results captured for this request item.</summary>
        public ICollection<LabTestResult> TestResults { get; set; } = new List<LabTestResult>();
    }
}
