namespace NMB_HlabSystem_Backend_.Models
{
    public class ResultConsent
    {
        public int PatientUserId { get; set; }
        public PatientProfile PatientProfile { get; set; } = null!;
        public int DoctorUserId { get; set; }
        public DoctorProfile DoctorProfile { get; set; } = null!;
        public int ResultId { get; set; }
        public PatientTestResult Result { get; set; } = null!;
        public DateTime GrantedAtUtc { get; set; } = DateTime.UtcNow;

        /// <summary>Set when the patient withdraws this doctor's access. A row stays so it is not granted again automatically.</summary>
        public DateTime? RevokedAtUtc { get; set; }
    }
}
