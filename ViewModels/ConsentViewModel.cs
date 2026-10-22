namespace NMB_HlabSystem_Backend_.ViewModels
{
    public class ConsentDoctorOption
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Specialty { get; set; } = string.Empty;
    }

    public class ConsentResultOption
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        public string Date { get; set; } = string.Empty;
        public List<int> OrderingDoctorIds { get; set; } = new();
    }

    public class ConsentPendingRequestOption
    {
        public int RequestId { get; set; }
        public int DoctorUserId { get; set; }
        public string DoctorName { get; set; } = string.Empty;
        public string Specialty { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public DateTime RequestedAtUtc { get; set; }
    }

    public class ConsentViewModel
    {
        public List<ConsentDoctorOption> Doctors { get; set; } = new();
        public List<ConsentResultOption> Results { get; set; } = new();
        public Dictionary<int, List<int>> GrantedResultIds { get; set; } = new();
        public List<ConsentPendingRequestOption> PendingRequests { get; set; } = new();
    }

    public class SaveConsentRequest
    {
        public int DoctorUserId { get; set; }
        public List<int> ResultIds { get; set; } = new();
    }

    public class RespondConsentRequest
    {
        public int RequestId { get; set; }
        /// <summary>grant | decline</summary>
        public string Decision { get; set; } = "grant";
    }
}
