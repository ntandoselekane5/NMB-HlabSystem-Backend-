using NMB_HlabSystem_Backend_.Validation;
using System.ComponentModel.DataAnnotations;
using NMB_HlabSystem_Backend_.Validation;

namespace NMB_HlabSystem_Backend_.ViewModels
{
    public class PatientRegisterViewModel
    {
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

        [Required, EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required, MaxLength(250)]
        public string HomeAddress { get; set; } = string.Empty;

        [Required]
        [PasswordComplexity]
        public string Password { get; set; } = string.Empty;

        [Required]
        [Compare(nameof(Password), ErrorMessage = "Passwords do not match")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }
}