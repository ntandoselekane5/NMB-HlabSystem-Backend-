using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NMB_HlabSystem_Backend_.Models.LabWorkflow
{
    /// <summary>
    /// Notification for lab technicians about workflow events.
    /// </summary>
    [Table("LabTechnicianNotifications")]
    public class LabTechnicianNotification
    {
        /// <summary>Primary key.</summary>
        [Key]
        public int NotificationId { get; set; }

        /// <summary>Foreign key to the lab technician (User ID).</summary>
        public int LabTechnicianUserId { get; set; }

        /// <summary>Notification title.</summary>
        [Required, MaxLength(200)]
        public string Title { get; set; } = string.Empty;

        /// <summary>Notification message body.</summary>
        [Required, MaxLength(1000)]
        public string Message { get; set; } = string.Empty;

        /// <summary>Type of notification (e.g., TestAssigned, ResultApproved).</summary>
        [Required, MaxLength(40)]
        public string NotificationType { get; set; } = string.Empty;

        /// <summary>Timestamp when the notification was created.</summary>
        public DateTime CreatedAt { get; set; }

        /// <summary>Indicates if the notification has been read by the technician.</summary>
        public bool IsRead { get; set; }

        /// <summary>Optional reference to related request item.</summary>
        public int? RelatedRequestItemId { get; set; }

        /// <summary>Optional reference to related test result.</summary>
        public int? RelatedTestResultId { get; set; }

        // ========= Navigation Properties =========

        /// <summary>Lab technician who receives this notification.</summary>
        [ForeignKey(nameof(LabTechnicianUserId))]
        public LabTechnicianProfile LabTechnician { get; set; } = null!;
    }
}
