using System.ComponentModel.DataAnnotations;
using NMB_HlabSystem_Backend_.Validation;

namespace NMB_HlabSystem_Backend_.DTOs
{
    public class PatientProfileUpdateRequest
    {
        [Required, PersonName, MaxLength(100)]
        public string FirstName { get; set; } = string.Empty;

        [Required, PersonName, MaxLength(100)]
        public string Surname { get; set; } = string.Empty;

        [Required, RegularExpression(@"^\d{13}$", ErrorMessage = "SA ID number must contain exactly 13 digits.")]
        [NMB_HlabSystem_Backend_.Validation.SouthAfricanId]
        public string IdNumber { get; set; } = string.Empty;

        [Required, SaPhone, MaxLength(30)]
        public string Phone { get; set; } = string.Empty;

        [Required, EmailAddress, MaxLength(256)]
        public string Email { get; set; } = string.Empty;

        [Required, PostalAddress, MaxLength(250)]
        public string Address { get; set; } = string.Empty;

        [PersonName, MaxLength(150)]
        public string? MedicalAidProvider { get; set; }

        [AidNumber, MaxLength(50)]
        public string? MedicalAidNumber { get; set; }

        [Required, PersonName, MaxLength(150)]
        public string EmergencyContactName { get; set; } = string.Empty;

        [Required, SaPhone, MaxLength(30)]
        public string EmergencyContactPhone { get; set; } = string.Empty;

        [Required]
        public string CurrentPassword { get; set; } = string.Empty;
    }
}
