namespace NMB_HlabSystem_Backend_.Models
{
    /// <summary>
    /// Represents a single row in the lab reports summary.
    /// </summary>
    public class ReportRow
    {
        /// <summary>Name of the test category.</summary>
        public string CategoryName { get; set; } = string.Empty;

        /// <summary>Total number of tests performed in this category during the reporting period.</summary>
        public int TotalTestsPerformed { get; set; }
    }
}
