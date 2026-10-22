using Microsoft.EntityFrameworkCore;
using NMB_HlabSystem_Backend_.Data;
using NMB_HlabSystem_Backend_.Models;

namespace NMB_HlabSystem_Backend_.Services
{
    // Doctor result endpoints must use this predicate before returning any result.
    public static class ResultAccessService
    {
        public static IQueryable<PatientTestResult> VisibleToDoctor(
            ApplicationDbContext db, int doctorUserId)
        {
            return db.PatientTestResults.AsNoTracking().Where(r =>
                r.IsPublished &&
                db.ResultConsents.Any(c => c.ResultId == r.Id &&
                    c.PatientUserId == r.PatientUserId &&
                    c.DoctorUserId == doctorUserId &&
                    c.RevokedAtUtc == null &&
                    c.DoctorProfile.User.IsActive &&
                    c.DoctorProfile.User.Role == UserRole.Doctor));
        }
    }
}
