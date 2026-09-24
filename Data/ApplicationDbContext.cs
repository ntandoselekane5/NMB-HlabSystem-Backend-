using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Http;
using NMB_HlabSystem_Backend_.Models;
using System.Security.Claims;

namespace NMB_HlabSystem_Backend_.Data
{
    public class ApplicationDbContext : DbContext
    {
        private readonly IHttpContextAccessor? _httpContextAccessor;
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options,
            IHttpContextAccessor? httpContextAccessor = null) : base(options)
        {
            _httpContextAccessor = httpContextAccessor;
        }

        public DbSet<User> Users => Set<User>();
        public DbSet<AdminProfile> AdminProfiles => Set<AdminProfile>();
        public DbSet<DoctorProfile> DoctorProfiles => Set<DoctorProfile>();
        public DbSet<PatientProfile> PatientProfiles => Set<PatientProfile>();
        public DbSet<LabTechnicianProfile> LabTechnicianProfiles => Set<LabTechnicianProfile>();
        public DbSet<LabManagerProfile> LabManagerProfiles => Set<LabManagerProfile>();
        public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();
        public DbSet<ConditionCategory> ConditionCategories => Set<ConditionCategory>();
        public DbSet<AllergyCategory> AllergyCategories => Set<AllergyCategory>();
        public DbSet<MedicationCategory> MedicationCategories => Set<MedicationCategory>();
        public DbSet<Medication> Medications => Set<Medication>();
        public DbSet<MedicalCondition> MedicalConditions => Set<MedicalCondition>();
        public DbSet<Allergy> Allergies => Set<Allergy>();
        public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();
        public DbSet<PatientCondition> PatientConditions => Set<PatientCondition>();
        public DbSet<PatientAllergy> PatientAllergies => Set<PatientAllergy>();
        public DbSet<PatientMedication> PatientMedications => Set<PatientMedication>();
        public DbSet<TestCategory> TestCategories => Set<TestCategory>();
        public DbSet<TestType> TestTypes => Set<TestType>();
        public DbSet<SampleType> SampleTypes => Set<SampleType>();
        public DbSet<Consumable> Consumables => Set<Consumable>();
        public DbSet<Supplier> Suppliers => Set<Supplier>();
        public DbSet<Order> Orders => Set<Order>();
        public DbSet<OrderItem> OrderItems => Set<OrderItem>();
        public DbSet<PatientTestResult> PatientTestResults => Set<PatientTestResult>();
        public DbSet<ResultConsent> ResultConsents => Set<ResultConsent>();

        public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
            => SaveChangesAsync(true, cancellationToken);

