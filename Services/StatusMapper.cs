using NMB_HlabSystem_Backend_.Data;

namespace NMB_HlabSystem_Backend_.Services;

/// <summary>Maps request/progress/result status names to the seeded lookup IDs.</summary>
public static class StatusMapper
{
    public const int RequestPending = 1;
    public const int RequestSamplesReceived = 2;
    public const int RequestSelected = 3;
    public const int RequestInProgress = 4;
    public const int RequestCompleted = 5;
    public const int RequestReleased = 6;
    public const int RequestCancelled = 7;

    public const int ProgressSubmitted = 1;
    public const int ProgressInProgress = 2;
    public const int ProgressCompleted = 3;
    public const int ProgressVerified = 4;
    public const int ProgressToBeReviewed = 5;
    public const int ProgressCancelled = 6;

    public const int ResultCaptured = 1;
    public const int ResultVerified = 2;
    public const int ResultToBeReviewed = 3;

    public const string Released = "Released";
    public const string Cancelled = "Cancelled";

    public static int RequestStatusId(string name) => name switch
    {
        StatusNames.Pending => RequestPending,
        StatusNames.SamplesReceived => RequestSamplesReceived,
        StatusNames.Selected => RequestSelected,
        StatusNames.InProgress => RequestInProgress,
        StatusNames.Completed => RequestCompleted,
        Released => RequestReleased,
        Cancelled => RequestCancelled,
        _ => 0
    };

    public static string? RequestStatusName(int id) => id switch
    {
        RequestPending => StatusNames.Pending,
        RequestSamplesReceived => StatusNames.SamplesReceived,
        RequestSelected => StatusNames.Selected,
        RequestInProgress => StatusNames.InProgress,
        RequestCompleted => StatusNames.Completed,
        RequestReleased => Released,
        RequestCancelled => Cancelled,
        _ => null
    };

    public static int ProgressStatusId(string name) => name switch
    {
        StatusNames.ProgressSubmitted => ProgressSubmitted,
        StatusNames.ProgressInProgress => ProgressInProgress,
        StatusNames.ProgressCompleted => ProgressCompleted,
        StatusNames.ProgressVerified => ProgressVerified,
        StatusNames.ProgressToBeReviewed => ProgressToBeReviewed,
        StatusNames.ProgressCancelled => ProgressCancelled,
        _ => 0
    };

    public static string? ProgressStatusName(int id) => id switch
    {
        ProgressSubmitted => StatusNames.ProgressSubmitted,
        ProgressInProgress => StatusNames.ProgressInProgress,
        ProgressCompleted => StatusNames.ProgressCompleted,
        ProgressVerified => StatusNames.ProgressVerified,
        ProgressToBeReviewed => StatusNames.ProgressToBeReviewed,
        ProgressCancelled => StatusNames.ProgressCancelled,
        _ => null
    };

    public static int ResultStatusId(string name) => name switch
    {
        StatusNames.ResultCaptured => ResultCaptured,
        StatusNames.ResultVerified => ResultVerified,
        StatusNames.ResultToBeReviewed => ResultToBeReviewed,
        _ => 0
    };

    public static string? ResultStatusName(int id) => id switch
    {
        ResultCaptured => StatusNames.ResultCaptured,
        ResultVerified => StatusNames.ResultVerified,
        ResultToBeReviewed => StatusNames.ResultToBeReviewed,
        _ => null
    };

    public static bool IsTerminalRequestStatus(int requestStatusId) =>
        requestStatusId is RequestReleased or RequestCancelled;

    public static bool IsCapturedProgress(int progressStatusId) =>
        progressStatusId is ProgressCompleted or ProgressVerified;

    public static bool IsCancelledProgress(int progressStatusId) =>
        progressStatusId == ProgressCancelled;

    public static bool IsStartedProgress(int progressStatusId) =>
        progressStatusId is ProgressInProgress or ProgressCompleted or ProgressVerified or ProgressToBeReviewed;
}

