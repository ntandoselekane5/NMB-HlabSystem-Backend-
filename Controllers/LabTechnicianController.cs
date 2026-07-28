using Microsoft.AspNetCore.Authorization;
using NMB_HlabSystem_Backend_.Data;
using NMB_HlabSystem_Backend_.Models;

namespace NMB_HlabSystem_Backend_.Controllers
{
    [Authorize(Roles = nameof(UserRole.LabTechnician))]
    public class LabTechnicianController : BaseProfileController
    {
        public LabTechnicianController(ApplicationDbContext db) : base(db) { }

        // TODO: create ~/Views/Shared/_LabTechnicianLayout.cshtml
        protected override string LayoutPath => "~/Views/Shared/_LabTechnicianLayout.cshtml";

        // Lab Technician-specific pages (capturing test results, etc.) go here.
    }
}
