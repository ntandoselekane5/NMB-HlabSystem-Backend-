using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using NMB_HlabSystem_Backend_.Models;
using SpecimenStorage = NMB_HlabSystem_Backend_.Doctor.SpecimenStorage;
using NMB_HlabSystem_Backend_.Models.LabWorkflow;
using NMB_HlabSystem_Backend_.Services;
using NMB_HlabSystem_Backend_.Utilities;

namespace NMB_HlabSystem_Backend_.Data
{
    public static class DbInitializer
    {
        public const string DefaultDemoPassword = "Password1!";

        public static async Task SeedInitialAdminAsync(
            ApplicationDbContext db,
            IEmailService emailService,
            IConfiguration config,
            ILogger logger)
        {
            var email = config["InitialAdmin:Email"]?.Trim();
            var firstName = config["InitialAdmin:FirstName"] ?? "Ntando";
            var surname = config["InitialAdmin:Surname"] ?? "Selekane";
            var phone = config["InitialAdmin:Phone"] ?? "0825550100";

            if (string.IsNullOrWhiteSpace(email))
            {
                logger.LogWarning("InitialAdmin:Email is not set - skipping admin seed.");
                return;
            }

            var passwordHasher = new PasswordHasher<User>();
            var existing = await db.Users
                .Include(u => u.AdminProfile)
                .FirstOrDefaultAsync(u => u.Role == UserRole.Admin);

            if (existing != null)
            {
                var repaired = false;
                if (string.IsNullOrWhiteSpace(existing.Username))
                {
                    existing.Username = email;
                    repaired = true;
                }
                if (string.IsNullOrWhiteSpace(existing.FirstName) || existing.FirstName == "System")
                {
                    existing.FirstName = firstName;
                    repaired = true;
                }
                if (string.IsNullOrWhiteSpace(existing.Surname) || existing.Surname == "Administrator")
                {
                    existing.Surname = surname;
                    repaired = true;
                }
                if (string.IsNullOrWhiteSpace(existing.Phone) || existing.Phone == "0000000000")
                {
                    existing.Phone = phone;
                    repaired = true;
                }
                if (string.IsNullOrWhiteSpace(existing.SAIdNumber) || existing.SAIdNumber.Length != 13)
                {
                    existing.SAIdNumber = "7001015800080";
                    repaired = true;
                }
                if (string.IsNullOrWhiteSpace(existing.Address))
                {
                    existing.Address = "Livingstone Hospital, Gqeberha";
                    repaired = true;
                }
                if (existing.DateOfBirth.Year < 1900)
                {
                    existing.DateOfBirth = new DateTime(1970, 1, 1);
                    repaired = true;
                }
                else if (existing.SAIdNumber == "7001015800080" && existing.DateOfBirth != new DateTime(1970, 1, 1))
                {
                    // DOB must match the first six digits of the SA ID.
                    existing.DateOfBirth = new DateTime(1970, 1, 1);
                    await db.SaveChangesAsync();
                }
                if (existing.AdminProfile == null)
                {
                    existing.AdminProfile = new AdminProfile
                    {
                        EmployeeNumber = "ADM-014",
                        AccessLevel = AdminAccessLevel.FullAccess
                    };
                    repaired = true;
                }

                if (repaired)
                {
                    var resetPassword = config["DemoSeed:Password"] ?? DefaultDemoPassword;
                    existing.PasswordHash = passwordHasher.HashPassword(existing, resetPassword);
                    existing.MustChangePassword = true;
                    existing.IsActive = true;
                    await db.SaveChangesAsync();
                    logger.LogWarning("Admin account repaired. Sign in with {Email}.", existing.Email);
                }

                return;
            }

            var tempPassword = config["DemoSeed:Password"] ?? SecureTokenGenerator.GenerateTemporaryPassword();

            var admin = new User
            {
                Username = email,
                FirstName = firstName,
                Surname = surname,
                Phone = phone,
                Email = email,
                SAIdNumber = "7001015800080",
                DateOfBirth = new DateTime(1970, 1, 1),
                Address = "Livingstone Hospital, Gqeberha",
                Role = UserRole.Admin,
                IsActive = true,
                MustChangePassword = true,
                AdminProfile = new AdminProfile
                {
                    EmployeeNumber = "ADM-014",
                    AccessLevel = AdminAccessLevel.FullAccess
                }
            };
            admin.PasswordHash = passwordHasher.HashPassword(admin, tempPassword);

            db.Users.Add(admin);
            await db.SaveChangesAsync();

            logger.LogWarning(
                "Seeded initial Admin account. Email: {Email} | Temporary password: {Password} " +
                "-- store this securely and delete it from logs after first login.",
                email, tempPassword);

            try
            {
                await emailService.SendAsync(
                    email,
                    "Your Admin account has been created",
                    $"<p>An initial Admin account has been created.</p>" +
                    $"<p>Username / email: <b>{email}</b></p>" +
                    $"<p>Temporary password: <b>{tempPassword}</b></p>" +
                    $"<p>You will be required to change this password on first login.</p>");
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex,
                    "Could not email the initial Admin credentials - check the console log above instead.");
            }
        }

