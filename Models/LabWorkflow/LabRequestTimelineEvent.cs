using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NMB_HlabSystem_Backend_.Models.LabWorkflow
{
    /// <summary>
    /// Represents a timeline event tracking workflow progress on a test request.
    /// </summary>
    [Table("RequestTimelineEvents")]
    public class LabRequestTimelineEvent
    {
        /// <summary>Primary key.</summary>
        [Key]
        public int EventId { get; set; }

        /// <summary>Foreign key to the parent test request.</summary>
        public int TestRequestId { get; set; }

        /// <summary>Timestamp of the event.</summary>
        public DateTime At { get; set; }

        /// <summary>Label or description of the event.</summary>
        [Required, MaxLength(200)]
        public string Label { get; set; } = string.Empty;

        /// <summary>Name of user/person who triggered the event.</summary>
        [Column("ByName"), MaxLength(120)]
        public string? ByName { get; set; }

        /// <summary>Additional details about the event.</summary>
        [MaxLength(1000)]
        public string? Detail { get; set; }

        // ========= Navigation Properties =========

        /// <summary>Parent test request.</summary>
        [ForeignKey(nameof(TestRequestId))]
        public LabTestRequest TestRequest { get; set; } = null!;
    }
}
