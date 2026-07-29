using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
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
        public IActionResult Dashboard()
        {
            return View();
        }

        public IActionResult Profile()
        {
            return View();
        }

        public IActionResult MedicalHistory()
        {
            return View();
        }

        public IActionResult TestRequests()
        {
            return View();
        }

        public IActionResult ViewResult(int id)
        {
            ViewBag.ResultId = id;
            return View();
        }

        public IActionResult Consent()
        {
            return View();
        }

        public IActionResult Reports()
        {
            return View();
        }
    }
}
