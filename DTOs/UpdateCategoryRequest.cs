using System.ComponentModel.DataAnnotations;
using NMB_HlabSystem_Backend_.Validation;

namespace NMB_HlabSystem_Backend_.DTOs
{
    public class UpdateCategoryRequest
    {
        [Range(1, int.MaxValue)]
        public int Id { get; set; }

        [Required]
        public string Type { get; set; } = string.Empty;

        [Required, CatalogueName, MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        [Required, MaxLength(10)]
        [RegularExpression(@"^[A-Za-z0-9-]{2,10}$", ErrorMessage = "Use 2 to 10 letters, numbers, or hyphens.")]
        public string Code { get; set; } = string.Empty;
    }
}
