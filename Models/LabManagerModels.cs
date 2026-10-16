using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NMB_HlabSystem_Backend_.Models
{
    public class TestCategory
    {
        public int Id { get; set; }
        public string CategoryName { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;

        public ICollection<TestType> TestTypes { get; set; } = new List<TestType>();
    }

    public class TestType
    {
        public int Id { get; set; }
        public string TestName { get; set; } = string.Empty;

        public int CategoryId { get; set; }
        public TestCategory Category { get; set; } = null!;

        public int SampleTypeId { get; set; }
        public SampleType SampleType { get; set; } = null!;

        public string UnitOfMeasurement { get; set; } = string.Empty;
        public decimal NormalRangeMin { get; set; }
        public decimal NormalRangeMax { get; set; }
        public int TurnaroundTimeMinutes { get; set; }

        /// <summary>Shorter window than the sample type, when this assay expires sooner. Blank uses the sample type.</summary>
        public int? SpecimenViabilityMinutes { get; set; }

        /// <summary>Shorter refrigerated window than the sample type, when this assay expires sooner.</summary>
        public int? RefrigeratedStabilityMinutes { get; set; }

        public bool IsActive { get; set; } = true;

        /// <summary>Set when the parent category was archived, so restore can bring these tests back.</summary>
        public bool ArchivedWithCategory { get; set; }

        // Filled for edit forms / details views (not stored)
        [NotMapped]
        public string SampleTypeName { get; set; } = string.Empty;
        [NotMapped]
        public List<int> ConsumableIds { get; set; } = new();
        [NotMapped]
        public Dictionary<int, int> ConsumableQuantities { get; set; } = new();
        [NotMapped]
        public List<int> TechnicianIds { get; set; } = new();
        [NotMapped]
        public List<int> BenchEquipmentIds { get; set; } = new();

        public ICollection<Consumable> Consumables { get; set; } = new List<Consumable>();
        public ICollection<LabTechnicianProfile> Technicians { get; set; } = new List<LabTechnicianProfile>();
        public ICollection<BenchEquipment> BenchEquipment { get; set; } = new List<BenchEquipment>();
    }

    public class SampleType
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;

        [MaxLength(40)]
        public string? TubeColour { get; set; }

        /// <summary>How long the specimen stays suitable after it is booked in.</summary>
        public int SpecimenViabilityMinutes { get; set; }

        /// <summary>How long the specimen stays suitable while refrigerated.</summary>
        public int RefrigeratedStabilityMinutes { get; set; }

        public ICollection<TestType> TestTypes { get; set; } = new List<TestType>();
    }

    /// <summary>Bench equipment the lab manager assigns to a test. Technicians only see the list.</summary>
    public class BenchEquipment
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Purpose { get; set; } = string.Empty;
        public string ImageFileName { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;

        public ICollection<TestType> TestTypes { get; set; } = new List<TestType>();
    }

    public class TestTypeEquipment
    {
        public int TestTypesId { get; set; }
        public TestType TestType { get; set; } = null!;

        public int BenchEquipmentsId { get; set; }
        public BenchEquipment BenchEquipment { get; set; } = null!;
    }

    /// <summary>How many of a consumable one test type uses. Stored in the existing ConsumableTestType link.</summary>
    public class TestTypeConsumable
    {
        public int TestTypesId { get; set; }
        public TestType TestType { get; set; } = null!;

        public int ConsumablesId { get; set; }
        public Consumable Consumable { get; set; } = null!;

        public int Quantity { get; set; } = 1;
    }

    public class Consumable
    {
        public int Id { get; set; }
        public string ConsumableName { get; set; } = string.Empty;
        public int ReorderLevel { get; set; }
        public int QuantityOnHand { get; set; }
        public bool IsActive { get; set; } = true;

        public int SupplierId { get; set; }
        public Supplier Supplier { get; set; } = null!;

        [NotMapped]
        public string SupplierName { get; set; } = string.Empty;

        public ICollection<TestType> TestTypes { get; set; } = new List<TestType>();
    }

    public class Supplier
    {
        public int Id { get; set; }
        public string SupplierName { get; set; } = string.Empty;
        public string ContactPerson { get; set; } = string.Empty;
        public string EmailAddress { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;

        public ICollection<Consumable> Consumables { get; set; } = new List<Consumable>();
    }

    public class Order
    {
        public int Id { get; set; }
        public string OrderNumber { get; set; } = string.Empty;

        // Foreign Key
        public int SupplierId { get; set; }
        public Supplier Supplier { get; set; } = null!;

        public DateTime OrderDate { get; set; } = DateTime.Today;
        public string Status { get; set; } = "Ordered";
        public string? CancellationReason { get; set; }
        public DateTime? DateCancelled { get; set; }
        public DateTime? DateCompleted { get; set; }
        public bool IsActive { get; set; } = true;

        // Real SQL Relationship
        public ICollection<OrderItem> Items { get; set; } = new List<OrderItem>();
    }

    public class OrderItem
    {
        public int Id { get; set; }

        // Foreign Keys
        public int OrderId { get; set; }
        public Order Order { get; set; } = null!;

        public int ConsumableId { get; set; }
        public Consumable Consumable { get; set; } = null!;

        public int QuantityOrdered { get; set; }
        public string Status { get; set; } = "Ordered";
        public string? CancellationReason { get; set; }
        public DateTime? DateReceived { get; set; }
        public DateTime? DateCancelled { get; set; }
    }


    // ========================================================
    // DATA TRANSFER OBJECTS (DTOs) & VIEW MODELS
    // (These are not saved directly to the database as tables)
    // ========================================================

    public class DoctorUser
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Surname { get; set; } = string.Empty;
        public string HpcsaNumber { get; set; } = string.Empty;
        public string Specialty { get; set; } = string.Empty;
        public string EmailAddress { get; set; } = string.Empty;
        public string ContactNumber { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public bool MustChangePassword { get; set; } = true;
    }

    public class LabTechnicianUser
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Surname { get; set; } = string.Empty;
        public string SouthAfricanIdNumber { get; set; } = string.Empty;
        public string EmployeeNumber { get; set; } = string.Empty;
        public string EmailAddress { get; set; } = string.Empty;
        public string ContactNumber { get; set; } = string.Empty;
        public string LabDepartment { get; set; } = string.Empty;
        public string Shift { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public bool MustChangePassword { get; set; } = true;
        public List<int> AssignedTestTypeIds { get; set; } = new();
    }

    public class TestPerformanceRecord
    {
        public int Id { get; set; }
        public int CategoryId { get; set; }
        public int TestTypeId { get; set; }
        public DateTime PerformedOn { get; set; }
    }

    public class ReportRow
    {
        public string CategoryName { get; set; } = string.Empty;
        public int TotalTestsPerformed { get; set; }
    }

    public class StockAdjustmentViewModel
    {
        [Required]
        public int ConsumableId { get; set; }
        [Required]
        public int AdjustmentValue { get; set; }
        public string AdjustmentMode { get; set; } = "increase";
    }

    public class ReportsViewModel
    {
        public DateTime StartDate { get; set; } = DateTime.Today.AddDays(-30);
        public DateTime EndDate { get; set; } = DateTime.Today;
        public List<ReportRow> ReportRows { get; set; } = new();
    }
}