using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace NMB_HlabSystem_Backend_.Models
{
    /// <summary>
    /// Represents a type of biological sample (e.g., Whole Blood, Serum).
    /// </summary>
    public class SampleType
    {
        /// <summary>Primary key.</summary>
        public int Id { get; set; }

        /// <summary>Name of the sample type.</summary>
        [Required, MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        /// <summary>Description of the sample type and collection requirements.</summary>
        [MaxLength(500)]
        public string Description { get; set; } = string.Empty;

        /// <summary>Indicates if this sample type is currently active.</summary>
        public bool IsActive { get; set; } = true;

        /// <summary>Color of the collection tube for this sample type.</summary>
        [MaxLength(40)]
        public string? TubeColour { get; set; }

        /// <summary>How long the specimen remains suitable after collection (in minutes).</summary>
        public int SpecimenViabilityMinutes { get; set; }

        /// <summary>How long the specimen remains suitable when refrigerated (in minutes).</summary>
        public int RefrigeratedStabilityMinutes { get; set; }

        /// <summary>Collection of test types that use this sample type.</summary>
        public ICollection<TestType> TestTypes { get; set; } = new List<TestType>();
    }
}
