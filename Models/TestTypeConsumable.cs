using System.ComponentModel.DataAnnotations;

namespace NMB_HlabSystem_Backend_.Models
{
    /// <summary>
    /// Represents the many-to-many relationship between test types and consumables,
    /// including the quantity of each consumable required per test.
    /// </summary>
    public class TestTypeConsumable
    {
        /// <summary>Foreign key to test type.</summary>
        public int TestTypesId { get; set; }

        /// <summary>Navigation property to test type.</summary>
        public TestType TestType { get; set; } = null!;

        /// <summary>Foreign key to consumable.</summary>
        public int ConsumablesId { get; set; }

        /// <summary>Navigation property to consumable.</summary>
        public Consumable Consumable { get; set; } = null!;

        /// <summary>Quantity of the consumable required for each test of this type.</summary>
        public int Quantity { get; set; } = 1;
    }
}
