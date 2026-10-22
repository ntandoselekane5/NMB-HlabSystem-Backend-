using System;
using System.Collections.Generic;

namespace NMB_HlabSystem_Backend_.Models
{
    /// <summary>
    /// View model for the lab reports page.
    /// </summary>
    public class ReportsViewModel
    {
        /// <summary>Start date for the reporting period filter.</summary>
        public DateTime StartDate { get; set; }

        /// <summary>End date for the reporting period filter.</summary>
        public DateTime EndDate { get; set; }

        /// <summary>Collection of report rows containing test category summaries.</summary>
        public List<ReportRow> ReportRows { get; set; } = new();

        /// <summary>Purchase orders placed during the reporting period.</summary>
        public List<ManagerOrderLine> Orders { get; set; } = new();

        /// <summary>Active consumables currently at or below their reorder level.</summary>
        public List<ManagerStockLine> Stock { get; set; } = new();

        /// <summary>When this report was assembled.</summary>
        public DateTime GeneratedAt { get; set; } = DateTime.Now;
    }

    /// <summary>One purchase order on the laboratory management report.</summary>
    public class ManagerOrderLine
    {
        public string OrderNumber { get; set; } = string.Empty;
        public string Supplier { get; set; } = string.Empty;
        public DateTime OrderedOn { get; set; }
        public string Status { get; set; } = string.Empty;
        public int Lines { get; set; }
        public int Quantity { get; set; }
    }

    /// <summary>One consumable on the reorder section of the management report.</summary>
    public class ManagerStockLine
    {
        public string Consumable { get; set; } = string.Empty;
        public string Supplier { get; set; } = string.Empty;
        public int OnHand { get; set; }
        public int ReorderLevel { get; set; }
        public int Shortfall => Math.Max(0, ReorderLevel - OnHand);
    }
}
