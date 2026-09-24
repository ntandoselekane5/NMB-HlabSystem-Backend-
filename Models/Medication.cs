using System.ComponentModel.DataAnnotations;

namespace NMB_HlabSystem_Backend_.Models
{
    public class Medication
    {
        public int Id { get; set; }
        [Required, MaxLength(100)]
        public string Name { get; set; } = string.Empty;
        [MaxLength(100)]
        public string? GenericName { get; set; }
        public int CategoryId { get; set; }
        public MedicationCategory Category { get; set; } = null!;
        [Required, MaxLength(40)]
        public string DosageForm { get; set; } = string.Empty;
        [MaxLength(50)]
        public string? Strength { get; set; }
        [MaxLength(1000)]
        public string? Notes { get; set; }
        public bool IsArchived { get; set; }
    }
}
