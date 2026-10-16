using System;
using System.Collections.Generic;

namespace NMB_HlabSystem_Backend_.DTOs;

/// <summary>Payload for capturing a numeric assay result on a request item.</summary>
public class CaptureResultDto
{
    public int RequestItemId { get; set; }
    public string ResultData { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public string TechnicianName { get; set; } = string.Empty;
    public string? TechnicianExternalKey { get; set; }
}

/// <summary>Payload for peer approve / reject of a captured result.</summary>
public class VerifyResultDto
{
    public int TestResultId { get; set; }
    public string TechnicianName { get; set; } = string.Empty;
    public string? TechnicianExternalKey { get; set; }
    /// <summary>Required when rejecting.</summary>
    public string? ValidationNotes { get; set; }
}

/// <summary>Payload for re-capturing a result that was sent back for review.</summary>
public class RecaptureDto
{
    public int TestResultId { get; set; }
    public string NewResultData { get; set; } = string.Empty;
    public string? NewNotes { get; set; }
    public string TechnicianName { get; set; } = string.Empty;
    public string? TechnicianExternalKey { get; set; }
}

/// <summary>Payload for booking physical samples into the lab.</summary>
public class ConfirmReceiveDto
{
    public string RequestNumber { get; set; } = string.Empty;
    /// <summary>Comma-separated request-item id groups, one entry per physical container.</summary>
    public string[] IdGroups { get; set; } = Array.Empty<string>();
    public string[] Barcodes { get; set; } = Array.Empty<string>();
    public string TechnicianName { get; set; } = string.Empty;
    /// <summary>When false, a scanned barcode must match the one registered on the request.</summary>
    public bool AllowBarcodeCorrection { get; set; }
}

/// <summary>Standard success/error envelope for technician mutations.</summary>
public class BenchEquipmentDto
{
    public string Name { get; set; } = "";
    public string Purpose { get; set; } = "";
    public string ImageFileName { get; set; } = "";
}

public class SelectTestResultDto
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public string? ConfirmationId { get; set; }

    public static SelectTestResultDto Ok(string message, string? confirmationId = null) =>
        new() { Success = true, Message = message, ConfirmationId = confirmationId };

    public static SelectTestResultDto Fail(string message) =>
        new() { Success = false, Message = message };
}

/// <summary>Consumable stock snapshot for technician inventory views.</summary>
public class ConsumableStockDto
{
    public int ConsumableId { get; set; }
    public string ConsumableName { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public int QuantityInStock { get; set; }
    public int MinimumThreshold { get; set; }
    public bool IsLow => QuantityInStock <= MinimumThreshold;
}

/// <summary>Technician notification row.</summary>
public class NotificationDto
{
    public int NotificationId { get; set; }
    public string TechnicianUserId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string NotificationType { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public bool IsRead { get; set; }
    public int? RelatedRequestItemId { get; set; }
    public int? RelatedTestResultId { get; set; }
}

/// <summary>Verified-results delivery recorded for the requesting doctor.</summary>
public class DeliveryDto
{
    public string RequestNumber { get; set; } = string.Empty;
    public string PatientName { get; set; } = string.Empty;
    public string Recipient { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string AttachmentName { get; set; } = string.Empty;
    public byte[] Attachment { get; set; } = Array.Empty<byte>();
    public DateTime SentAt { get; set; }
    public string SentBy { get; set; } = string.Empty;
    public int TestCount { get; set; }
}

/// <summary>
/// Lab technician dashboard headline counts.
/// Named LabDashboardStatsDto because doctor portal already owns DashboardStatsDto in this namespace.
/// </summary>
public class LabDashboardStatsDto
{
    public int SelectedByTechnician { get; set; }
    public int WaitingToBeSelected { get; set; }
    public int AwaitingSampleReceipt { get; set; }
    public int WaitingToBeVerified { get; set; }
    public int WaitingToBeReviewed { get; set; }
    public int UrgentTests { get; set; }
    public int OverdueTests { get; set; }
    public int BlockedByStock { get; set; }
    public int UnreadNotificationCount { get; set; }
    public List<string> QualifiedTestTypes { get; set; } = new();
}


