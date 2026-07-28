using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NMB_HlabSystem_Backend_.Data;
using NMB_HlabSystem_Backend_.Models;

namespace NMB_HlabSystem_Backend_.Controllers
{
    [Authorize(Roles = nameof(UserRole.Admin))]
    public class AdminController : BaseProfileController
    {
        public AdminController(ApplicationDbContext db) : base(db)
        {
        }


        protected override string LayoutPath =>
            "~/Views/Shared/_AdminLayout.cshtml";



        // GET: /Admin/Dashboard
        public IActionResult Dashboard()
        {
            return View();
        }
    }
}