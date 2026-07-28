using NMB_HlabSystem_Backend_.Validation;
using System.ComponentModel.DataAnnotations;

namespace NMB_HlabSystem_Backend_.ViewModels
{
    public class UpdatePasswordViewModel
    {
        [Required(ErrorMessage = "Current password is required")]
        public string CurrentPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "New password is required")]
        [PasswordComplexity]
        public string NewPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please confirm your new password")]
        [Compare(nameof(NewPassword), ErrorMessage = "Passwords do not match")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }
}