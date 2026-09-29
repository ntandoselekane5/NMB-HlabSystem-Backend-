namespace NMB_HlabSystem_Backend_.ViewModels
{
    public record AdminRequestRow(
        int Id,
        string RequestNumber,
        DateTime RequestDate,
        string Urgency,
        string Status,
        string PatientName,
        string DoctorName,
        int TestCount,
        int VerifiedCount);

    public class AdminTestRequestsViewModel
    {
        public string? Status { get; set; }
        public string? Search { get; set; }
        public IReadOnlyList<string> Statuses { get; set; } = Array.Empty<string>();
        public IReadOnlyList<AdminRequestRow> Rows { get; set; } = Array.Empty<AdminRequestRow>();
    }

    public record AdminCatalogueTest(
        string TestName,
        string SampleType,
        string Unit,
        decimal RangeMin,
        decimal RangeMax,
        int TurnaroundMinutes,
        int TechnicianCount,
        bool IsActive);

    public record AdminCatalogueCategory(
        string CategoryName,
        string Description,
        bool IsActive,
        IReadOnlyList<AdminCatalogueTest> Tests);

    public record AdminCountRow(string Label, int Count);

    public class AdminReportsViewModel
    {
        public DateTime From { get; set; }
        public DateTime To { get; set; }
        public int RequestsCreated { get; set; }
        public int TestsVerified { get; set; }
        public int ResultsReleased { get; set; }
        public int RequestsCancelled { get; set; }
        public int Rejections { get; set; }
        public double? AverageTurnaroundHours { get; set; }
        public IReadOnlyList<AdminCountRow> RequestsByStatus { get; set; } = Array.Empty<AdminCountRow>();
        public IReadOnlyList<AdminCountRow> TestsByCategory { get; set; } = Array.Empty<AdminCountRow>();
        public IReadOnlyList<AdminCountRow> ActiveUsersByRole { get; set; } = Array.Empty<AdminCountRow>();
        public IReadOnlyList<AdminCountRow> ActivityByAction { get; set; } = Array.Empty<AdminCountRow>();
    }

    public record AdminAlert(string Tone, string Icon, string Title, string Detail, string? Link);

    public record AdminActivity(DateTime At, string Actor, string Role, string Action, string Description);

    public class AdminAuditLogViewModel
    {
        public string? Search { get; set; }
        public string? Action { get; set; }
        public string? Role { get; set; }
        public DateTime? OnDate { get; set; }
        public int Page { get; set; } = 1;
        public int PageCount { get; set; } = 1;
        public int TotalCount { get; set; }
        public IReadOnlyList<string> Actions { get; set; } = Array.Empty<string>();
        public IReadOnlyList<string> Roles { get; set; } = Array.Empty<string>();
        public IReadOnlyList<NMB_HlabSystem_Backend_.Models.AuditEntry> Rows { get; set; } = Array.Empty<NMB_HlabSystem_Backend_.Models.AuditEntry>();
    }

    public class AdminNotificationsViewModel
    {
        public IReadOnlyList<AdminAlert> Alerts { get; set; } = Array.Empty<AdminAlert>();
        public IReadOnlyList<AdminActivity> Activity { get; set; } = Array.Empty<AdminActivity>();
    }
}
