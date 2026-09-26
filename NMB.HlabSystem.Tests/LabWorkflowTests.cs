using Microsoft.EntityFrameworkCore;
using NMB_HlabSystem_Backend_.Doctor;
using NMB_HlabSystem_Backend_.DTOs;
using NMB_HlabSystem_Backend_.Services;

namespace NMB.HlabSystem.Tests;

/// <summary>
/// Walks the main clinical path: doctor orders → lab processes → doctor releases.
/// Run with:  dotnet test
/// </summary>
public class LabWorkflowTests : IClassFixture<LabTestFixture>
{
    private readonly LabTestFixture _fx;

    public LabWorkflowTests(LabTestFixture fx) => _fx = fx;

    [Fact]
    public void Doctor_can_register_a_patient_and_see_them_in_My_Patients()
    {
        var doctor = _fx.DoctorService();

        var patient = doctor.SavePatient(new DocPatient
        {
            Name = "Thandi",
            Surname = "Ndlovu",
            SaIdNumber = "9001015800085",
            DateOfBirth = new DateTime(1990, 1, 1),
            Cellphone = "0821234567",
            Email = "thandi.ndlovu@example.com",
            TempPassword = "TempPass1!"
        });

        Assert.Contains(doctor.AssignedPatients(), p => p.PatientId == patient.PatientId);
    }

    [Fact]
    public async Task Full_path_order_receive_capture_verify_release()
    {
        var doctor = _fx.DoctorService();
        var lab = _fx.LabService();

        var patient = doctor.SavePatient(new DocPatient
        {
            Name = "Thandi",
            Surname = "Ndlovu",
            SaIdNumber = "9001015800085",
            DateOfBirth = new DateTime(1990, 1, 1),
            Cellphone = "0821234567",
            Email = "thandi.path@example.com",
            TempPassword = "TempPass1!"
        });

        var request = doctor.RegisterRequest(new SubmitRequestDto
        {
            PatientId = patient.PatientId,
            Urgency = "Routine",
            Notes = "Fatigue and bruising",
            TestTypeIds = new List<int> { _fx.FullBloodCount.Id },
            SampleBarcodes = new List<string> { "NMB-250926-0142" }
        });

        Assert.True(request.RequestId > 0);
        Assert.Equal(1, await _fx.Db.LabTestRequests.CountAsync(r => r.TestRequestId == request.RequestId));

        var item = await _fx.Db.LabRequestItems.SingleAsync(i => i.TestRequestId == request.RequestId);
        var techKey = _fx.Technician.Id.ToString();

        var received = lab.ConfirmReceiveSamples(new ConfirmReceiveDto
        {
            RequestNumber = request.RequestNumber,
            IdGroups = new[] { item.RequestItemId.ToString() },
            Barcodes = new[] { "NMB-250926-0142" },
            TechnicianName = "Lebo Khumalo"
        });
        Assert.True(received.Success, received.Message);

        var selected = lab.SelectTest(item.RequestItemId, techKey);
        Assert.True(selected.Success, selected.Message);

        var captured = lab.CaptureResult(new CaptureResultDto
        {
            RequestItemId = item.RequestItemId,
            ResultData = "7.2",
            Notes = "Within range",
            TechnicianName = "Lebo Khumalo",
            TechnicianExternalKey = techKey
        });
        Assert.True(captured.Success, captured.Message);

        var result = await _fx.Db.LabTestResults.SingleAsync(r => r.RequestItemId == item.RequestItemId);

        // Capturing tech cannot verify their own work
        var selfVerify = lab.ApproveResult(new VerifyResultDto
        {
            TestResultId = result.TestResultId,
            TechnicianName = "Lebo Khumalo",
            TechnicianExternalKey = techKey
        });
        Assert.False(selfVerify.Success);

        var peer = _fx.AddPeerTechnician();
        var verified = lab.ApproveResult(new VerifyResultDto
        {
            TestResultId = result.TestResultId,
            TechnicianName = "Aisha Petersen",
            TechnicianExternalKey = peer.Id.ToString()
        });
        Assert.True(verified.Success, verified.Message);

        Assert.True(await _fx.Db.PatientTestResults.AnyAsync(p =>
            p.PatientUserId == patient.PatientId && !p.IsPublished));

        var released = doctor.ReleaseResults(new ReleaseResultsDto
        {
            RequestId = request.RequestId,
            ReleaseMode = "results",
            Note = "Results available on the portal."
        });

        Assert.NotNull(released);
        Assert.Equal(RequestStatus.Released, released!.Status);
        Assert.True(await _fx.Db.PatientTestResults.AnyAsync(p =>
            p.PatientUserId == patient.PatientId && p.IsPublished));
    }
}
