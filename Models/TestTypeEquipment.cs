using System.ComponentModel.DataAnnotations;

namespace NMB_HlabSystem_Backend_.Models
{
    /// <summary>
    /// Represents the many-to-many relationship between test types and equipment.
    /// </summary>
    public class TestTypeEquipment
    {
        /// <summary>Foreign key to test type.</summary>
        public int TestTypesId { get; set; }

        /// <summary>Navigation property to test type.</summary>
        public TestType TestType { get; set; } = null!;

        /// <summary>Foreign key to bench equipment.</summary>
        public int BenchEquipmentsId { get; set; }

        /// <summary>Navigation property to bench equipment.</summary>
        public BenchEquipment BenchEquipment { get; set; } = null!;
    }
}
