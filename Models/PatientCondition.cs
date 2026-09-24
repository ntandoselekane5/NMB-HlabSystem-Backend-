namespace NMB_HlabSystem_Backend_.Models
{
    public class PatientCondition
    {
        public int UserId { get; set; }
        public PatientProfile PatientProfile { get; set; } = null!;
        public int ConditionId { get; set; }
        public MedicalCondition Condition { get; set; } = null!;
    }
}
