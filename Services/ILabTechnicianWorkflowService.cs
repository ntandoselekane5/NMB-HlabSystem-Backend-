using System.Collections.Generic;
using NMB_HlabSystem_Backend_.Data;
using NMB_HlabSystem_Backend_.DTOs;
using NMB_HlabSystem_Backend_.Models;
using NMB_HlabSystem_Backend_.Models.LabWorkflow;

namespace NMB_HlabSystem_Backend_.Services;

public interface ILabTechnicianWorkflowService
{
    /// <summary>Resolves the logged-in technician by <see cref="User.Id"/> as string.</summary>
    LabTechnicianProfile? GetTechnician(string? userId = null);

    /// <param name="userExternalKey">User.Id as string (int.ToString()).</param>
    List<int> AssignedTestTypeIds(string? userExternalKey = null);

    /// <param name="userExternalKey">User.Id as string (int.ToString()).</param>
    bool IsQualifiedFor(string? userExternalKey, int testTypeId);

    /// <param name="userExternalKey">User.Id as string (int.ToString()).</param>
    List<StubTestRequest> RequestsForTechnician(string? userExternalKey = null);

    List<StubTestRequest> AllRequests();

    /// <summary>Open lines whose sample has not been received, without loading every work line.</summary>
    int CountAwaitingSampleReceipt();
    List<StubTestRequest> LinesForRequest(string requestNumber);
    StubTestRequest? GetWorkLine(int requestItemId);
    StubTestRequest Hydrate(StubTestRequest line);

    /// <param name="userExternalKey">User.Id as string (int.ToString()).</param>
    List<StubTestResult> ResultsForTechnician(string? userExternalKey = null);

    StubTestResult? GetResult(int testResultId);

    void SyncRequestStatus(string requestNumber);

    SelectTestResultDto ConfirmReceiveSamples(ConfirmReceiveDto dto);
    SelectTestResultDto UpdateBarcode(int requestItemId, string barcode);

    /// <param name="techExternalKey">User.Id as string (int.ToString()).</param>
    SelectTestResultDto SelectTest(int requestItemId, string? techExternalKey = null);

    SelectTestResultDto CaptureResult(CaptureResultDto dto);
    SelectTestResultDto ApproveResult(VerifyResultDto dto);
    SelectTestResultDto RejectResult(VerifyResultDto dto);
    SelectTestResultDto SubmitRecapture(RecaptureDto dto);

    List<StubTestConsumableRequirement> ConsumablesForTestType(int testTypeId);
    bool HasSufficientConsumables(int testTypeId);
    List<StubTestConsumableRequirement> ShortStockedConsumables(int testTypeId);
    void DeductConsumables(int testTypeId);

    /// <param name="userExternalKey">User.Id as string (int.ToString()).</param>
    List<StubConsumable> ConsumablesForTechnician(string? userExternalKey = null);
    SelectTestResultDto CancelRequest(string requestNumber, string reason, string? techExternalKey = null);
    SelectTestResultDto CancelTests(IReadOnlyCollection<int> requestItemIds, string reason, string? techExternalKey = null);
    List<BenchEquipmentDto> EquipmentForTestType(int testTypeId);

    /// <param name="userExternalKey">User.Id as string (int.ToString()).</param>
    List<ConsumableStockDto> ConsumableStock(string? userExternalKey = null);

    /// <param name="userExternalKey">User.Id as string (int.ToString()).</param>
    void GenerateNotificationsForTechnician(string? userExternalKey = null);

    /// <param name="userExternalKey">User.Id as string (int.ToString()).</param>
    List<StubNotification> UnreadNotificationsForTechnician(string? userExternalKey = null);

    /// <param name="userExternalKey">User.Id as string (int.ToString()).</param>
    List<StubNotification> AllNotificationsForTechnician(string? userExternalKey = null);

    /// <param name="userExternalKey">User.Id as string (int.ToString()).</param>
    List<NotificationDto> ListNotifications(string? userExternalKey = null, bool unreadOnly = false);

    void MarkNotificationAsRead(int notificationId);

    bool AllTestsVerified(string requestNumber);

    StubResultDelivery RecordDelivery(DeliveryDto delivery);
    List<StubResultDelivery> GetDeliveries();
    StubResultDelivery? DeliveryFor(string requestNumber);

    List<StubRejectionLog> GetRejectionLogs(int? testResultId = null);

    /// <param name="userExternalKey">User.Id as string (int.ToString()).</param>
    LabDashboardStatsDto GetDashboardStats(string? userExternalKey = null);

    int RequestStatusId(string name);
    int ProgressStatusId(string name);
    int ResultStatusId(string name);
    StubRequestStatus? RequestStatusById(int? id);
    StubProgressStatus? ProgressStatusById(int? id);
    StubResultStatus? ResultStatusById(int? id);
    StubTestType? TestTypeById(int id);

    void ApplyFlag(LabRequestItem item);
}
