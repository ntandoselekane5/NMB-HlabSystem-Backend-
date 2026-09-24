using System.ComponentModel.DataAnnotations;
namespace NMB_HlabSystem_Backend_.Models
{
    public class MedicalCondition
    {
        public int Id { get; set; }
        [Required, MaxLength(100)]
        public string Name { get; set; } = string.Empty;
        public int CategoryId { get; set; }
        public ConditionCategory Category { get; set; } = null!;
        [MaxLength(20)]
        public string? ICDCode { get; set; }
        [MaxLength(1000)]
        public string? Description { get; set; }
        [MaxLength(20)]
        public string? Severity { get; set; }
        public bool IsArchived { get; set; }
    }
}
