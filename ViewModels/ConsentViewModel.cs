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
    }

    public class ConsentViewModel
    {
        public List<ConsentDoctorOption> Doctors { get; set; } = new();
        public List<ConsentResultOption> Results { get; set; } = new();
        public Dictionary<int, List<int>> GrantedResultIds { get; set; } = new();
    }

    public class SaveConsentRequest
    {
        public int DoctorUserId { get; set; }
        public List<int> ResultIds { get; set; } = new();
    }
}
