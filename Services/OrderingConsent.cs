using Microsoft.EntityFrameworkCore;
using NMB_HlabSystem_Backend_.Data;
using NMB_HlabSystem_Backend_.Models;

namespace NMB_HlabSystem_Backend_.Services
{
    /// <summary>
    /// A doctor who ordered a test can view that test's released result
    /// without a separate consent request from the patient.
    /// </summary>
    public static class OrderingConsent
    {
        /// <summary>
        /// Copies released laboratory results onto the patient's shareable list,
        /// then gives the ordering doctor access to those results.
        /// </summary>
        public static void SyncReleased(ApplicationDbContext db, int patientUserId)
        {
            if (!db.PatientProfiles.Any(p => p.UserId == patientUserId)) return;

            var released = db.LabTestResults.AsNoTracking()
                .Where(r => r.RequestItem.TestRequest.PatientUserId == patientUserId
                    && r.ResultStatusId == StatusMapper.ResultVerified
                    && r.RequestItem.TestRequest.RequestStatusId == StatusMapper.RequestReleased
                    && r.RequestItem.TestType != null)
                .Select(r => new
                {
                    Name = r.RequestItem.TestType!.TestName,
                    Category = r.RequestItem.TestType.Category.CategoryName,
                    When = r.VerifiedAt ?? r.CapturedAt
                })
                .ToList();

            var existing = db.PatientTestResults.Where(p => p.PatientUserId == patientUserId).ToList();
            var changed = false;
            foreach (var group in released.GroupBy(r => r.Name.Trim(), StringComparer.OrdinalIgnoreCase))
            {
                var latest = group.OrderByDescending(r => r.When).First();
                var name = latest.Name.Trim();
                if (name.Length == 0) continue;
                if (name.Length > 150) name = name[..150];
                var when = DateTime.SpecifyKind(latest.When, DateTimeKind.Utc);
                var category = string.IsNullOrWhiteSpace(latest.Category) ? "General" : latest.Category.Trim();
                if (category.Length > 100) category = category[..100];
                var row = existing.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
                if (row == null)
                {
                    db.PatientTestResults.Add(new PatientTestResult
                    {
                        PatientUserId = patientUserId,
                        Name = name,
                        Category = category,
                        ResultDateUtc = when,
                        IsPublished = true
                    });
                    changed = true;
                }
                else if (!row.IsPublished || !string.Equals(row.Category, category, StringComparison.Ordinal) || row.ResultDateUtc < when)
                {
                    row.IsPublished = true;
                    row.Category = category;
                    if (row.ResultDateUtc < when) row.ResultDateUtc = when;
                    changed = true;
                }
            }

            if (changed) db.SaveChanges();
            Ensure(db, patientUserId);
        }

        public static void Ensure(ApplicationDbContext db, int? patientUserId = null)
        {
            var ordersQuery = db.LabRequestItems.AsNoTracking()
                .Where(i => i.TestRequest.RequestStatusId == StatusMapper.RequestReleased
                            && i.TestType != null);
            if (patientUserId != null)
                ordersQuery = ordersQuery.Where(i => i.TestRequest.PatientUserId == patientUserId);

            var orders = ordersQuery
                .Select(i => new
                {
                    i.TestRequest.PatientUserId,
                    i.TestRequest.DoctorUserId,
                    Name = i.TestType!.TestName
                })
                .Distinct()
                .ToList();
            if (orders.Count == 0) return;

            var patientIds = orders.Select(o => o.PatientUserId).Distinct().ToList();
            var doctorIds = orders.Select(o => o.DoctorUserId).Distinct().ToList();

            var patients = db.PatientProfiles.AsNoTracking()
                .Where(p => patientIds.Contains(p.UserId))
                .Select(p => p.UserId)
                .ToHashSet();
            var doctors = db.DoctorProfiles.AsNoTracking()
                .Where(p => doctorIds.Contains(p.UserId) && p.User.IsActive && p.User.Role == UserRole.Doctor)
                .Select(p => p.UserId)
                .ToHashSet();

            var results = db.PatientTestResults.AsNoTracking()
                .Where(r => patientIds.Contains(r.PatientUserId) && r.IsPublished)
                .Select(r => new { r.Id, r.PatientUserId, r.Name })
                .ToList();
            var existing = db.ResultConsents.AsNoTracking()
                .Where(c => patientIds.Contains(c.PatientUserId))
                .Select(c => new { c.PatientUserId, c.DoctorUserId, c.ResultId })
                .ToList();
            var have = existing.Select(c => (c.PatientUserId, c.DoctorUserId, c.ResultId)).ToHashSet();

            var added = false;
            foreach (var order in orders)
            {
                if (!patients.Contains(order.PatientUserId) || !doctors.Contains(order.DoctorUserId))
                    continue;

                foreach (var result in results)
                {
                    if (result.PatientUserId != order.PatientUserId
                        || !string.Equals(result.Name, order.Name, StringComparison.OrdinalIgnoreCase))
                        continue;

                    if (!have.Add((order.PatientUserId, order.DoctorUserId, result.Id)))
                        continue;

                    db.ResultConsents.Add(new ResultConsent
                    {
                        PatientUserId = order.PatientUserId,
                        DoctorUserId = order.DoctorUserId,
                        ResultId = result.Id,
                        GrantedAtUtc = DateTime.UtcNow
                    });
                    added = true;
                }
            }

            if (added)
                db.SaveChanges();
        }

        public static HashSet<int> LockedResultIds(ApplicationDbContext db, int patientUserId, int doctorUserId)
        {
            var names = db.LabRequestItems.AsNoTracking()
                .Where(i => i.TestRequest.PatientUserId == patientUserId
                            && i.TestRequest.DoctorUserId == doctorUserId
                            && i.TestRequest.RequestStatusId == StatusMapper.RequestReleased
                            && i.TestType != null)
                .Select(i => i.TestType!.TestName)
                .Distinct()
                .ToList();
            if (names.Count == 0) return new HashSet<int>();

            return db.PatientTestResults.AsNoTracking()
                .Where(r => r.PatientUserId == patientUserId && r.IsPublished && names.Contains(r.Name))
                .Select(r => r.Id)
                .ToHashSet();
        }
    }
}
