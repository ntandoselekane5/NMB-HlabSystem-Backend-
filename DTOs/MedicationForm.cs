using System.ComponentModel.DataAnnotations;
using NMB_HlabSystem_Backend_.Validation;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace NMB_HlabSystem_Backend_.DTOs
{
    public class MedicationForm
    {
        public int Id { get; set; }
        [Required, CatalogueName, MaxLength(100)]
        public string Name { get; set; } = string.Empty;
        [CatalogueName, MaxLength(100)]
        public string? GenericName { get; set; }
        [Required(ErrorMessage = "Select a category.")]
        public int? CategoryId { get; set; }
        [Required, MaxLength(40)]
        [RegularExpression(@"^(Tablet|Capsule|Syrup|Injection|Cream|Drops|Inhaler)$", ErrorMessage = "Select a valid dosage form.")]
        public string DosageForm { get; set; } = string.Empty;
        [MaxLength(50)]
        [RegularExpression(@"^$|^(?=.*[\p{L}\p{N}])[\p{L}\p{N}\s./%]{1,50}$", ErrorMessage = "Strength can contain letters, numbers and a unit, for example 500 mg.")]
        public string? Strength { get; set; }
        [MaxLength(200, ErrorMessage = "Notes cannot be longer than 200 characters.")]
        public string? Notes { get; set; }
        public List<SelectListItem> Categories { get; set; } = new();
    }
}
