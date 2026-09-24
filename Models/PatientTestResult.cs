using System.ComponentModel.DataAnnotations;

namespace NMB_HlabSystem_Backend_.Models
{
    // Published results are the only results a patient may share.
    public class PatientTestResult
    {
        public int Id { get; set; }
        public int PatientUserId { get; set; }
        public PatientProfile PatientProfile { get; set; } = null!;
        [Required, MaxLength(150)] public string Name { get; set; } = string.Empty;
        [Required, MaxLength(100)] public string Category { get; set; } = string.Empty;
        public DateTime ResultDateUtc { get; set; }
        public bool IsPublished { get; set; }
    }
}
