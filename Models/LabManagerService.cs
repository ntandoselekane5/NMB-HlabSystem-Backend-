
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

        IEnumerable<TestType> GetTestTypes();
        TestType? GetTestType(int id);
        TestType CreateTestType(string testName, int categoryId, int sampleTypeId, string unitOfMeasurement, decimal minRange, decimal maxRange, int turnaroundTimeMinutes, IReadOnlyDictionary<int, int> consumableQuantities, IEnumerable<int> technicianIds, IEnumerable<int> equipmentIds, int? specimenViabilityMinutes, int? refrigeratedStabilityMinutes);
        TestType? UpdateTestType(int id, string testName, int categoryId, int sampleTypeId, string unitOfMeasurement, decimal minRange, decimal maxRange, int turnaroundTimeMinutes, IReadOnlyDictionary<int, int> consumableQuantities, IEnumerable<int> technicianIds, IEnumerable<int> equipmentIds, int? specimenViabilityMinutes, int? refrigeratedStabilityMinutes);
        bool DeleteTestType(int id);

        IEnumerable<SampleType> GetSampleTypes();
        SampleType? GetSampleType(int id);
        SampleType CreateSampleType(string name, string description, string? tubeColour, int specimenViabilityMinutes, int refrigeratedStabilityMinutes);
        SampleType? UpdateSampleType(int id, string name, string description, string? tubeColour, int specimenViabilityMinutes, int refrigeratedStabilityMinutes);
        IEnumerable<BenchEquipment> GetBenchEquipment();
        bool DeleteSampleType(int id);

        IEnumerable<Consumable> GetConsumables();
        Consumable? GetConsumable(int id);
        Consumable CreateConsumable(string name, int reorderLevel, int quantityOnHand, int supplierId);
        Consumable? UpdateConsumable(int id, string name, int reorderLevel, int quantityOnHand, int supplierId);
        bool DeleteConsumable(int id);
        bool AdjustStock(int consumableId, int value, string mode);
        IEnumerable<Consumable> GetReorderAlerts();

        IEnumerable<Supplier> GetSuppliers();
        Supplier? GetSupplier(int id);
        Supplier CreateSupplier(string supplierName, string contactPerson, string emailAddress);
        Supplier? UpdateSupplier(int id, string supplierName, string contactPerson, string emailAddress);
        bool DeleteSupplier(int id);

        IEnumerable<Order> GetOrders();
        Order? GetOrder(int id);
        Order CreateOrder(int supplierId, IEnumerable<(int ConsumableId, int Quantity)> items, string? orderNumber = null);
        bool DeleteOrder(int id);
        bool ReceiveOrder(int orderId);
        bool ReceiveOrderItem(int orderId, int orderItemId);
        bool CancelOrder(int orderId, string reason);
        bool CancelOrderItem(int orderId, int orderItemId, string reason);

        IEnumerable<DoctorUser> GetDoctors();
        DoctorUser? GetDoctor(int id);
        DoctorUser? CreateDoctor(string name, string surname, string hpcsaNumber, string specialty, string emailAddress, string contactNumber);
        DoctorUser? UpdateDoctor(int id, string name, string surname, string hpcsaNumber, string specialty, string emailAddress, string contactNumber);
        bool DeleteDoctor(int id);

        IEnumerable<LabTechnicianUser> GetLabTechnicians();
        LabTechnicianUser? GetLabTechnician(int id);
        LabTechnicianUser CreateLabTechnician(string name, string surname, string southAfricanIdNumber, string employeeNumber, string emailAddress, string contactNumber, IEnumerable<int> assignedTestTypeIds);
        LabTechnicianUser? UpdateLabTechnician(int id, string name, string surname, string southAfricanIdNumber, string employeeNumber, string emailAddress, string contactNumber, IEnumerable<int> assignedTestTypeIds);
        bool DeleteLabTechnician(int id);

        IEnumerable<ReportRow> GetReports(DateTime startDate, DateTime endDate);
        void PopulateReport(ReportsViewModel model);
        byte[] GenerateReportPdf(DateTime startDate, DateTime endDate);
    }
}
