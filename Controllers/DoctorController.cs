using Microsoft.AspNetCore.Authorization;
using NMB_HlabSystem_Backend_.Data;
using NMB_HlabSystem_Backend_.Models;

namespace NMB_HlabSystem_Backend_.Controllers
{
    [Authorize(Roles = nameof(UserRole.Doctor))]
    public class DoctorController : BaseProfileController
    {
        public DoctorController(ApplicationDbContext db) : base(db) { }

        // TODO: create ~/Views/Shared/_DoctorLayout.cshtml (can start as a
        // copy of _AdminLayout.cshtml with Doctor-specific nav links)
        protected override string LayoutPath => "~/Views/Shared/_DoctorLayout.cshtml";

        // Doctor-specific pages (viewing/approving results, etc.) go here.
    }
}
