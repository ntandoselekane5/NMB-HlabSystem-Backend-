using NMB_HlabSystem_Backend_.Models;
using System.ComponentModel.DataAnnotations;

namespace NMB_HlabSystem_Backend_.Models
{
    public class PatientProfile
    {
        [Key]
        public int UserId { get; set; }
        public User User { get; set; } = null!;

        [Required, MaxLength(13), MinLength(13)]
        public string SouthAfricanIdNumber { get; set; } = string.Empty;

        [Required]
        public DateTime DateOfBirth { get; set; }

        [Required, MaxLength(250)]
        public string HomeAddress { get; set; } = string.Empty;
    }
}
