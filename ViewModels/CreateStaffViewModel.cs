using NMB_HlabSystem_Backend_.Models;
using System.ComponentModel.DataAnnotations;
using NMB_HlabSystem_Backend_.Models;

namespace NMB_HlabSystem_Backend_.ViewModels
{
    public class CreateStaffViewModel
    {
        [Required, MaxLength(100)]
        public string FirstName { get; set; } = string.Empty;

        [Required, MaxLength(100)]
        public string Surname { get; set; } = string.Empty;

        [Required, Phone]
        public string Phone { get; set; } = string.Empty;

        [Required, EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required]
        public UserRole Role { get; set; } // Doctor / LabTechnician / LabManager / Admin

        // No password field - a temp password is generated and emailed;
        // the account is flagged MustChangePassword = true
    }
}
