using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
namespace NMB_HlabSystem_Backend_.DTOs
{
    public class ConditionForm
    {
        public int Id { get; set; }
        [Required, MaxLength(100)]
        public string Name { get; set; } = string.Empty;
        [Required(ErrorMessage = "Select a category.")]
        public int? CategoryId { get; set; }
        [MaxLength(20)]
        public string? ICDCode { get; set; }
        [MaxLength(200, ErrorMessage = "Notes cannot be longer than 200 characters.")]
        public string? Description { get; set; }
        [MaxLength(20)]
        public string? Severity { get; set; }
        public List<SelectListItem> Categories { get; set; } = new();
    }
}
