using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using NMB_HlabSystem_Backend_.Data;
using NMB_HlabSystem_Backend_.Doctor;
using NMB_HlabSystem_Backend_.DTOs;
using NMB_HlabSystem_Backend_.Models;
using NMB_HlabSystem_Backend_.Models.LabWorkflow;
using NMB_HlabSystem_Backend_.Validation;

namespace NMB_HlabSystem_Backend_.Services;

/// <summary>Lab technician workflow over shared lab request tables.</summary>
public class LabTechnicianWorkflowService : ILabTechnicianWorkflowService
{
    private readonly ApplicationDbContext _db;
    private readonly Dictionary<int, LabTechnicianProfile?> _technicians = new();
    private readonly Dictionary<string, List<StubTestRequest>> _requestsByTechnician = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<StubNotification>> _noticesByTechnician = new(StringComparer.Ordinal);
    private readonly Dictionary<int, (string conditions, string allergies, string medications)> _medical = new();
    private readonly Dictionary<int, StubTestType?> _testTypes = new();
    private readonly Dictionary<int, List<StubTestConsumableRequirement>> _consumablesByType = new();
    private List<StubTestRequest>? _allRequests;

    public LabTechnicianWorkflowService(ApplicationDbContext db) => _db = db;

    // ── Technician resolution ────────────────────────────────

    public LabTechnicianProfile? GetTechnician(string? userId = null)
    {
        if (!int.TryParse(userId, out var id)) return null;
        if (_technicians.TryGetValue(id, out var cached)) return cached;

        var tech = _db.LabTechnicianProfiles
            .Include(t => t.User)
            .Include(t => t.TestType)
            .FirstOrDefault(t => t.UserId == id);
        _technicians[id] = tech;
        return tech;
    }

    public List<int> AssignedTestTypeIds(string? userExternalKey = null)
    {
        if (!int.TryParse(userExternalKey, out var id)) return new List<int>();

        var fromAssignments = _db.LabTechnicianTestAssignments
            .Where(a => a.LabTechnicianUserId == id && a.TestType.IsActive)
            .Select(a => a.TestTypeId)
            .Distinct()
            .ToList();

        if (fromAssignments.Count > 0) return fromAssignments;

        var fromNav = _db.TestTypes
            .Where(t => t.IsActive && t.Technicians.Any(tech => tech.UserId == id))
            .Select(t => t.Id)
            .Distinct()
            .ToList();

        if (fromNav.Count > 0) return fromNav;

        var profile = GetTechnician(userExternalKey);
        if (profile?.TestTypeId is int tt) return new List<int> { tt };

        return new List<int>();
    }

    public bool IsQualifiedFor(string? userExternalKey, int testTypeId) =>
        AssignedTestTypeIds(userExternalKey).Contains(testTypeId);

    // ── Work-line queries ────────────────────────────────────

    public List<StubTestRequest> RequestsForTechnician(string? userExternalKey = null)
    {
        var key = NormalizeUserId(userExternalKey);
        if (_requestsByTechnician.TryGetValue(key, out var cached)) return cached;

        var assigned = AssignedTestTypeIds(key);
        var lines = ToLines(LoadItems(q => q.Where(i => assigned.Contains(i.TestTypeId))));
        _requestsByTechnician[key] = lines;
        return lines;
    }

    public List<StubTestRequest> AllRequests()
    {
        if (_allRequests != null) return _allRequests;
        _allRequests = ToLines(LoadItems());
        return _allRequests;
    }

    public int CountAwaitingSampleReceipt() =>
        _db.LabRequestItems.AsNoTracking().Count(i =>
            i.TestRequest.IsActive
            && i.TestRequest.RequestStatusId != StatusMapper.RequestReleased
            && i.TestRequest.RequestStatusId != StatusMapper.RequestCancelled
            && i.ProgressStatusId != StatusMapper.ProgressCancelled
            && (i.ProgressStatusId == StatusMapper.ProgressSubmitted
                || i.ProgressStatusId == StatusMapper.ProgressInProgress
                || i.ProgressStatusId == StatusMapper.ProgressToBeReviewed)
            && (i.SampleId == null || i.Sample!.ReceivedAt == null));

    public List<StubTestRequest> LinesForRequest(string requestNumber)
    {
        if (string.IsNullOrWhiteSpace(requestNumber)) return new List<StubTestRequest>();

        return ToLines(LoadItems(q => q.Where(i => i.TestRequest.RequestNumber == requestNumber)));
    }

    public StubTestRequest? GetWorkLine(int requestItemId)
    {
        var item = LoadItems(q => q.Where(i => i.RequestItemId == requestItemId)).FirstOrDefault();
        return item == null ? null : Hydrate(MapToStub(item));
    }

    public StubTestRequest Hydrate(StubTestRequest line)
    {
        line.TestType ??= TestTypeById(line.TestTypeId);
        line.RequestStatus ??= RequestStatusById(line.RequestStatusLookupId);
        line.TestProgressStatus ??= ProgressStatusById(line.TestProgressStatusLookupId);

        foreach (var tr in line.TestResults)
        {
            tr.ResultStatus ??= ResultStatusById(tr.ResultStatusLookupId);
            tr.TestRequest = line;
        }

        return line;
    }

    public List<StubTestResult> ResultsForTechnician(string? userExternalKey = null) =>
        RequestsForTechnician(userExternalKey).SelectMany(line => line.TestResults).ToList();

    public StubTestResult? GetResult(int testResultId)
    {
        var entity = _db.LabTestResults
            .AsNoTracking()
            .Include(r => r.ResultStatus)
            .Include(r => r.RequestItem)
            .FirstOrDefault(r => r.TestResultId == testResultId);

        if (entity == null) return null;

        var line = GetWorkLine(entity.RequestItemId);
        if (line == null) return null;
        var mapped = MapResult(entity, line);
        if (line != null && mapped.TestTypeId == 0)
            mapped.TestTypeId = line.TestTypeId;
        return mapped;
    }

    // ── SyncRequestStatus (header only) ──────────────────────

    public void SyncRequestStatus(string requestNumber)
    {
        var request = _db.LabTestRequests
            .Include(r => r.RequestItems)
            .Include(r => r.Samples)
            .FirstOrDefault(r => r.RequestNumber == requestNumber);

        if (request == null) return;

        if (StatusMapper.IsTerminalRequestStatus(request.RequestStatusId))
            return;

        var items = request.RequestItems
            .Where(i => !StatusMapper.IsCancelledProgress(i.ProgressStatusId))
            .ToList();
        if (items.Count == 0) return;

        var anySampleReceived = request.Samples.Any(s => s.ReceivedAt.HasValue)
            || items.Any(i =>
            {
                if (i.SampleId == null) return false;
                var sample = request.Samples.FirstOrDefault(s => s.SampleId == i.SampleId)
                             ?? _db.LabSamples.Local.FirstOrDefault(s => s.SampleId == i.SampleId)
                             ?? _db.LabSamples.Find(i.SampleId);
                return sample?.ReceivedAt.HasValue == true;
            });

        if (!anySampleReceived)
        {
            var sampleIds = items.Where(i => i.SampleId.HasValue).Select(i => i.SampleId!.Value).Distinct().ToList();
            if (sampleIds.Count > 0)
                anySampleReceived = _db.LabSamples.Any(s => sampleIds.Contains(s.SampleId) && s.ReceivedAt != null);
        }

        string status;
        if (!anySampleReceived)
            status = StatusNames.Pending;
        else if (items.TrueForAll(i => i.ProgressStatusId == StatusMapper.ProgressVerified))
            status = StatusNames.Completed;
        else if (items.Exists(i => StatusMapper.IsStartedProgress(i.ProgressStatusId))
                 || items.TrueForAll(i => StatusMapper.IsCapturedProgress(i.ProgressStatusId)))
            status = StatusNames.InProgress;
        else
            status = StatusNames.SamplesReceived;

        var newStatusId = StatusMapper.RequestStatusId(status);
        if (newStatusId == StatusMapper.RequestCompleted)
            request.LabCompletedAt ??= DateTime.Now;
        request.RequestStatusId = newStatusId;
        request.UpdatedAt = DateTime.Now;
        _db.SaveChanges();
    }

