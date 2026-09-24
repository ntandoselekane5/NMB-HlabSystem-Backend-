namespace NMB_HlabSystem_Backend_.Models
{
    public class PatientAllergy
    {
        public int UserId { get; set; }
        public PatientProfile PatientProfile { get; set; } = null!;
        public int AllergyId { get; set; }
        public Allergy Allergy { get; set; } = null!;
    }
}
