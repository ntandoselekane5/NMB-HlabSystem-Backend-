
namespace NMB_HlabSystem_Backend_.Models
{
    public interface ILabManagerService
    {
        IEnumerable<TestCategory> GetCategories(bool includeArchived = false);
        TestCategory? GetCategory(int id);
        TestCategory CreateCategory(string categoryName, string description);
        TestCategory? UpdateCategory(int id, string categoryName, string description);
        bool DeleteCategory(int id);
        bool RestoreCategory(int id);

        IEnumerable<TestType> GetTestTypes(bool includeArchived = false);
        TestType? GetTestType(int id);
        TestType CreateTestType(string testName, int categoryId, int sampleTypeId, string unitOfMeasurement, decimal minRange, decimal maxRange, int turnaroundTimeMinutes, IReadOnlyDictionary<int, int> consumableQuantities, IEnumerable<int> technicianIds, IEnumerable<int> equipmentIds, int? specimenViabilityMinutes, int? refrigeratedStabilityMinutes);
        TestType? UpdateTestType(int id, string testName, int categoryId, int sampleTypeId, string unitOfMeasurement, decimal minRange, decimal maxRange, int turnaroundTimeMinutes, IReadOnlyDictionary<int, int> consumableQuantities, IEnumerable<int> technicianIds, IEnumerable<int> equipmentIds, int? specimenViabilityMinutes, int? refrigeratedStabilityMinutes);
        bool DeleteTestType(int id);
        bool RestoreTestType(int id);

        IEnumerable<SampleType> GetSampleTypes(bool includeArchived = false);
        SampleType? GetSampleType(int id);
        SampleType CreateSampleType(string name, string description, string? tubeColour, int specimenViabilityMinutes, int refrigeratedStabilityMinutes);
        SampleType? UpdateSampleType(int id, string name, string description, string? tubeColour, int specimenViabilityMinutes, int refrigeratedStabilityMinutes);
        IEnumerable<BenchEquipment> GetBenchEquipment();
        bool DeleteSampleType(int id);
        bool RestoreSampleType(int id);

        IEnumerable<Consumable> GetConsumables(bool includeArchived = false);
        Consumable? GetConsumable(int id);
        Consumable CreateConsumable(string name, int reorderLevel, int quantityOnHand, int supplierId);
        Consumable? UpdateConsumable(int id, string name, int reorderLevel, int quantityOnHand, int supplierId);
        bool DeleteConsumable(int id);
        bool RestoreConsumable(int id);
        bool AdjustStock(int consumableId, int value, string mode);
        IEnumerable<Consumable> GetReorderAlerts();

        IEnumerable<Supplier> GetSuppliers(bool includeArchived = false);
        Supplier? GetSupplier(int id);
        Supplier CreateSupplier(string supplierName, string contactPerson, string emailAddress);
        Supplier? UpdateSupplier(int id, string supplierName, string contactPerson, string emailAddress);
        bool DeleteSupplier(int id);
        bool RestoreSupplier(int id);

        IEnumerable<Order> GetOrders();
        Order? GetOrder(int id);
        Order CreateOrder(int supplierId, IEnumerable<(int ConsumableId, int Quantity)> items, string? orderNumber = null);
        bool DeleteOrder(int id);
        bool ReceiveOrder(int orderId);
        bool ReceiveOrderItem(int orderId, int orderItemId);
        bool CancelOrder(int orderId, string reason);
        bool CancelOrderItem(int orderId, int orderItemId, string reason);

        IEnumerable<DoctorUser> GetDoctors(bool includeArchived = false);
        DoctorUser? GetDoctor(int id);
        DoctorUser? CreateDoctor(string name, string surname, string hpcsaNumber, string specialty, string emailAddress, string contactNumber);
        DoctorUser? UpdateDoctor(int id, string name, string surname, string hpcsaNumber, string specialty, string emailAddress, string contactNumber);
        bool DeleteDoctor(int id);
        bool RestoreDoctor(int id);

        IEnumerable<LabTechnicianUser> GetLabTechnicians(bool includeArchived = false);
        LabTechnicianUser? GetLabTechnician(int id);
        LabTechnicianUser CreateLabTechnician(string name, string surname, string southAfricanIdNumber, string employeeNumber, string emailAddress, string contactNumber, IEnumerable<int> assignedTestTypeIds);
        LabTechnicianUser? UpdateLabTechnician(int id, string name, string surname, string southAfricanIdNumber, string employeeNumber, string emailAddress, string contactNumber, IEnumerable<int> assignedTestTypeIds);
        bool DeleteLabTechnician(int id);
        bool RestoreLabTechnician(int id);

        IEnumerable<ReportRow> GetReports(DateTime startDate, DateTime endDate);
        void PopulateReport(ReportsViewModel model);
        byte[] GenerateReportPdf(DateTime startDate, DateTime endDate);
    }
}
