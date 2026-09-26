using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using NMB_HlabSystem_Backend_.Data;
using NMB_HlabSystem_Backend_.Doctor;
using NMB_HlabSystem_Backend_.DTOs;
using NMB_HlabSystem_Backend_.Models;
using NMB_HlabSystem_Backend_.Services;
using System.Security.Claims;

namespace NMB_HlabSystem_Backend_.Smoke;

/// <summary>
/// In-process smoke of Doctor → LabTech shared LabTestRequest + consent.
/// Run: dotnet run -- --smoke-doctor-lab
/// </summary>
public static class DoctorLabFlowSmoke
{
    public static async Task<int> RunAsync()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase("DoctorLabSmoke_" + Guid.NewGuid().ToString("N"))
            .Options;

        await using var db = new ApplicationDbContext(options);
        await SeedAsync(db);

        var doctorUser = await db.Users.SingleAsync(u => u.Role == UserRole.Doctor);
        var techUser = await db.Users.SingleAsync(u => u.Role == UserRole.LabTechnician);

        var doctorHttp = FakeHttp(doctorUser);
        var doctorSvc = new DoctorWorkflowService(db, doctorHttp);

        // 1) Create patient via doctor → must appear in My Patients immediately
        var created = doctorSvc.SavePatient(new DocPatient
        {
            PatientId = 0,
            Name = "Thandi",
            Surname = "Ndlovu",
            SaIdNumber = "9001015800085",
            DateOfBirth = new DateTime(1990, 1, 1),
            Cellphone = "0821234567",
            Email = "thandi@example.com",
            Conditions = new List<string>(),
            Allergies = new List<string>(),
            Medications = new List<string>(),
            TempPassword = "Tmp-smoke01"
        });

        var assigned = doctorSvc.AssignedPatients().ToList();
        if (assigned.All(p => p.PatientId != created.PatientId))
            throw new Exception("FAIL: newly created patient missing from My Patients.");

        // 2) City/postal on DoctorProfile
        doctorSvc.UpdateProfile(null, null, null, null, "Durban", "4001");
        await db.Entry(doctorUser).Reference(u => u.DoctorProfile).LoadAsync();
        if (doctorUser.DoctorProfile!.City != "Durban" || doctorUser.DoctorProfile.PostalCode != "4001")
            throw new Exception("FAIL: DoctorProfile city/postal not persisted.");

        // 3) Tube colour from SampleType
        var tt = doctorSvc.TestTypes.First();
        if (string.IsNullOrWhiteSpace(tt.TubeColour))
            throw new Exception("FAIL: TubeColour empty on DocTestType.");

        // 4) Doctor creates request on shared tables
        var request = doctorSvc.RegisterRequest(new SubmitRequestDto
        {
            PatientId = created.PatientId,
            Urgency = Urgency.Routine,
            Notes = "Smoke test",
            TestTypeIds = new List<int> { tt.TestTypeId },
            SampleBarcodes = new List<string> { "BC-SMOKE-1" }
        });

        if (request == null || request.RequestId <= 0)
            throw new Exception("FAIL: RegisterRequest did not persist.");

        if (await db.LabTestRequests.CountAsync(r => r.TestRequestId == request.RequestId) != 1)
            throw new Exception("FAIL: LabTestRequest not in shared table.");

        // 5) Consent request → grant → ResultConsent
        var msg = doctorSvc.RequestConsent(created.PatientId);
        if (string.IsNullOrWhiteSpace(msg) || !msg.Contains("Consent request", StringComparison.OrdinalIgnoreCase))
            throw new Exception("FAIL: RequestConsent message unexpected: " + msg);

        var pending = await db.ConsentAccessRequests.SingleAsync(r =>
            r.PatientUserId == created.PatientId && r.DoctorUserId == doctorUser.Id && r.Status == "Pending");

        var published = new PatientTestResult
        {
            PatientUserId = created.PatientId,
            Name = tt.TestName,
            Category = "Haematology",
            ResultDateUtc = DateTime.UtcNow,
            IsPublished = true
        };
        db.PatientTestResults.Add(published);
        await db.SaveChangesAsync();

        db.ResultConsents.Add(new ResultConsent
        {
            PatientUserId = created.PatientId,
            DoctorUserId = doctorUser.Id,
            ResultId = published.Id,
            GrantedAtUtc = DateTime.UtcNow
        });
        pending.Status = "Granted";
        await db.SaveChangesAsync();

