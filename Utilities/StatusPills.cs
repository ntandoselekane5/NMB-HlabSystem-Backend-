namespace NMB_HlabSystem_Backend_.Utilities
{
    /// <summary>
    /// Maps a status, severity, urgency or flag to one shared pill tone.
    /// Keep in step with wwwroot/js/status-pills.js.
    /// </summary>
    public static class StatusPills
    {
        public static string Tone(string? label)
        {
            var key = (label ?? "").Trim().ToLowerInvariant();
            return key switch
            {
                "active" or "released" or "completed" or "complete" or "normal" or "verified"
                    or "mild" or "login" or "success" or "granted" => "ok",

                "inactive" or "archived" or "routine" or "muted" => "muted",

                "submitted" or "pending" or "urgent" or "moderate" or "warning" or "logout" => "warn",

                "cancelled" or "canceled" or "critical" or "severe" or "high" or "h"
                    or "abnormal" or "stat" or "delete" or "deleted" or "deactivate"
                    or "deactivated" or "rejected" or "danger" or "none" => "danger",

                "in progress" or "samples received" or "low" or "l" or "chronic" or "info"
                    or "create" or "update" or "selected" => "info",

                _ => "accent"
            };
        }
    }
}
