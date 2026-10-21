using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace NMB_HlabSystem_Backend_.Models
{
    /// <summary>
    /// Represents a specific type of laboratory test (e.g., Blood Count).
    /// </summary>
    public class TestType
    {
        /// <summary>Primary key.</summary>
        public int Id { get; set; }

        /// <summary>Name of the test type.</summary>
        [Required, MaxLength(100)]
        public string TestName { get; set; } = string.Empty;

        /// <summary>Foreign key to the test category.</summary>
        public int CategoryId { get; set; }

        /// <summary>Navigation property to the test category.</summary>
        public TestCategory Category { get; set; } = null!;

        /// <summary>Foreign key to the sample type required for this test.</summary>
        public int SampleTypeId { get; set; }

        /// <summary>Navigation property to the sample type.</summary>
        public SampleType SampleType { get; set; } = null!;

        /// <summary>Unit of measurement for test results (e.g., g/dL, cells/µL).</summary>
        [MaxLength(50)]
        public string UnitOfMeasurement { get; set; } = string.Empty;

        /// <summary>Minimum value for normal range.</summary>
        [Precision(18, 2)]
        public decimal NormalRangeMin { get; set; }

        /// <summary>Maximum value for normal range.</summary>
        [Precision(18, 2)]
        public decimal NormalRangeMax { get; set; }

        /// <summary>Expected turnaround time in minutes.</summary>
        public int TurnaroundTimeMinutes { get; set; }

        /// <summary>Shorter specimen viability window than the sample type, if applicable.</summary>
        public int? SpecimenViabilityMinutes { get; set; }

        /// <summary>Shorter refrigerated stability window than the sample type, if applicable.</summary>
        public int? RefrigeratedStabilityMinutes { get; set; }

        /// <summary>Indicates if this test type is currently active.</summary>
        public bool IsActive { get; set; } = true;

        /// <summary>Set when the parent category was archived, allowing restoration.</summary>
        public bool ArchivedWithCategory { get; set; }

        // ========= NotMapped Properties (UI only, not stored) =========

        /// <summary>Sample type name for UI display (not persisted).</summary>
        [NotMapped]
        public string SampleTypeName { get; set; } = string.Empty;

        /// <summary>IDs of consumables associated with this test (not persisted).</summary>
        [NotMapped]
        public List<int> ConsumableIds { get; set; } = new();

        /// <summary>Quantities of consumables for this test (not persisted).</summary>
        [NotMapped]
        public Dictionary<int, int> ConsumableQuantities { get; set; } = new();

        /// <summary>IDs of lab technicians qualified for this test (not persisted).</summary>
        [NotMapped]
        public List<int> TechnicianIds { get; set; } = new();

        /// <summary>IDs of bench equipment needed for this test (not persisted).</summary>
        [NotMapped]
        public List<int> BenchEquipmentIds { get; set; } = new();

        // ========= Navigation Properties =========

        /// <summary>Collection of consumables required for this test.</summary>
        public ICollection<Consumable> Consumables { get; set; } = new List<Consumable>();

        /// <summary>Collection of lab technicians qualified for this test.</summary>
        public ICollection<LabTechnicianProfile> Technicians { get; set; } = new List<LabTechnicianProfile>();

        /// <summary>Collection of bench equipment required for this test.</summary>
        public ICollection<BenchEquipment> BenchEquipment { get; set; } = new List<BenchEquipment>();
    }
}
