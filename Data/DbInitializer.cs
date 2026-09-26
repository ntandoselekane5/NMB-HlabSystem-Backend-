using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using NMB_HlabSystem_Backend_.Models;
using NMB_HlabSystem_Backend_.Models.LabWorkflow;
using NMB_HlabSystem_Backend_.Services;
using NMB_HlabSystem_Backend_.Utilities;

namespace NMB_HlabSystem_Backend_.Data
{
    public static class DbInitializer
    {
        public const string DefaultDemoPassword = "Password1!";

        // Call this once at startup (see Program.cs snippet below).
        // Safe to run every time the app starts - it's a no-op once an
        // Admin already exists (unless the row is incomplete and needs repair).
        public static async Task SeedInitialAdminAsync(
            ApplicationDbContext db,
            IEmailService emailService,
            IConfiguration config,
            ILogger logger)
        {
            var email = config["InitialAdmin:Email"]?.Trim();
            var firstName = config["InitialAdmin:FirstName"] ?? "System";
            var surname = config["InitialAdmin:Surname"] ?? "Administrator";
            var phone = config["InitialAdmin:Phone"] ?? "0000000000";

            if (string.IsNullOrWhiteSpace(email))
            {
                logger.LogWarning(
                    "No InitialAdmin:Email configured - skipping first-admin seed. " +
                    "Add an 'InitialAdmin' section to appsettings.json to enable it.");
                return;
            }

            var passwordHasher = new PasswordHasher<User>();
            var existing = await db.Users
                .Include(u => u.AdminProfile)
                .FirstOrDefaultAsync(u => u.Role == UserRole.Admin);

            if (existing != null)
            {
                // Repair incomplete first-admin rows from older seeds so login/profile work.
                var repaired = false;
                if (string.IsNullOrWhiteSpace(existing.Username))
                {
                    existing.Username = email;
                    repaired = true;
                }
                if (string.IsNullOrWhiteSpace(existing.FirstName))
                {
                    existing.FirstName = firstName;
                    repaired = true;
                }
                if (string.IsNullOrWhiteSpace(existing.Surname))
                {
                    existing.Surname = surname;
                    repaired = true;
                }
                if (string.IsNullOrWhiteSpace(existing.Phone))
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
                    existing.Address = "NMB Haematology Lab";
                    repaired = true;
                }
                if (existing.DateOfBirth.Year < 1900)
                {
                    existing.DateOfBirth = new DateTime(1980, 1, 1);
                    repaired = true;
                }
                if (existing.AdminProfile == null)
                {
                    existing.AdminProfile = new AdminProfile
                    {
                        EmployeeNumber = "ADM-001",
                        AccessLevel = AdminAccessLevel.FullAccess
                    };
                    repaired = true;
                }

                if (repaired)
                {
                    // Reset to a known password so the repaired account is usable.
                    var resetPassword = config["DemoSeed:Password"] ?? DefaultDemoPassword;
                    existing.PasswordHash = passwordHasher.HashPassword(existing, resetPassword);
                    existing.MustChangePassword = true;
                    existing.IsActive = true;
                    await db.SaveChangesAsync();
                    logger.LogWarning(
                        "Repaired incomplete Admin account. Email: {Email} | Temporary password: {Password}",
                        existing.Email, resetPassword);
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
                DateOfBirth = new DateTime(1980, 1, 1),
                Address = "NMB Haematology Lab",
                Role = UserRole.Admin,
                IsActive = true,
                MustChangePassword = true,
                AdminProfile = new AdminProfile
                {
                    EmployeeNumber = "ADM-001",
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
                    new ProgressStatus { Id = 5, StatusName = "To Be Reviewed" });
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
                logger?.LogInformation("Seeded lab workflow status lookup tables.");
            }
        }

