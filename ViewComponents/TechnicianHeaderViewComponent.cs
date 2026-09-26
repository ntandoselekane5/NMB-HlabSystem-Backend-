// ============================================================
//  TechnicianHeaderViewComponent.cs  -  NMB_HLabSys (VIEWS)
// ============================================================
using Microsoft.AspNetCore.Mvc;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using NMB_HlabSystem_Backend_.Services;
using NMB_HlabSystem_Backend_.ViewModels;

namespace NMB_HlabSystem_Backend_.ViewComponents
{
    public class TechnicianHeaderViewComponent : ViewComponent
    {
        private readonly ILabTechnicianWorkflowService _lab;

        public TechnicianHeaderViewComponent(ILabTechnicianWorkflowService lab) => _lab = lab;

        public Task<IViewComponentResult> InvokeAsync()
        {
            var displayName = HttpContext.User?.Identity?.Name ?? "Lab Technician";
            var userId = HttpContext.User?.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userId))
            {
                return Task.FromResult<IViewComponentResult>(View(new TechnicianHeaderModel
                {
                    Email = displayName,
                    PhotoPath = "/uploads/default-tech.png",
                }));
            }

            var photo = "/uploads/default-tech.png";

            _lab.GenerateNotificationsForTechnician(userId);
            var notifications = _lab.AllNotificationsForTechnician(userId);

            return Task.FromResult<IViewComponentResult>(View(new TechnicianHeaderModel
            {
                Email = displayName,
                PhotoPath = photo,
                UnreadNotificationCount = notifications.Count(n => !n.IsRead),
                Notifications = notifications.ConvertAll(n => new NotificationViewModel
                {
                    NotificationId = n.NotificationId,
                    Title = n.Title,
                    Message = n.Message,
                    NotificationType = n.NotificationType,
                    CreatedAt = n.CreatedAt,
                    IsRead = n.IsRead,
                    RelatedTestRequestId = n.RelatedTestRequestId,
                    RelatedTestResultId = n.RelatedTestResultId,
                }),
            }));
        }
    }

    public class TechnicianHeaderModel
    {
        public string Email { get; set; } = "";
        public string PhotoPath { get; set; } = "";
        public int UnreadNotificationCount { get; set; }
        public List<NotificationViewModel> Notifications { get; set; } = new();
        public bool HasValidPhoto => !string.IsNullOrWhiteSpace(PhotoPath) && !PhotoPath.Contains("default");
    }
}

