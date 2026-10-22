using System.Collections.Generic;

namespace NMB_HlabSystem_Backend_.Models
{
    /// <summary>
    /// DTO representing a lab technician user for lab manager operations.
    /// </summary>
    public class LabTechnicianUser
    {
        /// <summary>Primary key / User ID.</summary>
        public int Id { get; set; }

        /// <summary>First name of the technician.</summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>Last name of the technician.</summary>
        public string Surname { get; set; } = string.Empty;

        /// <summary>Email address of the technician.</summary>
        public string EmailAddress { get; set; } = string.Empty;

        /// <summary>Contact phone number of the technician.</summary>
        public string ContactNumber { get; set; } = string.Empty;

        /// <summary>South African ID number of the technician.</summary>
        public string SouthAfricanIdNumber { get; set; } = string.Empty;

        /// <summary>Employee number or personnel ID.</summary>
        public string EmployeeNumber { get; set; } = string.Empty;

        /// <summary>Laboratory department or section assigned to.</summary>
        public string LabDepartment { get; set; } = string.Empty;

        /// <summary>Work shift assignment (e.g., Morning, Afternoon, Night).</summary>
        public string Shift { get; set; } = string.Empty;

        /// <summary>Hashed password (not exposed to UI).</summary>
        public string? Password { get; set; }

        /// <summary>Flag indicating password must be changed on next login.</summary>
        public bool? MustChangePassword { get; set; }

        /// <summary>False when the lab manager has archived this account.</summary>
        public bool IsActive { get; set; } = true;

        /// <summary>Collection of test type IDs the technician is qualified to perform.</summary>
        public ICollection<int> AssignedTestTypeIds { get; set; } = new List<int>();
    }
}
