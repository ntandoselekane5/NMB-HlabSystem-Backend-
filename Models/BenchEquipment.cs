using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace NMB_HlabSystem_Backend_.Models
{
    /// <summary>
    /// Represents laboratory bench equipment (e.g., Analyzer, Centrifuge).
    /// </summary>
    public class BenchEquipment
    {
        /// <summary>Primary key.</summary>
        public int Id { get; set; }

        /// <summary>Name of the equipment.</summary>
        [Required, MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        /// <summary>Purpose and function of the equipment.</summary>
        [MaxLength(500)]
        public string Purpose { get; set; } = string.Empty;

        /// <summary>File name of the equipment image for visual identification.</summary>
        [MaxLength(255)]
        public string ImageFileName { get; set; } = string.Empty;

        /// <summary>Indicates if this equipment is currently available for use.</summary>
        public bool IsActive { get; set; } = true;

        /// <summary>Collection of test types that require this equipment.</summary>
        public ICollection<TestType> TestTypes { get; set; } = new List<TestType>();
    }
}
