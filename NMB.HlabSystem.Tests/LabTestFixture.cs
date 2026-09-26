using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NMB_HlabSystem_Backend_.Data;
using NMB_HlabSystem_Backend_.Models;
using NMB_HlabSystem_Backend_.Models.LabWorkflow;
using NMB_HlabSystem_Backend_.Services;
using System.Security.Claims;

namespace NMB.HlabSystem.Tests;

/// <summary>
/// Builds a tiny in-memory lab database for each test (no SQL Server needed).
/// </summary>
public sealed class LabTestFixture : IAsyncLifetime, IDisposable
{
    public ApplicationDbContext Db { get; private set; } = null!;
    public User Doctor { get; private set; } = null!;
    public User Technician { get; private set; } = null!;
    public TestType FullBloodCount { get; private set; } = null!;
    public FakeEmail Email { get; } = new();

    public async Task InitializeAsync()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase("LabTests_" + Guid.NewGuid().ToString("N"))
            .Options;

        Db = new ApplicationDbContext(options);
        await DbInitializer.SeedLabWorkflowStatusesAsync(Db, null);

        Db.SampleTypes.Add(new SampleType
        {
            Name = "Whole Blood EDTA",
            Description = "EDTA tube",
            TubeColour = "Purple",
            IsActive = true
        });
        await Db.SaveChangesAsync();

        var sample = await Db.SampleTypes.SingleAsync();
        Db.TestCategories.Add(new TestCategory
        {
            CategoryName = "Haematology",
            Description = "Blood counts",
            IsActive = true
        });
        await Db.SaveChangesAsync();

        var category = await Db.TestCategories.SingleAsync();
        FullBloodCount = new TestType
        {
            TestName = "Full Blood Count",
            CategoryId = category.Id,
            SampleTypeId = sample.Id,
            UnitOfMeasurement = "x10^9/L",
            NormalRangeMin = 4,
            NormalRangeMax = 11,
            TurnaroundTimeMinutes = 60,
            IsActive = true
        };
        Db.TestTypes.Add(FullBloodCount);

        var hasher = new PasswordHasher<User>();
        Doctor = new User
        {
            Username = "sipho.mthembu@example.com",
            Email = "sipho.mthembu@example.com",
            FirstName = "Sipho",
            Surname = "Mthembu",
            SAIdNumber = "8001015800088",
            DateOfBirth = new DateTime(1980, 1, 1),
            Phone = "0824419032",
            Address = "Gqeberha",
            Role = UserRole.Doctor,
            IsActive = true,
            DoctorProfile = new DoctorProfile
            {
                HPCSANumber = "MP0621847",
                Specialization = "Haematologist",
                Qualification = "MBChB",
                Department = "Haematology"
            }
        };
        Doctor.PasswordHash = hasher.HashPassword(Doctor, "Password1!");

        Technician = new User
        {
            Username = "lebo.khumalo@example.com",
            Email = "lebo.khumalo@example.com",
            FirstName = "Lebo",
            Surname = "Khumalo",
            SAIdNumber = "8501015800083",
            DateOfBirth = new DateTime(1985, 3, 14),
            Phone = "0738821456",
            Address = "Lab",
            Role = UserRole.LabTechnician,
            IsActive = true,
            LabTechnicianProfile = new LabTechnicianProfile
            {
                EmployeeNumber = "LT-2019-084",
                LabDepartment = "Haematology",
                Shift = Shift.Morning
            }
        };
        Technician.PasswordHash = hasher.HashPassword(Technician, "Password1!");

        Db.Users.AddRange(Doctor, Technician);
        await Db.SaveChangesAsync();

        FullBloodCount = await Db.TestTypes.SingleAsync();
        Db.LabTechnicianTestAssignments.Add(new LabTechnicianTestAssignment
        {
            LabTechnicianUserId = Technician.Id,
            TestTypeId = FullBloodCount.Id
        });
        Technician.LabTechnicianProfile!.TestTypeId = FullBloodCount.Id;
        await Db.SaveChangesAsync();
    }

    public DoctorWorkflowService DoctorService() =>
        new(Db, FakeHttp(Doctor), Email);

    public LabTechnicianWorkflowService LabService() => new(Db);

    public LabManagerDbService ManagerService() => new(Db, Email);

    public User AddPeerTechnician(string email = "aisha.petersen@example.com")
    {
        var hasher = new PasswordHasher<User>();
        var peer = new User
        {
            Username = email,
            Email = email,
            FirstName = "Aisha",
            Surname = "Petersen",
            SAIdNumber = "8808085800081",
            DateOfBirth = new DateTime(1988, 8, 8),
            Phone = "0820000099",
            Address = "Lab",
            Role = UserRole.LabTechnician,
            IsActive = true,
            LabTechnicianProfile = new LabTechnicianProfile
            {
                EmployeeNumber = "LT-2021-033",
                LabDepartment = "Haematology",
                Shift = Shift.Afternoon,
                TestTypeId = FullBloodCount.Id
            }
        };
        peer.PasswordHash = hasher.HashPassword(peer, "Password1!");
        Db.Users.Add(peer);
        Db.SaveChanges();
        Db.LabTechnicianTestAssignments.Add(new LabTechnicianTestAssignment
        {
            LabTechnicianUserId = peer.Id,
            TestTypeId = FullBloodCount.Id
        });
        Db.SaveChanges();
        return peer;
    }

    public Task DisposeAsync()
    {
        Dispose();
        return Task.CompletedTask;
    }

    public void Dispose() => Db.Dispose();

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
                User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Test"))
            }
        };
    }
}

/// <summary>Records emails instead of sending them (so tests do not need SMTP).</summary>
public sealed class FakeEmail : IEmailService
{
    public int SentCount { get; private set; }

    public Task SendAsync(string toEmail, string subject, string htmlBody)
    {
        SentCount++;
        return Task.CompletedTask;
    }

    public Task SendAsync(string toEmail, string subject, string htmlBody, string? attachmentName, byte[]? attachmentBytes)
    {
        SentCount++;
        return Task.CompletedTask;
    }
}
