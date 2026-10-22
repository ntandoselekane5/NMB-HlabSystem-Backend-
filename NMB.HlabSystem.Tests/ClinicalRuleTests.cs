using NMB_HlabSystem_Backend_.Doctor;
using NMB_HlabSystem_Backend_.Models;

namespace NMB.HlabSystem.Tests;

public class ClinicalRuleTests : IClassFixture<LabTestFixture>
{
    private readonly LabTestFixture _fx;

    public ClinicalRuleTests(LabTestFixture fx) => _fx = fx;

    [Fact]
    public void Storage_zones_follow_the_specimen_rules()
    {
        Assert.Equal(SpecimenStorage.Ambient, SpecimenStorage.ZoneFor("Platelet Count", "Full Blood Count"));
        Assert.Equal(SpecimenStorage.Ambient, SpecimenStorage.ZoneFor("Prothrombin Time", "Coagulation Studies"));
        Assert.Equal(SpecimenStorage.Ambient, SpecimenStorage.ZoneFor("Blast Cells (Film)", "Peripheral Blood Film"));
        Assert.Equal(SpecimenStorage.Ambient, SpecimenStorage.ZoneFor("Haemoglobin", "Full Blood Count"));
        Assert.Equal(SpecimenStorage.Refrigerated, SpecimenStorage.ZoneFor("Delayed CBC", "Full Blood Count"));
        Assert.Equal(SpecimenStorage.Refrigerated, SpecimenStorage.ZoneFor("Sample Retention Archive", "Special Haematology"));
        Assert.Equal(SpecimenStorage.Warm, SpecimenStorage.ZoneFor("Cold Agglutinin", "Special Haematology"));
        Assert.Equal(SpecimenStorage.Warm, SpecimenStorage.ZoneFor("Cryoglobulin", "Special Haematology"));
    }

    [Fact]
    public void Completed_stays_only_until_the_doctor_acts()
    {
        var arrived = new DateTime(2026, 10, 20, 8, 0, 0);
        var released = arrived.AddHours(1);
        var appointment = arrived.AddHours(2);

        Assert.Equal("Completed", RequestStatus.ActionHistory(RequestStatus.Completed, arrived, null, null));
        Assert.Equal("Released", RequestStatus.ActionHistory(RequestStatus.Released, arrived, released, null));
        Assert.Equal("Appointment Requested", RequestStatus.ActionHistory(RequestStatus.Released, arrived, null, appointment));
        Assert.Equal(
            "Released / Appointment Requested",
            RequestStatus.ActionHistory(RequestStatus.Released, arrived, released, appointment));
        Assert.Equal(
            "Appointment Requested / Released",
            RequestStatus.ActionHistory(RequestStatus.Released, arrived, appointment.AddMinutes(30), appointment));
    }

    [Fact]
    public void Each_selected_test_gets_its_own_sample_even_in_the_same_category()
    {
        var category = _fx.Db.TestCategories.Single();
        var sample = _fx.Db.SampleTypes.Single();
        var platelet = new TestType
        {
            TestName = "Platelet Count",
            CategoryId = category.Id,
            SampleTypeId = sample.Id,
            UnitOfMeasurement = "x10^9/L",
            NormalRangeMin = 150,
            NormalRangeMax = 400,
            TurnaroundTimeMinutes = 60,
            IsActive = true
        };
        var delayed = new TestType
        {
            TestName = "Delayed CBC",
            CategoryId = category.Id,
            SampleTypeId = sample.Id,
            UnitOfMeasurement = "x10^9/L",
            NormalRangeMin = 4,
            NormalRangeMax = 11,
            TurnaroundTimeMinutes = 240,
            IsActive = true
        };
        var warm = new TestType
        {
            TestName = "Cold Agglutinin",
            CategoryId = category.Id,
            SampleTypeId = sample.Id,
            UnitOfMeasurement = "titre",
            NormalRangeMin = 0,
            NormalRangeMax = 64,
            TurnaroundTimeMinutes = 180,
            IsActive = true
        };
        _fx.Db.TestTypes.AddRange(platelet, delayed, warm);
        _fx.Db.SaveChanges();

        var lines = _fx.DoctorService().AllocateSpecimens(new[]
        {
            _fx.FullBloodCount.Id, platelet.Id, delayed.Id, warm.Id
        });

        Assert.Equal(4, lines.Count);
        Assert.All(lines, line => Assert.Single(line.TestTypeIds));
        Assert.Equal(2, lines.Count(l => l.StorageZone == SpecimenStorage.Ambient));
        Assert.Contains(lines, l => l.StorageZone == SpecimenStorage.Refrigerated && l.TestNames.Contains("Delayed CBC"));
        Assert.Contains(lines, l => l.StorageZone == SpecimenStorage.Warm && l.TestNames.Contains("Cold Agglutinin"));
    }
}