        public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess,
            CancellationToken cancellationToken = default)
        {
            AddAuditEntries();
            return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }

        public override int SaveChanges() => SaveChanges(true);

        public override int SaveChanges(bool acceptAllChangesOnSuccess)
        {
            AddAuditEntries();
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }

        private void AddAuditEntries()
        {
            ChangeTracker.DetectChanges();
            var http = _httpContextAccessor?.HttpContext;
            var actor = http?.User;
            var actorId = int.TryParse(actor?.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
                ? id : (int?)null;
            var email = actor?.FindFirstValue(ClaimTypes.Email);
            var role = actor?.FindFirstValue(ClaimTypes.Role) ?? "System";
            var ip = http?.Connection.RemoteIpAddress?.ToString();

            foreach (var entry in ChangeTracker.Entries().ToList())
            {
                if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
                    continue;

                var entity = entry.Entity;
                if (entity is not (User or AdminProfile or DoctorProfile or PatientProfile
                    or LabTechnicianProfile or LabManagerProfile or ConditionCategory
                    or AllergyCategory or MedicationCategory or Medication or MedicalCondition or Allergy))
                    continue;

                var type = entity switch
                {
                    User => "User",
                    AdminProfile => "Admin profile",
                    DoctorProfile => "Doctor profile",
                    PatientProfile => "Patient profile",
                    LabTechnicianProfile => "Lab technician profile",
                    LabManagerProfile => "Lab manager profile",
                    ConditionCategory => "Condition category",
                    AllergyCategory => "Allergy category",
                    MedicationCategory => "Medication category",
                    Medication => "Medication",
                    MedicalCondition => "Condition",
                    Allergy => "Allergy",
                    _ => "Record"
                };
                var action = entry.State switch
                {
                    EntityState.Added => "Create",
                    EntityState.Deleted => "Delete",
                    _ => "Update"
                };
                if (entry.State == EntityState.Modified && entry.Properties.Any(p => p.IsModified))
                {
                    var archived = entry.Properties.FirstOrDefault(p => p.Metadata.Name == "IsArchived" && p.IsModified);
                    if (archived != null) action = (bool)archived.CurrentValue! ? "Archive" : "Restore";
                    var active = entry.Properties.FirstOrDefault(p => p.Metadata.Name == "IsActive" && p.IsModified);
                    if (active != null) action = (bool)active.CurrentValue! ? "Activate" : "Deactivate";
                }
                AuditEntries.Add(new AuditEntry
                {
                    OccurredAtUtc = DateTime.UtcNow,
                    UserId = actorId,
                    Actor = email ?? (entity is User createdUser && entry.State == EntityState.Added
                        ? createdUser.Email : "System"),
                    Role = email == null && entity is User registeredUser && entry.State == EntityState.Added
                        ? registeredUser.Role.ToString() : role,
                    Action = action,
                    Description = action + " " + type,
                    IpAddress = ip
                });
            }
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<User>().HasIndex(u => u.Username).IsUnique();
            modelBuilder.Entity<User>().HasIndex(u => u.Email).IsUnique();
            modelBuilder.Entity<User>().HasIndex(u => u.SAIdNumber).IsUnique();
            modelBuilder.Entity<User>().Property(u => u.Role).HasConversion<string>();

            modelBuilder.Entity<AdminProfile>().HasOne(p => p.User).WithOne(u => u.AdminProfile)
                .HasForeignKey<AdminProfile>(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<AdminProfile>().HasIndex(p => p.EmployeeNumber).IsUnique();
            modelBuilder.Entity<AdminProfile>().Property(p => p.AccessLevel).HasConversion<string>();

            modelBuilder.Entity<DoctorProfile>().HasOne(p => p.User).WithOne(u => u.DoctorProfile)
                .HasForeignKey<DoctorProfile>(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<DoctorProfile>().HasIndex(p => p.HPCSANumber).IsUnique();

            modelBuilder.Entity<PatientProfile>().HasOne(p => p.User).WithOne(u => u.PatientProfile)
                .HasForeignKey<PatientProfile>(p => p.UserId).OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<LabTechnicianProfile>().HasOne(p => p.User).WithOne(u => u.LabTechnicianProfile)
                .HasForeignKey<LabTechnicianProfile>(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<LabTechnicianProfile>().HasIndex(p => p.EmployeeNumber).IsUnique();
            modelBuilder.Entity<LabTechnicianProfile>().Property(p => p.Shift).HasConversion<string>();

            modelBuilder.Entity<LabManagerProfile>().HasOne(p => p.User).WithOne(u => u.LabManagerProfile)
                .HasForeignKey<LabManagerProfile>(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<LabManagerProfile>().HasIndex(p => p.EmployeeNumber).IsUnique();

            modelBuilder.Entity<PasswordResetToken>().HasOne(t => t.User).WithMany()
                .HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<ConditionCategory>().HasIndex(c => c.Code).IsUnique();
            modelBuilder.Entity<AllergyCategory>().HasIndex(c => c.Code).IsUnique();
            modelBuilder.Entity<MedicationCategory>().HasIndex(c => c.Code).IsUnique();
            modelBuilder.Entity<Medication>().HasOne(m => m.Category).WithMany()
                .HasForeignKey(m => m.CategoryId).OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<MedicalCondition>().HasOne(c => c.Category).WithMany()
                .HasForeignKey(c => c.CategoryId).OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<Allergy>().HasOne(a => a.Category).WithMany()
                .HasForeignKey(a => a.CategoryId).OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<AuditEntry>().HasIndex(a => a.OccurredAtUtc);
            modelBuilder.Entity<PatientCondition>().HasKey(x => new { x.UserId, x.ConditionId });
            modelBuilder.Entity<PatientCondition>().HasOne(x => x.PatientProfile).WithMany()
                .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<PatientCondition>().HasOne(x => x.Condition).WithMany()
                .HasForeignKey(x => x.ConditionId).OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<PatientAllergy>().HasKey(x => new { x.UserId, x.AllergyId });
            modelBuilder.Entity<PatientAllergy>().HasOne(x => x.PatientProfile).WithMany()
                .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<PatientAllergy>().HasOne(x => x.Allergy).WithMany()
                .HasForeignKey(x => x.AllergyId).OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<PatientMedication>().HasKey(x => new { x.UserId, x.MedicationId });
            modelBuilder.Entity<PatientMedication>().HasOne(x => x.PatientProfile).WithMany()
                .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<PatientMedication>().HasOne(x => x.Medication).WithMany()
                .HasForeignKey(x => x.MedicationId).OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<OrderItem>()
        .HasOne(oi => oi.Consumable)
        .WithMany()
        .HasForeignKey(oi => oi.ConsumableId)
        .OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<ResultConsent>()
        .HasKey(rc => new { rc.PatientUserId, rc.DoctorUserId, rc.ResultId });

            // Prevent cascade delete cycles from the Doctor side
            modelBuilder.Entity<ResultConsent>()
                .HasOne(rc => rc.DoctorProfile)
                .WithMany()
                .HasForeignKey(rc => rc.DoctorUserId)
                .OnDelete(DeleteBehavior.Restrict);

            // 2. Fix the Decimal Precision Warnings for TestType
            modelBuilder.Entity<TestType>()
                .Property(t => t.NormalRangeMin)
                .HasPrecision(18, 2);

            modelBuilder.Entity<TestType>()
                .Property(t => t.NormalRangeMax)
                .HasPrecision(18, 2);
        }
    }
}
