using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NMB_HlabSystem_Backend_.Models
{
    /// <summary>
    /// Represents a laboratory consumable (e.g., reagent, pipette tip, collection tube).
    /// </summary>
    public class Consumable
    {
        /// <summary>Primary key.</summary>
        public int Id { get; set; }

        /// <summary>Name of the consumable.</summary>
        [Required, MaxLength(150)]
        public string ConsumableName { get; set; } = string.Empty;

        /// <summary>Reorder level quantity - triggers alert when stock falls below this.</summary>
        public int ReorderLevel { get; set; }

        /// <summary>Current quantity of this consumable on hand.</summary>
        public int QuantityOnHand { get; set; }

        /// <summary>Indicates if this consumable is currently active for use.</summary>
        public bool IsActive { get; set; } = true;

        /// <summary>Foreign key to the supplier of this consumable.</summary>
        public int SupplierId { get; set; }

        /// <summary>Navigation property to the supplier.</summary>
        public Supplier Supplier { get; set; } = null!;

        /// <summary>Supplier name for UI display (not persisted).</summary>
        [NotMapped]
        public string SupplierName { get; set; } = string.Empty;

        /// <summary>Collection of test types that use this consumable.</summary>
        public ICollection<TestType> TestTypes { get; set; } = new List<TestType>();
    }
}
