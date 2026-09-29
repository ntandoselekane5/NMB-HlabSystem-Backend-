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

        [Required, MaxLength(100)]
        public string FirstName { get; set; } = string.Empty;

        [Required, MaxLength(100)]
        public string Surname { get; set; } = string.Empty;

        [Required]
        [SouthAfricanId]
        public string SouthAfricanIdNumber { get; set; } = string.Empty;

        [Required]
        [DataType(DataType.Date)]
        public DateTime DateOfBirth { get; set; }

        [Required, Phone]
        public string Cellphone { get; set; } = string.Empty;

        [Required, EmailAddress, MaxLength(256)]
        public string Email { get; set; } = string.Empty;

        [Required, MaxLength(250)]
        public string HomeAddress { get; set; } = string.Empty;

        [Required]
        [PasswordComplexity]
        public string Password { get; set; } = string.Empty;

        // Set from Email in AccountController.Register (email = username policy).
        [MaxLength(256)]
        public string Username { get; set; } = string.Empty;

        [Required, MaxLength(150)]
        public string EmergencyContactName { get; set; } = string.Empty;

        [Required, MaxLength(30)]
        public string EmergencyContactPhone { get; set; } = string.Empty;

        [MaxLength(150)]
        public string? MedicalAidProvider { get; set; }

        [MaxLength(50)]
        public string? MedicalAidNumber { get; set; }

        [Required]
        [Compare(nameof(Password), ErrorMessage = "Passwords do not match")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }
}
