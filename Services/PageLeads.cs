namespace NMB_HlabSystem_Backend_.Services;

/// <summary>
/// One-line description shown under the top-bar title. Keyed by controller and action
/// so every full page gets a lead without repeating the title.
/// </summary>
public static class PageLeads
{
    public static string? For(string? controller, string? action)
    {
        if (string.IsNullOrEmpty(action))
            return null;

        if (!string.IsNullOrEmpty(controller)
            && Leads.TryGetValue($"{controller}.{action}", out var specific))
            return specific;

        return Shared.TryGetValue(action, out var shared) ? shared : null;
    }

    private static readonly Dictionary<string, string> Shared = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ProfileSettings"] = "Update your name, contact details, and password.",
    };

    private static readonly Dictionary<string, string> Leads = new(StringComparer.OrdinalIgnoreCase)
    {
        // Doctor
        ["Doctor.Dashboard"] = "Today’s requests, results that need you, and anything abnormal.",
        ["Doctor.Patients"] = "Open a row to request a test, or the name to update the record.",
        ["Doctor.PatientDetail"] = "Clinical background, results, and the full request history.",
        ["Doctor.CreateRequest"] = "Choose tests. Each selected test gets its own sample and barcode, even in the same category.",
        ["Doctor.Requests"] = "Follow each request from submission through the laboratory.",
        ["Doctor.Results"] = "Verified results ready to review and release to the patient.",
        ["Doctor.Alerts"] = "Abnormal and critical results on requests you ordered.",
        ["Doctor.Reports"] = "Requests in a date range, grouped by test category.",
        ["Doctor.ResultReport"] = "Printable laboratory report for this request.",
        ["Doctor.RequestReport"] = "Printable summary of requests in the chosen period.",
        ["Doctor.PreviousTests"] = "Earlier requests for this patient, with their progress.",

        // Patient
        ["Patient.Dashboard"] = "Your latest results, open requests, and consent status.",
        ["Patient.Profile"] = "The contact details and identity information the laboratory holds.",
        ["Patient.MedicalHistory"] = "Conditions, allergies, and medications on your record.",
        ["Patient.TestRequests"] = "Requests placed for you, and where each one stands.",
        ["Patient.ViewResult"] = "The laboratory report released for this request.",
        ["Patient.Consent"] = "Doctors who may see your results, and requests waiting on you.",
        ["Patient.Reports"] = "Your results for a date range, ready to print.",

        // Admin
        ["Admin.Dashboard"] = "Users, the catalogue, and activity across the laboratory.",
        ["Admin.Users"] = "Every account, and whether it can sign in.",
        ["Admin.CreateUser"] = "Add a doctor, technician, manager, or administrator.",
        ["Admin.EditUser"] = "Update this account’s name, role, and access.",
        ["Admin.Categories"] = "Groups used for conditions, allergies, and medications.",
        ["Admin.CreateCategory"] = "Add a group to the clinical catalogue.",
        ["Admin.EditCategory"] = "Rename this group or move it in the catalogue.",
        ["Admin.TestCategories"] = "The test catalogue doctors order from.",
        ["Admin.TestRequests"] = "Every request in the laboratory, across all doctors.",
        ["Admin.Medications"] = "Medicines that can be recorded on a patient.",
        ["Admin.CreateMedication"] = "Add a medicine to the clinical catalogue.",
        ["Admin.EditMedication"] = "Update this medicine’s name or group.",
        ["Admin.Conditions"] = "Conditions that can be recorded on a patient.",
        ["Admin.CreateCondition"] = "Add a condition to the clinical catalogue.",
        ["Admin.EditCondition"] = "Update this condition’s name or group.",
        ["Admin.Allergies"] = "Allergies that can be recorded on a patient.",
        ["Admin.CreateAllergy"] = "Add an allergy to the clinical catalogue.",
        ["Admin.EditAllergy"] = "Update this allergy’s name or group.",
        ["Admin.Notifications"] = "Messages for administrators.",
        ["Admin.Reports"] = "Laboratory activity for a date range.",
        ["Admin.AuditLog"] = "Who changed what, and when.",

        // Lab technician
        ["LabTechnician.Dashboard"] = "Samples waiting, work in progress, and results to verify.",
        ["LabTechnician.ReceiveSamples"] = "Requests whose samples have not been received yet.",
        ["LabTechnician.WaitingSelection"] = "Received samples that still need a technician.",
        ["LabTechnician.ReceiveSampleDetails"] = "Check the tubes, then accept this request into the lab.",
        ["LabTechnician.SelectTestConfirm"] = "Confirm you are taking this request onto your workload.",
        ["LabTechnician.SelectedTests"] = "Requests you have taken and are working on.",
        ["LabTechnician.UrgentTests"] = "STAT and urgent requests that are still open.",
        ["LabTechnician.OverdueTests"] = "Requests that have passed their turnaround time.",
        ["LabTechnician.NearingLimit"] = "Requests with little time left before they miss their deadline.",
        ["LabTechnician.TestRequests"] = "Every request currently with the laboratory.",
        ["LabTechnician.Tasks"] = "Open requests on your workload.",
        ["LabTechnician.TestResults"] = "Results you have captured.",
        ["LabTechnician.VerifyTests"] = "Captured results waiting for a second technician.",
        ["LabTechnician.ReviewTests"] = "Results sent back for you to correct.",
        ["LabTechnician.CaptureResultForm"] = "Enter the values for this request.",
        ["LabTechnician.VerifyResultForm"] = "Check another technician’s result before it is released.",
        ["LabTechnician.RejectionHistory"] = "Why this result was sent back.",
        ["LabTechnician.Reports"] = "Your completed work for a date range.",
        ["LabTechnician.ProductivityReport"] = "How much you completed in the chosen period.",
        ["LabTechnician.SentResults"] = "Results already released to the ordering doctor.",
        ["LabTechnician.Notifications"] = "Updates on the requests and results you are handling.",
        ["LabTechnician.ConsumableInventory"] = "Stock the bench uses for each test.",
        ["LabTechnician.RequiredConsumables"] = "What this test uses from the store.",
        ["LabTechnician.RejectedForRecapture"] = "Results sent back that need to be entered again.",
        ["LabTechnician.RecaptureForm"] = "Correct this result and send it for verification again.",
        ["LabTechnician.FilteredTests"] = "Search requests by patient, urgency, or status.",

        // Lab manager
        ["LabManager.Dashboard"] = "Stock, orders, staff, and the test catalogue.",
        ["LabManager.Consumables"] = "Items the laboratory keeps in stock.",
        ["LabManager.ConsumableDetails"] = "Stock level, supplier, and how this item is used.",
        ["LabManager.CreateConsumable"] = "Add an item to the laboratory store.",
        ["LabManager.EditConsumable"] = "Update this item’s name, supplier, or reorder level.",
        ["LabManager.DeleteConsumable"] = "Remove this item from the store.",
        ["LabManager.TestTypes"] = "Individual tests doctors can order.",
        ["LabManager.TestTypeDetails"] = "Sample, turnaround, and consumables for this test.",
        ["LabManager.CreateTestType"] = "Add a test to the catalogue.",
        ["LabManager.EditTestType"] = "Update this test’s sample, tube, or turnaround.",
        ["LabManager.DeleteTestType"] = "Remove this test from the catalogue.",
        ["LabManager.TestCategories"] = "Panels that group related tests.",
        ["LabManager.TestCategoryDetails"] = "Tests that belong to this panel.",
        ["LabManager.CreateTestCategory"] = "Add a panel to the catalogue.",
        ["LabManager.EditTestCategory"] = "Rename this panel.",
        ["LabManager.DeleteTestCategory"] = "Remove this panel from the catalogue.",
        ["LabManager.Suppliers"] = "Companies the laboratory orders stock from.",
        ["LabManager.SupplierDetails"] = "Contact details and what this supplier provides.",
        ["LabManager.CreateSupplier"] = "Add a company the laboratory orders from.",
        ["LabManager.EditSupplier"] = "Update this supplier’s contact details.",
        ["LabManager.DeleteSupplier"] = "Remove this supplier.",
        ["LabManager.Doctors"] = "Doctors who can order tests.",
        ["LabManager.DoctorDetails"] = "This doctor’s contact details and account.",
        ["LabManager.CreateDoctor"] = "Add a doctor who can order tests.",
        ["LabManager.EditDoctor"] = "Update this doctor’s details.",
        ["LabManager.DeleteDoctor"] = "Remove this doctor’s account.",
        ["LabManager.LabTechnicians"] = "Technicians who receive samples and capture results.",
        ["LabManager.LabTechnicianDetails"] = "This technician’s contact details and account.",
        ["LabManager.CreateLabTechnician"] = "Add a technician to the laboratory.",
        ["LabManager.EditLabTechnician"] = "Update this technician’s details.",
        ["LabManager.DeleteLabTechnician"] = "Remove this technician’s account.",
        ["LabManager.SampleTypes"] = "Specimen types and the tubes they are collected in.",
        ["LabManager.SampleTypeDetails"] = "How this specimen is collected and labelled.",
        ["LabManager.CreateSampleType"] = "Add a specimen type.",
        ["LabManager.EditSampleType"] = "Update this specimen type.",
        ["LabManager.DeleteSampleType"] = "Remove this specimen type.",
        ["LabManager.Orders"] = "Stock orders placed with suppliers.",
        ["LabManager.OrderDetails"] = "Lines on this order, and what has been received.",
        ["LabManager.CreateOrder"] = "Order stock from a supplier.",
        ["LabManager.ReorderAlerts"] = "Items at or below their reorder level.",
        ["LabManager.Reports"] = "Orders, stock, and usage for a date range.",
    };
}
