using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NMB_HlabSystem_Backend_.Models.LabWorkflow
{
    /// <summary>
    /// Tracking record for doctor alert notifications that have been read.
    /// </summary>
    [Table("DoctorAlertReads")]
    public class DoctorAlertRead
    {
        /// <summary>Primary key.</summary>
        [Key]
        public int Id { get; set; }

        /// <summary>Foreign key to the doctor user.</summary>
        public int DoctorUserId { get; set; }

        /// <summary>Alert key identifying the type/source of alert.</summary>
        [Required, MaxLength(40)]
        public string AlertKey { get; set; } = string.Empty;

        /// <summary>Timestamp when the alert was read/acknowledged.</summary>
        public DateTime ReadAt { get; set; }
    }
}
