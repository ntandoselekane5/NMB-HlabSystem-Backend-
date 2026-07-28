using Microsoft.AspNetCore.Authorization;
using NMB_HlabSystem_Backend_.Data;
using NMB_HlabSystem_Backend_.Models;

namespace NMB_HlabSystem_Backend_.Controllers
{
    [Authorize(Roles = nameof(UserRole.Patient))]
    public class PatientController : BaseProfileController
    {
        public PatientController(ApplicationDbContext db) : base(db) { }

        // TODO: create ~/Views/Shared/_PatientLayout.cshtml
        protected override string LayoutPath => "~/Views/Shared/_PatientLayout.cshtml";

        // Patient-specific pages (viewing own results, booking, etc.) go here.
    }
}
