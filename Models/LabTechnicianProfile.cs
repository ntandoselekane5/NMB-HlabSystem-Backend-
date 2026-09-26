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

        /// <summary>Primary assigned test type (kept for compatibility; prefer Assignments).</summary>
        public int? TestTypeId { get; set; }
        public TestType? TestType { get; set; }

        /// <summary>All test types this technician is qualified to perform.</summary>
        public ICollection<LabTechnicianTestAssignment> Assignments { get; set; } = new List<LabTechnicianTestAssignment>();
    }
}