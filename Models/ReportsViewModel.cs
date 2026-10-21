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
    }
}
