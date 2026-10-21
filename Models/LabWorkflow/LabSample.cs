using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NMB_HlabSystem_Backend_.Models.LabWorkflow
{
    /// <summary>
    /// Represents a biological sample collected for a test request.
    /// </summary>
    [Table("Samples")]
    public class LabSample
    {
        /// <summary>Primary key.</summary>
        [Key]
        public int SampleId { get; set; }

        /// <summary>Foreign key to the parent test request.</summary>
        public int TestRequestId { get; set; }

        /// <summary>Barcode or identifier for the sample container.</summary>
        [MaxLength(80)]
        public string? Barcode { get; set; }

        /// <summary>Type of sample (e.g., Whole Blood, Serum).</summary>
        [Required, MaxLength(80)]
        public string SampleTypeName { get; set; } = string.Empty;

        /// <summary>Color of the collection tube.</summary>
        [MaxLength(40)]
        public string? TubeColour { get; set; }

        /// <summary>Storage location (e.g., Fridge A1, Room B2).</summary>
        [MaxLength(120)]
        public string? StorageLocation { get; set; }

        /// <summary>Timestamp when the sample was received at the lab.</summary>
        public DateTime? ReceivedAt { get; set; }

        /// <summary>Name of the person who received/booked in the sample.</summary>
        [MaxLength(120)]
        public string? ReceivedBy { get; set; }

        // ========= Navigation Properties =========

        /// <summary>Parent test request.</summary>
        [ForeignKey(nameof(TestRequestId))]
        public LabTestRequest TestRequest { get; set; } = null!;

        /// <summary>Request items/tests using this sample.</summary>
        public ICollection<LabRequestItem> RequestItems { get; set; } = new List<LabRequestItem>();
    }
}