        /// <summary>
        /// Seeds demo Doctor / LabTechnician / LabManager / Patient accounts plus a small catalogue
        /// into the real SQL database (idempotent).
        /// </summary>
        public static async Task SeedDemoDataAsync(
            ApplicationDbContext db,
            IConfiguration config,
            ILogger logger)
        {
            var enabled = config.GetValue("DemoSeed:Enabled", true);
            if (!enabled)
            {
                logger.LogInformation("DemoSeed:Enabled=false — skipping demo users/catalogue seed.");
                return;
            }

            var password = config["DemoSeed:Password"] ?? DefaultDemoPassword;
            var hasher = new PasswordHasher<User>();

            await EnsureDemoUserAsync(db, hasher, password, new User
            {
                Username = "doctor.demo",
                FirstName = "Sipho",
                Surname = "Mthembu",
                Email = "doctor.demo@nmblab.local",
                Phone = "0820000001",
                SAIdNumber = "8001015800088",
                DateOfBirth = new DateTime(1980, 1, 1),
                Address = "NMB Clinic, Gqeberha",
                Role = UserRole.Doctor,
                IsActive = true,
                MustChangePassword = false,
                DoctorProfile = new DoctorProfile
                {
                    HPCSANumber = "MP-DEMO-001",
                    Specialization = "Haematologist",
                    Qualification = "MBChB, FCP",
                    Department = "NMB Haematology Clinic",
                    City = "Gqeberha",
                    PostalCode = "6001"
                }
            }, "Doctor");

            // Fix SA ID uniqueness if doctor already took 8001015800088 — use distinct IDs
            // Re-read: EnsureDemoUser uses email as key. Admin may also use 8001015800088.
            // Use unique SA IDs per role below...

            await EnsureDemoUserAsync(db, hasher, password, new User
            {
                Username = "tech.demo",
                FirstName = "Lebo",
                Surname = "Khumalo",
                Email = "tech.demo@nmblab.local",
                Phone = "0820000002",
                SAIdNumber = "8501015800083",
                DateOfBirth = new DateTime(1985, 1, 1),
                Address = "NMB Lab Bench",
                Role = UserRole.LabTechnician,
                IsActive = true,
                MustChangePassword = false,
                LabTechnicianProfile = new LabTechnicianProfile
                {
                    EmployeeNumber = "LT-DEMO-001",
                    LabDepartment = "Haematology",
                    Shift = Shift.Morning
                }
            }, "LabTechnician");

            await EnsureDemoUserAsync(db, hasher, password, new User
            {
                Username = "manager.demo",
                FirstName = "Naledi",
                Surname = "Dlamini",
                Email = "manager.demo@nmblab.local",
                Phone = "0820000003",
                SAIdNumber = "7801015800085",
                DateOfBirth = new DateTime(1978, 1, 1),
                Address = "NMB Lab Office",
                Role = UserRole.LabManager,
                IsActive = true,
                MustChangePassword = false,
                LabManagerProfile = new LabManagerProfile
                {
                    EmployeeNumber = "LM-DEMO-001",
                    ManagedDepartment = "Haematology Main Lab",
                    YearsOfExperience = 10
                }
            }, "LabManager");

            await EnsureDemoUserAsync(db, hasher, password, new User
            {
                Username = "patient.demo",
                FirstName = "Thandi",
                Surname = "Ndlovu",
                Email = "patient.demo@nmblab.local",
                Phone = "0821234567",
                SAIdNumber = "9001015800085",
                DateOfBirth = new DateTime(1990, 1, 1),
                Address = "12 Demo Street, Gqeberha",
                Role = UserRole.Patient,
                IsActive = true,
                MustChangePassword = false,
                PatientProfile = new PatientProfile
                {
                    EmergencyContactName = "Kin Ndlovu",
                    EmergencyContactPhone = "0827654321"
                }
            }, "Patient");

            // If admin and doctor share SA ID from repair, uniquify admin SA ID.
            var admin = await db.Users.FirstOrDefaultAsync(u => u.Role == UserRole.Admin);
            var doctor = await db.Users.FirstOrDefaultAsync(u => u.Email == "doctor.demo@nmblab.local");
            if (admin != null && doctor != null && admin.SAIdNumber == doctor.SAIdNumber)
            {
                admin.SAIdNumber = "7001015800080";
                await db.SaveChangesAsync();
            }

            await SeedCatalogueAsync(db, logger);

            logger.LogWarning(
                "Demo accounts ready (password for all: {Password}): " +
                "Admin={AdminEmail}; Doctor=doctor.demo@nmblab.local; " +
                "LabTechnician=tech.demo@nmblab.local; LabManager=manager.demo@nmblab.local; " +
                "Patient=patient.demo@nmblab.local",
                password,
                admin?.Email ?? config["InitialAdmin:Email"]);
        }

        private static async Task EnsureDemoUserAsync(
            ApplicationDbContext db,
            PasswordHasher<User> hasher,
            string password,
            User template,
            string roleLabel)
        {
            var existing = await db.Users
                .Include(u => u.DoctorProfile)
                .Include(u => u.LabTechnicianProfile)
                .Include(u => u.LabManagerProfile)
                .Include(u => u.PatientProfile)
                .FirstOrDefaultAsync(u => u.Email.ToLower() == template.Email.ToLower());

            if (existing != null)
            {
                // Keep existing demo users; ensure they stay active and password matches seed password
                // only when MustChangePassword is false and they are demo emails.
                existing.IsActive = true;
                if (string.IsNullOrWhiteSpace(existing.Username))
                    existing.Username = template.Username;
                if (existing.Role == UserRole.Doctor && existing.DoctorProfile == null && template.DoctorProfile != null)
                    existing.DoctorProfile = template.DoctorProfile;
                if (existing.Role == UserRole.LabTechnician && existing.LabTechnicianProfile == null && template.LabTechnicianProfile != null)
                    existing.LabTechnicianProfile = template.LabTechnicianProfile;
                if (existing.Role == UserRole.LabManager && existing.LabManagerProfile == null && template.LabManagerProfile != null)
                    existing.LabManagerProfile = template.LabManagerProfile;
                if (existing.Role == UserRole.Patient && existing.PatientProfile == null && template.PatientProfile != null)
                    existing.PatientProfile = template.PatientProfile;
                await db.SaveChangesAsync();
                return;
            }

            // Avoid SA ID collisions with existing rows.
            if (await db.Users.AnyAsync(u => u.SAIdNumber == template.SAIdNumber))
            {
                template.SAIdNumber = GenerateUniqueSaId(db, template.Role);
            }

            template.PasswordHash = hasher.HashPassword(template, password);
            db.Users.Add(template);
            await db.SaveChangesAsync();
        }

