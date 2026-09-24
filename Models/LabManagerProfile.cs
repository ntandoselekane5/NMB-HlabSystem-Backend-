using System.ComponentModel.DataAnnotations;

namespace NMB_HlabSystem_Backend_.Models
{
    public class LabManagerProfile
    {
        [Key]
        public int UserId { get; set; }
        public User User { get; set; } = null!;

        [Required, MaxLength(30)]
        public string EmployeeNumber { get; set; } = string.Empty;

        [Required, MaxLength(150)]
        public string ManagedDepartment { get; set; } = string.Empty;

        [Required, Range(0, 60)]
        public int YearsOfExperience { get; set; }
    }
}