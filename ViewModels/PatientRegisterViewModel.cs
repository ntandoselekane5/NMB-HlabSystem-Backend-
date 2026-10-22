using NMB_HlabSystem_Backend_.Validation;
using System.ComponentModel.DataAnnotations;

namespace NMB_HlabSystem_Backend_.ViewModels
{
    public class PatientRegisterViewModel : IValidatableObject
    {
        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            var error = SouthAfricanIdAttribute.DateOfBirthError(SouthAfricanIdNumber, DateOfBirth);
            if (error != null)
                yield return new ValidationResult(error, new[] { nameof(DateOfBirth) });
        }

        [Required, PersonName, MaxLength(100)]
        [Display(Name = "First name")]
        public string FirstName { get; set; } = string.Empty;

        [Required, PersonName, MaxLength(100)]
        public string Surname { get; set; } = string.Empty;

        [Required]
        [SouthAfricanId]
        [Display(Name = "SA ID number")]
        public string SouthAfricanIdNumber { get; set; } = string.Empty;

        [Required]
        [DataType(DataType.Date)]
        [Display(Name = "Date of birth")]
        public DateTime DateOfBirth { get; set; }

        [Required, SaPhone, MaxLength(30)]
        [Display(Name = "Cellphone number")]
        public string Cellphone { get; set; } = string.Empty;

        [Required, EmailAddress, MaxLength(256)]
        [Display(Name = "Email address")]
        public string Email { get; set; } = string.Empty;

        [Required, PostalAddress, MaxLength(250)]
        [Display(Name = "Home address")]
        public string HomeAddress { get; set; } = string.Empty;

        [Required]
        [PasswordComplexity]
        public string Password { get; set; } = string.Empty;

        // Set from Email in AccountController.Register (email = username policy).
        [MaxLength(256)]
        public string Username { get; set; } = string.Empty;

        [Required, PersonName, MaxLength(150)]
        [Display(Name = "Emergency contact name")]
        public string EmergencyContactName { get; set; } = string.Empty;

        [Required, SaPhone, MaxLength(30)]
        [Display(Name = "Emergency contact number")]
        public string EmergencyContactPhone { get; set; } = string.Empty;

        [PersonName, MaxLength(150)]
        [Display(Name = "Medical aid provider")]
        public string? MedicalAidProvider { get; set; }

        [AidNumber, MaxLength(50)]
        [Display(Name = "Medical aid number")]
        public string? MedicalAidNumber { get; set; }

        [Required]
        [Compare(nameof(Password), ErrorMessage = "Passwords do not match")]
        [Display(Name = "Confirm password")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }
}
