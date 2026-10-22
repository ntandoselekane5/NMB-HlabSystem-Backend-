using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NMB_HlabSystem_Backend_.Models;
using NMB_HlabSystem_Backend_.Models.LabWorkflow;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NMB_HlabSystem_Backend_.Data
{
    /// <summary>
    /// IIS-safe seeding helper that ensures idempotent operations.
    /// Prevents duplicate inserts and maintains referential integrity for production deployments.
    /// </summary>
    public static class IisSafeSeeder
    {
        /// <summary>
        /// Gets or creates an entity, updating it if necessary.
        /// Used to ensure seeding is idempotent (safe for IIS deployments).
        /// </summary>
        public static async Task<T> GetOrCreateAsync<T>(
            ApplicationDbContext db,
            Func<Task<T?>> fetchExisting,
            Func<T> createNew,
            Func<T, T, T>? updateExisting = null) where T : class
        {
            var existing = await fetchExisting();
            if (existing != null)
            {
                // If an update function is provided, apply updates
                if (updateExisting != null)
                {
                    var updated = updateExisting(existing, createNew());
                    if (db.Entry(updated).State == EntityState.Unchanged)
                    {
                        db.Update(updated);
                        await db.SaveChangesAsync();
                    }
                }
                return existing;
            }

            var newEntity = createNew();
            db.Add(newEntity);
            await db.SaveChangesAsync();
            return newEntity;
        }

        /// <summary>
        /// Safely seeds lookup status tables with fixed IDs (for referential integrity).
        /// Used by lab workflow, request, progress, and result statuses.
        /// </summary>
        public static async Task SeedStatusTablesAsync(ApplicationDbContext db, ILogger logger)
        {
            // RequestStatus
            await EnsureStatusAsync(db, 
                () => db.RequestStatuses.FirstOrDefaultAsync(s => s.Id == 1),
                new List<RequestStatus>
                {
                    new() { Id = 1, StatusName = "Pending" },
                    new() { Id = 2, StatusName = "Samples Received" },
                    new() { Id = 3, StatusName = "Selected" },
                    new() { Id = 4, StatusName = "In Progress" },
                    new() { Id = 5, StatusName = "Completed" },
                    new() { Id = 6, StatusName = "Released" },
                    new() { Id = 7, StatusName = "Cancelled" }
                },
                db.RequestStatuses,
                logger);

            // ProgressStatus
            await EnsureStatusAsync(db,
                () => db.ProgressStatuses.FirstOrDefaultAsync(s => s.Id == 1),
                new List<ProgressStatus>
                {
                    new() { Id = 1, StatusName = "Submitted" },
                    new() { Id = 2, StatusName = "In Progress" },
                    new() { Id = 3, StatusName = "Completed" },
                    new() { Id = 4, StatusName = "Verified" },
                    new() { Id = 5, StatusName = "To Be Reviewed" },
                    new() { Id = 6, StatusName = "Cancelled" }
                },
                db.ProgressStatuses,
                logger);

            // ResultStatus
            await EnsureStatusAsync(db,
                () => db.ResultStatuses.FirstOrDefaultAsync(s => s.Id == 1),
                new List<ResultStatus>
                {
                    new() { Id = 1, StatusName = "Captured" },
                    new() { Id = 2, StatusName = "Verified" },
                    new() { Id = 3, StatusName = "To Be Reviewed" }
                },
                db.ResultStatuses,
                logger);

            if (db.ChangeTracker.HasChanges())
            {
                await db.SaveChangesAsync();
                logger.LogInformation("✓ Seeded/verified lookup status tables");
            }
        }

        /// <summary>
        /// Ensures that lookup data exists and is properly referenced by workflow entities.
        /// This prevents foreign key violations when deploying to IIS.
        /// </summary>
        public static async Task EnsureWorkflowStatusesExistAsync(ApplicationDbContext db, ILogger logger)
        {
            // Verify statuses exist before any workflow data references them
            var requestStatusCount = await db.RequestStatuses.CountAsync();
            var progressStatusCount = await db.ProgressStatuses.CountAsync();
            var resultStatusCount = await db.ResultStatuses.CountAsync();

            if (requestStatusCount == 0 || progressStatusCount == 0 || resultStatusCount == 0)
            {
                logger.LogWarning("Missing status lookups detected - reseeding...");
                await SeedStatusTablesAsync(db, logger);
            }
            else
            {
                logger.LogInformation("✓ All required status lookups present");
            }
        }

        /// <summary>
        /// Ensures user profile references exist for a user.
        /// Prevents orphaned users when deployed to IIS.
        /// </summary>
        public static async Task EnsureUserProfileAsync(ApplicationDbContext db, User user, ILogger? logger = null)
        {
            if (user.Role == UserRole.Admin && user.AdminProfile == null)
            {
                user.AdminProfile = new AdminProfile
                {
                    EmployeeNumber = $"ADM-{user.Id:D3}",
                    AccessLevel = AdminAccessLevel.FullAccess
                };
                logger?.LogWarning("Created missing AdminProfile for {Email}", user.Email);
            }
            else if (user.Role == UserRole.Doctor && user.DoctorProfile == null)
            {
                user.DoctorProfile = new DoctorProfile();
                logger?.LogWarning("Created missing DoctorProfile for {Email}", user.Email);
            }
            else if (user.Role == UserRole.LabTechnician && user.LabTechnicianProfile == null)
            {
                user.LabTechnicianProfile = new LabTechnicianProfile
                {
                    EmployeeNumber = $"LT-{user.Id:D3}",
                    Shift = Shift.Morning
                };
                logger?.LogWarning("Created missing LabTechnicianProfile for {Email}", user.Email);
            }
            else if (user.Role == UserRole.Patient && user.PatientProfile == null)
            {
                user.PatientProfile = new PatientProfile();
                logger?.LogWarning("Created missing PatientProfile for {Email}", user.Email);
            }
            else if (user.Role == UserRole.LabManager && user.LabManagerProfile == null)
            {
                user.LabManagerProfile = new LabManagerProfile
                {
                    EmployeeNumber = $"LM-{user.Id:D3}"
                };
                logger?.LogWarning("Created missing LabManagerProfile for {Email}", user.Email);
            }
        }

        /// <summary>
        /// Ensures all user profiles are properly linked after user creation/update.
        /// Runs repair pass to fix orphaned user accounts.
        /// </summary>
        public static async Task RepairUserProfilesAsync(ApplicationDbContext db, ILogger logger)
        {
            var usersNeedingRepair = new List<User>();

            var adminsWithoutProfile = await db.Users
                .Where(u => u.Role == UserRole.Admin && u.AdminProfile == null)
                .ToListAsync();
            usersNeedingRepair.AddRange(adminsWithoutProfile);

            var doctorsWithoutProfile = await db.Users
                .Where(u => u.Role == UserRole.Doctor && u.DoctorProfile == null)
                .ToListAsync();
            usersNeedingRepair.AddRange(doctorsWithoutProfile);

            var techsWithoutProfile = await db.Users
                .Where(u => u.Role == UserRole.LabTechnician && u.LabTechnicianProfile == null)
                .ToListAsync();
            usersNeedingRepair.AddRange(techsWithoutProfile);

            var patientsWithoutProfile = await db.Users
                .Where(u => u.Role == UserRole.Patient && u.PatientProfile == null)
                .ToListAsync();
            usersNeedingRepair.AddRange(patientsWithoutProfile);

            var managersWithoutProfile = await db.Users
                .Where(u => u.Role == UserRole.LabManager && u.LabManagerProfile == null)
                .ToListAsync();
            usersNeedingRepair.AddRange(managersWithoutProfile);

            if (usersNeedingRepair.Any())
            {
                logger.LogWarning("Repairing {Count} user profiles...", usersNeedingRepair.Count);
                foreach (var user in usersNeedingRepair)
                {
                    await EnsureUserProfileAsync(db, user, logger);
                }
                await db.SaveChangesAsync();
                logger.LogInformation("✓ Repaired user profiles for {Count} users", usersNeedingRepair.Count);
            }
        }

        /// <summary>
        /// Validates and fixes missing foreign key references in the lab workflow.
        /// Ensures safe data consistency for IIS deployments.
        /// </summary>
        public static async Task RepairLabWorkflowReferencesAsync(ApplicationDbContext db, ILogger logger)
        {
            var fixedCount = 0;

            // Ensure LabTestRequests have valid status references
            var requestsNeedingStatus = await db.LabTestRequests
                .Where(r => r.RequestStatusId <= 0 || !db.RequestStatuses.Any(s => s.Id == r.RequestStatusId))
                .ToListAsync();

            if (requestsNeedingStatus.Any())
            {
                logger.LogWarning("Fixing {Count} lab requests with invalid status references", requestsNeedingStatus.Count);
                var defaultStatus = await db.RequestStatuses.FirstOrDefaultAsync(s => s.Id == 1);
                if (defaultStatus != null)
                {
                    foreach (var request in requestsNeedingStatus)
                    {
                        request.RequestStatusId = defaultStatus.Id;
                        fixedCount++;
                    }
                    await db.SaveChangesAsync();
                }
            }

            // Ensure LabRequestItems have valid progress status references
            var itemsNeedingStatus = await db.LabRequestItems
                .Where(i => i.ProgressStatusId <= 0 || !db.ProgressStatuses.Any(s => s.Id == i.ProgressStatusId))
                .ToListAsync();

            if (itemsNeedingStatus.Any())
            {
                logger.LogWarning("Fixing {Count} lab request items with invalid status references", itemsNeedingStatus.Count);
                var defaultStatus = await db.ProgressStatuses.FirstOrDefaultAsync(s => s.Id == 1);
                if (defaultStatus != null)
                {
                    foreach (var item in itemsNeedingStatus)
                    {
                        item.ProgressStatusId = defaultStatus.Id;
                        fixedCount++;
                    }
                    await db.SaveChangesAsync();
                }
            }

            // Ensure LabTestResults have valid result status references
            var resultsNeedingStatus = await db.LabTestResults
                .Where(r => r.ResultStatusId <= 0 || !db.ResultStatuses.Any(s => s.Id == r.ResultStatusId))
                .ToListAsync();

            if (resultsNeedingStatus.Any())
            {
                logger.LogWarning("Fixing {Count} lab test results with invalid status references", resultsNeedingStatus.Count);
                var defaultStatus = await db.ResultStatuses.FirstOrDefaultAsync(s => s.Id == 1);
                if (defaultStatus != null)
                {
                    foreach (var result in resultsNeedingStatus)
                    {
                        result.ResultStatusId = defaultStatus.Id;
                        fixedCount++;
                    }
                    await db.SaveChangesAsync();
                }
            }

            if (fixedCount > 0)
            {
                logger.LogInformation("✓ Repaired {Count} workflow reference issues", fixedCount);
            }
        }

        private static async Task EnsureStatusAsync<T>(
            ApplicationDbContext db,
            Func<Task<T?>> firstCheck,
            List<T> statuses,
            DbSet<T> dbSet,
            ILogger logger) where T : class
        {
            var exists = await firstCheck();
            if (exists != null)
            {
                logger.LogDebug("Status table {Type} already populated", typeof(T).Name);
                return;
            }

            dbSet.AddRange(statuses);
        }
    }
}
