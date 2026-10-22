using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NMB_HlabSystem_Backend_.Models;
using NMB_HlabSystem_Backend_.Models.LabWorkflow;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NMB_HlabSystem_Backend_.Data
{
    /// <summary>
    /// Validates referential integrity of seeded data and ensures all foreign keys are properly linked.
    /// This prevents orphaned records and ensures safe IIS publishing.
    /// </summary>
    public static class SeedingDataValidator
    {
        /// <summary>
        /// Validates all critical foreign key relationships in the database.
        /// Returns a validation report with any issues found.
        /// </summary>
        public static async Task<ValidationReport> ValidateAsync(ApplicationDbContext db, ILogger logger)
        {
            var report = new ValidationReport();

            try
            {
                logger.LogInformation("Starting referential integrity validation...");

                // Validate User → Profile relationships
                await ValidateUserProfilesAsync(db, report, logger);

                // Validate Lab Workflow relationships
                await ValidateLabWorkflowAsync(db, report, logger);

                // Validate Test Type catalog
                await ValidateTestCatalogAsync(db, report, logger);

                if (report.IsValid)
                {
                    logger.LogInformation("✓ All referential integrity checks passed.");
                }
                else
                {
                    logger.LogWarning("✗ Validation found {ErrorCount} issue(s). Review the logs above.",
                        report.Errors.Count);
                }

                return report;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Validation failed with exception");
                report.Errors.Add(new ValidationError
                {
                    Category = "System",
                    Message = $"Validation crashed: {ex.Message}"
                });
                return report;
            }
        }

        private static async Task ValidateUserProfilesAsync(ApplicationDbContext db, ValidationReport report, ILogger logger)
        {
            // Check Users with Admin role have AdminProfile
            var adminsWithoutProfile = await db.Users
                .Where(u => u.Role == UserRole.Admin && u.AdminProfile == null)
                .Select(u => u.Email)
                .ToListAsync();

            if (adminsWithoutProfile.Any())
            {
                var msg = $"Admin users without profiles: {string.Join(", ", adminsWithoutProfile)}";
                report.Errors.Add(new ValidationError { Category = "UserProfile", Message = msg });
                logger.LogWarning("⚠ {Message}", msg);
            }

            // Check Doctors
            var doctorsWithoutProfile = await db.Users
                .Where(u => u.Role == UserRole.Doctor && u.DoctorProfile == null)
                .Select(u => u.Email)
                .ToListAsync();

            if (doctorsWithoutProfile.Any())
            {
                var msg = $"Doctors without profiles: {string.Join(", ", doctorsWithoutProfile)}";
                report.Errors.Add(new ValidationError { Category = "UserProfile", Message = msg });
                logger.LogWarning("⚠ {Message}", msg);
            }

            // Check LabTechnicians
            var techsWithoutProfile = await db.Users
                .Where(u => u.Role == UserRole.LabTechnician && u.LabTechnicianProfile == null)
                .Select(u => u.Email)
                .ToListAsync();

            if (techsWithoutProfile.Any())
            {
                var msg = $"Lab technicians without profiles: {string.Join(", ", techsWithoutProfile)}";
                report.Errors.Add(new ValidationError { Category = "UserProfile", Message = msg });
                logger.LogWarning("⚠ {Message}", msg);
            }

            // Check Patients
            var patientsWithoutProfile = await db.Users
                .Where(u => u.Role == UserRole.Patient && u.PatientProfile == null)
                .Select(u => u.Email)
                .ToListAsync();

            if (patientsWithoutProfile.Any())
            {
                var msg = $"Patients without profiles: {string.Join(", ", patientsWithoutProfile)}";
                report.Errors.Add(new ValidationError { Category = "UserProfile", Message = msg });
                logger.LogWarning("⚠ {Message}", msg);
            }

            // Check LabManagers
            var managersWithoutProfile = await db.Users
                .Where(u => u.Role == UserRole.LabManager && u.LabManagerProfile == null)
                .Select(u => u.Email)
                .ToListAsync();

            if (managersWithoutProfile.Any())
            {
                var msg = $"Lab managers without profiles: {string.Join(", ", managersWithoutProfile)}";
                report.Errors.Add(new ValidationError { Category = "UserProfile", Message = msg });
                logger.LogWarning("⚠ {Message}", msg);
            }
        }

        private static async Task ValidateLabWorkflowAsync(ApplicationDbContext db, ValidationReport report, ILogger logger)
        {
            // Check LabTestRequests have valid doctors, patients, and status
            var orphanedRequests = await db.LabTestRequests
                .Where(r => !db.Users.Any(u => u.Id == r.DoctorUserId) ||
                            !db.Users.Any(u => u.Id == r.PatientUserId) ||
                            !db.RequestStatuses.Any(s => s.Id == r.RequestStatusId))
                .CountAsync();

            if (orphanedRequests > 0)
            {
                var msg = $"Lab test requests with invalid references: {orphanedRequests} records";
                report.Errors.Add(new ValidationError { Category = "LabWorkflow", Message = msg });
                logger.LogWarning("⚠ {Message}", msg);
            }

            // Check LabSamples reference valid requests
            var orphanedSamples = await db.LabSamples
                .Where(s => !db.LabTestRequests.Any(r => r.TestRequestId == s.TestRequestId))
                .CountAsync();

            if (orphanedSamples > 0)
            {
                var msg = $"Lab samples without valid requests: {orphanedSamples} records";
                report.Errors.Add(new ValidationError { Category = "LabWorkflow", Message = msg });
                logger.LogWarning("⚠ {Message}", msg);
            }

            // Check LabRequestItems reference valid requests and progress status
            var orphanedItems = await db.LabRequestItems
                .Where(i => !db.LabTestRequests.Any(r => r.TestRequestId == i.TestRequestId) ||
                            !db.ProgressStatuses.Any(s => s.Id == i.ProgressStatusId))
                .CountAsync();

            if (orphanedItems > 0)
            {
                var msg = $"Lab request items with invalid references: {orphanedItems} records";
                report.Errors.Add(new ValidationError { Category = "LabWorkflow", Message = msg });
                logger.LogWarning("⚠ {Message}", msg);
            }

            // Check LabTestResults reference valid items and result status
            var orphanedResults = await db.LabTestResults
                .Where(r => !db.LabRequestItems.Any(i => i.RequestItemId == r.RequestItemId) ||
                            !db.ResultStatuses.Any(s => s.Id == r.ResultStatusId))
                .CountAsync();

            if (orphanedResults > 0)
            {
                var msg = $"Lab test results with invalid references: {orphanedResults} records";
                report.Errors.Add(new ValidationError { Category = "LabWorkflow", Message = msg });
                logger.LogWarning("⚠ {Message}", msg);
            }
        }

        private static async Task ValidateTestCatalogAsync(ApplicationDbContext db, ValidationReport report, ILogger logger)
        {
            // Check Consumables reference valid suppliers
            var orphanedConsumables = await db.Consumables
                .Where(c => c.SupplierId > 0 && 
                            !db.Suppliers.Any(s => s.Id == c.SupplierId))
                .CountAsync();

            if (orphanedConsumables > 0)
            {
                var msg = $"Consumables with invalid suppliers: {orphanedConsumables} records";
                report.Errors.Add(new ValidationError { Category = "Catalog", Message = msg });
                logger.LogWarning("⚠ {Message}", msg);
            }
        }
    }

    /// <summary>Validation report containing any issues found during integrity check.</summary>
    public class ValidationReport
    {
        public List<ValidationError> Errors { get; } = new();
        public bool IsValid => Errors.Count == 0;
    }

    /// <summary>Individual validation error.</summary>
    public class ValidationError
    {
        public string Category { get; set; } = "";
        public string Message { get; set; } = "";
    }
}
