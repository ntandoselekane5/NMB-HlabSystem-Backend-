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
                logger.LogWarning("InitialAdmin:Email is not set — skipping admin seed.");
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
                    existing.DateOfBirth = new DateTime(1980, 1, 1);
                    repaired = true;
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
                DateOfBirth = new DateTime(1980, 1, 1),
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
                Username = "doctor.demo@nmblab.local",
                FirstName = "Sipho",
                Surname = "Mthembu",
                Email = "doctor.demo@nmblab.local",
                Phone = "0824419032",
                SAIdNumber = "8001015800088",
                DateOfBirth = new DateTime(1980, 1, 1),
                Address = "Suite 4, Netcare Greenacres, Gqeberha",
                Role = UserRole.Doctor,
                IsActive = true,
                MustChangePassword = false,
                DoctorProfile = new DoctorProfile
                {
                    HPCSANumber = "MP0621847",
                    Specialization = "Haematologist",
                    Qualification = "MBChB, FCP(SA)",
                    Department = "Haematology",
                    City = "Gqeberha",
                    PostalCode = "6001"
                }
            }, "Doctor");

            await EnsureDemoUserAsync(db, hasher, password, new User
            {
                Username = "tech.demo@nmblab.local",
                FirstName = "Lebo",
                Surname = "Khumalo",
                Email = "tech.demo@nmblab.local",
                Phone = "0738821456",
                SAIdNumber = "8501015800083",
                DateOfBirth = new DateTime(1985, 3, 14),
                Address = "Livingstone Hospital Laboratory",
                Role = UserRole.LabTechnician,
                IsActive = true,
                MustChangePassword = false,
                LabTechnicianProfile = new LabTechnicianProfile
                {
                    EmployeeNumber = "LT-2019-084",
                    LabDepartment = "Haematology",
                    Shift = Shift.Morning
                }
            }, "LabTechnician");

            // Second technician so peer verification can be demonstrated.
            await EnsureDemoUserAsync(db, hasher, password, new User
            {
                Username = "tech2.demo@nmblab.local",
                FirstName = "Aisha",
                Surname = "Petersen",
                Email = "tech2.demo@nmblab.local",
                Phone = "0820000099",
                SAIdNumber = "8808085800081",
                DateOfBirth = new DateTime(1988, 8, 8),
                Address = "Livingstone Hospital Laboratory",
                Role = UserRole.LabTechnician,
                IsActive = true,
                MustChangePassword = false,
                LabTechnicianProfile = new LabTechnicianProfile
                {
                    EmployeeNumber = "LT-2021-033",
                    LabDepartment = "Haematology",
                    Shift = Shift.Afternoon
                }
            }, "LabTechnician");

            await EnsureDemoUserAsync(db, hasher, password, new User
            {
                Username = "manager.demo@nmblab.local",
                FirstName = "Naledi",
                Surname = "Dlamini",
                Email = "manager.demo@nmblab.local",
                Phone = "0413928801",
                SAIdNumber = "7801015800085",
                DateOfBirth = new DateTime(1978, 7, 22),
                Address = "Livingstone Hospital Laboratory",
                Role = UserRole.LabManager,
                IsActive = true,
                MustChangePassword = false,
                LabManagerProfile = new LabManagerProfile
                {
                    EmployeeNumber = "LM-2015-012",
                    ManagedDepartment = "Haematology",
                    YearsOfExperience = 11
                }
            }, "LabManager");

            await EnsureDemoUserAsync(db, hasher, password, new User
            {
                Username = "patient.demo@nmblab.local",
                FirstName = "Thandi",
                Surname = "Ndlovu",
                Email = "patient.demo@nmblab.local",
                Phone = "0821234567",
                SAIdNumber = "9001015800085",
                DateOfBirth = new DateTime(1990, 1, 1),
                Address = "18 Cuyler Crescent, Central, Gqeberha",
                Role = UserRole.Patient,
                IsActive = true,
                MustChangePassword = false,
                PatientProfile = new PatientProfile
                {
                    EmergencyContactName = "Busisiwe Ndlovu",
                    EmergencyContactPhone = "0835562190"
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
                existing.IsActive = true;
                existing.FirstName = template.FirstName;
                existing.Surname = template.Surname;
                existing.Phone = template.Phone;
                existing.Address = template.Address;
                existing.Username = template.Email;

                if (existing.Role == UserRole.Doctor && template.DoctorProfile != null)
                {
                    if (existing.DoctorProfile == null)
                        existing.DoctorProfile = template.DoctorProfile;
                    else
                    {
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
                    SupplierName = "Bay Medical Supplies CC",
                    ContactPerson = "Anelisa Botha",
                    EmailAddress = "orders@baymedsupplies.co.za",
                    IsActive = true
                });
                await db.SaveChangesAsync();
            }
            else
            {
                var supplier = await db.Suppliers.FirstOrDefaultAsync(s =>
                    s.SupplierName.Contains("Demo") || s.EmailAddress.Contains("nmblab.local"));
                if (supplier != null)
                {
                    supplier.SupplierName = "Bay Medical Supplies CC";
                    supplier.ContactPerson = "Anelisa Botha";
                    supplier.EmailAddress = "orders@baymedsupplies.co.za";
                    await db.SaveChangesAsync();
                }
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

            // Assign demo technicians to every active test type (assignments + M2M so Lab Manager Details match).
            var techProfiles = await db.LabTechnicianProfiles
                .Include(p => p.User)
                .Include(p => p.TestType)
                .Where(p => p.User.Email == "tech.demo@nmblab.local"
                         || p.User.Email == "tech2.demo@nmblab.local")
                .ToListAsync();
            var activeTypes = await db.TestTypes
                .Include(t => t.Technicians)
                .Where(t => t.IsActive)
                .ToListAsync();
            if (techProfiles.Count > 0 && activeTypes.Count > 0)
            {
                foreach (var tech in techProfiles)
                {
                    tech.TestTypeId ??= activeTypes[0].Id;
                    foreach (var tt in activeTypes)
                    {
                        var exists = await db.LabTechnicianTestAssignments
                            .AnyAsync(a => a.LabTechnicianUserId == tech.UserId && a.TestTypeId == tt.Id);
                        if (!exists)
                        {
                            db.LabTechnicianTestAssignments.Add(new LabTechnicianTestAssignment
                            {
                                LabTechnicianUserId = tech.UserId,
                                TestTypeId = tt.Id
                            });
                        }

                        if (!tt.Technicians.Any(x => x.UserId == tech.UserId))
                            tt.Technicians.Add(tech);
                    }
                }
                await db.SaveChangesAsync();
            }

            // Seed a stock order so Lab Manager Orders is not empty on a fresh demo.
            if (!await db.Orders.AnyAsync())
            {
                var supplier = await db.Suppliers.FirstOrDefaultAsync(s => s.IsActive);
                var reagent = await db.Consumables.FirstOrDefaultAsync(c => c.ConsumableName == "Reagent Kit FBC");
                if (supplier != null && reagent != null)
                {
                    db.Orders.Add(new Order
                    {
                        OrderNumber = $"PO-{DateTime.Today:yyyyMMdd}-001",
                        SupplierId = supplier.Id,
                        OrderDate = DateTime.Today.AddDays(-1),
                        Status = "Ordered",
                        IsActive = true,
                        Items =
                        {
                            new OrderItem
                            {
                                ConsumableId = reagent.Id,
                                QuantityOrdered = 10,
                                Status = "Ordered"
                            }
                        }
                    });
                    await db.SaveChangesAsync();
                }
            }

            await SeedAdminReferenceDataAsync(db);
            await SeedSampleWorkflowAsync(db, logger);

            logger.LogInformation("Demo catalogue seed checked (sample types / categories / test types / consumables).");
        }

        private static async Task SeedAdminReferenceDataAsync(ApplicationDbContext db)
        {
            if (!await db.ConditionCategories.AnyAsync())
            {
                db.ConditionCategories.AddRange(
                    new ConditionCategory { Name = "Metabolic", Code = "MET" },
                    new ConditionCategory { Name = "Cardiovascular", Code = "CVD" },
                    new ConditionCategory { Name = "Respiratory", Code = "RSP" });
                await db.SaveChangesAsync();
            }

            if (!await db.MedicalConditions.AnyAsync())
            {
                var metabolic = await db.ConditionCategories.FirstAsync(c => c.Name == "Metabolic");
                var cardio = await db.ConditionCategories.FirstAsync(c => c.Name == "Cardiovascular");
                var resp = await db.ConditionCategories.FirstAsync(c => c.Name == "Respiratory");
                db.MedicalConditions.AddRange(
                    new MedicalCondition { Name = "Diabetes mellitus", CategoryId = metabolic.Id, Severity = "Chronic" },
                    new MedicalCondition { Name = "Hypertension", CategoryId = cardio.Id, Severity = "Chronic" },
                    new MedicalCondition { Name = "Asthma", CategoryId = resp.Id, Severity = "Moderate" });
                await db.SaveChangesAsync();
            }

            if (!await db.AllergyCategories.AnyAsync())
            {
                db.AllergyCategories.AddRange(
                    new AllergyCategory { Name = "Drug", Code = "DRG" },
                    new AllergyCategory { Name = "Food", Code = "FOOD" });
                await db.SaveChangesAsync();
            }

            if (!await db.Allergies.AnyAsync())
            {
                var drug = await db.AllergyCategories.FirstAsync(c => c.Name == "Drug");
                var food = await db.AllergyCategories.FirstAsync(c => c.Name == "Food");
                db.Allergies.AddRange(
                    new Allergy { Name = "Penicillin", CategoryId = drug.Id, Severity = "High" },
                    new Allergy { Name = "Peanuts", CategoryId = food.Id, Severity = "High" });
                await db.SaveChangesAsync();
            }

            if (!await db.MedicationCategories.AnyAsync())
            {
                db.MedicationCategories.AddRange(
                    new MedicationCategory { Name = "Antihypertensive", Code = "AHTN" },
                    new MedicationCategory { Name = "Antidiabetic", Code = "ADIA" });
                await db.SaveChangesAsync();
            }

            if (!await db.Medications.AnyAsync())
            {
                var antiHtn = await db.MedicationCategories.FirstAsync(c => c.Name == "Antihypertensive");
                var antiDiab = await db.MedicationCategories.FirstAsync(c => c.Name == "Antidiabetic");
                db.Medications.AddRange(
                    new Medication { Name = "Amlodipine", CategoryId = antiHtn.Id, DosageForm = "Tablet", Strength = "5mg" },
                    new Medication { Name = "Metformin", CategoryId = antiDiab.Id, DosageForm = "Tablet", Strength = "500mg" });
                await db.SaveChangesAsync();
            }

            var patient = await db.Users
                .Include(u => u.PatientProfile)
                .FirstOrDefaultAsync(u => u.Email == "patient.demo@nmblab.local");
            if (patient?.PatientProfile != null)
            {
                var diabetes = await db.MedicalConditions.FirstOrDefaultAsync(c => c.Name == "Diabetes mellitus");
                if (diabetes != null && !await db.PatientConditions.AnyAsync(pc => pc.UserId == patient.Id && pc.ConditionId == diabetes.Id))
                {
                    db.PatientConditions.Add(new PatientCondition
                    {
                        UserId = patient.Id,
                        ConditionId = diabetes.Id
                    });
                }

                var penicillin = await db.Allergies.FirstOrDefaultAsync(a => a.Name == "Penicillin");
                if (penicillin != null && !await db.PatientAllergies.AnyAsync(pa => pa.UserId == patient.Id && pa.AllergyId == penicillin.Id))
                {
                    db.PatientAllergies.Add(new PatientAllergy
                    {
                        UserId = patient.Id,
                        AllergyId = penicillin.Id
                    });
                }

                var metformin = await db.Medications.FirstOrDefaultAsync(m => m.Name == "Metformin");
                if (metformin != null && !await db.PatientMedications.AnyAsync(pm => pm.UserId == patient.Id && pm.MedicationId == metformin.Id))
                {
                    db.PatientMedications.Add(new PatientMedication
                    {
                        UserId = patient.Id,
                        MedicationId = metformin.Id
                    });
                }

                await db.SaveChangesAsync();
            }
        }

        private static async Task SeedSampleWorkflowAsync(ApplicationDbContext db, ILogger logger)
        {
            var doctor = await db.Users.FirstOrDefaultAsync(u => u.Email == "doctor.demo@nmblab.local");
            var patient = await db.Users.FirstOrDefaultAsync(u => u.Email == "patient.demo@nmblab.local");
            var fbc = await db.TestTypes.FirstOrDefaultAsync(t => t.TestName == "Full Blood Count" && t.IsActive);
            if (doctor == null || patient == null || fbc == null)
                return;

            if (!await db.RequestStatuses.AnyAsync() || !await db.ProgressStatuses.AnyAsync())
                return;

            // Repair older demos: request items must point at their sample so barcodes show in the lab UI.
            var unlinkeds = await db.LabRequestItems
                .Include(i => i.TestRequest).ThenInclude(r => r.Samples)
                .Where(i => i.SampleId == null)
                .ToListAsync();
            foreach (var unlink in unlinkeds)
            {
                var claimed = await db.LabRequestItems
                    .Where(x => x.SampleId != null && x.TestRequestId == unlink.TestRequestId)
                    .Select(x => x.SampleId!.Value)
                    .ToListAsync();
                var orphan = unlink.TestRequest.Samples.FirstOrDefault(s => !claimed.Contains(s.SampleId));
                if (orphan != null)
                    unlink.SampleId = orphan.SampleId;
            }
            if (db.ChangeTracker.HasChanges())
                await db.SaveChangesAsync();

            // Soft-refresh an older placeholder request if it is still sitting at Submitted.
            var existing = await db.LabTestRequests
                .Include(r => r.Samples)
                .Include(r => r.RequestItems)
                .Include(r => r.TimelineEvents)
                .FirstOrDefaultAsync(r => r.RequestNumber.StartsWith("REQ-DEMO")
                    || (r.ClinicalNotes != null && r.ClinicalNotes.Contains("end-to-end")));

            if (existing != null)
            {
                existing.RequestNumber = $"REQ-{existing.RequestDate:yyyyMMdd}-0142";
                existing.ClinicalNotes = "Persistent fatigue and easy bruising for 3 weeks. Please include differential count.";
                foreach (var demoSample in existing.Samples.Where(s => s.Barcode != null && s.Barcode.StartsWith("DEMO")))
                    demoSample.Barcode = $"NMB-{existing.RequestDate:yyMMdd}-0142";
                foreach (var evt in existing.TimelineEvents.Where(e => e.Detail != null && e.Detail.Contains("Seeded")))
                    evt.Detail = "Submitted from clinic";
                foreach (var missingLink in existing.RequestItems.Where(i => i.SampleId == null))
                {
                    var firstSample = existing.Samples.FirstOrDefault();
                    if (firstSample != null) missingLink.SampleId = firstSample.SampleId;
                }
                await db.SaveChangesAsync();
                return;
            }

            // Prefer the canonical demo request number; skip insert if any request already exists
            // except when the DB is empty of workflow demos for this patient+doctor.
            var demoNumber = $"REQ-{DateTime.Today:yyyyMMdd}-0142";
            if (await db.LabTestRequests.AnyAsync(r => r.RequestNumber == demoNumber))
                return;

            if (await db.LabTestRequests.AnyAsync(r =>
                    r.PatientUserId == patient.Id && r.DoctorUserId == doctor.Id))
                return;

            var requestDate = DateTime.Now.AddHours(-2);
            var seedSample = new LabSample
            {
                Barcode = $"NMB-{DateTime.Today:yyMMdd}-0142",
                SampleTypeName = "Whole Blood EDTA",
                TubeColour = "Purple"
            };
            var seedItem = new LabRequestItem
            {
                TestTypeId = fbc.Id,
                ProgressStatusId = StatusMapper.ProgressSubmitted,
                DueDate = requestDate.AddMinutes(fbc.TurnaroundTimeMinutes),
                Sample = seedSample
            };

            var request = new LabTestRequest
            {
                RequestNumber = demoNumber,
                PatientUserId = patient.Id,
                DoctorUserId = doctor.Id,
                RequestDate = requestDate,
                UpdatedAt = requestDate,
                Urgency = "Routine",
                ClinicalNotes = "Persistent fatigue and easy bruising for 3 weeks. Please include differential count.",
                RequestStatusId = StatusMapper.RequestPending
            };
            request.Samples.Add(seedSample);
            request.RequestItems.Add(seedItem);
            request.TimelineEvents.Add(new LabRequestTimelineEvent
            {
                At = request.RequestDate,
                Label = "Request submitted",
                ByName = $"Dr {doctor.Surname}",
                Detail = "Submitted from clinic"
            });

            db.LabTestRequests.Add(request);

            if (!await db.DoctorPatientCares.AnyAsync(c => c.DoctorUserId == doctor.Id && c.PatientUserId == patient.Id))
            {
                db.DoctorPatientCares.Add(new DoctorPatientCare
                {
                    DoctorUserId = doctor.Id,
                    PatientUserId = patient.Id,
                    AssignedAtUtc = DateTime.UtcNow
                });
            }

            var low = await db.Consumables.FirstOrDefaultAsync(c => c.ConsumableName == "Reagent Kit FBC");
            if (low != null && low.QuantityOnHand > low.ReorderLevel)
                low.QuantityOnHand = Math.Max(1, (int)(low.ReorderLevel * 0.9));

            await db.SaveChangesAsync();
            // Ensure FK is persisted even if EF navigation order differed.
            if (seedItem.SampleId == null && seedSample.SampleId > 0)
            {
                seedItem.SampleId = seedSample.SampleId;
                await db.SaveChangesAsync();
            }

            logger.LogInformation("Sample request {RequestNumber} ready for testing.", request.RequestNumber);
        }
    }
}