    // ── Sample receive / barcode ─────────────────────────────

    public SelectTestResultDto ConfirmReceiveSamples(ConfirmReceiveDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.RequestNumber))
            return SelectTestResultDto.Fail("Request number is required.");

        var request = _db.LabTestRequests
            .Include(r => r.RequestItems)
            .ThenInclude(i => i.Sample)
            .Include(r => r.RequestItems)
            .ThenInclude(i => i.TestType)
            .ThenInclude(t => t.SampleType)
            .Include(r => r.Samples)
            .FirstOrDefault(r => r.RequestNumber == dto.RequestNumber);

        if (request == null)
            return SelectTestResultDto.Fail("Request not found.");
        if (ReadOnlyIfCancelled(request) is { } locked)
            return locked;

        var idGroups = dto.IdGroups ?? Array.Empty<string>();
        var barcodes = dto.Barcodes ?? Array.Empty<string>();

        if (idGroups.Length == 0)
            return SelectTestResultDto.Fail("No sample containers were submitted. Open the request and confirm again.");

        var submitted = barcodes.Take(idGroups.Length)
            .Select(b => b?.Trim())
            .Where(b => !string.IsNullOrWhiteSpace(b))
            .Select(b => b!)
            .ToList();
        var repeated = submitted.GroupBy(b => b, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1);
        if (repeated != null)
            return SelectTestResultDto.Fail($"Barcode {repeated.Key} was entered for more than one container.");
        var taken = _db.LabSamples
            .Where(s => s.TestRequestId != request.TestRequestId && s.Barcode != null && submitted.Contains(s.Barcode))
            .Select(s => s.Barcode)
            .FirstOrDefault();
        if (taken != null)
            return SelectTestResultDto.Fail($"Barcode {taken} is already assigned to a sample on another request.");

        for (var i = 0; i < idGroups.Length; i++)
        {
            var scanned = i < barcodes.Length ? barcodes[i]?.Trim() : null;
            var groupItems = (idGroups[i] ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(t => int.TryParse(t, out var id) ? request.RequestItems.FirstOrDefault(x => x.RequestItemId == id) : null)
                .Where(x => x != null)
                .Select(x => x!)
                .ToList();
            if (groupItems.Count == 0) continue;

            var registered = groupItems
                .Select(x => (x.Sample ?? request.Samples.FirstOrDefault(s => s.SampleId == x.SampleId))?.Barcode)
                .FirstOrDefault(b => !string.IsNullOrWhiteSpace(b));

            if (string.IsNullOrWhiteSpace(scanned))
                return SelectTestResultDto.Fail($"Scan or type the barcode on container {i + 1} before confirming receipt.");

            if (registered != null
                && !string.Equals(registered.Trim(), scanned, StringComparison.OrdinalIgnoreCase)
                && !dto.AllowBarcodeCorrection)
                return SelectTestResultDto.Fail(
                    $"Barcode {scanned} on container {i + 1} does not match the barcode registered on {request.RequestNumber}. " +
                    "Check that you have the right tube. If the label on the tube is correct, tick \"The tube label differs\" to update the request.");
        }

        var received = 0;
        var techName = string.IsNullOrWhiteSpace(dto.TechnicianName) ? "Lab Technician" : dto.TechnicianName;

        for (var i = 0; i < idGroups.Length; i++)
        {
            var barcode = i < barcodes.Length ? barcodes[i]?.Trim() : null;

            foreach (var idText in (idGroups[i] ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                if (!int.TryParse(idText, out var itemId)) continue;

                var item = request.RequestItems.FirstOrDefault(x => x.RequestItemId == itemId);
                if (item == null) continue;

                var sample = item.Sample
                             ?? request.Samples.FirstOrDefault(s => s.SampleId == item.SampleId)
                             ?? EnsureSampleForItem(request, item);

                if (!string.IsNullOrWhiteSpace(barcode))
                    sample.Barcode = barcode;

                if (!sample.ReceivedAt.HasValue)
                {
                    sample.ReceivedAt = DateTime.Now;
                    sample.ReceivedBy = techName;
                    if (!StatusMapper.IsCancelledProgress(item.ProgressStatusId))
                        item.ProgressStatusId = StatusMapper.ProgressSubmitted;
                    received++;
                }

                if (sample.ReceivedAt.HasValue && !StatusMapper.IsCancelledProgress(item.ProgressStatusId))
                    item.DueDate = SpecimenStability.DueAt(sample.ReceivedAt.Value, item.TestType);
            }
        }

        SyncRequestStatus(dto.RequestNumber);

        return SelectTestResultDto.Ok(
            received > 0
                ? $"{received} sample(s) booked in for {dto.RequestNumber} by {techName} at {DateTime.Now:dd MMM HH:mm}. They now appear in the Waiting Selection queue."
                : $"Barcodes updated for {dto.RequestNumber}.",
            $"#{dto.RequestNumber}");
    }

    public SelectTestResultDto UpdateBarcode(int requestItemId, string barcode)
    {
        if (string.IsNullOrWhiteSpace(barcode))
            return SelectTestResultDto.Fail("Barcode cannot be blank.");

        var item = _db.LabRequestItems
            .Include(i => i.Sample)
            .Include(i => i.TestRequest)
            .ThenInclude(r => r.Samples)
            .FirstOrDefault(i => i.RequestItemId == requestItemId);

        if (item == null)
            return SelectTestResultDto.Fail("Test line not found.");
        if (ReadOnlyIfCancelled(item.TestRequest) is { } locked)
            return locked;

        var sample = item.Sample ?? EnsureSampleForItem(item.TestRequest, item);
        var trimmed = barcode.Trim();
        if (_db.LabSamples.Any(s => s.SampleId != sample.SampleId && s.Barcode == trimmed))
            return SelectTestResultDto.Fail($"Barcode {trimmed} is already assigned to another sample.");
        sample.Barcode = trimmed;
        _db.SaveChanges();

        return SelectTestResultDto.Ok($"Barcode updated to {sample.Barcode}.");
    }

    // ── Select / capture / verify / recapture ─────────────────

    public SelectTestResultDto SelectTest(int requestItemId, string? techExternalKey = null)
    {
        var tech = GetTechnician(techExternalKey);
        if (tech == null)
            return SelectTestResultDto.Fail("Technician profile not found.");

        var item = _db.LabRequestItems
            .Include(i => i.TestType)
            .ThenInclude(t => t.SampleType)
            .Include(i => i.Sample)
            .Include(i => i.AssignedLabTechnician)
            .ThenInclude(t => t!.User)
            .Include(i => i.TestRequest)
            .FirstOrDefault(i => i.RequestItemId == requestItemId);

        if (item == null)
            return SelectTestResultDto.Fail("Test line not found.");
        if (ReadOnlyIfCancelled(item.TestRequest) is { } locked)
            return locked;

        var userId = tech.UserId.ToString();
        if (!IsQualifiedFor(userId, item.TestTypeId))
            return SelectTestResultDto.Fail("You are not assigned to this test type, so you cannot take it on.");

        if (item.AssignedLabTechnicianUserId.HasValue || item.SelectedAt.HasValue)
        {
            var own = item.AssignedLabTechnicianUserId == tech.UserId;
            return SelectTestResultDto.Fail(own
                ? "This test is already on your workload."
                : "This test has already been taken on by another technician.");
        }

        var shortStock = ShortStockedConsumables(item.TestTypeId);
        if (shortStock.Count > 0)
        {
            var names = string.Join(", ", shortStock.ConvertAll(s => s.Consumable?.ConsumableName ?? "consumable"));
            return SelectTestResultDto.Fail($"Cannot select this test - out of stock: {names}. Contact the lab manager to reorder.");
        }

        if (item.Sample?.ReceivedAt == null)
            return SelectTestResultDto.Fail("The sample for this test has not been booked in yet. Receive it first.");

        item.AssignedLabTechnicianUserId = tech.UserId;
        item.ProgressStatusId = StatusMapper.ProgressInProgress;
        item.SelectedAt = DateTime.Now;

        DeductConsumables(item.TestTypeId);
        SyncRequestStatus(item.TestRequest.RequestNumber);

        var testName = item.TestType?.TestName ?? "Test";
        return SelectTestResultDto.Ok(
            $"{testName} ({item.TestRequest.RequestNumber}) added to your workload. Started at {item.SelectedAt:HH:mm}, consumables deducted.",
            $"#{item.TestRequest.RequestNumber}");
    }

    public SelectTestResultDto CaptureResult(CaptureResultDto dto)
    {
        if (!TryNormalizeNumericResult(dto.ResultData, out var normalized))
            return SelectTestResultDto.Fail("Result value must be numeric (for example 6.8 or 12,5).");
        if (!FieldRules.Within(dto.Notes, FieldRules.NotesMax))
            return SelectTestResultDto.Fail("Technician notes cannot be longer than 500 characters.");

        var tech = GetTechnician(dto.TechnicianExternalKey);
        if (tech == null)
            return SelectTestResultDto.Fail("Technician profile not found.");

        var item = _db.LabRequestItems
            .Include(i => i.TestType)
            .ThenInclude(t => t.SampleType)
            .Include(i => i.Sample)
            .Include(i => i.TestResults)
            .Include(i => i.AssignedLabTechnician)
            .ThenInclude(t => t!.User)
            .Include(i => i.TestRequest)
            .ThenInclude(r => r.PatientUser)
            .FirstOrDefault(i => i.RequestItemId == dto.RequestItemId);

        if (item == null)
            return SelectTestResultDto.Fail("Test line not found.");
        if (ReadOnlyIfCancelled(item.TestRequest) is { } locked)
            return locked;

        if (item.AssignedLabTechnicianUserId != tech.UserId)
            return SelectTestResultDto.Fail("This test is not on your workload. Select it first.");

        if (item.ProgressStatusId is not (StatusMapper.ProgressInProgress or StatusMapper.ProgressToBeReviewed))
            return SelectTestResultDto.Fail("Results can only be captured while the test is in progress or awaiting re-capture.");

        if (item.Sample?.ReceivedAt == null)
            return SelectTestResultDto.Fail("The sample for this test has not been booked in yet.");

        var openStatuses = new[] { StatusMapper.ResultCaptured, StatusMapper.ResultVerified };
        if (item.TestResults.Any(r => openStatuses.Contains(r.ResultStatusId)))
            return SelectTestResultDto.Fail("A result is already on file for this test. Use re-capture only after a peer rejection.");

        var techName = string.IsNullOrWhiteSpace(dto.TechnicianName) ? TechDisplayName(tech) : dto.TechnicianName;
        var patientUser = item.TestRequest.PatientUser;
        var patientUserId = item.TestRequest.PatientUserId;
        var medical = GetPatientMedicalSnapshots(patientUserId);
        var attempt = item.TestResults.Count == 0 ? 1 : item.TestResults.Max(r => r.AttemptNumber) + 1;

        var result = new LabTestResult
        {
            RequestItemId = item.RequestItemId,
            ResultData = normalized,
            Notes = dto.Notes ?? "",
            CapturedBy = techName,
            CapturedAt = DateTime.Now,
            ResultStatusId = StatusMapper.ResultCaptured,
            AttemptNumber = attempt,
            ContextClinicalNotes = item.TestRequest.ClinicalNotes,
            ContextConditions = medical.conditions,
            ContextAllergies = medical.allergies,
            ContextMedications = medical.medications,
            ContextPatientSummary = PatientSummary(patientUser),
            ContextSampleBarcode = item.Sample?.Barcode,
            ContextSampleType = item.Sample?.SampleTypeName ?? item.TestType?.SampleType?.Name
        };

        _db.LabTestResults.Add(result);

        item.ProgressStatusId = StatusMapper.ProgressCompleted;
        item.CompletedAt = result.CapturedAt;
        item.ResultValue = normalized;
        item.TechnicianNotes = dto.Notes;
        item.PerformedBy = techName;
        ApplyFlag(item);

        SyncRequestStatus(item.TestRequest.RequestNumber);
        _db.Entry(item.TestRequest).Reload();
        var closed = item.TestRequest.RequestStatusId == StatusMapper.RequestCompleted;

        return SelectTestResultDto.Ok(
            closed
                ? $"Results captured at {item.CompletedAt:HH:mm}. That was the last outstanding test, so {item.TestRequest.RequestNumber} is now Completed and awaiting verification."
                : $"Results captured at {item.CompletedAt:HH:mm}. Awaiting peer verification.",
            $"#{item.TestRequest.RequestNumber}");
    }

    public SelectTestResultDto ApproveResult(VerifyResultDto dto)
    {
        var tech = GetTechnician(dto.TechnicianExternalKey);
        if (tech == null)
            return SelectTestResultDto.Fail("Technician profile not found.");

        var result = _db.LabTestResults
            .Include(r => r.RequestItem)
            .ThenInclude(i => i.TestRequest)
            .Include(r => r.RequestItem)
            .ThenInclude(i => i.TestType)
            .ThenInclude(t => t!.Category)
            .FirstOrDefault(r => r.TestResultId == dto.TestResultId);

        if (result == null)
            return SelectTestResultDto.Fail("Result not found.");

        if (ReadOnlyIfCancelled(result.RequestItem.TestRequest) is { } locked)
            return locked;

        if (result.ResultStatusId != StatusMapper.ResultCaptured)
            return SelectTestResultDto.Fail("Only captured results awaiting verification can be approved.");

        var techName = string.IsNullOrWhiteSpace(dto.TechnicianName) ? TechDisplayName(tech) : dto.TechnicianName;
        if (string.Equals(result.CapturedBy, techName, StringComparison.OrdinalIgnoreCase))
            return SelectTestResultDto.Fail("You cannot verify your own results. A different technician must approve.");

        if (!IsQualifiedFor(tech.UserId.ToString(), result.RequestItem.TestTypeId))
            return SelectTestResultDto.Fail("You are not assigned to this test type, so you cannot verify its results.");

        result.ResultStatusId = StatusMapper.ResultVerified;
        result.VerifiedBy = techName;
        result.VerifiedAt = DateTime.Now;

        var item = result.RequestItem;
        item.ProgressStatusId = StatusMapper.ProgressVerified;
        item.VerifiedBy = techName;
        item.VerifiedAt = result.VerifiedAt;
        item.ResultValue = result.ResultData;
        ApplyFlag(item);

        SyncRequestStatus(item.TestRequest.RequestNumber);

        var patientUserId = item.TestRequest.PatientUserId;
        var testName = item.TestType?.TestName ?? "Lab test";
        var category = item.TestType?.Category?.CategoryName ?? "General";
        var published = _db.PatientTestResults.FirstOrDefault(p =>
            p.PatientUserId == patientUserId
            && p.Name == testName
            && p.ResultDateUtc.Date == DateTime.UtcNow.Date);

        if (published == null)
        {
            _db.PatientTestResults.Add(new PatientTestResult
            {
                PatientUserId = patientUserId,
                Name = testName,
                Category = category,
                ResultDateUtc = DateTime.UtcNow,
                IsPublished = false
            });
        }
        else if (!published.IsPublished)
        {
            // A row the doctor already released stays visible until the next release.
            published.Category = category;
            published.ResultDateUtc = DateTime.UtcNow;
        }

        _db.SaveChanges();

        if (AllTestsVerified(item.TestRequest.RequestNumber))
        {
            return SelectTestResultDto.Ok(
                $"Result verified. All tests on {item.TestRequest.RequestNumber} are now verified.",
                $"#{item.TestRequest.RequestNumber}");
        }

        return SelectTestResultDto.Ok("Result verified successfully.", $"#VR-{dto.TestResultId}");
    }

    public SelectTestResultDto RejectResult(VerifyResultDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.ValidationNotes))
            return SelectTestResultDto.Fail("Rejection notes are required.");
        if (!FieldRules.Within(dto.ValidationNotes, FieldRules.NotesMax))
            return SelectTestResultDto.Fail("Rejection notes cannot be longer than 500 characters.");

        var tech = GetTechnician(dto.TechnicianExternalKey);
        if (tech == null)
            return SelectTestResultDto.Fail("Technician profile not found.");

        var result = _db.LabTestResults
            .Include(r => r.RequestItem)
            .ThenInclude(i => i.TestRequest)
            .FirstOrDefault(r => r.TestResultId == dto.TestResultId);

        if (result == null)
            return SelectTestResultDto.Fail("Result not found.");

        if (ReadOnlyIfCancelled(result.RequestItem.TestRequest) is { } locked)
            return locked;

        if (result.ResultStatusId != StatusMapper.ResultCaptured)
            return SelectTestResultDto.Fail("Only captured results awaiting verification can be rejected.");

        var techName = string.IsNullOrWhiteSpace(dto.TechnicianName) ? TechDisplayName(tech) : dto.TechnicianName;
        if (string.Equals(result.CapturedBy, techName, StringComparison.OrdinalIgnoreCase))
            return SelectTestResultDto.Fail("You cannot reject your own results.");

        if (!IsQualifiedFor(tech.UserId.ToString(), result.RequestItem.TestTypeId))
            return SelectTestResultDto.Fail("You are not assigned to this test type, so you cannot review its results.");

        _db.LabRejectionLogs.Add(new LabRejectionLog
        {
            TestResultId = result.TestResultId,
            RejectedBy = techName,
            RejectionNotes = dto.ValidationNotes.Trim(),
            PreviousResultData = result.ResultData,
            PreviousTechnicianNotes = result.Notes,
            RejectedAt = DateTime.Now
        });

        result.ResultStatusId = StatusMapper.ResultToBeReviewed;
        result.VerificationNotes = dto.ValidationNotes.Trim();
        result.VerifiedBy = techName;
        result.VerifiedAt = DateTime.Now;

        var item = result.RequestItem;
        item.ProgressStatusId = StatusMapper.ProgressToBeReviewed;
        item.CompletedAt = null;
        item.VerifiedBy = null;
        item.VerifiedAt = null;

        if (item.AssignedLabTechnicianUserId is int capturerId && capturerId != tech.UserId)
        {
            _db.LabTechnicianNotifications.Add(new LabTechnicianNotification
            {
                LabTechnicianUserId = capturerId,
                Title = $"Result sent back: {item.TestRequest.RequestNumber}",
                Message = $"{techName} rejected your result ({result.ResultData}). {dto.ValidationNotes.Trim()}",
                NotificationType = "Rejection",
                CreatedAt = DateTime.Now,
                IsRead = false,
                RelatedRequestItemId = item.RequestItemId,
                RelatedTestResultId = result.TestResultId
            });
        }

        SyncRequestStatus(item.TestRequest.RequestNumber);

        return SelectTestResultDto.Ok(
            $"{result.CapturedBy}'s result was sent back for re-capture.",
            $"#RJ-{dto.TestResultId}");
    }

    public SelectTestResultDto SubmitRecapture(RecaptureDto dto)
    {
        if (!TryNormalizeNumericResult(dto.NewResultData, out var normalized))
            return SelectTestResultDto.Fail("Result value must be numeric (for example 6.8 or 12,5).");
        if (!FieldRules.Within(dto.NewNotes, FieldRules.NotesMax))
            return SelectTestResultDto.Fail("Technician notes cannot be longer than 500 characters.");

        var tech = GetTechnician(dto.TechnicianExternalKey);
        if (tech == null)
            return SelectTestResultDto.Fail("Technician profile not found.");

        var result = _db.LabTestResults
            .Include(r => r.RequestItem)
            .ThenInclude(i => i.TestRequest)
            .Include(r => r.RequestItem)
            .ThenInclude(i => i.TestType)
            .FirstOrDefault(r => r.TestResultId == dto.TestResultId);

        if (result == null)
            return SelectTestResultDto.Fail("Result not found.");

        if (ReadOnlyIfCancelled(result.RequestItem.TestRequest) is { } locked)
            return locked;

        if (result.ResultStatusId != StatusMapper.ResultToBeReviewed)
            return SelectTestResultDto.Fail("Only rejected results can be re-captured.");

        if (!IsQualifiedFor(tech.UserId.ToString(), result.RequestItem.TestTypeId))
            return SelectTestResultDto.Fail("You are not assigned to this test type, so you cannot re-capture its result.");

        var techName = string.IsNullOrWhiteSpace(dto.TechnicianName) ? TechDisplayName(tech) : dto.TechnicianName;
        if (string.Equals(result.VerifiedBy, techName, StringComparison.OrdinalIgnoreCase))
            return SelectTestResultDto.Fail("You rejected this result, so a different technician must re-capture it.");

        result.ResultData = normalized;
        result.Notes = dto.NewNotes ?? "";
        result.CapturedBy = techName;
        result.CapturedAt = DateTime.Now;
        result.AttemptNumber++;
        result.VerifiedBy = null;
        result.VerifiedAt = null;
        result.VerificationNotes = null;
        result.ResultStatusId = StatusMapper.ResultCaptured;

        var item = result.RequestItem;
        item.ProgressStatusId = StatusMapper.ProgressCompleted;
        item.CompletedAt = result.CapturedAt;
        item.ResultValue = normalized;
        item.TechnicianNotes = dto.NewNotes;
        item.PerformedBy = techName;
        ApplyFlag(item);

        SyncRequestStatus(item.TestRequest.RequestNumber);

        return SelectTestResultDto.Ok(
            "Result recaptured and marked Complete. Awaiting peer verification.",
            $"#{item.TestRequest.RequestNumber}");
    }

    /// <summary>
    /// Laboratory-side cancellation (e.g. rejected or haemolysed sample). Not allowed once
    /// every test is captured, released, or already cancelled.
    /// </summary>
    public SelectTestResultDto CancelRequest(string requestNumber, string reason, string? techExternalKey = null)
    {
        if (string.IsNullOrWhiteSpace(reason))
            return SelectTestResultDto.Fail("A cancellation reason is required.");

        var tech = GetTechnician(techExternalKey);
        if (tech == null)
            return SelectTestResultDto.Fail("Technician profile not found.");

        var request = _db.LabTestRequests.FirstOrDefault(r => r.RequestNumber == requestNumber);
        if (request == null)
            return SelectTestResultDto.Fail("Request not found.");

        if (ReadOnlyIfCancelled(request) is { } locked)
            return locked;

        if (request.RequestStatusId is StatusMapper.RequestCompleted
            or StatusMapper.RequestReleased)
            return SelectTestResultDto.Fail("This request can no longer be cancelled.");

        var qualifiedIds = AssignedTestTypeIds(tech.UserId.ToString());
        if (!_db.LabRequestItems.Any(i => i.TestRequestId == request.TestRequestId && qualifiedIds.Contains(i.TestTypeId)))
            return SelectTestResultDto.Fail("You are not assigned to any test on this request, so you cannot cancel it.");

        var techName = TechDisplayName(tech);
        CloseRequest(request, reason, techName, DateTime.Now);
        _db.SaveChanges();

        return SelectTestResultDto.Ok($"{requestNumber} cancelled. The requesting doctor will be notified.", $"#{requestNumber}");
    }

    /// <summary>
    /// Cancels the chosen test lines. When that leaves no open test on the request, the whole request is cancelled.
    /// </summary>
    public SelectTestResultDto CancelTests(IReadOnlyCollection<int> requestItemIds, string reason, string? techExternalKey = null)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 3)
            return SelectTestResultDto.Fail("A cancellation reason is required.");
        if (requestItemIds == null || requestItemIds.Count == 0)
            return SelectTestResultDto.Fail("Choose the test to cancel.");

        var tech = GetTechnician(techExternalKey);
        if (tech == null)
            return SelectTestResultDto.Fail("Technician profile not found.");

        var ids = requestItemIds.Distinct().ToList();
        var items = _db.LabRequestItems
            .Include(i => i.TestType)
            .Include(i => i.TestRequest)
            .Where(i => ids.Contains(i.RequestItemId))
            .ToList();
        if (items.Count != ids.Count)
            return SelectTestResultDto.Fail("One of the selected tests could not be found.");

        var request = items[0].TestRequest;
        if (items.Any(i => i.TestRequestId != request.TestRequestId))
            return SelectTestResultDto.Fail("Those tests are not on the same request.");
        if (ReadOnlyIfCancelled(request) is { } locked)
            return locked;
        if (request.RequestStatusId is StatusMapper.RequestCompleted or StatusMapper.RequestReleased)
            return SelectTestResultDto.Fail("This request can no longer be cancelled.");

        var qualifiedIds = AssignedTestTypeIds(tech.UserId.ToString());
        if (!_db.LabRequestItems.Any(i => i.TestRequestId == request.TestRequestId && qualifiedIds.Contains(i.TestTypeId)))
            return SelectTestResultDto.Fail("You are not assigned to any test on this request, so you cannot cancel it.");

        if (items.Any(i => i.ProgressStatusId is StatusMapper.ProgressCompleted or StatusMapper.ProgressVerified))
            return SelectTestResultDto.Fail("A test that already has a captured result cannot be cancelled.");

        var open = items.Where(i => !StatusMapper.IsCancelledProgress(i.ProgressStatusId)).ToList();
        if (open.Count == 0)
            return SelectTestResultDto.Fail("That test is already cancelled.");

        var techName = TechDisplayName(tech);
        var now = DateTime.Now;
        foreach (var item in open)
            item.ProgressStatusId = StatusMapper.ProgressCancelled;

        var names = string.Join(", ", open.Select(i => i.TestType?.TestName ?? "Test"));
        var remaining = _db.LabRequestItems.Count(i =>
            i.TestRequestId == request.TestRequestId
            && !ids.Contains(i.RequestItemId)
            && i.ProgressStatusId != StatusMapper.ProgressCancelled);

        if (remaining == 0)
        {
            CloseRequest(request, reason, techName, now);
            _db.SaveChanges();
            return SelectTestResultDto.Ok(
                $"{names} was the last open test, so {request.RequestNumber} is cancelled. The requesting doctor will be notified.",
                "request");
        }

        _db.LabRequestTimelineEvents.Add(new LabRequestTimelineEvent
        {
            TestRequestId = request.TestRequestId,
            At = now,
            Label = "Test cancelled by laboratory",
            ByName = techName,
            Detail = $"{names}. {reason.Trim()}"
        });
        request.UpdatedAt = now;
        _db.SaveChanges();
        SyncRequestStatus(request.RequestNumber);

        return SelectTestResultDto.Ok(
            $"{names} cancelled on {request.RequestNumber}. The other tests on this request stay open.",
            "test");
    }

    private void CloseRequest(LabTestRequest request, string reason, string techName, DateTime now)
    {
        request.RequestStatusId = StatusMapper.RequestCancelled;
        request.IsActive = false;
        request.CancellationReason = reason.Trim();
        request.CancelledAt = now;
        request.CancelledBy = techName;
        request.UpdatedAt = now;
        _db.LabRequestTimelineEvents.Add(new LabRequestTimelineEvent
        {
            TestRequestId = request.TestRequestId,
            At = now,
            Label = "Cancelled by laboratory",
            ByName = techName,
            Detail = request.CancellationReason
        });
    }

    // ── Consumables ──────────────────────────────────────────

    public List<StubTestConsumableRequirement> ConsumablesForTestType(int testTypeId)
    {
        if (_consumablesByType.TryGetValue(testTypeId, out var cached)) return cached;

        var tt = _db.TestTypes.AsNoTracking()
            .Include(t => t.Consumables)
            .Include(t => t.Category)
            .Include(t => t.SampleType)
            .FirstOrDefault(t => t.Id == testTypeId);

        if (tt == null)
        {
            var empty = new List<StubTestConsumableRequirement>();
            _consumablesByType[testTypeId] = empty;
            return empty;
        }

        var stubTt = MapTestType(tt);
        var requirements = tt.Consumables.Select(c => new StubTestConsumableRequirement
        {
            RequirementId = c.Id,
            TestTypeId = testTypeId,
            ConsumableId = c.Id,
            QuantityRequired = 1,
            TestType = stubTt,
            Consumable = new StubConsumable
            {
                ConsumableId = c.Id,
                ConsumableName = c.ConsumableName,
                Unit = "units",
                QuantityInStock = c.QuantityOnHand,
                MinimumThreshold = c.ReorderLevel
            }
        }).ToList();
        _consumablesByType[testTypeId] = requirements;
        return requirements;
    }

    public List<BenchEquipmentDto> EquipmentForTestType(int testTypeId) =>
        _db.TestTypeEquipments.AsNoTracking()
            .Where(x => x.TestTypesId == testTypeId && x.BenchEquipment.IsActive)
            .OrderBy(x => x.BenchEquipment.Name)
            .Select(x => new BenchEquipmentDto
            {
                Name = x.BenchEquipment.Name,
                Purpose = x.BenchEquipment.Purpose,
                ImageFileName = x.BenchEquipment.ImageFileName
            })
            .ToList();

    public bool HasSufficientConsumables(int testTypeId) =>
        ShortStockedConsumables(testTypeId).Count == 0;

    public List<StubTestConsumableRequirement> ShortStockedConsumables(int testTypeId) =>
        ConsumablesForTestType(testTypeId)
            .FindAll(r => (r.Consumable?.QuantityInStock ?? 0) < r.QuantityRequired);

    public void DeductConsumables(int testTypeId)
    {
        var tt = _db.TestTypes
            .Include(t => t.Consumables)
            .FirstOrDefault(t => t.Id == testTypeId);

        if (tt == null) return;
        _consumablesByType.Remove(testTypeId);

        foreach (var consumable in tt.Consumables)
            consumable.QuantityOnHand = Math.Max(0, consumable.QuantityOnHand - 1);

        _db.SaveChanges();
    }

    public List<StubConsumable> ConsumablesForTechnician(string? userExternalKey = null)
    {
        var assigned = AssignedTestTypeIds(userExternalKey);
        if (assigned.Count == 0) return new List<StubConsumable>();

        var consumableIds = _db.TestTypes
            .AsNoTracking()
            .Where(t => assigned.Contains(t.Id))
            .SelectMany(t => t.Consumables.Select(c => c.Id))
            .Distinct()
            .ToList();

        return _db.Consumables
            .AsNoTracking()
            .Where(c => consumableIds.Contains(c.Id))
            .AsEnumerable()
            .Select(c => new StubConsumable
            {
                ConsumableId = c.Id,
                ConsumableName = c.ConsumableName,
                Unit = "units",
                QuantityInStock = c.QuantityOnHand,
                MinimumThreshold = c.ReorderLevel
            })
            .ToList();
    }

    public List<ConsumableStockDto> ConsumableStock(string? userExternalKey = null) =>
        ConsumablesForTechnician(userExternalKey)
            .ConvertAll(c => new ConsumableStockDto
            {
                ConsumableId = c.ConsumableId,
                ConsumableName = c.ConsumableName,
                Unit = c.Unit,
                QuantityInStock = c.QuantityInStock,
                MinimumThreshold = c.MinimumThreshold
            });

    // ── Notifications ────────────────────────────────────────

    public void GenerateNotificationsForTechnician(string? userExternalKey = null) =>
        EnsureNotices(userExternalKey);

    public List<StubNotification> UnreadNotificationsForTechnician(string? userExternalKey = null) =>
        ListStubNotifications(userExternalKey, unreadOnly: true);

    public List<StubNotification> AllNotificationsForTechnician(string? userExternalKey = null) =>
        ListStubNotifications(userExternalKey, unreadOnly: false);

    public List<NotificationDto> ListNotifications(string? userExternalKey = null, bool unreadOnly = false)
    {
        var tech = GetTechnician(userExternalKey);
        if (tech == null) return new List<NotificationDto>();

        var q = _db.LabTechnicianNotifications.AsNoTracking()
            .Where(n => n.LabTechnicianUserId == tech.UserId);

        if (unreadOnly) q = q.Where(n => !n.IsRead);

        return q.OrderByDescending(n => n.CreatedAt)
            .AsEnumerable()
            .Select(n => new NotificationDto
            {
                NotificationId = n.NotificationId,
                TechnicianUserId = tech.UserId.ToString(),
                Title = n.Title,
                Message = n.Message,
                NotificationType = n.NotificationType,
                CreatedAt = n.CreatedAt,
                IsRead = n.IsRead,
                RelatedRequestItemId = n.RelatedRequestItemId,
                RelatedTestResultId = n.RelatedTestResultId
            })
            .ToList();
    }

    public void MarkNotificationAsRead(int notificationId)
    {
        var n = _db.LabTechnicianNotifications.Find(notificationId);
        if (n == null) return;
        n.IsRead = true;
        _db.SaveChanges();
    }

    // ── Delivery / rejections / dashboard ────────────────────

    public bool AllTestsVerified(string requestNumber)
    {
        var items = _db.LabRequestItems
            .AsNoTracking()
            .Where(i => i.TestRequest.RequestNumber == requestNumber)
            .ToList();

        return items.Count > 0 && items.TrueForAll(i => i.ProgressStatusId == StatusMapper.ProgressVerified);
    }

    public StubResultDelivery RecordDelivery(DeliveryDto delivery)
    {
        var request = _db.LabTestRequests.FirstOrDefault(r => r.RequestNumber == delivery.RequestNumber);
        if (request == null)
            throw new InvalidOperationException($"Request {delivery.RequestNumber} not found.");

        var existing = _db.LabResultDeliveries.Where(d => d.RequestNumber == delivery.RequestNumber).ToList();
        _db.LabResultDeliveries.RemoveRange(existing);

        var entity = new LabResultDelivery
        {
            TestRequestId = request.TestRequestId,
            RequestNumber = delivery.RequestNumber,
            PatientName = delivery.PatientName,
            Recipient = delivery.Recipient,
            Subject = delivery.Subject,
            Body = delivery.Body,
            AttachmentName = delivery.AttachmentName,
            Attachment = delivery.Attachment,
            SentAt = delivery.SentAt == default ? DateTime.Now : delivery.SentAt,
            SentBy = delivery.SentBy,
            TestCount = delivery.TestCount
        };

        _db.LabResultDeliveries.Add(entity);
        _db.SaveChanges();

        return MapDelivery(entity);
    }

    public List<StubResultDelivery> GetDeliveries() =>
        _db.LabResultDeliveries
            .AsNoTracking()
            .OrderByDescending(d => d.SentAt)
            .AsEnumerable()
            .Select(MapDelivery)
            .ToList();

    public StubResultDelivery? DeliveryFor(string requestNumber) =>
        _db.LabResultDeliveries
            .AsNoTracking()
            .Where(d => d.RequestNumber == requestNumber)
            .OrderByDescending(d => d.SentAt)
            .AsEnumerable()
            .Select(MapDelivery)
            .FirstOrDefault();

    public List<StubRejectionLog> GetRejectionLogs(int? testResultId = null)
    {
        var q = _db.LabRejectionLogs.AsNoTracking().AsQueryable();
        if (testResultId.HasValue)
            q = q.Where(l => l.TestResultId == testResultId.Value);

        return q.OrderByDescending(l => l.RejectedAt)
            .AsEnumerable()
            .Select(l => new StubRejectionLog
            {
                RejectionLogId = l.RejectionLogId,
                TestResultId = l.TestResultId,
                RejectedBy = l.RejectedBy,
                RejectionNotes = l.RejectionNotes,
                PreviousResultData = l.PreviousResultData ?? "",
                PreviousTechnicianNotes = l.PreviousTechnicianNotes ?? "",
                RejectedAt = l.RejectedAt
            })
            .ToList();
    }

    public LabDashboardStatsDto GetDashboardStats(string? userExternalKey = null)
    {
        var key = NormalizeUserId(userExternalKey);
        if (string.IsNullOrEmpty(key))
            return new LabDashboardStatsDto();

        var all = RequestsForTechnician(key);
        var results = ResultsForTechnician(key);
        var inProgressId = StatusMapper.ProgressInProgress;
        var capturedId = StatusMapper.ResultCaptured;
        var reviewId = StatusMapper.ResultToBeReviewed;

        return new LabDashboardStatsDto
        {
            SelectedByTechnician = all.Count(r =>
                string.Equals(r.AssignedTechnicianUserId, key, StringComparison.OrdinalIgnoreCase)
                && r.TestProgressStatusLookupId == inProgressId),
            WaitingToBeSelected = all.Count(r =>
                string.IsNullOrWhiteSpace(r.AssignedTechnicianUserId)
                && r.SampleReceivedAt.HasValue
                && r.TestProgressStatusLookupId == StatusMapper.ProgressSubmitted),
            AwaitingSampleReceipt = CountAwaitingSampleReceipt(),
            WaitingToBeVerified = results.Count(r => r.ResultStatusLookupId == capturedId),
            WaitingToBeReviewed = results.Count(r => r.ResultStatusLookupId == reviewId),
            UrgentTests = all.Count(r => r.IsUrgent && r.IsOpen),
            OverdueTests = all.Count(r => r.IsOverdue),
            BlockedByStock = all.Count(r =>
                string.IsNullOrWhiteSpace(r.AssignedTechnicianUserId)
                && r.SampleReceivedAt.HasValue
                && !HasSufficientConsumables(r.TestTypeId)),
            UnreadNotificationCount = UnreadNotificationsForTechnician(key).Count,
            QualifiedTestTypes = AssignedTestTypeIds(key)
                .Select(TestTypeById)
                .Where(t => t != null)
                .Select(t => t!.TestName)
                .ToList()
        };
    }

    // ── Status helpers ───────────────────────────────────────

    public int RequestStatusId(string name) => StatusMapper.RequestStatusId(name);
    public int ProgressStatusId(string name) => StatusMapper.ProgressStatusId(name);
    public int ResultStatusId(string name) => StatusMapper.ResultStatusId(name);

    public StubRequestStatus? RequestStatusById(int? id) =>
        id is null or 0 ? null : new StubRequestStatus { Id = id.Value, StatusName = StatusMapper.RequestStatusName(id.Value) ?? "" };

    public StubProgressStatus? ProgressStatusById(int? id) =>
        id is null or 0 ? null : new StubProgressStatus { Id = id.Value, StatusName = StatusMapper.ProgressStatusName(id.Value) ?? "" };

    public StubResultStatus? ResultStatusById(int? id) =>
        id is null or 0 ? null : new StubResultStatus { Id = id.Value, StatusName = StatusMapper.ResultStatusName(id.Value) ?? "" };

    public StubTestType? TestTypeById(int id)
    {
        if (_testTypes.TryGetValue(id, out var cached)) return cached;

        var t = _db.TestTypes.AsNoTracking()
            .Include(tt => tt.Category)
            .Include(tt => tt.SampleType)
            .FirstOrDefault(tt => tt.Id == id);

        var mapped = t == null ? null : MapTestType(t);
        _testTypes[id] = mapped;
        return mapped;
    }

    public void ApplyFlag(LabRequestItem item)
    {
        var tt = item.TestType ?? _db.TestTypes
            .Include(t => t.Category)
            .Include(t => t.SampleType)
            .FirstOrDefault(t => t.Id == item.TestTypeId);

        if (tt == null) return;
        if (tt.NormalRangeMin == 0 && tt.NormalRangeMax == 0) return;
        if (!double.TryParse(item.ResultValue, NumberStyles.Any, CultureInfo.InvariantCulture, out var v))
            return;

        var low = (double)tt.NormalRangeMin;
        var high = (double)tt.NormalRangeMax;

        if (v < low)
        {
            item.IsAbnormal = true;
            item.Flag = v < low * 0.6 ? "Critical" : "L";
        }
        else if (v > high)
        {
            item.IsAbnormal = true;
            item.Flag = v > high * 1.6 ? "Critical" : "H";
        }
        else
        {
            item.IsAbnormal = false;
            item.Flag = null;
        }
    }

    // ── Mapping / private helpers ────────────────────────────

    private static SelectTestResultDto? ReadOnlyIfCancelled(LabTestRequest request) =>
        request.IsActive && request.RequestStatusId != StatusMapper.RequestCancelled
            ? null
            : SelectTestResultDto.Fail($"{request.RequestNumber} was cancelled and is read-only. No further changes can be made to it.");

    /// <summary>Cancelled requests are kept for the requesting doctor only, so the lab never sees them.</summary>
    private List<LabRequestItem> LoadItems(Func<IQueryable<LabRequestItem>, IQueryable<LabRequestItem>>? filter = null)
    {
        IQueryable<LabRequestItem> q = _db.LabRequestItems
            .AsNoTracking()
            .Where(i => i.TestRequest.IsActive
                && i.TestRequest.RequestStatusId != StatusMapper.RequestCancelled
                && i.ProgressStatusId != StatusMapper.ProgressCancelled)
            .Include(i => i.TestRequest).ThenInclude(r => r.PatientUser)
            .Include(i => i.TestRequest).ThenInclude(r => r.DoctorUser)
            .Include(i => i.TestRequest).ThenInclude(r => r.RequestStatus)
            .Include(i => i.TestType).ThenInclude(t => t.Category)
            .Include(i => i.TestType).ThenInclude(t => t.SampleType)
            .Include(i => i.Sample)
            .Include(i => i.ProgressStatus)
            .Include(i => i.AssignedLabTechnician).ThenInclude(t => t!.User)
            .Include(i => i.TestResults).ThenInclude(tr => tr.ResultStatus);

        if (filter != null)
            q = filter(q);

        return q.AsSplitQuery().ToList();
    }

    private List<StubTestRequest> ToLines(List<LabRequestItem> items)
    {
        PrefetchMedical(items.Select(i => i.TestRequest.PatientUserId));
        return items.Select(MapToStub).Select(Hydrate).ToList();
    }

    private StubTestRequest MapToStub(LabRequestItem item)
    {
        var req = item.TestRequest;
        var patientUser = req.PatientUser;
        var sample = item.Sample
            ?? (item.SampleId.HasValue
                ? req.Samples?.FirstOrDefault(s => s.SampleId == item.SampleId.Value)
                : null)
            ?? req.Samples?.FirstOrDefault(s =>
                item.TestType?.SampleType == null ||
                string.Equals(s.SampleTypeName, item.TestType.SampleType.Name, StringComparison.OrdinalIgnoreCase))
            ?? req.Samples?.FirstOrDefault();
        var testType = item.TestType;
        var medical = GetPatientMedicalSnapshots(req.PatientUserId);

        var line = new StubTestRequest
        {
            TestRequestId = item.RequestItemId,
            RequestNumber = req.RequestNumber,
            PatientName = patientUser == null ? "" : $"{patientUser.FirstName} {patientUser.Surname}".Trim(),
            // Doctors store "Stat"; technician screens compare against "STAT".
            Urgency = string.Equals(req.Urgency, "Stat", StringComparison.OrdinalIgnoreCase) ? "STAT" : req.Urgency,
            RequestDate = req.RequestDate,
            DueDate = item.DueDate,
            ClinicalNotes = req.ClinicalNotes ?? "",
            AssignedTechnicianUserId = item.AssignedLabTechnicianUserId?.ToString() ?? "",
            RequestingDoctorEmail = req.DoctorUser?.Email ?? "",
            PatientConditionsSnapshot = medical.conditions,
            PatientAllergiesSnapshot = medical.allergies,
            PatientMedicationsSnapshot = medical.medications,
            PatientNumber = patientUser?.SAIdNumber ?? "",
            PatientAge = patientUser == null ? 0 : AgeFromDob(patientUser.DateOfBirth),
            PatientGender = GenderFromSaId(patientUser?.SAIdNumber),
            SampleBarcode = sample?.Barcode ?? "",
            SampleTypeName = sample?.SampleTypeName ?? testType?.SampleType?.Name ?? "",
            StorageLocation = SpecimenStorage.Resolve(
                sample?.StorageLocation,
                testType?.TestName,
                testType?.Category?.CategoryName),
            SampleReceivedAt = sample?.ReceivedAt,
            SampleReceivedBy = sample?.ReceivedBy ?? "",
            SelectedAt = item.SelectedAt,
            CompletedAt = item.CompletedAt,
            TestTypeId = item.TestTypeId,
            RequestStatusLookupId = req.RequestStatusId,
            TestProgressStatusLookupId = item.ProgressStatusId,
            TestType = testType == null ? null : MapTestType(testType),
            RequestStatus = RequestStatusById(req.RequestStatusId),
            TestProgressStatus = ProgressStatusById(item.ProgressStatusId),
            TestResults = item.TestResults?
                .Select(r =>
                {
                    var mapped = MapResult(r, null);
                    mapped.TestTypeId = item.TestTypeId;
                    return mapped;
                })
                .ToList() ?? new List<StubTestResult>()
        };

        foreach (var tr in line.TestResults)
            tr.TestRequest = line;

        return line;
    }

    private StubTestResult MapResult(LabTestResult r, StubTestRequest? line) => new()
    {
        TestResultId = r.TestResultId,
        TestRequestId = r.RequestItemId,
        TestTypeId = line?.TestTypeId ?? r.RequestItem?.TestTypeId ?? 0,
        ResultData = r.ResultData,
        Notes = r.Notes ?? "",
        CapturedBy = r.CapturedBy,
        CapturedAt = r.CapturedAt,
        VerifiedBy = r.VerifiedBy ?? "",
        VerifiedAt = r.VerifiedAt,
        ResultStatusLookupId = r.ResultStatusId,
        VerificationNotes = r.VerificationNotes ?? "",
        AttemptNumber = r.AttemptNumber,
        ContextClinicalNotes = r.ContextClinicalNotes ?? "",
        ContextConditions = r.ContextConditions ?? "",
        ContextAllergies = r.ContextAllergies ?? "",
        ContextMedications = r.ContextMedications ?? "",
        ContextPatientSummary = r.ContextPatientSummary ?? "",
        ContextSampleBarcode = r.ContextSampleBarcode ?? "",
        ContextSampleType = r.ContextSampleType ?? "",
        ResultStatus = ResultStatusById(r.ResultStatusId),
        TestRequest = line
    };

    private LabSample EnsureSampleForItem(LabTestRequest request, LabRequestItem item)
    {
        if (item.Sample != null) return item.Sample;

        if (item.SampleId.HasValue)
        {
            var existing = request.Samples.FirstOrDefault(s => s.SampleId == item.SampleId)
                           ?? _db.LabSamples.Find(item.SampleId.Value);
            if (existing != null)
            {
                item.Sample = existing;
                return existing;
            }
        }

        // Prefer an orphaned sample already on the request (e.g. from demo seed).
        var claimedIds = request.RequestItems
            .Where(i => i.SampleId.HasValue && i.RequestItemId != item.RequestItemId)
            .Select(i => i.SampleId!.Value)
            .ToHashSet();
        var orphan = request.Samples.FirstOrDefault(s => !claimedIds.Contains(s.SampleId));
        if (orphan != null)
        {
            item.SampleId = orphan.SampleId;
            item.Sample = orphan;
            _db.SaveChanges();
            return orphan;
        }

        var testType = item.TestType ?? _db.TestTypes
            .Include(t => t.SampleType)
            .Include(t => t.Category)
            .FirstOrDefault(t => t.Id == item.TestTypeId);

        var created = new LabSample
        {
            TestRequestId = request.TestRequestId,
            SampleTypeName = testType?.SampleType?.Name ?? "Whole Blood",
            TubeColour = testType?.SampleType?.TubeColour,
            StorageLocation = SpecimenStorage.ZoneFor(testType?.TestName, testType?.Category?.CategoryName)
        };

        _db.LabSamples.Add(created);
        _db.SaveChanges();
        item.SampleId = created.SampleId;
        item.Sample = created;
        request.Samples.Add(created);
        return created;
    }

    private static string GenderFromSaId(string? saId)
    {
        if (string.IsNullOrWhiteSpace(saId) || saId.Length < 7 || !char.IsDigit(saId[6]))
            return "";
        // SA ID digits 7–10 (1-based): sequence; 5000+ = male.
        return saId[6] >= '5' ? "Male" : "Female";
    }

    private List<StubNotification> ListStubNotifications(string? userExternalKey, bool unreadOnly)
    {
        var all = EnsureNotices(userExternalKey);
        return unreadOnly ? all.Where(n => !n.IsRead).ToList() : all;
    }

    /// <summary>
    /// Urgent, turnaround and overdue notices are derived from the current queue.
    /// Rewriting them on every page was a full reload plus a delete-and-insert.
    /// Rejection notices stay in the database because a technician can mark those read.
    /// </summary>
    private List<StubNotification> EnsureNotices(string? userExternalKey)
    {
        var key = NormalizeUserId(userExternalKey);
        if (_noticesByTechnician.TryGetValue(key, out var cached)) return cached;

        var tech = GetTechnician(key);
        if (tech == null)
            return _noticesByTechnician[key] = new List<StubNotification>();

        var all = RequestsForTechnician(key);
        var list = new List<StubNotification>();
        var seq = -1;

        foreach (var req in all.Where(r => r.IsUrgent && r.IsOpen))
        {
            list.Add(new StubNotification
            {
                NotificationId = seq--,
                TechnicianUserId = key,
                Title = $"{req.Urgency} Request: {req.RequestNumber}",
                Message = $"{req.PatientName} - {req.TestType?.TestName ?? "Test"}",
                NotificationType = "Urgent",
                CreatedAt = DateTime.Now,
                IsRead = false,
                RelatedTestRequestId = req.TestRequestId
            });
        }

        foreach (var req in all.Where(r =>
                     r.IsOpen
                     && r.DueDate.HasValue
                     && r.DueDate.Value <= DateTime.Now.AddDays(2)
                     && r.DueDate.Value > DateTime.Now))
        {
            var hoursRemaining = (req.DueDate!.Value - DateTime.Now).TotalHours;
            list.Add(new StubNotification
            {
                NotificationId = seq--,
                TechnicianUserId = key,
                Title = "Test Approaching TAT Limit",
                Message = $"{req.RequestNumber} due in {(int)hoursRemaining} hours.",
                NotificationType = "TAT",
                CreatedAt = DateTime.Now,
                IsRead = false,
                RelatedTestRequestId = req.TestRequestId
            });
        }

        foreach (var req in all.Where(r => r.IsOverdue))
        {
            var hoursOverdue = (DateTime.Now - req.DueDate!.Value).TotalHours;
            list.Add(new StubNotification
            {
                NotificationId = seq--,
                TechnicianUserId = key,
                Title = "Overdue Test",
                Message = $"{req.RequestNumber} is now {(int)hoursOverdue} hours overdue.",
                NotificationType = "Overdue",
                CreatedAt = DateTime.Now,
                IsRead = false,
                RelatedTestRequestId = req.TestRequestId
            });
        }

        var rejections = _db.LabTechnicianNotifications.AsNoTracking()
            .Where(n => n.LabTechnicianUserId == tech.UserId && n.NotificationType == "Rejection")
            .OrderByDescending(n => n.CreatedAt)
            .ToList();
        foreach (var n in rejections)
        {
            list.Add(new StubNotification
            {
                NotificationId = n.NotificationId,
                TechnicianUserId = key,
                Title = n.Title,
                Message = n.Message,
                NotificationType = n.NotificationType,
                CreatedAt = n.CreatedAt,
                IsRead = n.IsRead,
                RelatedTestRequestId = n.RelatedRequestItemId,
                RelatedTestResultId = n.RelatedTestResultId
            });
        }

        var ordered = list.OrderByDescending(n => n.CreatedAt).ToList();
        _noticesByTechnician[key] = ordered;
        return ordered;
    }

    private static StubResultDelivery MapDelivery(LabResultDelivery d) => new()
    {
        RequestNumber = d.RequestNumber,
        PatientName = d.PatientName,
        Recipient = d.Recipient,
        Subject = d.Subject,
        Body = d.Body ?? "",
        AttachmentName = d.AttachmentName ?? "",
        Attachment = d.Attachment ?? Array.Empty<byte>(),
        SentAt = d.SentAt,
        SentBy = d.SentBy,
        TestCount = d.TestCount
    };

    private static StubTestType MapTestType(TestType t) => new()
    {
        TestTypeId = t.Id,
        TestName = t.TestName,
        UnitOfMeasurement = t.UnitOfMeasurement,
        MinNormalRange = t.NormalRangeMin.ToString(CultureInfo.InvariantCulture),
        MaxNormalRange = t.NormalRangeMax.ToString(CultureInfo.InvariantCulture),
        TurnaroundTimeMinutes = t.TurnaroundTimeMinutes,
        SpecimenViabilityMinutes = t.SpecimenViabilityMinutes ?? t.SampleType?.SpecimenViabilityMinutes ?? 0,
        RefrigeratedStabilityMinutes = t.RefrigeratedStabilityMinutes ?? t.SampleType?.RefrigeratedStabilityMinutes ?? 0,
        SampleTypeName = t.SampleType?.Name ?? "",
        StorageLocation = SpecimenStorage.ZoneFor(t.TestName, t.Category?.CategoryName),
        TestCategory = t.Category == null ? null : new StubTestCategory
        {
            TestCategoryId = t.Category.Id,
            CategoryName = t.Category.CategoryName
        }
    };

    private void PrefetchMedical(IEnumerable<int> patientIds)
    {
        var missing = patientIds.Where(id => id > 0 && !_medical.ContainsKey(id)).Distinct().ToList();
        if (missing.Count == 0) return;

        var conditions = _db.PatientConditions.AsNoTracking()
            .Where(pc => missing.Contains(pc.UserId))
            .Select(pc => new { pc.UserId, Name = pc.Condition.Name })
            .ToList();
        var allergies = _db.PatientAllergies.AsNoTracking()
            .Where(pa => missing.Contains(pa.UserId))
            .Select(pa => new { pa.UserId, Name = pa.Allergy.Name })
            .ToList();
        var medications = _db.PatientMedications.AsNoTracking()
            .Where(pm => missing.Contains(pm.UserId))
            .Select(pm => new { pm.UserId, Name = pm.Medication.Name })
            .ToList();

        var conditionNames = conditions.GroupBy(x => x.UserId)
            .ToDictionary(g => g.Key, g => JoinNames(g.Select(x => x.Name)));
        var allergyNames = allergies.GroupBy(x => x.UserId)
            .ToDictionary(g => g.Key, g => JoinNames(g.Select(x => x.Name)));
        var medicationNames = medications.GroupBy(x => x.UserId)
            .ToDictionary(g => g.Key, g => JoinNames(g.Select(x => x.Name)));

        foreach (var id in missing)
        {
            _medical[id] = (
                conditionNames.GetValueOrDefault(id) ?? "",
                allergyNames.GetValueOrDefault(id) ?? "",
                medicationNames.GetValueOrDefault(id) ?? "");
        }
    }

    private (string conditions, string allergies, string medications) GetPatientMedicalSnapshots(int patientUserId)
    {
        if (_medical.TryGetValue(patientUserId, out var hit)) return hit;
        PrefetchMedical(new[] { patientUserId });
        return _medical.TryGetValue(patientUserId, out hit) ? hit : ("", "", "");
    }

    private static string NormalizeUserId(string? userId) =>
        string.IsNullOrWhiteSpace(userId) ? "" : userId.Trim();

    private static string TechDisplayName(LabTechnicianProfile tech) =>
        tech.User == null ? "" : $"{tech.User.FirstName} {tech.User.Surname}".Trim();

    private static string JoinNames(IEnumerable<string>? names) =>
        names == null ? "" : string.Join("; ", names.Where(n => !string.IsNullOrWhiteSpace(n)));

    private static string PatientSummary(User? patientUser)
    {
        if (patientUser == null) return "";
        var age = AgeFromDob(patientUser.DateOfBirth);
        var idNumber = patientUser.SAIdNumber ?? "";
        return $"{patientUser.FirstName} {patientUser.Surname} ({idNumber}) - {age} yrs";
    }

    private static int AgeFromDob(DateTime dob)
    {
        var today = DateTime.Today;
        var age = today.Year - dob.Year;
        if (dob.Date > today.AddYears(-age)) age--;
        return age < 0 ? 0 : age;
    }

    /// <summary>Accepts 6.8 / 12,5 style lab values and stores them with a dot decimal.</summary>
    internal static bool TryNormalizeNumericResult(string? raw, out string normalized)
    {
        normalized = "";
        if (string.IsNullOrWhiteSpace(raw)) return false;

        var candidate = raw.Trim().Replace(',', '.');
        if (!double.TryParse(candidate, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
            return false;

        if (double.IsNaN(value) || double.IsInfinity(value)) return false;

        normalized = value.ToString(CultureInfo.InvariantCulture);
        return true;
    }
}