        private static string GenerateUniqueSaId(ApplicationDbContext db, UserRole role)
        {
            // Deterministic-ish unique 13-digit placeholders per role.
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

        private static async Task SeedCatalogueAsync(ApplicationDbContext db, ILogger logger)
        {
            if (!await db.SampleTypes.AnyAsync())
            {
                db.SampleTypes.AddRange(
                    new SampleType { Name = "Whole Blood EDTA", Description = "EDTA anticoagulated whole blood", TubeColour = "Purple", IsActive = true },
                    new SampleType { Name = "Citrated Plasma", Description = "Sodium citrate tube", TubeColour = "Blue", IsActive = true },
                    new SampleType { Name = "Serum SST", Description = "Serum separator tube", TubeColour = "Gold", IsActive = true });
                await db.SaveChangesAsync();
            }

            if (!await db.TestCategories.AnyAsync())
            {
                db.TestCategories.Add(new TestCategory
                {
                    CategoryName = "Haematology",
                    Description = "Blood cell and coagulation assays",
                    IsActive = true
                });
                await db.SaveChangesAsync();
            }

            if (!await db.Suppliers.AnyAsync())
            {
                db.Suppliers.Add(new Supplier
                {
                    SupplierName = "Demo Diagnostics Supply",
                    ContactPerson = "Supply Desk",
                    EmailAddress = "supply@nmblab.local",
                    IsActive = true
                });
                await db.SaveChangesAsync();
            }

            if (!await db.Consumables.AnyAsync())
            {
                var supplierId = await db.Suppliers.Select(s => s.Id).FirstAsync();
                db.Consumables.AddRange(
                    new Consumable
                    {
                        ConsumableName = "EDTA Tube",
                        ReorderLevel = 20,
                        QuantityOnHand = 120,
                        SupplierId = supplierId,
                        IsActive = true
                    },
                    new Consumable
                    {
                        ConsumableName = "Reagent Kit FBC",
                        ReorderLevel = 5,
                        QuantityOnHand = 40,
                        SupplierId = supplierId,
                        IsActive = true
                    });
                await db.SaveChangesAsync();
            }

            if (!await db.TestTypes.AnyAsync())
            {
                var categoryId = await db.TestCategories.Select(c => c.Id).FirstAsync();
                var edtaId = await db.SampleTypes.Where(s => s.Name.Contains("EDTA")).Select(s => s.Id).FirstAsync();
                var citrateId = await db.SampleTypes.Where(s => s.Name.Contains("Citrate")).Select(s => s.Id).FirstOrDefaultAsync();
                if (citrateId == 0) citrateId = edtaId;

                var fbc = new TestType
                {
                    TestName = "Full Blood Count",
                    CategoryId = categoryId,
                    SampleTypeId = edtaId,
                    UnitOfMeasurement = "x10^9/L",
                    NormalRangeMin = 4,
                    NormalRangeMax = 11,
                    TurnaroundTimeMinutes = 60,
                    IsActive = true
                };
                var inr = new TestType
                {
                    TestName = "INR",
                    CategoryId = categoryId,
                    SampleTypeId = citrateId,
                    UnitOfMeasurement = "ratio",
                    NormalRangeMin = 0.8m,
                    NormalRangeMax = 1.2m,
                    TurnaroundTimeMinutes = 45,
                    IsActive = true
                };

                db.TestTypes.AddRange(fbc, inr);
                await db.SaveChangesAsync();

                var tubes = await db.Consumables.Where(c => c.IsActive).ToListAsync();
                fbc = await db.TestTypes.Include(t => t.Consumables).FirstAsync(t => t.TestName == "Full Blood Count");
                foreach (var c in tubes) fbc.Consumables.Add(c);
                await db.SaveChangesAsync();
            }

            // Assign demo technician to FBC if both exist.
            var tech = await db.LabTechnicianProfiles
                .Include(p => p.User)
                .FirstOrDefaultAsync(p => p.User.Email == "tech.demo@nmblab.local");
            var fbcType = await db.TestTypes.Include(t => t.Technicians)
                .FirstOrDefaultAsync(t => t.TestName == "Full Blood Count" && t.IsActive);
            if (tech != null && fbcType != null)
            {
                tech.TestTypeId ??= fbcType.Id;
                if (!fbcType.Technicians.Any(t => t.UserId == tech.UserId))
                    fbcType.Technicians.Add(tech);
                await db.SaveChangesAsync();
            }

            logger.LogInformation("Demo catalogue seed checked (sample types / categories / test types / consumables).");
        }
    }
}
