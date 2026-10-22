using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NMB_HlabSystem_Backend_.Data;
using NMB_HlabSystem_Backend_.Models;
using NMB_HlabSystem_Backend_.Services;

namespace NMB_HlabSystem_Backend_.ViewComponents
{
    /// <summary>
    /// One small banner on the first page after sign-in. The count is the
    /// unread work that belongs to the signed-in role.
    /// </summary>
    public class LoginNoticeViewComponent : ViewComponent
    {
        private readonly IServiceProvider _services;

        public LoginNoticeViewComponent(IServiceProvider services) => _services = services;

        public async Task<IViewComponentResult> InvokeAsync()
        {
            var http = ViewContext.HttpContext;
            if (http.Request.Cookies[UserNotice.LoginCookie] != "1")
                return Content(string.Empty);

            var count = await CountAsync(http.User);
            http.Response.Cookies.Delete(UserNotice.LoginCookie, new CookieOptions { Path = "/" });
            if (count <= 0)
                return Content(string.Empty);

            return View(count);
        }

        private async Task<int> CountAsync(ClaimsPrincipal user)
        {
            if (!int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
                return 0;

            var role = user.FindFirstValue(ClaimTypes.Role);
            var db = _services.GetRequiredService<ApplicationDbContext>();

            return role switch
            {
                nameof(UserRole.Patient) => await PatientCountAsync(db, userId),
                nameof(UserRole.Doctor) => DoctorCount(),
                nameof(UserRole.LabTechnician) => TechnicianCount(),
                nameof(UserRole.LabManager) => await db.Consumables.AsNoTracking()
                    .CountAsync(c => c.IsActive && c.QuantityOnHand <= c.ReorderLevel),
                nameof(UserRole.Admin) => await AdminCountAsync(db),
                _ => 0
            };
        }

        private async Task<int> PatientCountAsync(ApplicationDbContext db, int userId)
        {
            await EnsurePatientNoticesAsync(db, userId);
            var unread = await db.UserNotices
                .Where(n => n.UserId == userId && !n.IsRead)
                .ToListAsync();
            if (unread.Count == 0)
                return 0;

            foreach (var notice in unread)
                notice.IsRead = true;
            await db.SaveChangesAsync();
            return unread.Count;
        }

        /// <summary>
        /// Recent releases and pending consent requests become notices if the
        /// release path did not record one yet.
        /// </summary>
        private static async Task EnsurePatientNoticesAsync(ApplicationDbContext db, int userId)
        {
            var since = DateTime.Now.AddDays(-14);
            var released = await db.LabTestRequests.AsNoTracking()
                .Where(r => r.PatientUserId == userId
                    && r.RequestStatusId == StatusMapper.RequestReleased
                    && r.ReleasedAt != null
                    && r.ReleasedAt >= since)
                .Select(r => new { r.TestRequestId, r.ResultsReleasedAt })
                .ToListAsync();
            var pending = await db.ConsentAccessRequests.AsNoTracking()
                .Where(c => c.PatientUserId == userId && c.Status == "Pending")
                .Select(c => c.Id)
                .ToListAsync();

            var keys = new List<string>();
            foreach (var request in released)
            {
                keys.Add((request.ResultsReleasedAt != null ? "result-" : "appointment-") + request.TestRequestId);
            }
            foreach (var id in pending)
                keys.Add("consent-" + id);
            if (keys.Count == 0)
                return;

            var known = (await db.UserNotices
                    .Where(n => n.UserId == userId && keys.Contains(n.SourceKey))
                    .Select(n => n.SourceKey)
                    .ToListAsync())
                .ToHashSet(StringComparer.Ordinal);

            var added = false;
            foreach (var key in keys)
            {
                if (!known.Add(key))
                    continue;
                db.UserNotices.Add(new UserNotice
                {
                    UserId = userId,
                    SourceKey = key,
                    CreatedAtUtc = DateTime.UtcNow
                });
                added = true;
            }
            if (added)
                await db.SaveChangesAsync();
        }

        private int DoctorCount()
        {
            try
            {
                return _services.GetRequiredService<IDoctorWorkflowService>()
                    .GetNotificationSnapshot()
                    .UnreadCount;
            }
            catch (InvalidOperationException)
            {
                return 0;
            }
        }

        private int TechnicianCount()
        {
            var lab = _services.GetRequiredService<ILabTechnicianWorkflowService>();
            lab.GenerateNotificationsForTechnician();
            return lab.UnreadNotificationsForTechnician().Count;
        }

        private static async Task<int> AdminCountAsync(ApplicationDbContext db)
        {
            var now = DateTime.Now;
            var count = 0;
            if (await db.LabRequestItems.AsNoTracking().AnyAsync(i =>
                    i.DueDate != null && i.DueDate < now
                    && i.ProgressStatusId != StatusMapper.ProgressVerified
                    && i.TestRequest.RequestStatusId != StatusMapper.RequestCancelled))
                count++;
            if (await db.Consumables.AsNoTracking().AnyAsync(c => c.IsActive && c.QuantityOnHand <= c.ReorderLevel))
                count++;
            if (await db.LabTestRequests.AsNoTracking().AnyAsync(r =>
                    r.RequestStatusId == StatusMapper.RequestCompleted
                    && r.RequestItems.All(i => i.ProgressStatusId == StatusMapper.ProgressVerified)))
                count++;
            if (await db.Users.AsNoTracking().AnyAsync(u => u.IsActive && u.MustChangePassword))
                count++;
            if (await db.ConsentAccessRequests.AsNoTracking().AnyAsync(c => c.Status == "Pending"))
                count++;
            return count;
        }
    }
}
