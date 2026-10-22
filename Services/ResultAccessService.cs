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
                (db.ResultConsents.Any(c => c.ResultId == r.Id &&
                    c.PatientUserId == r.PatientUserId &&
                    c.DoctorUserId == doctorUserId &&
                    c.DoctorProfile.User.IsActive &&
                    c.DoctorProfile.User.Role == UserRole.Doctor)
                || db.LabRequestItems.Any(i =>
                    i.TestType != null &&
                    i.TestType.TestName == r.Name &&
                    i.TestRequest.PatientUserId == r.PatientUserId &&
                    i.TestRequest.DoctorUserId == doctorUserId &&
                    i.TestRequest.RequestStatusId == StatusMapper.RequestReleased &&
                    i.TestRequest.DoctorUser.IsActive &&
                    i.TestRequest.DoctorUser.Role == UserRole.Doctor)));
        }
    }
}
