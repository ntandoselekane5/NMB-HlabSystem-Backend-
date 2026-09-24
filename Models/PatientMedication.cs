namespace NMB_HlabSystem_Backend_.Models
{
    public class PatientMedication
    {
        public int UserId { get; set; }
        public PatientProfile PatientProfile { get; set; } = null!;
        public int MedicationId { get; set; }
        public Medication Medication { get; set; } = null!;
    }
}
