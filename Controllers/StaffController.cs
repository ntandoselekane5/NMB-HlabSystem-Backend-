using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NMB_HlabSystem_Backend_.Models;

namespace NMB_HlabSystem_Backend_.Controllers
{
    // Staff accounts need a role profile (HPCSA, employee number, shift, ...), which only Admin/CreateUser captures.
    [Authorize(Roles = nameof(UserRole.Admin))]
    public class StaffController : Controller
    {
        [HttpGet]
        public IActionResult Create() => RedirectToAction("CreateUser", "Admin");
    }
}
