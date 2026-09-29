using System.ComponentModel.DataAnnotations;

namespace NMB_HlabSystem_Backend_.Models
{
    public class User
    {
        [Key]
        public int Id { get; set; }

        [Required, MaxLength(256)]
        public string Username { get; set; } = string.Empty;

        [Required, MaxLength(100)]
        public string FirstName { get; set; } = string.Empty;

        [Required, MaxLength(100)]
        public string Surname { get; set; } = string.Empty;

        [Required, MaxLength(13), MinLength(13)]
        [RegularExpression(@"^\d{13}$", ErrorMessage = "SA ID Number must be exactly 13 digits.")]
        public string SAIdNumber { get; set; } = string.Empty;

        [Required]
        public DateTime DateOfBirth { get; set; }

        [Required, MaxLength(30)]
        public string Phone { get; set; } = string.Empty;

        [Required, MaxLength(250)]
        public string Address { get; set; } = string.Empty;

        [Required, MaxLength(256)]
        public string Email { get; set; } = string.Empty;

        [Required]
        public string PasswordHash { get; set; } = string.Empty;

        [Required]
        public UserRole Role { get; set; }

        public bool IsActive { get; set; } = true;

        public bool MustChangePassword { get; set; } = false;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? LastPasswordChangeAt { get; set; }

        public const string SecurityStampClaim = "nmb:security_stamp";

        // Carried in the sign-in cookie; rotating it (logout, password change/reset) ends every existing session.
        [Required, MaxLength(36)]
        public string SecurityStamp { get; set; } = NewSecurityStamp();

        public static string NewSecurityStamp() => Guid.NewGuid().ToString("N");

        // Exactly one of these will be populated, matching Role.
        public AdminProfile? AdminProfile { get; set; }
        public DoctorProfile? DoctorProfile { get; set; }
        public PatientProfile? PatientProfile { get; set; }
        public LabTechnicianProfile? LabTechnicianProfile { get; set; }
        public LabManagerProfile? LabManagerProfile { get; set; }
    }
}
