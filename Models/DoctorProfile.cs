using System.ComponentModel.DataAnnotations;

namespace NMB_HlabSystem_Backend_.Models
{
    public class DoctorProfile
    {
        [Key]
        public int UserId { get; set; }
        public User User { get; set; } = null!;

        [Required, MaxLength(30)]
        public string HPCSANumber { get; set; } = string.Empty;

        [Required, MaxLength(150)]
        public string Specialization { get; set; } = string.Empty;

        [Required, MaxLength(150)]
        public string Qualification { get; set; } = string.Empty;

        [Required, MaxLength(150)]
        public string Department { get; set; } = string.Empty;
    }
}