using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace NMB_HlabSystem_Backend_.DTOs
{
    public class MedicationForm
    {
        public int Id { get; set; }
        [Required, MaxLength(100)]
        public string Name { get; set; } = string.Empty;
        [MaxLength(100)]
        public string? GenericName { get; set; }
        [Required(ErrorMessage = "Select a category.")]
        public int? CategoryId { get; set; }
        [Required, MaxLength(40)]
        public string DosageForm { get; set; } = string.Empty;
        [MaxLength(50)]
        public string? Strength { get; set; }
        [MaxLength(200, ErrorMessage = "Notes cannot be longer than 200 characters.")]
        public string? Notes { get; set; }
        public List<SelectListItem> Categories { get; set; } = new();
    }
}
