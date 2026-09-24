using System.ComponentModel.DataAnnotations;

namespace NMB_HlabSystem_Backend_.ViewModels
{
    public class MedicalHistoryOption
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public bool Archived { get; set; }
    }

    public class MedicalHistoryViewModel
    {
        public List<int> ConditionIds { get; set; } = new();
        public List<int> AllergyIds { get; set; } = new();
        public List<int> MedicationIds { get; set; } = new();

        public List<MedicalHistoryOption> Conditions { get; set; } = new();
        public List<MedicalHistoryOption> Allergies { get; set; } = new();
        public List<MedicalHistoryOption> Medications { get; set; } = new();
    }
}
