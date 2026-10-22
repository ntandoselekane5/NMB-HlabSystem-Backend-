using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Http;
using NMB_HlabSystem_Backend_.Models;
using NMB_HlabSystem_Backend_.Models.LabWorkflow;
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
        public DbSet<TestTypeConsumable> TestTypeConsumables => Set<TestTypeConsumable>();
        public DbSet<BenchEquipment> BenchEquipments => Set<BenchEquipment>();
        public DbSet<TestTypeEquipment> TestTypeEquipments => Set<TestTypeEquipment>();
        public DbSet<SampleType> SampleTypes => Set<SampleType>();
        public DbSet<Consumable> Consumables => Set<Consumable>();
        public DbSet<Supplier> Suppliers => Set<Supplier>();
        public DbSet<Order> Orders => Set<Order>();
        public DbSet<OrderItem> OrderItems => Set<OrderItem>();
        public DbSet<PatientTestResult> PatientTestResults => Set<PatientTestResult>();
        public DbSet<ResultConsent> ResultConsents => Set<ResultConsent>();
        public DbSet<DoctorPatientCare> DoctorPatientCares => Set<DoctorPatientCare>();
        public DbSet<ConsentAccessRequest> ConsentAccessRequests => Set<ConsentAccessRequest>();
        public DbSet<UserNotice> UserNotices => Set<UserNotice>();

        // Lab technician workflow
        public DbSet<RequestStatus> RequestStatuses => Set<RequestStatus>();
        public DbSet<ProgressStatus> ProgressStatuses => Set<ProgressStatus>();
        public DbSet<ResultStatus> ResultStatuses => Set<ResultStatus>();
        public DbSet<LabTestRequest> LabTestRequests => Set<LabTestRequest>();
        public DbSet<LabSample> LabSamples => Set<LabSample>();
        public DbSet<LabRequestItem> LabRequestItems => Set<LabRequestItem>();
        public DbSet<LabTestResult> LabTestResults => Set<LabTestResult>();
        public DbSet<LabRejectionLog> LabRejectionLogs => Set<LabRejectionLog>();
        public DbSet<LabRequestTimelineEvent> LabRequestTimelineEvents => Set<LabRequestTimelineEvent>();
        public DbSet<LabTechnicianNotification> LabTechnicianNotifications => Set<LabTechnicianNotification>();
        public DbSet<DoctorAlertRead> DoctorAlertReads => Set<DoctorAlertRead>();
        public DbSet<LabResultDelivery> LabResultDeliveries => Set<LabResultDelivery>();
        public DbSet<LabTechnicianTestAssignment> LabTechnicianTestAssignments => Set<LabTechnicianTestAssignment>();

        public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
            => SaveChangesAsync(true, cancellationToken);

        public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess,
            CancellationToken cancellationToken = default)
        {
            EnforceInactiveRequestsReadOnly();
            AddAuditEntries();
            return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }

        public override int SaveChanges() => SaveChanges(true);

        public override int SaveChanges(bool acceptAllChangesOnSuccess)
        {
            EnforceInactiveRequestsReadOnly();
            AddAuditEntries();
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }

        /// <summary>Only the demo seeder may re-time requests that are already cancelled.</summary>
        public bool AllowInactiveRequestChanges { get; set; }

        /// <summary>
        /// A cancelled request, and every sample, test line, result and history entry under it,
        /// is read-only. The save that performs the cancellation passes because the stored row
        /// is still active at that point.
        /// </summary>
        private void EnforceInactiveRequestsReadOnly()
        {
            if (AllowInactiveRequestChanges) return;

            ChangeTracker.DetectChanges();
            var requestIds = new HashSet<int>();
            var itemIds = new HashSet<int>();
            var resultIds = new HashSet<int>();

            foreach (var entry in ChangeTracker.Entries())
            {
                if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
                    continue;

                switch (entry.Entity)
                {
                    case LabTestRequest r when entry.State != EntityState.Added: requestIds.Add(r.TestRequestId); break;
                    case LabSample s: requestIds.Add(s.TestRequestId); break;
                    case LabRequestItem i: requestIds.Add(i.TestRequestId); break;
                    case LabRequestTimelineEvent t: requestIds.Add(t.TestRequestId); break;
                    case LabResultDelivery d: requestIds.Add(d.TestRequestId); break;
                    case LabTestResult tr: itemIds.Add(tr.RequestItemId); break;
                    case LabRejectionLog l: resultIds.Add(l.TestResultId); break;
                }
            }

            if (resultIds.Count > 0)
                itemIds.UnionWith(LabTestResults.AsNoTracking()
                    .Where(x => resultIds.Contains(x.TestResultId)).Select(x => x.RequestItemId).ToList());
            if (itemIds.Count > 0)
                requestIds.UnionWith(LabRequestItems.AsNoTracking()
                    .Where(x => itemIds.Contains(x.RequestItemId)).Select(x => x.TestRequestId).ToList());
            requestIds.RemoveWhere(id => id <= 0);
            if (requestIds.Count == 0) return;

            var locked = LabTestRequests.AsNoTracking()
                .Where(r => requestIds.Contains(r.TestRequestId)
                    && (!r.IsActive || r.RequestStatusId == Services.StatusMapper.RequestCancelled))
                .Select(r => r.RequestNumber)
                .FirstOrDefault();
            if (locked != null)
                throw new InactiveRequestException(locked);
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
                var signedIn = actor?.Identity?.IsAuthenticated == true;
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
                    LabTestRequest when signedIn => "Test request",
                    LabRequestItem when signedIn => "Laboratory test",
                    TestCategory when signedIn => "Test category",
                    TestType when signedIn => "Test type",
                    _ => null
                };
                if (type == null) continue;
                if (entity is LabRequestItem && entry.State == EntityState.Modified &&
                    !entry.Property(nameof(LabRequestItem.ProgressStatusId)).IsModified &&
                    !entry.Property(nameof(LabRequestItem.AssignedLabTechnicianUserId)).IsModified)
                    continue;
                if (entity is LabTestRequest && entry.State == EntityState.Modified &&
                    !entry.Property(nameof(LabTestRequest.RequestStatusId)).IsModified &&
                    !entry.Property(nameof(LabTestRequest.IsActive)).IsModified &&
                    !entry.Property(nameof(LabTestRequest.ReleasedAt)).IsModified &&
                    !entry.Property(nameof(LabTestRequest.ResultsReleasedAt)).IsModified &&
                    !entry.Property(nameof(LabTestRequest.CancelledAt)).IsModified)
                    continue;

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
                var description = entity switch
                {
                    LabTestRequest request when request.RequestNumber.Length > 0 => action + " test request " + request.RequestNumber,
                    TestCategory category when category.CategoryName.Length > 0 => action + " test category " + category.CategoryName,
                    TestType test when test.TestName.Length > 0 => action + " test type " + test.TestName,
                    _ => action + " " + type
                };
                if (description.Length > 300) description = description[..300];
                AuditEntries.Add(new AuditEntry
                {
                    OccurredAtUtc = DateTime.UtcNow,
                    UserId = actorId,
                    Actor = email ?? (entity is User createdUser && entry.State == EntityState.Added
                        ? createdUser.Email : "System"),
                    Role = email == null && entity is User registeredUser && entry.State == EntityState.Added
                        ? registeredUser.Role.ToString() : role,
                    Action = action,
                    Description = description,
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

            // Use PatientUserId as the FK (not a shadow PatientProfileUserId column).
            modelBuilder.Entity<ResultConsent>()
                .HasOne(rc => rc.PatientProfile)
                .WithMany()
                .HasForeignKey(rc => rc.PatientUserId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<PatientTestResult>()
                .HasOne(r => r.PatientProfile)
                .WithMany()
                .HasForeignKey(r => r.PatientUserId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<DoctorPatientCare>(e =>
            {
                e.HasKey(x => new { x.DoctorUserId, x.PatientUserId });
                e.HasOne(x => x.DoctorProfile).WithMany()
                    .HasForeignKey(x => x.DoctorUserId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(x => x.PatientProfile).WithMany()
                    .HasForeignKey(x => x.PatientUserId).OnDelete(DeleteBehavior.Cascade);
                e.HasIndex(x => x.PatientUserId);
            });

            modelBuilder.Entity<ConsentAccessRequest>(e =>
            {
                e.HasIndex(x => new { x.DoctorUserId, x.PatientUserId, x.Status });
                e.HasOne(x => x.DoctorProfile).WithMany()
                    .HasForeignKey(x => x.DoctorUserId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(x => x.PatientProfile).WithMany()
                    .HasForeignKey(x => x.PatientUserId).OnDelete(DeleteBehavior.Cascade);
                e.Property(x => x.Status).HasMaxLength(20).IsRequired();
            });

            modelBuilder.Entity<SampleType>()
                .Property(s => s.TubeColour).HasMaxLength(40);

            // Master data is retired (IsActive = false) rather than deleted once it is in use,
            // so deleting a parent must never silently cascade into catalogue or stock rows.
            modelBuilder.Entity<TestType>()
                .HasOne(t => t.Category).WithMany(c => c.TestTypes)
                .HasForeignKey(t => t.CategoryId).OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<TestType>()
                .HasOne(t => t.SampleType).WithMany(s => s.TestTypes)
                .HasForeignKey(t => t.SampleTypeId).OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<TestType>()
                .HasMany(t => t.Consumables)
                .WithMany(c => c.TestTypes)
                .UsingEntity<TestTypeConsumable>(
                    j => j.HasOne(x => x.Consumable).WithMany().HasForeignKey(x => x.ConsumablesId),
                    j => j.HasOne(x => x.TestType).WithMany().HasForeignKey(x => x.TestTypesId),
                    j =>
                    {
                        j.ToTable("ConsumableTestType");
                        j.HasKey(x => new { x.ConsumablesId, x.TestTypesId });
                        j.Property(x => x.Quantity).HasDefaultValue(1);
                    });
            modelBuilder.Entity<TestType>()
                .HasMany(t => t.BenchEquipment)
                .WithMany(e => e.TestTypes)
                .UsingEntity<TestTypeEquipment>(
                    j => j.HasOne(x => x.BenchEquipment).WithMany().HasForeignKey(x => x.BenchEquipmentsId),
                    j => j.HasOne(x => x.TestType).WithMany().HasForeignKey(x => x.TestTypesId),
                    j =>
                    {
                        j.ToTable("TestTypeBenchEquipment");
                        j.HasKey(x => new { x.BenchEquipmentsId, x.TestTypesId });
                    });
            modelBuilder.Entity<Consumable>()
                .HasOne(c => c.Supplier).WithMany(s => s.Consumables)
                .HasForeignKey(c => c.SupplierId).OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<Order>()
                .HasOne(o => o.Supplier).WithMany()
                .HasForeignKey(o => o.SupplierId).OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<OrderItem>()
                .HasOne(oi => oi.Order).WithMany(o => o.Items)
                .HasForeignKey(oi => oi.OrderId).OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<ResultConsent>()
                .HasOne(rc => rc.Result).WithMany()
                .HasForeignKey(rc => rc.ResultId).OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<UserNotice>(notice =>
            {
                notice.Property(n => n.SourceKey).HasMaxLength(80).IsRequired();
                notice.HasIndex(n => new { n.UserId, n.SourceKey }).IsUnique();
                notice.HasOne(n => n.User).WithMany()
                    .HasForeignKey(n => n.UserId).OnDelete(DeleteBehavior.Cascade);
            });

            // Names are unique among live rows only: a retired row may be recreated under the same name.
            modelBuilder.Entity<TestCategory>().HasIndex(c => c.CategoryName).IsUnique().HasFilter("[IsActive] = 1");
            modelBuilder.Entity<SampleType>().HasIndex(s => s.Name).IsUnique().HasFilter("[IsActive] = 1");
            modelBuilder.Entity<Supplier>().HasIndex(s => s.SupplierName).IsUnique().HasFilter("[IsActive] = 1");
            modelBuilder.Entity<Consumable>().HasIndex(c => c.ConsumableName).IsUnique().HasFilter("[IsActive] = 1");
            modelBuilder.Entity<TestType>().HasIndex(t => t.TestName).IsUnique().HasFilter("[IsActive] = 1");
            modelBuilder.Entity<Order>().HasIndex(o => o.OrderNumber).IsUnique();

            modelBuilder.Entity<DoctorProfile>()
                .Property(d => d.City).HasMaxLength(80);
            modelBuilder.Entity<DoctorProfile>()
                .Property(d => d.PostalCode).HasMaxLength(20);

            modelBuilder.Entity<TestType>()
                .Property(t => t.NormalRangeMin)
                .HasPrecision(18, 2);

            modelBuilder.Entity<TestType>()
                .Property(t => t.NormalRangeMax)
                .HasPrecision(18, 2);

            modelBuilder.Entity<RequestStatus>(e =>
            {
                e.HasIndex(x => x.StatusName).IsUnique();
                e.Property(x => x.Id).ValueGeneratedNever();
            });
            modelBuilder.Entity<ProgressStatus>(e =>
            {
                e.HasIndex(x => x.StatusName).IsUnique();
                e.Property(x => x.Id).ValueGeneratedNever();
            });
            modelBuilder.Entity<ResultStatus>(e =>
            {
                e.HasIndex(x => x.StatusName).IsUnique();
                e.Property(x => x.Id).ValueGeneratedNever();
            });

            modelBuilder.Entity<LabTestRequest>(e =>
            {
                e.HasIndex(x => x.RequestNumber).IsUnique();
                e.HasIndex(x => new { x.DoctorUserId, x.RequestDate });
                e.HasIndex(x => x.PatientUserId);
                e.HasIndex(x => x.RequestStatusId);

                e.HasOne(x => x.PatientUser)
                    .WithMany()
                    .HasForeignKey(x => x.PatientUserId)
                    .OnDelete(DeleteBehavior.Restrict);

                e.HasOne(x => x.DoctorUser)
                    .WithMany()
                    .HasForeignKey(x => x.DoctorUserId)
                    .OnDelete(DeleteBehavior.Restrict);

                e.HasOne(x => x.RequestStatus)
                    .WithMany()
                    .HasForeignKey(x => x.RequestStatusId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<LabSample>(e =>
            {
                e.HasIndex(x => x.Barcode)
                    .IsUnique()
                    .HasFilter("[Barcode] IS NOT NULL AND [Barcode] <> N''");

                e.HasOne(x => x.TestRequest)
                    .WithMany(r => r.Samples)
                    .HasForeignKey(x => x.TestRequestId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<LabRequestItem>(e =>
            {
                e.HasIndex(x => x.ProgressStatusId);
                e.HasIndex(x => x.AssignedLabTechnicianUserId);

                e.HasOne(x => x.TestRequest)
                    .WithMany(r => r.RequestItems)
                    .HasForeignKey(x => x.TestRequestId)
                    .OnDelete(DeleteBehavior.Cascade);

                e.HasOne(x => x.TestType)
                    .WithMany()
                    .HasForeignKey(x => x.TestTypeId)
                    .OnDelete(DeleteBehavior.Restrict);

                e.HasOne(x => x.Sample)
                    .WithMany(s => s.RequestItems)
                    .HasForeignKey(x => x.SampleId)
                    .OnDelete(DeleteBehavior.Restrict);

                e.HasOne(x => x.ProgressStatus)
                    .WithMany()
                    .HasForeignKey(x => x.ProgressStatusId)
                    .OnDelete(DeleteBehavior.Restrict);

                e.HasOne(x => x.AssignedLabTechnician)
                    .WithMany()
                    .HasForeignKey(x => x.AssignedLabTechnicianUserId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<LabTestResult>(e =>
            {
                e.HasIndex(x => x.RequestItemId);

                e.HasOne(x => x.RequestItem)
                    .WithMany(i => i.TestResults)
                    .HasForeignKey(x => x.RequestItemId)
                    .OnDelete(DeleteBehavior.Cascade);

                e.HasOne(x => x.ResultStatus)
                    .WithMany()
                    .HasForeignKey(x => x.ResultStatusId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<LabRejectionLog>(e =>
            {
                e.HasOne(x => x.TestResult)
                    .WithMany(r => r.RejectionLogs)
                    .HasForeignKey(x => x.TestResultId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<LabRequestTimelineEvent>(e =>
            {
                e.HasOne(x => x.TestRequest)
                    .WithMany(r => r.TimelineEvents)
                    .HasForeignKey(x => x.TestRequestId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<LabTechnicianNotification>(e =>
            {
                e.HasOne(x => x.LabTechnician)
                    .WithMany()
                    .HasForeignKey(x => x.LabTechnicianUserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<DoctorAlertRead>(e =>
            {
                e.HasIndex(x => new { x.DoctorUserId, x.AlertKey }).IsUnique();
            });

            modelBuilder.Entity<LabResultDelivery>(e =>
            {
                e.HasOne(x => x.TestRequest)
                    .WithMany(r => r.ResultDeliveries)
                    .HasForeignKey(x => x.TestRequestId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<LabTechnicianProfile>()
                .HasOne(p => p.TestType)
                .WithMany(t => t.Technicians)
                .HasForeignKey(p => p.TestTypeId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<LabTechnicianTestAssignment>(e =>
            {
                e.HasKey(x => new { x.LabTechnicianUserId, x.TestTypeId });
                e.HasOne(x => x.Technician)
                    .WithMany(p => p.Assignments)
                    .HasForeignKey(x => x.LabTechnicianUserId)
                    .OnDelete(DeleteBehavior.Cascade);
                e.HasOne(x => x.TestType)
                    .WithMany()
                    .HasForeignKey(x => x.TestTypeId)
                    .OnDelete(DeleteBehavior.Cascade);
            });
        }
    }

    public class InactiveRequestException : InvalidOperationException
    {
        public InactiveRequestException(string requestNumber)
            : base($"{requestNumber} was cancelled and is read-only. No further changes can be made to it.")
            => RequestNumber = requestNumber;

        public string RequestNumber { get; }
    }
}
