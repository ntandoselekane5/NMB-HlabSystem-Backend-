using System.Collections.Generic;

namespace NMB_HlabSystem_Backend_.DTOs;

/// <summary>Payload for submitting a new lab test request from the doctor portal.</summary>
public class SubmitRequestDto
{
    public int PatientId { get; set; }
    public string Urgency { get; set; } = "Routine";
    public string? Notes { get; set; }
    public List<int> TestTypeIds { get; set; } = new();
    public List<string> SampleBarcodes { get; set; } = new();
}

/// <summary>Payload for cancelling an in-flight request.</summary>
public class CancelRequestDto
{
    public int RequestId { get; set; }
    public string CancellationReason { get; set; } = string.Empty;
}

/// <summary>Payload for releasing completed results to the patient.</summary>
public class ReleaseResultsDto
{
    public int RequestId { get; set; }
    public string? ReleaseMode { get; set; }
    public string? Note { get; set; }
    public DateTime? AppointmentAt { get; set; }

    /// <summary>Doctor confirmed they discussed abnormal findings with the patient before e-mailing them.</summary>
    public bool ConsultationConfirmed { get; set; }

    /// <summary>Verified tests to include. Empty means every verified test that has not been sent yet.</summary>
    public List<int> RequestItemIds { get; set; } = new();
}

/// <summary>Dashboard headline counts for the doctor overview.</summary>
public class DashboardStatsDto
{
    public int SubmittedToday { get; set; }
    public int InLab { get; set; }
    public int AwaitingRelease { get; set; }
    public int AlertCount { get; set; }
}
