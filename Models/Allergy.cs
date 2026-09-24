using System.ComponentModel.DataAnnotations;
namespace NMB_HlabSystem_Backend_.Models
{
    public class Allergy
    {
        public int Id { get; set; }
        [Required, MaxLength(100)]
        public string Name { get; set; } = string.Empty;
        public int CategoryId { get; set; }
        public AllergyCategory Category { get; set; } = null!;
        [Required, MaxLength(20)]
        public string Severity { get; set; } = string.Empty;
        [MaxLength(1000)]
        public string? CommonReaction { get; set; }
        public bool IsArchived { get; set; }
    }
}
