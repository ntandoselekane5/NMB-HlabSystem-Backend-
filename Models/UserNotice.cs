using System;
using System.ComponentModel.DataAnnotations;

namespace NMB_HlabSystem_Backend_.Models
{
    /// <summary>
    /// A short in-app notice for one user. The row stays after it has been shown
    /// so the same event is not announced again on the next sign-in.
    /// </summary>
    public class UserNotice
    {
        public const string LoginCookie = "nmb_login_notice";

        public int Id { get; set; }

        public int UserId { get; set; }

        public User User { get; set; } = null!;

        /// <summary>Stable key for the event, such as result-12 or consent-4.</summary>
        [Required, MaxLength(80)]
        public string SourceKey { get; set; } = string.Empty;

        public DateTime CreatedAtUtc { get; set; }

        public bool IsRead { get; set; }
    }
}
