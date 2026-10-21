using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NMB_HlabSystem_Backend_.Models.LabWorkflow
{
    /// <summary>
    /// Record of test result delivery (email, etc.) to a patient.
    /// </summary>
    [Table("ResultDeliveries")]
    public class LabResultDelivery
    {
        /// <summary>Primary key.</summary>
        [Key]
        public int ResultDeliveryId { get; set; }

        /// <summary>Foreign key to the parent test request.</summary>
        public int TestRequestId { get; set; }

        /// <summary>Request number for reference.</summary>
        [Required, MaxLength(40)]
        public string RequestNumber { get; set; } = string.Empty;

        /// <summary>Patient name from the request.</summary>
        [Required, MaxLength(160)]
        public string PatientName { get; set; } = string.Empty;

        /// <summary>Email address or recipient identifier.</summary>
        [Required, MaxLength(256)]
        public string Recipient { get; set; } = string.Empty;

        /// <summary>Email subject line.</summary>
        [Required, MaxLength(300)]
        public string Subject { get; set; } = string.Empty;

        /// <summary>Email body content.</summary>
        public string? Body { get; set; }

        /// <summary>Name of attachment file, if any.</summary>
        [MaxLength(200)]
        public string? AttachmentName { get; set; }

        /// <summary>Binary attachment data (PDF, etc.), if any.</summary>
        public byte[]? Attachment { get; set; }

        /// <summary>Timestamp when the delivery was sent.</summary>
        public DateTime SentAt { get; set; }

        /// <summary>Name of the person who sent the delivery.</summary>
        [Required, MaxLength(120)]
        public string SentBy { get; set; } = string.Empty;

        /// <summary>Number of tests included in this delivery.</summary>
        public int TestCount { get; set; }

        // ========= Navigation Properties =========

        /// <summary>Parent test request.</summary>
        [ForeignKey(nameof(TestRequestId))]
        public LabTestRequest TestRequest { get; set; } = null!;
    }
}
