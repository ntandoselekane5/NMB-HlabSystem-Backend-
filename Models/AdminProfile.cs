using System.ComponentModel.DataAnnotations;

namespace NMB_HlabSystem_Backend_.Models
{
    public class AdminProfile
    {
        [Key]
        public int UserId { get; set; }
        public User User { get; set; } = null!;

        [Required, MaxLength(30)]
        public string EmployeeNumber { get; set; } = string.Empty;

        [Required]
        public AdminAccessLevel AccessLevel { get; set; }
    }
}