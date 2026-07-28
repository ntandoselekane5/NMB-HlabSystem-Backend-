using Microsoft.AspNetCore.Authorization;
using NMB_HlabSystem_Backend_.Data;
using NMB_HlabSystem_Backend_.Models;

namespace NMB_HlabSystem_Backend_.Controllers
{
    [Authorize(Roles = nameof(UserRole.LabManager))]
    public class LabManagerController : BaseProfileController
    {
        public LabManagerController(ApplicationDbContext db) : base(db) { }

        // TODO: create ~/Views/Shared/_LabManagerLayout.cshtml
        protected override string LayoutPath => "~/Views/Shared/_LabManagerLayout.cshtml";

        // Lab Manager-specific pages (approvals, oversight, reporting) go here.
    }
}