        /// <summary>
        /// Drops and rebuilds the database from the migrations, carrying every Admin account
        /// (including its password hash) across so existing admin credentials keep working.
        /// A JSON copy of the admin rows is written to the temp folder before anything is dropped.
        /// </summary>
        public static async Task ResetDatabaseAsync(ApplicationDbContext db, ILogger logger)
        {
            if (db.Database.HasPendingModelChanges())
                throw new InvalidOperationException(
                    "The model has changes without a migration. Add a migration and rebuild before resetting; nothing was dropped.");

            var admins = new List<AdminBackup>();
            if (await db.Database.CanConnectAsync())
            {
                try
                {
                    admins = await db.Users.AsNoTracking()
                        .Where(u => u.Role == UserRole.Admin)
                        .Select(a => new AdminBackup(
                            a.Username, a.FirstName, a.Surname, a.SAIdNumber, a.DateOfBirth, a.Phone, a.Address, a.Email,
                            a.PasswordHash, a.IsActive, a.MustChangePassword, a.CreatedAt, a.LastPasswordChangeAt,
                            a.AdminProfile != null ? a.AdminProfile.EmployeeNumber : null,
                            a.AdminProfile != null ? a.AdminProfile.AccessLevel : null))
                        .ToListAsync();
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Could not read existing admin accounts.");
                }
            }

            if (admins.Count > 0)
            {
                var backup = Path.Combine(Path.GetTempPath(), $"nmb-admin-backup-{DateTime.Now:yyyyMMddHHmmss}.json");
                await File.WriteAllTextAsync(backup, System.Text.Json.JsonSerializer.Serialize(admins,
                    new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
                logger.LogWarning("Backed up {Count} admin account(s) to {Path}.", admins.Count, backup);
            }
            else
            {
                // A previous reset may have dropped the database and then failed; recover from its backup.
                var latest = new DirectoryInfo(Path.GetTempPath()).GetFiles("nmb-admin-backup-*.json")
                    .OrderByDescending(f => f.Name).FirstOrDefault();
                if (latest != null)
                {
                    admins = System.Text.Json.JsonSerializer.Deserialize<List<AdminBackup>>(
                        await File.ReadAllTextAsync(latest.FullName)) ?? new();
                    logger.LogWarning("No admins in the database; restoring {Count} from {Path}.", admins.Count, latest.FullName);
                }
                else
                {
                    logger.LogWarning("No admin accounts found; the initial admin will be recreated from configuration.");
                }
            }

            await db.Database.EnsureDeletedAsync();
            await db.Database.MigrateAsync();

            foreach (var a in admins)
            {
                db.Users.Add(new User
                {
                    Username = a.Username,
                    FirstName = a.FirstName,
                    Surname = a.Surname,
                    SAIdNumber = a.SAIdNumber,
                    DateOfBirth = a.DateOfBirth,
                    Phone = a.Phone,
                    Address = a.Address,
                    Email = a.Email,
                    PasswordHash = a.PasswordHash,
                    Role = UserRole.Admin,
                    IsActive = a.IsActive,
                    MustChangePassword = a.MustChangePassword,
                    CreatedAt = a.CreatedAt,
                    LastPasswordChangeAt = a.LastPasswordChangeAt,
                    AdminProfile = new AdminProfile
                    {
                        EmployeeNumber = a.EmployeeNumber ?? "ADM-014",
                        AccessLevel = a.AccessLevel ?? AdminAccessLevel.FullAccess
                    }
                });
            }
            await db.SaveChangesAsync();
            logger.LogWarning("Database rebuilt from migrations; {Count} admin account(s) restored.", admins.Count);
        }

        private sealed record AdminBackup(
            string Username, string FirstName, string Surname, string SAIdNumber, DateTime DateOfBirth,
            string Phone, string Address, string Email, string PasswordHash, bool IsActive, bool MustChangePassword,
            DateTime CreatedAt, DateTime? LastPasswordChangeAt, string? EmployeeNumber, AdminAccessLevel? AccessLevel);

        /// <summary>Seeds Request/Progress/Result status lookup rows with fixed IDs matching StatusMapper.</summary>
        public static async Task SeedLabWorkflowStatusesAsync(ApplicationDbContext db, ILogger? logger)
        {
            if (!await db.RequestStatuses.AnyAsync())
            {
                db.RequestStatuses.AddRange(
                    new RequestStatus { Id = 1, StatusName = "Pending" },
                    new RequestStatus { Id = 2, StatusName = "Samples Received" },
                    new RequestStatus { Id = 3, StatusName = "Selected" },
                    new RequestStatus { Id = 4, StatusName = "In Progress" },
                    new RequestStatus { Id = 5, StatusName = "Completed" },
                    new RequestStatus { Id = 6, StatusName = "Released" },
                    new RequestStatus { Id = 7, StatusName = "Cancelled" });
            }

            if (!await db.ProgressStatuses.AnyAsync())
            {
                db.ProgressStatuses.AddRange(
                    new ProgressStatus { Id = 1, StatusName = "Submitted" },
                    new ProgressStatus { Id = 2, StatusName = "In Progress" },
                    new ProgressStatus { Id = 3, StatusName = "Completed" },
                    new ProgressStatus { Id = 4, StatusName = "Verified" },
                    new ProgressStatus { Id = 5, StatusName = "To Be Reviewed" },
                    new ProgressStatus { Id = 6, StatusName = "Cancelled" });
            }

            if (!await db.ResultStatuses.AnyAsync())
            {
                db.ResultStatuses.AddRange(
                    new ResultStatus { Id = 1, StatusName = "Captured" },
                    new ResultStatus { Id = 2, StatusName = "Verified" },
                    new ResultStatus { Id = 3, StatusName = "To Be Reviewed" });
            }

            if (db.ChangeTracker.HasChanges())
            {
                await db.SaveChangesAsync();
                logger?.LogInformation("✓ Seeded lab workflow status lookup tables.");
            }
        }

        /// <summary>
        /// Seeds demo staff accounts, then fills linked operational data when empty
        /// (patients, clinical catalogues, lab catalogue, orders, sample requests).
        /// </summary>
        public static async Task SeedDemoDataAsync(
            ApplicationDbContext db,
            IConfiguration config,
            ILogger logger,
            bool forceReseed = false)
        {
            var enabled = forceReseed || config.GetValue("DemoSeed:Enabled", true);
            if (!enabled)
            {
                logger.LogInformation("DemoSeed:Enabled=false - skipping demo users/catalogue seed.");
                return;
            }

            var password = config["DemoSeed:Password"] ?? DefaultDemoPassword;
            var hasher = new PasswordHasher<User>();

            foreach (var person in DemoPeople.Staff().Concat(DemoPeople.Patients()))
                await EnsureDemoUserAsync(db, hasher, password, person, refreshExisting: forceReseed);

            var admin = await db.Users.FirstOrDefaultAsync(u => u.Role == UserRole.Admin);

            await ClearDemoBusinessDataAsync(db, config, logger, forceReseed);
            await DemoWorkflowSeeder.SeedAsync(db, hasher, password, logger);

            logger.LogWarning(
                "Demo accounts ready (demo password: {Password}; admin {AdminEmail} keeps its own password). " +
                "Primary doctor s225646684@mandela.ac.za, doctor2.demo; " +
                "primary technician s227284674@mandela.ac.za, tech2.demo; " +
                "managers s227416333@mandela.ac.za and manager.demo; " +
                "patients s225579693@mandela.ac.za and patient2.demo.",
                password,
                admin?.Email ?? config["InitialAdmin:Email"]);
        }
        /// <summary>
        /// Removes demo catalogue / orders / lab workflow / patient clinical links.
        /// Keeps Users (+ role profiles) and status lookup tables.
        /// Controlled by DemoSeed:ClearBusinessData (default true once until you turn it off).
        /// </summary>
        public static async Task ClearDemoBusinessDataAsync(
            ApplicationDbContext db,
            IConfiguration config,
            ILogger logger,
            bool force = false)
        {
            if (!force && !config.GetValue("DemoSeed:ClearBusinessData", true))
            {
                logger.LogInformation("DemoSeed:ClearBusinessData=false - leaving existing catalogue/workflow rows.");
                return;
            }
            // Consent / published portal results
            db.ResultConsents.RemoveRange(db.ResultConsents);
            db.ConsentAccessRequests.RemoveRange(db.ConsentAccessRequests);
            db.PatientTestResults.RemoveRange(db.PatientTestResults);

            // Lab workflow (a full demo wipe also removes cancelled, read-only requests)
            db.AllowInactiveRequestChanges = true;
            db.LabRejectionLogs.RemoveRange(db.LabRejectionLogs);
            db.LabTechnicianNotifications.RemoveRange(db.LabTechnicianNotifications);
            db.LabResultDeliveries.RemoveRange(db.LabResultDeliveries);
            db.LabRequestTimelineEvents.RemoveRange(db.LabRequestTimelineEvents);
            db.LabTestResults.RemoveRange(db.LabTestResults);
            db.LabRequestItems.RemoveRange(db.LabRequestItems);
            db.LabSamples.RemoveRange(db.LabSamples);
            db.LabTestRequests.RemoveRange(db.LabTestRequests);
            db.DoctorPatientCares.RemoveRange(db.DoctorPatientCares);
            db.PasswordResetTokens.RemoveRange(db.PasswordResetTokens.Where(t => t.User.Role != UserRole.Admin));

            // Orders / stock catalogue
            db.OrderItems.RemoveRange(db.OrderItems);
            db.Orders.RemoveRange(db.Orders);
            db.LabTechnicianTestAssignments.RemoveRange(db.LabTechnicianTestAssignments);

            foreach (var tech in db.LabTechnicianProfiles.Where(p => p.TestTypeId != null))
                tech.TestTypeId = null;

            // Clear M2M join tables via SQL-friendly load
            var testTypes = await db.TestTypes
                .Include(t => t.Consumables)
                .Include(t => t.Technicians)
                .ToListAsync();
            foreach (var tt in testTypes)
            {
                tt.Consumables.Clear();
                tt.Technicians.Clear();
            }
            await db.SaveChangesAsync();

            db.TestTypes.RemoveRange(db.TestTypes);
            db.Consumables.RemoveRange(db.Consumables);
            db.Suppliers.RemoveRange(db.Suppliers);
            db.SampleTypes.RemoveRange(db.SampleTypes);
            db.TestCategories.RemoveRange(db.TestCategories);

            // Patient clinical links (keep master Medication/Condition/Allergy catalogues empty too)
            db.PatientConditions.RemoveRange(db.PatientConditions);
            db.PatientAllergies.RemoveRange(db.PatientAllergies);
            db.PatientMedications.RemoveRange(db.PatientMedications);
            db.MedicalConditions.RemoveRange(db.MedicalConditions);
            db.Allergies.RemoveRange(db.Allergies);
            db.Medications.RemoveRange(db.Medications);
            db.ConditionCategories.RemoveRange(db.ConditionCategories);
            db.AllergyCategories.RemoveRange(db.AllergyCategories);
            db.MedicationCategories.RemoveRange(db.MedicationCategories);

            await db.SaveChangesAsync();
            db.AllowInactiveRequestChanges = false;
            logger.LogInformation("Cleared demo business data; demo users retained.");
        }

        private static async Task EnsureDemoUserAsync(
            ApplicationDbContext db,
            PasswordHasher<User> hasher,
            string password,
            User template,
            bool refreshExisting)
        {
            var existing = await db.Users
                .Include(u => u.DoctorProfile)
                .Include(u => u.LabTechnicianProfile)
                .Include(u => u.LabManagerProfile)
                .Include(u => u.PatientProfile)
                .FirstOrDefaultAsync(u => u.Email.ToLower() == template.Email.ToLower());

            // On a normal start, edits made through the app (deactivation, profile changes, passwords) must survive.
            if (existing != null && !refreshExisting)
                return;

            if (existing != null)
            {
                existing.IsActive = true;
                existing.PasswordHash = hasher.HashPassword(existing, password);
                existing.MustChangePassword = false;
                existing.LastPasswordChangeAt = template.LastPasswordChangeAt;
                var keepName = existing.Email.EndsWith("@mandela.ac.za", StringComparison.OrdinalIgnoreCase);
                if (!keepName)
                {
                    existing.FirstName = template.FirstName;
                    existing.Surname = template.Surname;
                    existing.Phone = template.Phone;
                    existing.Address = template.Address;
                }
                existing.Username = template.Email;

                if (existing.Role == UserRole.Doctor && template.DoctorProfile != null)
                {
                    if (existing.DoctorProfile == null)
                        existing.DoctorProfile = template.DoctorProfile;
                    else
                    {
                        if (string.IsNullOrWhiteSpace(existing.DoctorProfile.HPCSANumber))
                            existing.DoctorProfile.HPCSANumber = template.DoctorProfile.HPCSANumber;
                        existing.DoctorProfile.Specialization = template.DoctorProfile.Specialization;
                        existing.DoctorProfile.Qualification = template.DoctorProfile.Qualification;
                        existing.DoctorProfile.Department = template.DoctorProfile.Department;
                        existing.DoctorProfile.City = template.DoctorProfile.City;
                        existing.DoctorProfile.PostalCode = template.DoctorProfile.PostalCode;
                    }
                }
                if (existing.Role == UserRole.LabTechnician && template.LabTechnicianProfile != null)
                {
                    if (existing.LabTechnicianProfile == null)
                        existing.LabTechnicianProfile = template.LabTechnicianProfile;
                    else
                    {
                        if (string.IsNullOrWhiteSpace(existing.LabTechnicianProfile.EmployeeNumber))
                            existing.LabTechnicianProfile.EmployeeNumber = template.LabTechnicianProfile.EmployeeNumber;
                        existing.LabTechnicianProfile.LabDepartment = template.LabTechnicianProfile.LabDepartment;
                    }
                }
                if (existing.Role == UserRole.LabManager && template.LabManagerProfile != null)
                {
                    if (existing.LabManagerProfile == null)
                        existing.LabManagerProfile = template.LabManagerProfile;
                    else
                    {
                        if (string.IsNullOrWhiteSpace(existing.LabManagerProfile.EmployeeNumber))
                            existing.LabManagerProfile.EmployeeNumber = template.LabManagerProfile.EmployeeNumber;
                        existing.LabManagerProfile.ManagedDepartment = template.LabManagerProfile.ManagedDepartment;
                        existing.LabManagerProfile.YearsOfExperience = template.LabManagerProfile.YearsOfExperience;
                    }
                }
                if (existing.Role == UserRole.Patient && template.PatientProfile != null)
                {
                    if (existing.PatientProfile == null)
                        existing.PatientProfile = template.PatientProfile;
                    else
                    {
                        existing.PatientProfile.EmergencyContactName = template.PatientProfile.EmergencyContactName;
                        existing.PatientProfile.EmergencyContactPhone = template.PatientProfile.EmergencyContactPhone;
                    }
                }

                await db.SaveChangesAsync();
                return;
            }

            if (await db.Users.AnyAsync(u => u.SAIdNumber == template.SAIdNumber))
                template.SAIdNumber = GenerateUniqueSaId(db, template.Role);

            template.PasswordHash = hasher.HashPassword(template, password);
            db.Users.Add(template);
            await db.SaveChangesAsync();
        }

        /// <summary>
        /// Runs comprehensive post-seeding validation and repair.
        /// Ensures all data is properly linked and ready for IIS publishing.
        /// Call this after all seeding operations are complete.
        /// </summary>
        /// <summary>
        /// Adds the temperature-specific assays when the catalogue is already seeded,
        /// and stamps every specimen with its storage zone.
        /// </summary>
        public static async Task EnsureSpecimenStorageAsync(ApplicationDbContext db, ILogger? logger)
        {
            if (!await db.TestTypes.AnyAsync())
                return;

            var edta = await db.SampleTypes.FirstOrDefaultAsync(s => s.Name.Contains("EDTA"));
            var fbc = await db.TestCategories.FirstOrDefaultAsync(c => c.CategoryName.Contains("Full Blood"))
                ?? await db.TestCategories.FirstOrDefaultAsync();
            var special = await db.TestCategories.FirstOrDefaultAsync(c => c.CategoryName.Contains("Special"))
                ?? fbc;
            if (edta != null && fbc != null && special != null)
            {
                async Task Add(string name, TestCategory category, string unit, decimal min, decimal max, int minutes)
                {
                    if (await db.TestTypes.AnyAsync(t => t.TestName == name))
                        return;

                    var test = new TestType
                    {
                        TestName = name,
                        CategoryId = category.Id,
                        SampleTypeId = edta.Id,
                        UnitOfMeasurement = unit,
                        NormalRangeMin = min,
                        NormalRangeMax = max,
                        TurnaroundTimeMinutes = minutes,
                        IsActive = true
                    };
                    db.TestTypes.Add(test);
                    await db.SaveChangesAsync();

                    var techs = await db.LabTechnicianProfiles.Select(p => p.UserId).ToListAsync();
                    foreach (var techId in techs)
                    {
                        db.LabTechnicianTestAssignments.Add(new LabTechnicianTestAssignment
                        {
                            LabTechnicianUserId = techId,
                            TestTypeId = test.Id
                        });
                    }
                    await db.SaveChangesAsync();
                    logger?.LogInformation("Added storage-zone test {Test}.", name);
                }

                await Add("Delayed CBC", fbc, "x10³/µL", 4m, 11m, 240);
                await Add("Sample Retention Archive", special, "archive", 0m, 1m, 1440);
                await Add("Cold Agglutinin", special, "titre", 0m, 64m, 180);
                await Add("Cryoglobulin", special, "qual", 0m, 0m, 180);
            }

            var samples = await db.LabSamples
                .Include(s => s.RequestItems)
                .ThenInclude(i => i.TestType)
                .ThenInclude(t => t.Category)
                .ToListAsync();
            var changed = 0;
            foreach (var sample in samples)
            {
                if (SpecimenStorage.IsKnown(sample.StorageLocation))
                    continue;
                var item = sample.RequestItems.FirstOrDefault();
                sample.StorageLocation = SpecimenStorage.ZoneFor(
                    item?.TestType?.TestName,
                    item?.TestType?.Category?.CategoryName);
                changed++;
            }
            if (changed > 0)
            {
                db.AllowInactiveRequestChanges = true;
                try
                {
                    await db.SaveChangesAsync();
                }
                finally
                {
                    db.AllowInactiveRequestChanges = false;
                }
                logger?.LogInformation("Stamped storage zones on {Count} specimen(s).", changed);
            }
        }

        public static async Task ValidateAndRepairAsync(ApplicationDbContext db, ILogger logger)
        {
            logger.LogInformation("=== Starting post-seeding validation and repair ===");

            try
            {
                // Step 1: Ensure all status lookups exist
                logger.LogInformation("Step 1/5: Ensuring workflow statuses...");
                await IisSafeSeeder.EnsureWorkflowStatusesExistAsync(db, logger);

                // Step 2: Repair user profiles
                logger.LogInformation("Step 2/5: Repairing user profiles...");
                await IisSafeSeeder.RepairUserProfilesAsync(db, logger);

                // Step 3: Repair lab workflow references
                logger.LogInformation("Step 3/5: Repairing lab workflow references...");
                await IisSafeSeeder.RepairLabWorkflowReferencesAsync(db, logger);

                // Step 4: Run comprehensive validation
                logger.LogInformation("Step 4/5: Running comprehensive validation...");
                var report = await SeedingDataValidator.ValidateAsync(db, logger);

                if (!report.IsValid)
                {
                    logger.LogWarning("Validation found {Count} issue(s)", report.Errors.Count);
                    foreach (var error in report.Errors)
                    {
                        logger.LogWarning("  [{Category}] {Message}", error.Category, error.Message);
                    }
                    logger.LogWarning("Review warnings above before deploying to production!");
                }
                else
                {
                    logger.LogInformation("✓ All validation checks passed - database is ready for IIS publishing");
                }

                logger.LogInformation("Step 5/6: Assigning specimen storage zones...");
                await EnsureSpecimenStorageAsync(db, logger);

                // Step 6: Summary
                logger.LogInformation("Step 6/6: Generating summary...");
                var summary = new
                {
                    Users = await db.Users.CountAsync(),
                    AdminProfiles = await db.AdminProfiles.CountAsync(),
                    DoctorProfiles = await db.DoctorProfiles.CountAsync(),
                    PatientProfiles = await db.PatientProfiles.CountAsync(),
                    LabTechnicianProfiles = await db.LabTechnicianProfiles.CountAsync(),
                    LabManagerProfiles = await db.LabManagerProfiles.CountAsync(),
                    TestTypes = await db.TestTypes.CountAsync(),
                    TestCategories = await db.TestCategories.CountAsync(),
                    SampleTypes = await db.SampleTypes.CountAsync(),
                    Consumables = await db.Consumables.CountAsync(),
                    Suppliers = await db.Suppliers.CountAsync(),
                    LabTestRequests = await db.LabTestRequests.CountAsync(),
                    LabTestResults = await db.LabTestResults.CountAsync(),
                    Orders = await db.Orders.CountAsync(),
                    ConditionCategories = await db.ConditionCategories.CountAsync(),
                    AllergyCategories = await db.AllergyCategories.CountAsync(),
                    MedicationCategories = await db.MedicationCategories.CountAsync()
                };

                logger.LogInformation("=== Seeding Summary ===");
                logger.LogInformation("Users: {Users} | Profiles: A:{AdminProfiles} D:{DoctorProfiles} P:{PatientProfiles} T:{LabTechnicianProfiles} M:{LabManagerProfiles}",
                    summary.Users, summary.AdminProfiles, summary.DoctorProfiles, summary.PatientProfiles,
                    summary.LabTechnicianProfiles, summary.LabManagerProfiles);
                logger.LogInformation("Lab: {TestTypes} tests | {TestCategories} categories | {SampleTypes} sample types",
                    summary.TestTypes, summary.TestCategories, summary.SampleTypes);
                logger.LogInformation("Catalog: {Consumables} consumables | {Suppliers} suppliers | {Orders} orders",
                    summary.Consumables, summary.Suppliers, summary.Orders);
                logger.LogInformation("Workflow: {LabTestRequests} requests | {LabTestResults} results",
                    summary.LabTestRequests, summary.LabTestResults);
                logger.LogInformation("Clinical: {ConditionCategories} condition cats | {AllergyCategories} allergy cats | {MedicationCategories} medication cats",
                    summary.ConditionCategories, summary.AllergyCategories, summary.MedicationCategories);

                logger.LogInformation("=== Validation and repair complete ===");
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Validation and repair failed!");
                throw;
            }
        }

        private static string GenerateUniqueSaId(ApplicationDbContext db, UserRole role)
        {
            var prefix = role switch
            {
                UserRole.Doctor => "81",
                UserRole.LabTechnician => "82",
                UserRole.LabManager => "83",
                UserRole.Patient => "84",
                _ => "89"
            };
            for (var i = 0; i < 1000; i++)
            {
                var candidate = $"{prefix}0101{i:D4}008";
                if (candidate.Length > 13) candidate = candidate[..13];
                while (candidate.Length < 13) candidate += "0";
                if (!db.Users.Any(u => u.SAIdNumber == candidate))
                    return candidate;
            }
            return Guid.NewGuid().ToString("N")[..13];
        }
    }
}
