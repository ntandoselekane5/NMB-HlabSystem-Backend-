using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace NMB_HlabSystem_Backend_.Models
{
    /// <summary>
    /// Represents a category for test types (e.g., Haematology, Chemistry).
    /// </summary>
    public class TestCategory
    {
        /// <summary>Primary key.</summary>
        public int Id { get; set; }

        /// <summary>Name of the test category.</summary>
        [Required, MaxLength(100)]
        public string CategoryName { get; set; } = string.Empty;

        /// <summary>Description of the category and its purpose.</summary>
        [MaxLength(500)]
        public string Description { get; set; } = string.Empty;

        /// <summary>Indicates if this category is currently active.</summary>
        public bool IsActive { get; set; } = true;

        /// <summary>Collection of test types within this category.</summary>
        public ICollection<TestType> TestTypes { get; set; } = new List<TestType>();
    }
}
