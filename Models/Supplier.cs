using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace NMB_HlabSystem_Backend_.Models
{
    /// <summary>
    /// Represents a supplier of laboratory consumables and equipment.
    /// </summary>
    public class Supplier
    {
        /// <summary>Primary key.</summary>
        public int Id { get; set; }

        /// <summary>Name of the supplier company.</summary>
        [Required, MaxLength(150)]
        public string SupplierName { get; set; } = string.Empty;

        /// <summary>Primary contact person at the supplier.</summary>
        [MaxLength(100)]
        public string ContactPerson { get; set; } = string.Empty;

        /// <summary>Email address for communications with the supplier.</summary>
        [MaxLength(100)]
        public string EmailAddress { get; set; } = string.Empty;

        /// <summary>Indicates if this supplier is currently active.</summary>
        public bool IsActive { get; set; } = true;

        /// <summary>Collection of consumables supplied by this supplier.</summary>
        public ICollection<Consumable> Consumables { get; set; } = new List<Consumable>();
    }
}
