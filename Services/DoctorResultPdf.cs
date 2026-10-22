using System.Globalization;
using NMB_HlabSystem_Backend_.Doctor;

namespace NMB_HlabSystem_Backend_.Services
{
    /// <summary>The results PDF a doctor downloads or e-mails to the patient.</summary>
    public static class DoctorResultPdf
    {
        public static string FileName(DocRequest request) => $"Results-{request.RequestNumber}.pdf";

        public static byte[] Build(DocRequest request, DocPatient patient, string doctorName,
            Func<int, DocTestType?> testTypeOf, string? note = null)
        {
            var pdf = new PdfBuilder(
                "Laboratory Results Report",
                $"NMB Health Laboratory  |  {request.RequestNumber}");

            pdf.SubHeading("Report details");
            pdf.Text($"Request: {request.RequestNumber}");
            pdf.Text($"Patient: {patient.FullName}");
            pdf.Text($"SA ID: {patient.SaIdNumber}    Age: {patient.Age}");
            pdf.Text($"Requested: {request.RequestDate:d MMMM yyyy HH:mm} by {doctorName}");
            pdf.Text($"Urgency: {Urgency.Label(request.UrgencyLevel)}");
            pdf.Text($"Generated: {DateTime.Now:d MMMM yyyy HH:mm}");
            if (!string.IsNullOrWhiteSpace(request.ClinicalNotes))
                pdf.Text($"Clinical notes: {request.ClinicalNotes}");

            pdf.Space(4);
            pdf.SubHeading("Results");

            float[] widths = { 140, 80, 100, 60, 119 };
            pdf.TableHeader(new[] { "Test", "Result", "Reference range", "Flag", "Verified by" }, widths);

            foreach (var item in request.Items.OrderBy(i => testTypeOf(i.TestTypeId)?.TestName ?? "", StringComparer.OrdinalIgnoreCase))
            {
                var type = testTypeOf(item.TestTypeId);
                var unit = type?.Unit ?? "";
                var range = type == null
                    ? ""
                    : $"{type.RefLow.ToString("0.##", CultureInfo.InvariantCulture)} - " +
                      $"{type.RefHigh.ToString("0.##", CultureInfo.InvariantCulture)} {unit}".Trim();
                var verified = item.Status == ItemStatus.Verified && item.HasResult;

                pdf.Row(new[]
                {
                    type?.TestName ?? "Test",
                    verified ? $"{item.ResultValue} {unit}".Trim() : "Pending",
                    range,
                    !verified ? "" : item.IsAbnormal ? $"ABNORMAL {item.Flag}".Trim() : "Normal",
                    verified ? item.VerifiedBy ?? "" : "",
                }, widths, bold: verified && item.IsAbnormal);

                if (verified && !string.IsNullOrWhiteSpace(item.TechnicianNotes))
                    pdf.Text($"Technician note: {item.TechnicianNotes}", size: 8f);
            }

            if (!string.IsNullOrWhiteSpace(note))
            {
                pdf.Space(4);
                pdf.SubHeading("Note from the doctor");
                pdf.Text(note);
            }

            pdf.Rule();
            pdf.Text("Every result was captured by one technician and independently verified by a second. " +
                     "Abnormal values are flagged against the laboratory reference range.", size: 8f);

            return pdf.Build();
        }
    }
}
