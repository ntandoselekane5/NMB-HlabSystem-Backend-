using System.ComponentModel.DataAnnotations;

namespace NMB_HlabSystem_Backend_.Models
{
    public class MedicationCategory
    {
        [Key]
        public int Id { get; set; }

        [Required, MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        [Required, MaxLength(10)]
        public string Code { get; set; } = string.Empty;

        public bool IsArchived { get; set; }
    }
}
