using System.ComponentModel.DataAnnotations;
using NMB_HlabSystem_Backend_.Validation;
using Microsoft.AspNetCore.Mvc.Rendering;
namespace NMB_HlabSystem_Backend_.DTOs
{
    public class AllergyForm
    {
        public int Id { get; set; }
        [Required, CatalogueName, MaxLength(100)]
        public string Name { get; set; } = string.Empty;
        [Required(ErrorMessage = "Select a category.")]
        public int? CategoryId { get; set; }
        [Required, MaxLength(20)]
        [RegularExpression(@"^(Mild|Moderate|Severe)$", ErrorMessage = "Select Mild, Moderate or Severe.")]
        public string Severity { get; set; } = string.Empty;
        [MaxLength(200, ErrorMessage = "Notes cannot be longer than 200 characters.")]
        public string? CommonReaction { get; set; }
        public List<SelectListItem> Categories { get; set; } = new();
    }
}