        var visible = ResultAccessService.VisibleToDoctor(db, doctorUser.Id).Count();
        if (visible < 1) throw new Exception("FAIL: VisibleToDoctor empty after consent.");

        // 6) Lab tech can see the same request
        var techProfile = await db.LabTechnicianProfiles.SingleAsync(p => p.UserId == techUser.Id);
        techProfile.TestTypeId = tt.TestTypeId;
        await db.SaveChangesAsync();

        var lab = new LabTechnicianWorkflowService(db);
        var lines = lab.AllRequests();
        if (lines.All(l => l.RequestNumber != request.RequestNumber))
            throw new Exception("FAIL: Lab tech cannot see doctor's request.");

        Console.WriteLine("SMOKE OK: assignment, city/postal, tube colour, shared LabTestRequest, consent, lab visibility.");
        Console.WriteLine($"  patient={created.PatientId} request={request.RequestNumber} tube={tt.TubeColour} visibleResults={visible}");
        return 0;
    }

    private static IHttpContextAccessor FakeHttp(User user)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, $"{user.FirstName} {user.Surname}"),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role.ToString())
        };
        return new HttpContextAccessor
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Smoke"))
            }
        };
    }

    private static async Task SeedAsync(ApplicationDbContext db)
    {
        await DbInitializer.SeedLabWorkflowStatusesAsync(db, null);

        db.SampleTypes.Add(new SampleType
        {
            Name = "Whole Blood EDTA",
            Description = "EDTA",
            TubeColour = "Purple"
        });
        await db.SaveChangesAsync();

        var sample = await db.SampleTypes.SingleAsync();
        db.TestCategories.Add(new TestCategory { CategoryName = "Haematology", Description = "Blood" });
        await db.SaveChangesAsync();
        var cat = await db.TestCategories.SingleAsync();

        db.TestTypes.Add(new TestType
        {
            TestName = "Full Blood Count",
            CategoryId = cat.Id,
            SampleTypeId = sample.Id,
            UnitOfMeasurement = "x10^9/L",
            NormalRangeMin = 4,
            NormalRangeMax = 11,
            TurnaroundTimeMinutes = 60
        });

        var hasher = new Microsoft.AspNetCore.Identity.PasswordHasher<User>();

        var doctor = new User
        {
            Username = "doc.smoke",
            FirstName = "Sipho",
            Surname = "Mthembu",
            SAIdNumber = "8001015800088",
            DateOfBirth = new DateTime(1980, 1, 1),
            Phone = "0820000001",
            Address = "Lab",
            Email = "doc.smoke@example.com",
            Role = UserRole.Doctor,
            IsActive = true,
            DoctorProfile = new DoctorProfile
            {
                HPCSANumber = "MP0001",
                Specialization = "Haematologist",
                Qualification = "MBChB",
                Department = "NMB Clinic"
            }
        };
        doctor.PasswordHash = hasher.HashPassword(doctor, "Password1!");

        var tech = new User
        {
            Username = "tech.smoke",
            FirstName = "Lebo",
            Surname = "Khumalo",
            SAIdNumber = "8501015800083",
            DateOfBirth = new DateTime(1985, 1, 1),
            Phone = "0820000002",
            Address = "Lab",
            Email = "tech.smoke@example.com",
            Role = UserRole.LabTechnician,
            IsActive = true,
            LabTechnicianProfile = new LabTechnicianProfile
            {
                EmployeeNumber = "LT001",
                LabDepartment = "Haematology",
                Shift = Shift.Morning
            }
        };
        tech.PasswordHash = hasher.HashPassword(tech, "Password1!");

        var patient = new User
        {
            Username = "pat.smoke",
            FirstName = "Existing",
            Surname = "Patient",
            SAIdNumber = "9202025800080",
            DateOfBirth = new DateTime(1992, 2, 2),
            Phone = "0820000003",
            Address = "Home",
            Email = "pat.smoke@example.com",
            Role = UserRole.Patient,
            IsActive = true,
            PatientProfile = new PatientProfile
            {
                EmergencyContactName = "Kin",
                EmergencyContactPhone = "0820000004"
            }
        };
        patient.PasswordHash = hasher.HashPassword(patient, "Password1!");

        db.Users.AddRange(doctor, tech, patient);
        await db.SaveChangesAsync();
    }
}
