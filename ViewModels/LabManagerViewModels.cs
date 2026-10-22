using NMB_HlabSystem_Backend_.Models;
using System.ComponentModel.DataAnnotations;
namespace NMB_HlabSystem_Backend_.ViewModels
{
    public class TestTypeDetailsViewModel
    {
        public int Id { get; set; }
        public string TestName { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public string SampleTypeName { get; set; } = string.Empty;
        public string UnitOfMeasurement { get; set; } = string.Empty;
        public decimal NormalRangeMin { get; set; }
        public decimal NormalRangeMax { get; set; }
        public int TurnaroundTimeMinutes { get; set; }
        public bool IsActive { get; set; } = true;
        public List<string> ConsumableNames { get; set; } = new();
        public List<string> TechnicianNames { get; set; } = new();
        public List<string> EquipmentNames { get; set; } = new();
    }
    public class CheckboxItemViewModel
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public bool IsSelected { get; set; }
        public int Quantity { get; set; } = 1;
    }
    public class EditTestTypeViewModel
    {
        public int Id { get; set; }
        public string TestName { get; set; } = string.Empty;
        public int CategoryId { get; set; }
        public int SampleTypeId { get; set; }
        public string UnitOfMeasurement { get; set; } = string.Empty;
        public decimal NormalRangeMin { get; set; }
        public decimal NormalRangeMax { get; set; }
        public int TurnaroundTimeMinutes { get; set; }
        public List<TestCategory> AvailableCategories { get; set; } = new();
        public List<SampleType> AvailableSampleTypes { get; set; } = new();
        public List<CheckboxItemViewModel> AvailableConsumables { get; set; } = new();
        public List<CheckboxItemViewModel> AvailableTechnicians { get; set; } = new();
        public List<CheckboxItemViewModel> AvailableEquipment { get; set; } = new();
        public int? SpecimenViabilityMinutes { get; set; }
        public int? RefrigeratedStabilityMinutes { get; set; }
    }
    public class DeleteTestTypeViewModel
    {
        public int Id { get; set; }
        public string TestName { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public string SampleTypeName { get; set; } = string.Empty;
        public int TurnaroundTimeMinutes { get; set; }
    }
    public class DeleteConsumableViewModel
    {
        public int Id { get; set; }
        public string ConsumableName { get; set; } = string.Empty;
        public string SupplierName { get; set; } = string.Empty;
        public int ReorderLevel { get; set; }
        public int QuantityOnHand { get; set; }
    }
    public class TechnicianDetailsViewModel
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Surname { get; set; } = string.Empty;
        public string SouthAfricanIdNumber { get; set; } = string.Empty;
        public string EmployeeNumber { get; set; } = string.Empty;
        public string EmailAddress { get; set; } = string.Empty;
        public string ContactNumber { get; set; } = string.Empty;
        public List<string> AssociatedTests { get; set; } = new();
    }
}
