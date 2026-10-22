using System;
using System.Collections.Generic;
using NMB_HlabSystem_Backend_.Doctor;
using NMB_HlabSystem_Backend_.DTOs;

namespace NMB_HlabSystem_Backend_.Services;

public interface IDoctorWorkflowService
{
    string DoctorName { get; set; }
    string DoctorRole { get; set; }
    string DoctorEmail { get; set; }
    string DoctorPhone { get; set; }
    string DoctorHpcsa { get; set; }
    string DoctorPractice { get; set; }
    string DoctorCity { get; set; }
    string DoctorPostalCode { get; set; }
    string DoctorInitials { get; }
    int CurrentDoctorId { get; }

    bool ChangePassword(string currentPassword, string newPassword);

    List<DocTestCategory> Categories { get; }
    List<DocTestType> TestTypes { get; }

    IReadOnlyList<string> ConditionNames { get; }
    IReadOnlyList<string> AllergyNames { get; }
    IReadOnlyList<string> MedicationNames { get; }

    IReadOnlyList<ClinicalCatalogueGroup> ConditionCatalogue { get; }
    IReadOnlyList<ClinicalCatalogueGroup> AllergyCatalogue { get; }
    IReadOnlyList<ClinicalCatalogueGroup> MedicationCatalogue { get; }

    DocPatient Nobody { get; }

    DocPatient PatientOf(int id);
    DocPatient? PatientOf(DocRequest r);
    string PatientNameOf(DocRequest r);
    void PrefetchPatientNames(IEnumerable<int> patientIds);
    DocTestType? TestTypeOf(int id);
    string CategoryNameOf(int categoryId);
    string CategoryOfTest(int testTypeId);
    DocRequest? RequestOf(int id);
    DocRequest? RequestOfForDoctor(int id, int? doctorId = null);
    bool IsKnownTestType(int testTypeId);
    bool IsKnownUrgency(string? urgency);
    bool BarcodeInUse(string barcode, int? exceptRequestId = null);
    IEnumerable<DocRequest> ForDoctor(int? doctorId = null);
    IEnumerable<DocPatient> AssignedPatients(int? doctorId = null);
    IEnumerable<DocPatient> SearchPatients(string query, int take = 20);
    DocPatient? FindPatientBySaId(string saIdOrPrefix);
    bool PatientEmailInUse(string email, int? exceptPatientId = null);
    bool PatientSaIdInUse(string saId, int? exceptPatientId = null);
    string TubeColourLabel(string? colour);
    IEnumerable<DocRequest> RequestsForPatient(int patientId);
    string NextRequestNumber();
    int NextPatientId();
    string RequestingDoctorName(DocRequest r);

    void WireRequestGraph(DocRequest r);
    DocRequest RegisterRequest(DocRequest r);
    DocRequest RegisterRequest(SubmitRequestDto dto);
    List<(string SampleType, string TubeColour, List<string> Tests)> RequiredSamples(IEnumerable<int> testTypeIds);
    List<SpecimenAllocation> AllocateSpecimens(IEnumerable<int> testTypeIds);
    List<(int TestTypeId, string TestName, string Category, string SampleType, string TubeColour)> SamplesPerTest(IEnumerable<int> testTypeIds);
    DocNotificationSnapshot GetNotificationSnapshot(DateTime? from = null, DateTime? to = null);
    void AcknowledgeAlerts(IEnumerable<string>? keys);
    DocRequest? LatestRequestForPatient(int patientId);
    HashSet<int> RecentTestTypeIds(int patientId);
    List<string> SuggestTests(DocPatient patient);
    List<DocAlert> Alerts(DateTime from, DateTime to, int? doctorId = null);
    IEnumerable<DocRequest> LabCancellations(int? doctorId = null);
    void Log(DocRequest r, string label, string? by = null, string? detail = null);
    void CancelItems(DocRequest r);
    void ApplyFlag(DocRequestItem item);
    DocPatient SavePatient(DocPatient patient);
    string? RequestConsent(int patientId);
    string? PrimaryDoctorName(int patientId);
    string RequestHistoryAccess(int patientId);
    List<DocAccessRequest> PendingHistoryApprovals();
    string DecideHistoryAccess(int requestId, bool grant);
    string? RetractConsentRequest(int patientId);
    List<DocSharedResult> SharedResults(int patientId);
    List<DocRestrictedResult> RestrictedResults(int patientId);
    DocRequest? CancelRequest(CancelRequestDto dto);
    DocRequest? ReleaseResults(ReleaseResultsDto dto);
    DashboardStatsDto GetDashboardStats();
}
