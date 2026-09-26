using System.ComponentModel.DataAnnotations;

namespace NMB_HlabSystem_Backend_.Models
{
    public class LabTechnicianProfile
    {
        [Key]
        public int UserId { get; set; }
        public User User { get; set; } = null!;

        [Required, MaxLength(30)]
        public string EmployeeNumber { get; set; } = string.Empty;

        [Required, MaxLength(150)]
        public string LabDepartment { get; set; } = string.Empty;

        [Required]
        public Shift Shift { get; set; }

        /// <summary>Optional assigned test type (Backend catalogue uses a 1:N FK today).</summary>
        public int? TestTypeId { get; set; }
        public TestType? TestType { get; set; }
    }
}