using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace NMB_HlabSystem_Backend_.Models
{
    /// <summary>
    /// Represents a purchase order for laboratory consumables.
    /// </summary>
    public class Order
    {
        /// <summary>Primary key.</summary>
        public int Id { get; set; }

        /// <summary>Unique order number for tracking and reference.</summary>
        [Required, MaxLength(50)]
        public string OrderNumber { get; set; } = string.Empty;

        /// <summary>Foreign key to the supplier.</summary>
        public int SupplierId { get; set; }

        /// <summary>Navigation property to the supplier.</summary>
        public Supplier Supplier { get; set; } = null!;

        /// <summary>Date when the order was placed.</summary>
        public DateTime OrderDate { get; set; } = DateTime.Today;

        /// <summary>Current status of the order (e.g., Ordered, Partial, Received, Cancelled).</summary>
        [MaxLength(50)]
        public string Status { get; set; } = "Ordered";

        /// <summary>Reason if the order was cancelled.</summary>
        [MaxLength(500)]
        public string? CancellationReason { get; set; }

        /// <summary>Date when the order was cancelled, if applicable.</summary>
        public DateTime? DateCancelled { get; set; }

        /// <summary>Date when the complete order was received.</summary>
        public DateTime? DateCompleted { get; set; }

        /// <summary>Indicates if this order is currently active.</summary>
        public bool IsActive { get; set; } = true;

        /// <summary>Collection of items in this order.</summary>
        public ICollection<OrderItem> Items { get; set; } = new List<OrderItem>();
    }
}
