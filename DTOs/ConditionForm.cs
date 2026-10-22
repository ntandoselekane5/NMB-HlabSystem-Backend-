using System.ComponentModel.DataAnnotations;
using NMB_HlabSystem_Backend_.Validation;
using Microsoft.AspNetCore.Mvc.Rendering;
namespace NMB_HlabSystem_Backend_.DTOs
{
    public class ConditionForm
    {
        public int Id { get; set; }
        [Required, CatalogueName, MaxLength(100)]
        public string Name { get; set; } = string.Empty;
        [Required(ErrorMessage = "Select a category.")]
        public int? CategoryId { get; set; }
        [IcdCode, MaxLength(20)]
        public string? ICDCode { get; set; }
        [MaxLength(200, ErrorMessage = "Notes cannot be longer than 200 characters.")]
        public string? Description { get; set; }
        [RegularExpression(@"^(Mild|Moderate|Chronic|Critical)?$", ErrorMessage = "Select a valid severity.")]
        [MaxLength(20)]
        public string? Severity { get; set; }
        public List<SelectListItem> Categories { get; set; } = new();
    }
}
