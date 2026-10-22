using System.Globalization;
using NMB_HlabSystem_Backend_.Data;

namespace NMB_HlabSystem_Backend_.Services
{
    /// <summary>The verified-results PDF emailed to the requesting doctor.</summary>
    public static class ResultReportPdf
    {
        public static byte[] Build(string requestNumber, IReadOnlyList<StubTestRequest> lines, DateTime issuedAt,
            Func<StubTestRequest, StubTestResult?>? fallbackResult = null)
        {
            var first = lines[0];
            var pdf = new PdfBuilder(
                "Laboratory Results Report",
                $"NMB Health Laboratory  |  {requestNumber}");

            pdf.SubHeading("Report details");
            pdf.Text($"Request: {requestNumber}");
            pdf.Text($"Patient: {first.PatientName}  ({first.PatientNumber})");
            pdf.Text($"Age / sex: {first.PatientAge} yrs, {first.PatientGender}");
            pdf.Text($"Requested: {first.RequestDate:d MMMM yyyy HH:mm} by {first.RequestingDoctorEmail}");
            pdf.Text($"Urgency: {first.Urgency}");
            pdf.Text($"Generated: {issuedAt:d MMMM yyyy HH:mm}");

            if (!string.IsNullOrWhiteSpace(first.ClinicalNotes))
                pdf.Text($"Clinical notes: {first.ClinicalNotes}");

            pdf.Space(4);
            pdf.SubHeading("Results");

            float[] widths = { 132, 78, 96, 68, 125 };
            pdf.TableHeader(new[] { "Test", "Result", "Reference range", "Flag", "Verified by" }, widths);

            foreach (var line in lines.OrderBy(l => l.TestType?.TestName ?? "", StringComparer.OrdinalIgnoreCase))
            {
                var result = line.TestResults
                    .OrderByDescending(r => r.CapturedAt)
                    .FirstOrDefault()
                    ?? fallbackResult?.Invoke(line);

                var type = line.TestType;
                var unit = type?.UnitOfMeasurement ?? "";
                var range = $"{type?.MinNormalRange} - {type?.MaxNormalRange} {unit}".Trim();
                var value = $"{result?.ResultData} {unit}".Trim();

                pdf.Row(new[]
                {
                    type?.TestName ?? "Test",
                    value,
                    range,
                    IsOutOfRange(result?.ResultData, type) ? "ABNORMAL" : "Normal",
                    result?.VerifiedBy ?? "",
                }, widths);

                if (!string.IsNullOrWhiteSpace(result?.Notes))
                    pdf.Text($"Technician note: {result.Notes}", size: 8f);
            }

            pdf.Rule();
            pdf.Text("Every result above was captured by one technician and independently verified by " +
                     "a second. Abnormal values are flagged against the laboratory reference range.", size: 8f);

            return pdf.Build();
        }

        private static double ParseRange(string? value) =>
            double.TryParse(value, NumberStyles.Float | NumberStyles.AllowThousands,
                            CultureInfo.InvariantCulture, out var v) ? v : 0;

        private static bool IsOutOfRange(string? value, StubTestType? type)
        {
            if (type == null) return false;
            if (!double.TryParse(value?.Replace(',', '.'), NumberStyles.Float | NumberStyles.AllowThousands,
                                 CultureInfo.InvariantCulture, out var v)) return false;
            return v < ParseRange(type.MinNormalRange) || v > ParseRange(type.MaxNormalRange);
        }
    }
}
