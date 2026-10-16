using Microsoft.EntityFrameworkCore;
using NMB_HlabSystem_Backend_.Data;
using NMB_HlabSystem_Backend_.Doctor;
using NMB_HlabSystem_Backend_.DTOs;
using NMB_HlabSystem_Backend_.Models.LabWorkflow;
using NMB_HlabSystem_Backend_.Services;

namespace NMB.HlabSystem.Tests;

/// <summary>A cancelled request becomes inactive and read-only for everyone.</summary>
public class CancelledRequestTests : IAsyncLifetime
{
    private readonly LabTestFixture _fx = new();

    public Task InitializeAsync() => _fx.InitializeAsync();
    public Task DisposeAsync() => _fx.DisposeAsync();

    private DocRequest Order(string barcode)
    {
        var doctor = _fx.DoctorService();
        var patient = doctor.SavePatient(new DocPatient
        {
            Name = "Thandi",
            Surname = "Ndlovu",
            SaIdNumber = "9001015800085",
            DateOfBirth = new DateTime(1990, 1, 1),
            Cellphone = "0821234567",
            Email = "thandi.cancel@example.com",
            TempPassword = "TempPass1!"
        });
        return doctor.RegisterRequest(new SubmitRequestDto
        {
            PatientId = patient.PatientId,
            Urgency = "Routine",
            TestTypeIds = new List<int> { _fx.FullBloodCount.Id },
            SampleBarcodes = new List<string> { barcode }
        });
    }

    [Fact]
    public async Task Doctor_cancellation_marks_the_request_inactive_and_blocks_the_lab()
    {
        var request = Order("NMB-CANCEL-01");
        var cancelled = _fx.DoctorService().CancelRequest(new CancelRequestDto
        {
            RequestId = request.RequestId,
            CancellationReason = "Ordered twice in error"
        });

        Assert.NotNull(cancelled);
        Assert.True(cancelled!.IsReadOnly);
        var entity = await _fx.Db.LabTestRequests.AsNoTracking().SingleAsync(r => r.TestRequestId == request.RequestId);
        Assert.False(entity.IsActive);
        Assert.Equal(StatusMapper.RequestCancelled, entity.RequestStatusId);

        var lab = _fx.LabService();
        var item = await _fx.Db.LabRequestItems.AsNoTracking().SingleAsync(i => i.TestRequestId == request.RequestId);
        Assert.DoesNotContain(lab.AllRequests(), l => l.RequestNumber == request.RequestNumber);

        var receive = lab.ConfirmReceiveSamples(new ConfirmReceiveDto
        {
            RequestNumber = request.RequestNumber,
            IdGroups = new[] { item.RequestItemId.ToString() },
            Barcodes = new[] { "NMB-CANCEL-01" },
            TechnicianName = "Lebo Khumalo"
        });
        Assert.False(receive.Success);
        Assert.Contains("read-only", receive.Message);

        var select = lab.SelectTest(item.RequestItemId, _fx.Technician.Id.ToString());
        Assert.False(select.Success);
        Assert.False(await _fx.Db.LabSamples.AsNoTracking().AnyAsync(s => s.TestRequestId == request.RequestId && s.ReceivedAt != null));
    }

    [Fact]
    public async Task Lab_cancellation_mid_test_freezes_results_for_verification_and_doctor_email()
    {
        var request = Order("NMB-CANCEL-02");
        var lab = _fx.LabService();
        var techKey = _fx.Technician.Id.ToString();
        var item = await _fx.Db.LabRequestItems.SingleAsync(i => i.TestRequestId == request.RequestId);

        Assert.True(lab.ConfirmReceiveSamples(new ConfirmReceiveDto
        {
            RequestNumber = request.RequestNumber,
            IdGroups = new[] { item.RequestItemId.ToString() },
            Barcodes = new[] { "NMB-CANCEL-02" },
            TechnicianName = "Lebo Khumalo"
        }).Success);
        Assert.True(lab.SelectTest(item.RequestItemId, techKey).Success);

        var cancel = lab.CancelRequest(request.RequestNumber, "Sample haemolysed", techKey);
        Assert.True(cancel.Success, cancel.Message);

        var capture = lab.CaptureResult(new CaptureResultDto
        {
            RequestItemId = item.RequestItemId,
            ResultData = "7.2",
            TechnicianName = "Lebo Khumalo",
            TechnicianExternalKey = techKey
        });
        Assert.False(capture.Success);
        Assert.Contains("read-only", capture.Message);
        Assert.False(await _fx.Db.LabTestResults.AnyAsync(r => r.RequestItemId == item.RequestItemId));
        Assert.Null(lab.GetWorkLine(item.RequestItemId));

        var again = lab.CancelRequest(request.RequestNumber, "Second attempt", techKey);
        Assert.False(again.Success);

        var docView = _fx.DoctorService().RequestOfForDoctor(request.RequestId);
        Assert.NotNull(docView);
        Assert.True(docView!.IsReadOnly);
        Assert.False(docView.IsInterim);
    }

    [Fact]
    public async Task Any_direct_write_to_a_cancelled_request_is_rejected_by_the_database_context()
    {
        var request = Order("NMB-CANCEL-03");
        _fx.DoctorService().CancelRequest(new CancelRequestDto
        {
            RequestId = request.RequestId,
            CancellationReason = "Patient declined"
        });

        var entity = await _fx.Db.LabTestRequests.SingleAsync(r => r.TestRequestId == request.RequestId);
        entity.ClinicalNotes = "edited after cancellation";
        Assert.Throws<InactiveRequestException>(() => _fx.Db.SaveChanges());
        _fx.Db.Entry(entity).Reload();

        var item = await _fx.Db.LabRequestItems.SingleAsync(i => i.TestRequestId == request.RequestId);
        item.ResultValue = "9.9";
        await Assert.ThrowsAsync<InactiveRequestException>(() => _fx.Db.SaveChangesAsync());
        _fx.Db.Entry(item).Reload();

        _fx.Db.LabRequestTimelineEvents.Add(new LabRequestTimelineEvent
        {
            TestRequestId = request.RequestId,
            At = DateTime.Now,
            Label = "Late note"
        });
        Assert.Throws<InactiveRequestException>(() => _fx.Db.SaveChanges());
    }
}
