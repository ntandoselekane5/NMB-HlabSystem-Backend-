using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NMB_HlabSystem_Backend_.Data;
using NMB_HlabSystem_Backend_.Models;
using NMB_HlabSystem_Backend_.Services;

namespace NMB_HlabSystem_Backend_.ViewComponents
{
    /// <summary>Bell list for patient, admin, and lab manager. Links stay inside the IIS application folder.</summary>
    public class PortalNoticesViewComponent : ViewComponent
    {
        private readonly ApplicationDbContext _db;

        public PortalNoticesViewComponent(ApplicationDbContext db) => _db = db;

        public async Task<IViewComponentResult> InvokeAsync()
        {
            var user = ViewContext.HttpContext.User;
            var role = user.FindFirstValue(ClaimTypes.Role) ?? "";
            int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var userId);

            var model = role switch
            {
                nameof(UserRole.Patient) => await PatientAsync(userId),
                nameof(UserRole.Admin) => await AdminAsync(),
                nameof(UserRole.LabManager) => await ManagerAsync(),
                _ => new PortalNoticesModel()
            };
            return View(model);
        }

        private async Task<PortalNoticesModel> PatientAsync(int userId)
        {
            var rows = await _db.UserNotices.AsNoTracking()
                .Where(n => n.UserId == userId && !n.IsRead)
                .OrderByDescending(n => n.CreatedAtUtc)
                .Take(8)
                .ToListAsync();

            var requestIds = rows
                .Select(n => RequestIdOf(n.SourceKey))
                .Where(id => id > 0)
                .Distinct()
                .ToList();
            var numbers = requestIds.Count == 0
                ? new Dictionary<int, string>()
                : await _db.LabTestRequests.AsNoTracking()
                    .Where(r => requestIds.Contains(r.TestRequestId))
                    .Select(r => new { r.TestRequestId, r.RequestNumber })
                    .ToDictionaryAsync(r => r.TestRequestId, r => r.RequestNumber);

            var items = rows.Select(n =>
            {
                var requestId = RequestIdOf(n.SourceKey);
                numbers.TryGetValue(requestId, out var number);
                var label = string.IsNullOrEmpty(number) ? "" : number;
                if (n.SourceKey.StartsWith("appointment-", StringComparison.Ordinal))
                    return Item("Appointment booked", label, "~/Patient/TestRequests");
                if (n.SourceKey.StartsWith("consent-", StringComparison.Ordinal))
                    return Item("A doctor asked to see your history", "", "~/Patient/Consent");
                return Item("A result is ready", label, "~/Patient/Reports");
            }).ToList();

            return new PortalNoticesModel
            {
                Items = items,
                SeeAllHref = "~/Patient/Reports"
            };
        }

        private async Task<PortalNoticesModel> AdminAsync()
        {
            var now = DateTime.Now;
            var items = new List<PortalNoticeItem>();
            var overdue = await _db.LabRequestItems.AsNoTracking().CountAsync(i =>
                i.DueDate != null && i.DueDate < now
                && i.ProgressStatusId != StatusMapper.ProgressVerified
                && i.TestRequest.RequestStatusId != StatusMapper.RequestCancelled);
            if (overdue > 0)
                items.Add(Item($"{overdue} test(s) past their turnaround time", "Open test requests", "~/Admin/TestRequests"));

            var lowStock = await _db.Consumables.AsNoTracking().CountAsync(c => c.IsActive && c.QuantityOnHand <= c.ReorderLevel);
            if (lowStock > 0)
                items.Add(Item($"{lowStock} consumable(s) need reordering", "Tell the lab manager", "~/Admin/Notifications"));

            var awaiting = await _db.LabTestRequests.AsNoTracking().CountAsync(r =>
                r.RequestStatusId == StatusMapper.RequestCompleted
                && r.RequestItems.All(i => i.ProgressStatusId == StatusMapper.ProgressVerified));
            if (awaiting > 0)
                items.Add(Item($"{awaiting} verified request(s) waiting for a doctor", "Results are not with the patient yet", "~/Admin/TestRequests"));

            var passwords = await _db.Users.AsNoTracking().CountAsync(u => u.IsActive && u.MustChangePassword);
            if (passwords > 0)
                items.Add(Item($"{passwords} account(s) still use a temporary password", "They must change it at next sign-in", "~/Admin/Users"));

            var consent = await _db.ConsentAccessRequests.AsNoTracking().CountAsync(c => c.Status == "Pending");
            if (consent > 0)
                items.Add(Item($"{consent} consent request(s) waiting for a patient", "", "~/Admin/Notifications"));

            return new PortalNoticesModel { Items = items, SeeAllHref = "~/Admin/Notifications" };
        }

        private async Task<PortalNoticesModel> ManagerAsync()
        {
            var lows = await _db.Consumables.AsNoTracking()
                .Where(c => c.IsActive && c.QuantityOnHand <= c.ReorderLevel * 1.1m)
                .OrderBy(c => c.QuantityOnHand)
                .Take(6)
                .Select(c => new { c.ConsumableName, c.QuantityOnHand, c.ReorderLevel })
                .ToListAsync();

            return new PortalNoticesModel
            {
                Items = lows.Select(c => Item(
                    c.ConsumableName,
                    $"{c.QuantityOnHand} in stock, reorder at {c.ReorderLevel}",
                    "~/LabManager/ReorderAlerts")).ToList(),
                SeeAllHref = "~/LabManager/ReorderAlerts"
            };
        }

        private static int RequestIdOf(string key)
        {
            var dash = key.IndexOf('-');
            return dash > 0 && int.TryParse(key[(dash + 1)..], out var id) ? id : 0;
        }

        private static PortalNoticeItem Item(string title, string meta, string href) =>
            new() { Title = title, Meta = meta, Href = href };
    }

    public class PortalNoticesModel
    {
        public List<PortalNoticeItem> Items { get; set; } = new();
        public string SeeAllHref { get; set; } = "";
        public int Count => Items.Count;
    }

    public class PortalNoticeItem
    {
        public string Title { get; set; } = "";
        public string Meta { get; set; } = "";
        public string Href { get; set; } = "";
    }
}
