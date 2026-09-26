using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NMB_HlabSystem_Backend_.Models
{
    /// <summary>
    /// Many-to-many: a technician may perform many test types;
    /// a test type may be assigned to many technicians.
    /// </summary>
    public class LabTechnicianTestAssignment
    {
        public int LabTechnicianUserId { get; set; }
        public LabTechnicianProfile Technician { get; set; } = null!;

        public int TestTypeId { get; set; }
        public TestType TestType { get; set; } = null!;
    }
}
