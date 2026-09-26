using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NMB_HlabSystem_Backend_.Models
{
    /// <summary>
    /// Treating relationship: doctor added / claimed a patient for their practice.
    /// Separate from ResultConsent (which gates sharing published portal results).
    /// </summary>
    public class DoctorPatientCare
    {
        public int DoctorUserId { get; set; }
        public DoctorProfile DoctorProfile { get; set; } = null!;

        public int PatientUserId { get; set; }
        public PatientProfile PatientProfile { get; set; } = null!;

        public DateTime AssignedAtUtc { get; set; } = DateTime.UtcNow;
    }

    /// <summary>
    /// Doctor asked the patient to share published results via ResultConsent.
    /// Cleared when the patient grants or declines, or when the doctor retracts.
    /// </summary>
    public class ConsentAccessRequest
    {
        [Key]
        public int Id { get; set; }

        public int DoctorUserId { get; set; }
        public DoctorProfile DoctorProfile { get; set; } = null!;

        public int PatientUserId { get; set; }
        public PatientProfile PatientProfile { get; set; } = null!;

        public DateTime RequestedAtUtc { get; set; } = DateTime.UtcNow;

        [MaxLength(500)]
        public string? Message { get; set; }

        /// <summary>Pending | Granted | Declined | Cancelled</summary>
        [Required, MaxLength(20)]
        public string Status { get; set; } = "Pending";
    }
}
