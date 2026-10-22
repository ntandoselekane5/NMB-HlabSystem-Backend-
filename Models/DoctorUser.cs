namespace NMB_HlabSystem_Backend_.Models
{
    /// <summary>
    /// DTO representing a doctor user for lab manager operations.
    /// </summary>
    public class DoctorUser
    {
        /// <summary>Primary key / User ID.</summary>
        public int Id { get; set; }

        /// <summary>First name of the doctor.</summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>Last name of the doctor.</summary>
        public string Surname { get; set; } = string.Empty;

        /// <summary>Email address of the doctor.</summary>
        public string EmailAddress { get; set; } = string.Empty;

        /// <summary>Contact phone number of the doctor.</summary>
        public string ContactNumber { get; set; } = string.Empty;

        /// <summary>HPCSA registration number.</summary>
        public string HpcsaNumber { get; set; } = string.Empty;

        /// <summary>Medical specialty or field of practice.</summary>
        public string? Specialty { get; set; }

        /// <summary>Hashed password (not exposed to UI).</summary>
        public string? Password { get; set; }

        /// <summary>Flag indicating password must be changed on next login.</summary>
        public bool? MustChangePassword { get; set; }

        /// <summary>False when the lab manager has archived this account.</summary>
        public bool IsActive { get; set; } = true;
    }
}
