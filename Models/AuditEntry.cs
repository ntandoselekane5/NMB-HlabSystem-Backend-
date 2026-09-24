using System.ComponentModel.DataAnnotations;

namespace NMB_HlabSystem_Backend_.Models
{
    public class AuditEntry
    {
        public long Id { get; set; }
        public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;
        public int? UserId { get; set; }
        [Required, MaxLength(256)]
        public string Actor { get; set; } = string.Empty;
        [Required, MaxLength(40)]
        public string Role { get; set; } = string.Empty;
        [Required, MaxLength(20)]
        public string Action { get; set; } = string.Empty;
        [Required, MaxLength(300)]
        public string Description { get; set; } = string.Empty;
        [MaxLength(50)]
        public string? IpAddress { get; set; }
    }
}
