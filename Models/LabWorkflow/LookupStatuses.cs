using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NMB_HlabSystem_Backend_.Models.LabWorkflow
{
    [Table("RequestStatuses")]
    public class RequestStatus
    {
        [Key]
        public int Id { get; set; }

        [Required, MaxLength(50)]
        public string StatusName { get; set; } = string.Empty;
    }

    [Table("ProgressStatuses")]
    public class ProgressStatus
    {
        [Key]
        public int Id { get; set; }

        [Required, MaxLength(50)]
        public string StatusName { get; set; } = string.Empty;
    }

    [Table("ResultStatuses")]
    public class ResultStatus
    {
        [Key]
        public int Id { get; set; }

        [Required, MaxLength(50)]
        public string StatusName { get; set; } = string.Empty;
    }
}
