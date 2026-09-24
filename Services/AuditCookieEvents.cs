using Microsoft.EntityFrameworkCore;
using NMB_HlabSystem_Backend_.Data;
using NMB_HlabSystem_Backend_.Models;
using System.Security.Claims;

namespace NMB_HlabSystem_Backend_.Services
{
    public static class AuditCookieEvents
    {
        public static async Task RecordAsync(HttpContext http, ClaimsPrincipal? principal, string action)
        {
            if (action == "Login" && http.Items.ContainsKey("AuditSkipLogin")) return;
            var db = http.RequestServices.GetRequiredService<ApplicationDbContext>();
            var email = principal?.FindFirstValue(ClaimTypes.Email) ?? "Unknown";
            var role = principal?.FindFirstValue(ClaimTypes.Role) ?? "Unknown";
            int? userId = int.TryParse(principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
            db.AuditEntries.Add(new AuditEntry
            {
                UserId = userId, Actor = email, Role = role,
                Action = action, Description = action == "Login" ? "User logged in" : "User logged out",
                IpAddress = http.Connection.RemoteIpAddress?.ToString()
            });
            await db.SaveChangesAsync();
        }
    }
}
