using System.ComponentModel.DataAnnotations;
using NMB_HlabSystem_Backend_.Validation;

namespace NMB_HlabSystem_Backend_.ViewModels
{
    // Matches the "firstName", "surname", "phone", "email", "currentPassword"
    // fields posted by the Profile & Contact form
    public class UpdateProfileViewModel
    {
        [Required(ErrorMessage = "First name is required")]
        [PersonName, MaxLength(100)]
        public string FirstName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Surname is required")]
        [PersonName, MaxLength(100)]
        public string Surname { get; set; } = string.Empty;

        [Required(ErrorMessage = "Phone number is required")]
        [SaPhone, MaxLength(30)]
        public string Phone { get; set; } = string.Empty;

        [Required(ErrorMessage = "Email is required")]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Username is required")]
        [MaxLength(256)]
        public string Username { get; set; } = string.Empty;

        [Required(ErrorMessage = "Current password is required to save changes")]
        public string CurrentPassword { get; set; } = string.Empty;
    }

    // Matches the "currentPassword", "newPassword", "confirmPassword"
    // fields posted by the Change Password form
   
}
