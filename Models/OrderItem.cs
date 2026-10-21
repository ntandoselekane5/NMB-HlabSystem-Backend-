using System;
using System.ComponentModel.DataAnnotations;

namespace NMB_HlabSystem_Backend_.Models
{
    /// <summary>
    /// Represents a line item in a purchase order.
    /// </summary>
    public class OrderItem
    {
        /// <summary>Primary key.</summary>
        public int Id { get; set; }

        /// <summary>Foreign key to the order.</summary>
        public int OrderId { get; set; }

        /// <summary>Navigation property to the order.</summary>
        public Order Order { get; set; } = null!;

        /// <summary>Foreign key to the consumable being ordered.</summary>
        public int ConsumableId { get; set; }

        /// <summary>Navigation property to the consumable.</summary>
        public Consumable Consumable { get; set; } = null!;

        /// <summary>Quantity of the consumable ordered.</summary>
        public int QuantityOrdered { get; set; }

        /// <summary>Current status of this line item (e.g., Ordered, Partial, Received, Cancelled).</summary>
        [MaxLength(50)]
        public string Status { get; set; } = "Ordered";

        /// <summary>Reason if this line item was cancelled.</summary>
        [MaxLength(500)]
        public string? CancellationReason { get; set; }

        /// <summary>Date when this line item was received, if applicable.</summary>
        public DateTime? DateReceived { get; set; }

        /// <summary>Date when this line item was cancelled, if applicable.</summary>
        public DateTime? DateCancelled { get; set; }
    }
}
