using System.ComponentModel.DataAnnotations;

namespace NMB_HlabSystem_Backend_.Models
{
    public class PatientProfile
    {
        [Key]
        public int UserId { get; set; }
        public User User { get; set; } = null!;

        // Optional - not every patient has medical aid
        [MaxLength(150)]
        public string? MedicalAidProvider { get; set; }

        [MaxLength(50)]
        public string? MedicalAidNumber { get; set; }

        [Required, MaxLength(150)]
        public string EmergencyContactName { get; set; } = string.Empty;

        [Required, MaxLength(30)]
        public string EmergencyContactPhone { get; set; } = string.Empty;
    }
}