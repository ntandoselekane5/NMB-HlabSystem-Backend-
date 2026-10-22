using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NMB_HlabSystem_Backend_.Data;
using NMB_HlabSystem_Backend_.Models;
using NMB_HlabSystem_Backend_.Utilities;
using NMB_HlabSystem_Backend_.Validation;


namespace NMB_HlabSystem_Backend_.Services
{
    public class LabManagerDbService : ILabManagerService
    {
        private readonly ApplicationDbContext _db;
        private readonly IEmailService _email;
        private readonly PasswordHasher<User> _hasher = new();

        public LabManagerDbService(ApplicationDbContext db, IEmailService email)
        {
            _db = db;
            _email = email;
        }

        public IEnumerable<TestCategory> GetCategories(bool includeArchived = false) =>
            _db.TestCategories
                .Include(c => c.TestTypes)
                .Where(c => includeArchived || c.IsActive)
                .OrderByDescending(c => c.IsActive)
                .ThenBy(c => c.CategoryName)
                .ToList();

        public TestCategory? GetCategory(int id) =>
            _db.TestCategories.Include(c => c.TestTypes).FirstOrDefault(c => c.Id == id);

        public TestCategory CreateCategory(string categoryName, string description)
        {
            categoryName = Label(categoryName, "Category name");
            description = Cap(description, 500, "Description");
            if (_db.TestCategories.Any(x => x.IsActive && x.CategoryName == categoryName))
                throw new InvalidOperationException("A category with that name already exists.");

            var category = new TestCategory { CategoryName = categoryName, Description = description, IsActive = true };
            _db.TestCategories.Add(category);
            _db.SaveChanges();
            return category;
        }

        public TestCategory? UpdateCategory(int id, string categoryName, string description)
        {
            var category = _db.TestCategories.FirstOrDefault(c => c.Id == id);
            if (category == null) return null;
            categoryName = Label(categoryName, "Category name");
            description = Cap(description, 500, "Description");

            if (_db.TestCategories.Any(x => x.IsActive && x.Id != id && x.CategoryName == categoryName))
                throw new InvalidOperationException("A category with that name already exists.");

            category.CategoryName = categoryName;
            category.Description = description;
            _db.SaveChanges();
            return category;
        }

        public bool DeleteCategory(int id)
        {
            var category = _db.TestCategories.Include(c => c.TestTypes).FirstOrDefault(c => c.Id == id);
            if (category == null || !category.IsActive) return false;

            foreach (var test in category.TestTypes.Where(t => t.IsActive))
            {
                test.IsActive = false;
                test.ArchivedWithCategory = true;
            }

            category.IsActive = false;
            _db.SaveChanges();
            return true;
        }

        public bool RestoreCategory(int id)
        {
            var category = _db.TestCategories.Include(c => c.TestTypes).FirstOrDefault(c => c.Id == id);
            if (category == null || category.IsActive) return false;

            category.IsActive = true;
            foreach (var test in category.TestTypes.Where(t => t.ArchivedWithCategory))
            {
                test.IsActive = true;
                test.ArchivedWithCategory = false;
            }

            _db.SaveChanges();
            return true;
        }
        public IEnumerable<SampleType> GetSampleTypes(bool includeArchived = false) =>
            _db.SampleTypes
                .Where(s => includeArchived || s.IsActive)
                .OrderByDescending(s => s.IsActive)
                .ThenBy(s => s.Name)
                .ToList();

        public SampleType? GetSampleType(int id) => _db.SampleTypes.FirstOrDefault(s => s.Id == id);

        public SampleType CreateSampleType(string name, string description, string? tubeColour, int specimenViabilityMinutes, int refrigeratedStabilityMinutes)
        {
            name = Label(name, "Sample type name");
            description = Cap(description, 500, "Description");
            tubeColour = Tube(tubeColour);
            StabilityWindow(specimenViabilityMinutes, refrigeratedStabilityMinutes);
            if (_db.SampleTypes.Any(x => x.IsActive && x.Name == name))
                throw new InvalidOperationException("A sample type with that name already exists.");

            var sampleType = new SampleType
            {
                Name = name,
                Description = description,
                TubeColour = string.IsNullOrWhiteSpace(tubeColour) ? null : tubeColour.Trim(),
                SpecimenViabilityMinutes = specimenViabilityMinutes,
                RefrigeratedStabilityMinutes = refrigeratedStabilityMinutes,
                IsActive = true
            };
            _db.SampleTypes.Add(sampleType);
            _db.SaveChanges();
            return sampleType;
        }

        public SampleType? UpdateSampleType(int id, string name, string description, string? tubeColour, int specimenViabilityMinutes, int refrigeratedStabilityMinutes)
        {
            var sampleType = _db.SampleTypes.FirstOrDefault(s => s.Id == id);
            if (sampleType == null) return null;
            name = Label(name, "Sample type name");
            description = Cap(description, 500, "Description");
            tubeColour = Tube(tubeColour);
            StabilityWindow(specimenViabilityMinutes, refrigeratedStabilityMinutes);

            if (_db.SampleTypes.Any(x => x.IsActive && x.Id != id && x.Name == name))
                throw new InvalidOperationException("A sample type with that name already exists.");

            sampleType.Name = name;
            sampleType.Description = description;
            sampleType.TubeColour = string.IsNullOrWhiteSpace(tubeColour) ? null : tubeColour.Trim();
            sampleType.SpecimenViabilityMinutes = specimenViabilityMinutes;
            sampleType.RefrigeratedStabilityMinutes = refrigeratedStabilityMinutes;
            _db.SaveChanges();
            return sampleType;
        }

        public IEnumerable<BenchEquipment> GetBenchEquipment() =>
            _db.BenchEquipments.Where(e => e.IsActive).OrderBy(e => e.Name).ToList();

        private static void StabilityWindow(int viability, int refrigerated)
        {
            if (viability < 1 || refrigerated < 1)
                throw new InvalidOperationException("Specimen viability and refrigerated stability must be whole numbers of minutes, at least 1.");
        }

        public bool DeleteSampleType(int id)
        {
            var sampleType = _db.SampleTypes.FirstOrDefault(s => s.Id == id);
            if (sampleType == null || !sampleType.IsActive) return false;
            if (_db.TestTypes.Any(t => t.IsActive && t.SampleTypeId == id)) return false;

            sampleType.IsActive = false;
            _db.SaveChanges();
            return true;
        }

        public bool RestoreSampleType(int id)
        {
            var sampleType = _db.SampleTypes.FirstOrDefault(s => s.Id == id);
            if (sampleType == null || sampleType.IsActive) return false;
            if (_db.SampleTypes.Any(s => s.IsActive && s.Id != id && s.Name == sampleType.Name)) return false;

            sampleType.IsActive = true;
            _db.SaveChanges();
            return true;
        }

        public IEnumerable<TestType> GetTestTypes(bool includeArchived = false)
        {
            var list = _db.TestTypes
                .AsNoTracking()
                .Where(t => includeArchived || t.IsActive)
                .Select(t => new TestType
                {
                    Id = t.Id,
                    TestName = t.TestName,
                    CategoryId = t.CategoryId,
                    SampleTypeId = t.SampleTypeId,
                    UnitOfMeasurement = t.UnitOfMeasurement,
                    NormalRangeMin = t.NormalRangeMin,
                    NormalRangeMax = t.NormalRangeMax,
                    TurnaroundTimeMinutes = t.TurnaroundTimeMinutes,
                    IsActive = t.IsActive,
                    SampleTypeName = t.SampleType.Name,
                    ConsumableIds = t.Consumables.Select(c => c.Id).ToList()
                })
                .OrderByDescending(t => t.IsActive)
                .ThenBy(t => t.TestName)
                .ToList();

            var typeIds = list.Select(t => t.Id).ToList();
            var technicians = _db.LabTechnicianTestAssignments.AsNoTracking()
                .Where(a => typeIds.Contains(a.TestTypeId))
                .Select(a => new { a.TestTypeId, a.LabTechnicianUserId })
                .ToList()
                .GroupBy(a => a.TestTypeId)
                .ToDictionary(
                    g => g.Key,
                    g => g.Select(x => x.LabTechnicianUserId).Distinct().ToList());
            foreach (var test in list)
            {
                if (technicians.TryGetValue(test.Id, out var assigned))
                    test.TechnicianIds = assigned;
            }

            AttachConsumableQuantities(list);
            return list;
        }

        public TestType? GetTestType(int id)
        {
            var t = _db.TestTypes
                .Include(t => t.Category)
                .Include(t => t.SampleType)
                .Include(t => t.Consumables)
                .Include(t => t.Technicians)
                .FirstOrDefault(t => t.Id == id);

            if (t == null) return null;

            t.SampleTypeName = t.SampleType?.Name ?? string.Empty;
            t.ConsumableIds = t.Consumables.Select(c => c.Id).ToList();
            AttachConsumableQuantities(new[] { t });
            var fromAssignments = _db.LabTechnicianTestAssignments
                .Where(a => a.TestTypeId == t.Id)
                .Select(a => a.LabTechnicianUserId)
                .ToList();
            t.TechnicianIds = fromAssignments.Count > 0
                ? fromAssignments.Distinct().ToList()
                : t.Technicians.Select(tech => tech.UserId).ToList();
            t.BenchEquipmentIds = _db.TestTypeEquipments
                .Where(x => x.TestTypesId == t.Id)
                .Select(x => x.BenchEquipmentsId)
                .ToList();

            return t;
        }

        public TestType CreateTestType(string testName, int categoryId, int sampleTypeId, string unitOfMeasurement,
            decimal minRange, decimal maxRange, int turnaroundTimeMinutes,
            IReadOnlyDictionary<int, int> consumableQuantities, IEnumerable<int> technicianIds,
            IEnumerable<int> equipmentIds, int? specimenViabilityMinutes, int? refrigeratedStabilityMinutes)
        {
            unitOfMeasurement = unitOfMeasurement?.Trim() ?? string.Empty;
            testName = ValidateTestType(testName, categoryId, sampleTypeId, unitOfMeasurement, minRange, maxRange, turnaroundTimeMinutes);
            OptionalWindow(specimenViabilityMinutes, refrigeratedStabilityMinutes);
            if (_db.TestTypes.Any(x => x.IsActive && x.TestName == testName))
                throw new InvalidOperationException("A test type with that name already exists.");

            var testType = new TestType
            {
                TestName = testName,
                CategoryId = categoryId,
                SampleTypeId = sampleTypeId,
                UnitOfMeasurement = unitOfMeasurement,
                NormalRangeMin = minRange,
                NormalRangeMax = maxRange,
                TurnaroundTimeMinutes = turnaroundTimeMinutes,
                SpecimenViabilityMinutes = specimenViabilityMinutes,
                RefrigeratedStabilityMinutes = refrigeratedStabilityMinutes,
                IsActive = true
            };

            var techs = _db.LabTechnicianProfiles.Where(t => technicianIds.Contains(t.UserId)).ToList();
            foreach (var t in techs) testType.Technicians.Add(t);

            _db.TestTypes.Add(testType);
            _db.SaveChanges();

            ReplaceConsumableUses(testType.Id, consumableQuantities);
            ReplaceEquipment(testType.Id, equipmentIds);
            SyncTestTypeAssignments(testType.Id, techs.Select(t => t.UserId));

            return testType;
        }

        public TestType? UpdateTestType(int id, string testName, int categoryId, int sampleTypeId, string unitOfMeasurement,
            decimal minRange, decimal maxRange, int turnaroundTimeMinutes,
            IReadOnlyDictionary<int, int> consumableQuantities, IEnumerable<int> technicianIds,
            IEnumerable<int> equipmentIds, int? specimenViabilityMinutes, int? refrigeratedStabilityMinutes)
        {
            var testType = _db.TestTypes
                .Include(t => t.Technicians)
                .FirstOrDefault(t => t.Id == id);

            if (testType == null) return null;
            unitOfMeasurement = unitOfMeasurement?.Trim() ?? string.Empty;
            testName = ValidateTestType(testName, categoryId, sampleTypeId, unitOfMeasurement, minRange, maxRange, turnaroundTimeMinutes);
            OptionalWindow(specimenViabilityMinutes, refrigeratedStabilityMinutes);
            if (_db.TestTypes.Any(x => x.IsActive && x.Id != id && x.TestName == testName))
                throw new InvalidOperationException("A test type with that name already exists.");

            testType.TestName = testName;
            testType.CategoryId = categoryId;
            testType.SampleTypeId = sampleTypeId;
            testType.UnitOfMeasurement = unitOfMeasurement;
            testType.NormalRangeMin = minRange;
            testType.NormalRangeMax = maxRange;
            testType.TurnaroundTimeMinutes = turnaroundTimeMinutes;
            testType.SpecimenViabilityMinutes = specimenViabilityMinutes;
            testType.RefrigeratedStabilityMinutes = refrigeratedStabilityMinutes;

            testType.Technicians.Clear();
            var techs = _db.LabTechnicianProfiles.Where(t => technicianIds.Contains(t.UserId)).ToList();
            foreach (var t in techs) testType.Technicians.Add(t);

            _db.SaveChanges();
            ReplaceConsumableUses(testType.Id, consumableQuantities);
            ReplaceEquipment(testType.Id, equipmentIds);
            SyncTestTypeAssignments(testType.Id, techs.Select(t => t.UserId));
            return testType;
        }

        private void ReplaceEquipment(int testTypeId, IEnumerable<int> equipmentIds)
        {
            var wanted = equipmentIds.Distinct().ToList();
            var active = _db.BenchEquipments.Where(e => e.IsActive && wanted.Contains(e.Id)).Select(e => e.Id).ToList();
            if (active.Count != wanted.Count)
                throw new InvalidOperationException("One of the selected equipment items is no longer available.");

            var existing = _db.TestTypeEquipments.Where(x => x.TestTypesId == testTypeId).ToList();
            _db.TestTypeEquipments.RemoveRange(existing);
            foreach (var id in active)
            {
                _db.TestTypeEquipments.Add(new TestTypeEquipment
                {
                    TestTypesId = testTypeId,
                    BenchEquipmentsId = id
                });
            }
            _db.SaveChanges();
        }

        private static void OptionalWindow(int? viability, int? refrigerated)
        {
            if (viability is < 1 || refrigerated is < 1)
                throw new InvalidOperationException("A stability override must be a whole number of minutes, at least 1. Leave it blank to use the sample type.");
        }

        private void AttachConsumableQuantities(IEnumerable<TestType> tests)
        {
            var ids = tests.Select(t => t.Id).ToList();
            if (ids.Count == 0) return;
            var uses = _db.TestTypeConsumables.AsNoTracking()
                .Where(u => ids.Contains(u.TestTypesId))
                .ToList();
            foreach (var test in tests)
            {
                test.ConsumableQuantities = uses
                    .Where(u => u.TestTypesId == test.Id)
                    .ToDictionary(u => u.ConsumablesId, u => u.Quantity < 1 ? 1 : u.Quantity);
                if (test.ConsumableQuantities.Count > 0)
                    test.ConsumableIds = test.ConsumableQuantities.Keys.ToList();
            }
        }

        private void ReplaceConsumableUses(int testTypeId, IReadOnlyDictionary<int, int> quantities)
        {
            var wanted = new Dictionary<int, int>();
            foreach (var pair in quantities)
            {
                if (pair.Value < 1)
                    throw new InvalidOperationException("Each selected consumable needs a quantity of at least 1.");
                wanted[pair.Key] = pair.Value;
            }

            var activeIds = _db.Consumables.Where(c => c.IsActive && wanted.Keys.Contains(c.Id)).Select(c => c.Id).ToList();
            if (activeIds.Count != wanted.Count)
                throw new InvalidOperationException("One of the selected consumables is no longer available.");

            var existing = _db.TestTypeConsumables.Where(u => u.TestTypesId == testTypeId).ToList();
            _db.TestTypeConsumables.RemoveRange(existing);
            foreach (var pair in wanted)
            {
                _db.TestTypeConsumables.Add(new TestTypeConsumable
                {
                    TestTypesId = testTypeId,
                    ConsumablesId = pair.Key,
                    Quantity = pair.Value
                });
            }
            _db.SaveChanges();
        }

        private string ValidateTestType(string testName, int categoryId, int sampleTypeId, string unitOfMeasurement,
            decimal minRange, decimal maxRange, int turnaroundTimeMinutes)
        {
            testName = Label(testName, "Test name");
            if (!FieldRules.IsUnit(unitOfMeasurement))
                throw new InvalidOperationException("Unit of measurement must include a letter or %, for example g/dL.");
            if (!_db.TestCategories.Any(c => c.Id == categoryId && c.IsActive))
                throw new InvalidOperationException("Please select a valid test category.");
            if (!_db.SampleTypes.Any(s => s.Id == sampleTypeId && s.IsActive))
                throw new InvalidOperationException("Please select a valid sample type.");
            if (minRange < 0 || maxRange < 0)
                throw new InvalidOperationException("Normal range values cannot be negative.");
            if (minRange > maxRange)
                throw new InvalidOperationException("The normal range minimum cannot be greater than the maximum.");
            if (turnaroundTimeMinutes <= 0)
                throw new InvalidOperationException("Turnaround time must be greater than zero minutes.");
            return testName;
        }

        private void SyncTestTypeAssignments(int testTypeId, IEnumerable<int> technicianUserIds)
        {
            var desired = technicianUserIds.Distinct().ToHashSet();
            var existing = _db.LabTechnicianTestAssignments
                .Where(a => a.TestTypeId == testTypeId)
                .ToList();

            _db.LabTechnicianTestAssignments.RemoveRange(existing.Where(a => !desired.Contains(a.LabTechnicianUserId)));

            var have = existing.Select(a => a.LabTechnicianUserId).ToHashSet();
            foreach (var userId in desired.Except(have))
            {
                _db.LabTechnicianTestAssignments.Add(new LabTechnicianTestAssignment
                {
                    LabTechnicianUserId = userId,
                    TestTypeId = testTypeId
                });
            }

            foreach (var userId in desired)
            {
                var profile = _db.LabTechnicianProfiles.FirstOrDefault(p => p.UserId == userId);
                if (profile != null && profile.TestTypeId == null)
                    profile.TestTypeId = testTypeId;
            }

            _db.SaveChanges();
        }

        public bool DeleteTestType(int id)
        {
            var testType = _db.TestTypes.FirstOrDefault(t => t.Id == id);
            if (testType == null) return false;
            if (_db.LabRequestItems.Any(i => i.TestTypeId == id
                    && i.ProgressStatusId != StatusMapper.ProgressVerified
                    && i.TestRequest.RequestStatusId != StatusMapper.RequestCancelled))
                return false;

            testType.IsActive = false;
            _db.SaveChanges();
            return true;
        }

        public bool RestoreTestType(int id)
        {
            var testType = _db.TestTypes.Include(t => t.Category).FirstOrDefault(t => t.Id == id);
            if (testType == null || testType.IsActive) return false;
            if (testType.Category == null || !testType.Category.IsActive) return false;
            if (_db.TestTypes.Any(t => t.IsActive && t.Id != id && t.TestName == testType.TestName)) return false;

            testType.IsActive = true;
            testType.ArchivedWithCategory = false;
            _db.SaveChanges();
            return true;
        }

        public IEnumerable<Consumable> GetConsumables(bool includeArchived = false)
        {
            return _db.Consumables
                .Include(c => c.Supplier)
                .Where(c => includeArchived || c.IsActive)
                .Select(c => new Consumable
                {
                    Id = c.Id,
                    ConsumableName = c.ConsumableName,
                    ReorderLevel = c.ReorderLevel,
                    QuantityOnHand = c.QuantityOnHand,
                    SupplierId = c.SupplierId,
                    SupplierName = c.Supplier.SupplierName,
                    IsActive = c.IsActive
                })
                .OrderByDescending(c => c.IsActive)
                .ThenBy(c => c.ConsumableName)
                .ToList();
        }

        public Consumable? GetConsumable(int id) => _db.Consumables.Include(c => c.Supplier).FirstOrDefault(c => c.Id == id);

        private string ValidateConsumable(string name, int reorderLevel, int quantityOnHand, int supplierId)
        {
            name = Label(name, "Consumable name");
            if (reorderLevel < 0) throw new InvalidOperationException("Reorder level cannot be negative.");
            if (quantityOnHand < 0) throw new InvalidOperationException("Quantity on hand cannot be negative.");
            if (reorderLevel > 1_000_000 || quantityOnHand > 1_000_000)
                throw new InvalidOperationException("Stock quantities cannot be greater than 1 000 000.");
            if (!_db.Suppliers.Any(s => s.Id == supplierId && s.IsActive))
                throw new InvalidOperationException("Please select a valid supplier.");
            return name;
        }

        public Consumable CreateConsumable(string name, int reorderLevel, int quantityOnHand, int supplierId)
        {
            name = ValidateConsumable(name, reorderLevel, quantityOnHand, supplierId);
            if (_db.Consumables.Any(x => x.IsActive && x.ConsumableName == name))
                throw new InvalidOperationException("A consumable with that name already exists.");

            var consumable = new Consumable
            {
                ConsumableName = name,
                ReorderLevel = reorderLevel,
                QuantityOnHand = quantityOnHand,
                SupplierId = supplierId,
                IsActive = true
            };

            _db.Consumables.Add(consumable);
            _db.SaveChanges();
            return consumable;
        }

        public Consumable? UpdateConsumable(int id, string name, int reorderLevel, int quantityOnHand, int supplierId)
        {
            var consumable = _db.Consumables.FirstOrDefault(c => c.Id == id);
            if (consumable == null) return null;
            name = ValidateConsumable(name, reorderLevel, quantityOnHand, supplierId);
            if (_db.Consumables.Any(x => x.IsActive && x.Id != id && x.ConsumableName == name))
                throw new InvalidOperationException("A consumable with that name already exists.");

            consumable.ConsumableName = name;
            consumable.ReorderLevel = reorderLevel;
            consumable.QuantityOnHand = quantityOnHand;
            consumable.SupplierId = supplierId;

            _db.SaveChanges();
            return consumable;
        }

        public bool DeleteConsumable(int id)
        {
            var consumable = _db.Consumables.FirstOrDefault(c => c.Id == id);
            if (consumable == null) return false;
            if (_db.TestTypeConsumables.Any(u => u.ConsumablesId == id && u.TestType.IsActive)) return false;

            consumable.IsActive = false;
            _db.SaveChanges();
            return true;
        }

        public bool RestoreConsumable(int id)
        {
            var consumable = _db.Consumables.FirstOrDefault(c => c.Id == id);
            if (consumable == null || consumable.IsActive) return false;
            if (!_db.Suppliers.Any(s => s.Id == consumable.SupplierId && s.IsActive)) return false;
            if (_db.Consumables.Any(c => c.IsActive && c.Id != id && c.ConsumableName == consumable.ConsumableName)) return false;

            consumable.IsActive = true;
            _db.SaveChanges();
            return true;
        }

        public bool AdjustStock(int consumableId, int value, string mode)
        {
            var consumable = _db.Consumables.FirstOrDefault(c => c.Id == consumableId);
            if (consumable == null || !consumable.IsActive || value < 0 || value > 1_000_000) return false;

            if (mode.Equals("set", StringComparison.OrdinalIgnoreCase))
                consumable.QuantityOnHand = value;
            else if (mode.Equals("increase", StringComparison.OrdinalIgnoreCase))
                consumable.QuantityOnHand += value;
            else if (mode.Equals("decrease", StringComparison.OrdinalIgnoreCase))
            {
                if (value > consumable.QuantityOnHand) return false;
                consumable.QuantityOnHand -= value;
            }
            else
                return false;

            _db.SaveChanges();
            return true;
        }
        public IEnumerable<Consumable> GetReorderAlerts()
        {
            return _db.Consumables
                .Include(c => c.Supplier)
                .Where(c => c.IsActive && c.QuantityOnHand <= c.ReorderLevel * 1.1m)
                .OrderBy(c => c.QuantityOnHand)
                .ToList();
        }
        public IEnumerable<Supplier> GetSuppliers(bool includeArchived = false) =>
            _db.Suppliers
                .Where(s => includeArchived || s.IsActive)
                .OrderByDescending(s => s.IsActive)
                .ThenBy(s => s.SupplierName)
                .ToList();

        public Supplier? GetSupplier(int id) => _db.Suppliers.FirstOrDefault(s => s.Id == id);

        public Supplier CreateSupplier(string supplierName, string contactPerson, string emailAddress)
        {
            supplierName = Label(supplierName, "Supplier name");
            contactPerson = Words(contactPerson, "Contact person");
            emailAddress = RequiredEmail(emailAddress);
            if (_db.Suppliers.Any(x => x.IsActive && x.SupplierName == supplierName))
                throw new InvalidOperationException("A supplier with that name already exists.");

            var supplier = new Supplier
            {
                SupplierName = supplierName,
                ContactPerson = contactPerson,
                EmailAddress = emailAddress,
                IsActive = true
            };

            _db.Suppliers.Add(supplier);
            _db.SaveChanges();
            return supplier;
        }

        public Supplier? UpdateSupplier(int id, string supplierName, string contactPerson, string emailAddress)
        {
            var supplier = _db.Suppliers.FirstOrDefault(s => s.Id == id);
            if (supplier == null) return null;
            supplierName = Label(supplierName, "Supplier name");
            contactPerson = Words(contactPerson, "Contact person");
            emailAddress = RequiredEmail(emailAddress);
            if (_db.Suppliers.Any(x => x.IsActive && x.Id != id && x.SupplierName == supplierName))
                throw new InvalidOperationException("A supplier with that name already exists.");

            supplier.SupplierName = supplierName;
            supplier.ContactPerson = contactPerson;
            supplier.EmailAddress = emailAddress;

            _db.SaveChanges();
            return supplier;
        }

        public bool DeleteSupplier(int id)
        {
            var supplier = _db.Suppliers.FirstOrDefault(s => s.Id == id);
            if (supplier == null) return false;
            if (_db.Consumables.Any(c => c.IsActive && c.SupplierId == id)) return false;
            if (_db.Orders.Any(o => o.IsActive && o.SupplierId == id
                    && (o.Status == "Ordered" || o.Status == "Partially complete")))
                return false;

            supplier.IsActive = false;
            _db.SaveChanges();
            return true;
        }

        public bool RestoreSupplier(int id)
        {
            var supplier = _db.Suppliers.FirstOrDefault(s => s.Id == id);
            if (supplier == null || supplier.IsActive) return false;
            if (_db.Suppliers.Any(s => s.IsActive && s.Id != id && s.SupplierName == supplier.SupplierName)) return false;

            supplier.IsActive = true;
            _db.SaveChanges();
            return true;
        }
        public IEnumerable<Order> GetOrders() =>
            _db.Orders.Include(o => o.Items).Where(o => o.IsActive).OrderByDescending(o => o.OrderDate).ToList();

        public Order? GetOrder(int id) => _db.Orders.Include(o => o.Items).FirstOrDefault(o => o.Id == id);

        public Order CreateOrder(int supplierId, IEnumerable<(int ConsumableId, int Quantity)> items, string? orderNumber = null)
        {
            var supplier = _db.Suppliers.FirstOrDefault(s => s.IsActive && s.Id == supplierId)
                ?? throw new InvalidOperationException("The selected supplier does not exist.");

            var itemList = items.Where(i => i.Quantity > 0).ToList();
            if (itemList.Count == 0)
                throw new InvalidOperationException("An order must contain at least one consumable item.");
            if (itemList.Any(i => i.Quantity > 100_000))
                throw new InvalidOperationException("Each order quantity must be a whole number from 1 to 100 000.");

            var itemIds = itemList.Select(i => i.ConsumableId).Distinct().ToList();
            var fromSupplier = _db.Consumables
                .Count(c => c.IsActive && c.SupplierId == supplierId && itemIds.Contains(c.Id));
            if (fromSupplier != itemIds.Count || itemIds.Count != itemList.Count)
                throw new InvalidOperationException($"Every item must be an active consumable supplied by {supplier.SupplierName}, listed once.");

            // Prefer caller-supplied number when unique; otherwise allocate with retry.
            string number;
            if (!string.IsNullOrWhiteSpace(orderNumber)
                && !_db.Orders.Any(o => o.OrderNumber == orderNumber.Trim()))
            {
                number = orderNumber.Trim();
            }
            else
            {
                number = NextUniqueOrderNumber();
            }

            var order = new Order
            {
                SupplierId = supplierId,
                OrderNumber = number,
                OrderDate = DateTime.Today,
                Status = "Ordered",
                IsActive = true
            };

            foreach (var item in itemList)
            {
                order.Items.Add(new OrderItem
                {
                    ConsumableId = item.ConsumableId,
                    QuantityOrdered = item.Quantity,
                    Status = "Ordered"
                });
            }

            _db.Orders.Add(order);
            _db.SaveChanges();

            var lines = string.Join("", order.Items.Select(i =>
            {
                var name = _db.Consumables.Where(c => c.Id == i.ConsumableId).Select(c => c.ConsumableName).FirstOrDefault() ?? $"#{i.ConsumableId}";
                return $"<li>{name} - qty {i.QuantityOrdered}</li>";
            }));

            _ = _email.SendAsync(
                supplier.EmailAddress,
                $"Stock order {order.OrderNumber}",
                $"<p>Dear {supplier.ContactPerson},</p>" +
                $"<p>Please supply the following items for order <b>{order.OrderNumber}</b> dated {order.OrderDate:dd MMM yyyy}:</p>" +
                $"<ul>{lines}</ul>" +
                "<p>Thank you,<br/>NMB Haematology Laboratory</p>");

            return order;
        }

        private string NextUniqueOrderNumber()
        {
            for (var attempt = 0; attempt < 20; attempt++)
            {
                var candidate = $"ORD-{DateTime.Today:yyyyMMdd}-{Random.Shared.Next(1000, 9999)}";
                if (!_db.Orders.Any(o => o.OrderNumber == candidate))
                    return candidate;
            }
            return $"ORD-{DateTime.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..4]}";
        }

        public bool DeleteOrder(int id)
        {
            var order = _db.Orders.Include(o => o.Items).FirstOrDefault(o => o.Id == id);
            if (order == null || !order.IsActive) return false;
            // Received stock is already on the shelf; such orders must stay in the history.
            if (order.Items.Any(i => i.Status == "Received")) return false;

            order.Status = "Cancelled";
            order.IsActive = false;
            order.DateCancelled ??= DateTime.Today;

            foreach (var item in order.Items.Where(i => i.Status != "Cancelled"))
            {
                item.Status = "Cancelled";
                item.DateCancelled ??= DateTime.Today;
            }

            _db.SaveChanges();
            return true;
        }

        public bool ReceiveOrder(int orderId)
        {
            var order = _db.Orders.Include(o => o.Items).FirstOrDefault(o => o.Id == orderId);
            if (order == null) return false;
            if (order.Status is "Complete" or "Cancelled") return false;

            foreach (var item in order.Items.Where(i => i.Status == "Ordered"))
            {
                ApplyItemReceived(item);
            }

            RecalcOrderStatus(order);
            _db.SaveChanges();
            return true;
        }

        public bool ReceiveOrderItem(int orderId, int orderItemId)
        {
            var order = _db.Orders.Include(o => o.Items).FirstOrDefault(o => o.Id == orderId);
            if (order == null || order.Status == "Cancelled") return false;

            var item = order.Items.FirstOrDefault(i => i.Id == orderItemId);
            if (item == null || item.Status != "Ordered") return false;

            ApplyItemReceived(item);
            RecalcOrderStatus(order);
            _db.SaveChanges();
            return true;
        }

        private void ApplyItemReceived(OrderItem item)
        {
            item.Status = "Received";
            item.DateReceived = DateTime.Today;
            var consumable = _db.Consumables.FirstOrDefault(c => c.Id == item.ConsumableId);
            if (consumable != null)
                consumable.QuantityOnHand += item.QuantityOrdered;
        }

        private static void RecalcOrderStatus(Order order)
        {
            var active = order.Items.Where(i => i.Status != "Cancelled").ToList();
            if (active.Count == 0)
            {
                order.Status = "Cancelled";
                order.DateCancelled ??= DateTime.Today;
                return;
            }

            var received = active.Count(i => i.Status == "Received");
            if (received == 0)
            {
                order.Status = "Ordered";
                order.DateCompleted = null;
            }
            else if (received == active.Count)
            {
                order.Status = "Complete";
                order.DateCompleted = DateTime.Today;
            }
            else
            {
                order.Status = "Partially complete";
                order.DateCompleted = null;
            }
        }

        public bool CancelOrder(int orderId, string reason)
        {
            var order = _db.Orders
                .Include(o => o.Items)
                .Include(o => o.Supplier)
                .FirstOrDefault(o => o.Id == orderId);
            if (order == null) return false;
            if (order.Status != "Ordered") return false;
            if (order.Items.Any(i => i.Status == "Received")) return false;
            reason = Cap(reason, 300, "Cancellation reason");
            if (reason.Length < 3)
                throw new InvalidOperationException("Enter a short reason for the cancellation.");

            order.Status = "Cancelled";
            order.CancellationReason = reason;
            order.DateCancelled = DateTime.Today;

            foreach (var item in order.Items.Where(i => i.Status == "Ordered"))
            {
                item.Status = "Cancelled";
                item.CancellationReason = reason;
                item.DateCancelled = DateTime.Today;
            }

            _db.SaveChanges();

            if (order.Supplier != null)
            {
                _ = _email.SendAsync(
                    order.Supplier.EmailAddress,
                    $"Order {order.OrderNumber} cancelled",
                    $"<p>Dear {order.Supplier.ContactPerson},</p>" +
                    $"<p>Order <b>{order.OrderNumber}</b> has been cancelled.</p>" +
                    $"<p>Reason: {System.Net.WebUtility.HtmlEncode(reason)}</p>");
            }

            return true;
        }

        public bool CancelOrderItem(int orderId, int orderItemId, string reason)
        {
            reason = Cap(reason, 300, "Cancellation reason");
            if (reason.Length < 3)
                throw new InvalidOperationException("Enter a short reason for cancelling this item.");

            var order = _db.Orders
                .Include(o => o.Items)
                .Include(o => o.Supplier)
                .FirstOrDefault(o => o.Id == orderId);
            if (order == null || order.Status == "Cancelled") return false;

            var item = order.Items.FirstOrDefault(i => i.Id == orderItemId);
            if (item == null || item.Status != "Ordered") return false;

            item.Status = "Cancelled";
            item.CancellationReason = reason.Trim();
            item.DateCancelled = DateTime.Today;
            RecalcOrderStatus(order);
            if (order.Status == "Cancelled")
            {
                order.CancellationReason = reason.Trim();
                order.IsActive = false;
            }

            _db.SaveChanges();

            var name = _db.Consumables.Where(c => c.Id == item.ConsumableId).Select(c => c.ConsumableName).FirstOrDefault() ?? "Item";
            if (order.Supplier != null)
            {
                _ = _email.SendAsync(
                    order.Supplier.EmailAddress,
                    $"Item cancelled on order {order.OrderNumber}",
                    $"<p>Dear {order.Supplier.ContactPerson},</p>" +
                    $"<p><b>{System.Net.WebUtility.HtmlEncode(name)}</b> has been cancelled on order <b>{order.OrderNumber}</b>.</p>" +
                    $"<p>Reason: {System.Net.WebUtility.HtmlEncode(reason.Trim())}</p>");
            }

            return true;
        }

        public IEnumerable<DoctorUser> GetDoctors(bool includeArchived = false)
        {
            return _db.Users
                .Include(u => u.DoctorProfile)
                .Where(u => u.DoctorProfile != null && u.Role == UserRole.Doctor && (includeArchived || u.IsActive))
                .Select(u => new DoctorUser
                {
                    Id = u.Id,
                    Name = u.FirstName,
                    Surname = u.Surname,
                    EmailAddress = u.Email,
                    ContactNumber = u.Phone,
                    HpcsaNumber = u.DoctorProfile!.HPCSANumber,
                    Specialty = u.DoctorProfile.Specialization,
                    IsActive = u.IsActive
                })
                .ToList()
                .OrderByDescending(d => d.IsActive)
                .ThenBy(d => d.Surname, StringComparer.OrdinalIgnoreCase)
                .ThenBy(d => d.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public DoctorUser? GetDoctor(int id)
        {
            return _db.Users
                .Include(u => u.DoctorProfile)
                .Where(u => u.Id == id && u.DoctorProfile != null)
                .Select(u => new DoctorUser
                {
                    Id = u.Id,
                    Name = u.FirstName,
                    Surname = u.Surname,
                    EmailAddress = u.Email,
                    ContactNumber = u.Phone,
                    HpcsaNumber = u.DoctorProfile!.HPCSANumber,
                    Specialty = u.DoctorProfile.Specialization
                })
                .FirstOrDefault();
        }

        public DoctorUser? CreateDoctor(string name, string surname, string hpcsaNumber, string specialization, string emailAddress, string contactNumber)
        {
            name = Words(name, "First name");
            surname = Words(surname, "Surname");
            hpcsaNumber = Hpcsa(hpcsaNumber);
            specialization = Words(specialization, "Specialty");
            emailAddress = RequiredEmail(emailAddress);
            contactNumber = Phone(contactNumber, "Contact number");

            if (_db.DoctorProfiles.Any(p => p.HPCSANumber == hpcsaNumber))
                throw new InvalidOperationException("A doctor with that HPCSA number already exists.");

            if (_db.Users.Any(u => u.Email.ToLower() == emailAddress.ToLower() || u.Username.ToLower() == emailAddress.ToLower()))
                throw new InvalidOperationException("A user with that email address already exists.");

            var placeholderDob = new DateTime(1985, 1, 1);
            var tempPassword = SecureTokenGenerator.GenerateTemporaryPassword();
            var user = new User
            {
                Username = emailAddress,
                Email = emailAddress,
                FirstName = name,
                Surname = surname,
                Phone = contactNumber,
                SAIdNumber = UniquePlaceholderSaId(placeholderDob),
                DateOfBirth = placeholderDob,
                Address = "NMB Clinic",
                Role = UserRole.Doctor,
                IsActive = true,
                MustChangePassword = true
            };
            user.PasswordHash = _hasher.HashPassword(user, tempPassword);

            var specialty = specialization;
            user.DoctorProfile = new DoctorProfile
            {
                HPCSANumber = hpcsaNumber.Trim(),
                Specialization = specialty,
                Qualification = specialty,
                Department = specialty
            };

            _db.Users.Add(user);
            _db.SaveChanges();

            _ = _email.SendAsync(
                user.Email,
                "Your doctor account has been created",
                $"<p>Hello Dr. {user.Surname},</p>" +
                $"<p>An account has been created for you on the NMB Haematology Lab System.</p>" +
                $"<p>Username (email): <b>{user.Email}</b></p>" +
                $"<p>Temporary password: <b>{tempPassword}</b></p>" +
                "<p>You must change this password when you first log in.</p>");

            return new DoctorUser
            {
                Id = user.Id,
                Name = user.FirstName,
                Surname = user.Surname,
                EmailAddress = user.Email,
                HpcsaNumber = hpcsaNumber,
                Specialty = specialty,
                ContactNumber = contactNumber,
                Password = tempPassword,
                MustChangePassword = true
            };
        }

        public DoctorUser? UpdateDoctor(int id, string name, string surname, string hpcsaNumber, string specialization, string emailAddress, string contactNumber)
        {
            var user = _db.Users.Include(u => u.DoctorProfile).FirstOrDefault(u => u.Id == id && u.Role == UserRole.Doctor);
            if (user == null || user.DoctorProfile == null) return null;

            name = Words(name, "First name");
            surname = Words(surname, "Surname");
            hpcsaNumber = Hpcsa(hpcsaNumber);
            emailAddress = RequiredEmail(emailAddress);
            contactNumber = Phone(contactNumber, "Contact number");
            if (string.IsNullOrWhiteSpace(specialization))
                throw new InvalidOperationException("Specialty is required.");
            specialization = Words(specialization, "Specialty");
            if (_db.DoctorProfiles.Any(p => p.UserId != id && p.HPCSANumber == hpcsaNumber))
                throw new InvalidOperationException("A doctor with that HPCSA number already exists.");
            if (_db.Users.Any(u => u.Id != id && (u.Email.ToLower() == emailAddress.ToLower() || u.Username.ToLower() == emailAddress.ToLower())))
                throw new InvalidOperationException("A user with that email address already exists.");

            user.FirstName = name;
            user.Surname = surname;
            user.Email = emailAddress;
            user.Username = emailAddress;
            user.Phone = contactNumber;
            user.DoctorProfile.HPCSANumber = hpcsaNumber;
            user.DoctorProfile.Specialization = specialization;

            _db.SaveChanges();
            return GetDoctor(id);
        }

        public bool DeleteDoctor(int id)
        {
            var user = _db.Users.FirstOrDefault(u => u.Id == id && u.Role == UserRole.Doctor);
            if (user == null) return false;
            if (_db.LabTestRequests.Any(r => r.DoctorUserId == id
                    && r.RequestStatusId != StatusMapper.RequestReleased
                    && r.RequestStatusId != StatusMapper.RequestCancelled))
                return false;
            user.IsActive = false;
            _db.SaveChanges();
            return true;
        }

        public bool RestoreDoctor(int id)
        {
            var user = _db.Users.FirstOrDefault(u => u.Id == id && u.Role == UserRole.Doctor);
            if (user == null || user.IsActive) return false;
            user.IsActive = true;
            _db.SaveChanges();
            return true;
        }

        public IEnumerable<LabTechnicianUser> GetLabTechnicians(bool includeArchived = false)
        {
            var techs = _db.Users
                .Include(u => u.LabTechnicianProfile)!
                .ThenInclude(p => p!.Assignments)
                .Where(u => u.Role == UserRole.LabTechnician && u.LabTechnicianProfile != null && (includeArchived || u.IsActive))
                .ToList();

            return techs.Select(u => new LabTechnicianUser
            {
                Id = u.Id,
                Name = u.FirstName,
                Surname = u.Surname,
                EmailAddress = u.Email,
                ContactNumber = u.Phone,
                SouthAfricanIdNumber = u.SAIdNumber,
                EmployeeNumber = u.LabTechnicianProfile!.EmployeeNumber,
                LabDepartment = u.LabTechnicianProfile.LabDepartment,
                Shift = u.LabTechnicianProfile.Shift.ToString(),
                AssignedTestTypeIds = AssignedIdsFor(u.LabTechnicianProfile!),
                IsActive = u.IsActive
            }).OrderByDescending(t => t.IsActive)
              .ThenBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
              .ThenBy(t => t.Surname, StringComparer.OrdinalIgnoreCase)
              .ToList();
        }

        public LabTechnicianUser? GetLabTechnician(int id)
        {
            var u = _db.Users
                .Include(x => x.LabTechnicianProfile)!
                .ThenInclude(p => p!.Assignments)
                .FirstOrDefault(x => x.Id == id && x.LabTechnicianProfile != null);
            if (u == null) return null;

            return new LabTechnicianUser
            {
                Id = u.Id,
                Name = u.FirstName,
                Surname = u.Surname,
                EmailAddress = u.Email,
                ContactNumber = u.Phone,
                SouthAfricanIdNumber = u.SAIdNumber,
                EmployeeNumber = u.LabTechnicianProfile!.EmployeeNumber,
                LabDepartment = u.LabTechnicianProfile.LabDepartment,
                Shift = u.LabTechnicianProfile.Shift.ToString(),
                AssignedTestTypeIds = AssignedIdsFor(u.LabTechnicianProfile)
            };
        }

        private static List<int> AssignedIdsFor(LabTechnicianProfile profile)
        {
            var fromAssignments = profile.Assignments.Select(a => a.TestTypeId).Distinct().ToList();
            if (fromAssignments.Count > 0) return fromAssignments;
            if (profile.TestTypeId.HasValue) return new List<int> { profile.TestTypeId.Value };
            return new List<int>();
        }

        public LabTechnicianUser CreateLabTechnician(string name, string surname, string southAfricanIdNumber, string employeeNumber, string emailAddress, string contactNumber, IEnumerable<int> assignedTestTypeIds)
        {
            var typeIds = assignedTestTypeIds.Distinct().ToList();
            if (typeIds.Count == 0)
                throw new InvalidOperationException("At least one test type must be assigned to each technician.");

            name = Words(name, "First name");
            surname = Words(surname, "Surname");
            employeeNumber = Employee(employeeNumber);
            emailAddress = RequiredEmail(emailAddress);
            contactNumber = Phone(contactNumber, "Contact number");
            southAfricanIdNumber = Required(southAfricanIdNumber, "South African ID number");
            var dob = DobFromSaId(southAfricanIdNumber);

            if (_db.LabTechnicianProfiles.Any(p => p.EmployeeNumber == employeeNumber))
                throw new InvalidOperationException("A technician with that employee number already exists.");

            if (_db.Users.Any(u => u.Email.ToLower() == emailAddress.ToLower() || u.Username.ToLower() == emailAddress.ToLower()))
                throw new InvalidOperationException("A user with that email address already exists.");

            if (_db.Users.Any(u => u.SAIdNumber == southAfricanIdNumber))
                throw new InvalidOperationException("A user with that South African ID number already exists.");

            var validTypeIds = _db.TestTypes.Where(t => t.IsActive && typeIds.Contains(t.Id)).Select(t => t.Id).ToList();
            if (validTypeIds.Count == 0)
                throw new InvalidOperationException("None of the selected test types are valid.");

            var tempPassword = SecureTokenGenerator.GenerateTemporaryPassword();
            var user = new User
            {
                Username = emailAddress,
                Email = emailAddress,
                FirstName = name,
                Surname = surname,
                Phone = contactNumber,
                SAIdNumber = southAfricanIdNumber,
                DateOfBirth = dob,
                Address = "NMB Laboratory",
                Role = UserRole.LabTechnician,
                IsActive = true,
                MustChangePassword = true
            };
            user.PasswordHash = _hasher.HashPassword(user, tempPassword);

            user.LabTechnicianProfile = new LabTechnicianProfile
            {
                EmployeeNumber = employeeNumber.Trim(),
                LabDepartment = "Haematology",
                Shift = Shift.Morning,
                TestTypeId = validTypeIds[0]
            };

            _db.Users.Add(user);
            _db.SaveChanges();

            foreach (var ttId in validTypeIds)
            {
                _db.LabTechnicianTestAssignments.Add(new LabTechnicianTestAssignment
                {
                    LabTechnicianUserId = user.Id,
                    TestTypeId = ttId
                });
            }
            _db.SaveChanges();

            _ = _email.SendAsync(
                user.Email,
                "Your lab technician account has been created",
                $"<p>Hello {user.FirstName},</p>" +
                $"<p>An account has been created for you as a Lab Technician.</p>" +
                $"<p>Username (email): <b>{user.Email}</b></p>" +
                $"<p>Temporary password: <b>{tempPassword}</b></p>" +
                "<p>You must change this password when you first log in.</p>");

            return new LabTechnicianUser
            {
                Id = user.Id,
                Name = user.FirstName,
                Surname = user.Surname,
                EmployeeNumber = employeeNumber,
                EmailAddress = user.Email,
                ContactNumber = contactNumber,
                SouthAfricanIdNumber = southAfricanIdNumber,
                Password = tempPassword,
                MustChangePassword = true,
                AssignedTestTypeIds = validTypeIds
            };
        }

        public LabTechnicianUser? UpdateLabTechnician(int id, string name, string surname, string southAfricanIdNumber, string employeeNumber, string emailAddress, string contactNumber, IEnumerable<int> assignedTestTypeIds)
        {
            var user = _db.Users
                .Include(u => u.LabTechnicianProfile)!
                .ThenInclude(p => p!.Assignments)
                .FirstOrDefault(u => u.Id == id);
            if (user == null || user.LabTechnicianProfile == null) return null;

            var typeIds = assignedTestTypeIds.Distinct().ToList();
            if (typeIds.Count == 0)
                throw new InvalidOperationException("At least one test type must be assigned to each technician.");

            var validTypeIds = _db.TestTypes.Where(t => t.IsActive && typeIds.Contains(t.Id)).Select(t => t.Id).ToList();
            if (validTypeIds.Count == 0)
                throw new InvalidOperationException("None of the selected test types are valid.");

            name = Words(name, "First name");
            surname = Words(surname, "Surname");
            employeeNumber = Employee(employeeNumber);
            emailAddress = RequiredEmail(emailAddress);
            contactNumber = Phone(contactNumber, "Contact number");
            southAfricanIdNumber = Required(southAfricanIdNumber, "South African ID number");
            var dob = DobFromSaId(southAfricanIdNumber);
            if (_db.LabTechnicianProfiles.Any(p => p.UserId != id && p.EmployeeNumber == employeeNumber))
                throw new InvalidOperationException("A technician with that employee number already exists.");
            if (_db.Users.Any(u => u.Id != id && (u.Email.ToLower() == emailAddress.ToLower() || u.Username.ToLower() == emailAddress.ToLower())))
                throw new InvalidOperationException("A user with that email address already exists.");
            if (_db.Users.Any(u => u.Id != id && u.SAIdNumber == southAfricanIdNumber))
                throw new InvalidOperationException("A user with that South African ID number already exists.");

            user.FirstName = name;
            user.Surname = surname;
            user.Email = emailAddress;
            user.Username = emailAddress;
            user.SAIdNumber = southAfricanIdNumber;
            user.DateOfBirth = dob;
            user.Phone = contactNumber;
            user.LabTechnicianProfile.EmployeeNumber = employeeNumber;
            user.LabTechnicianProfile.TestTypeId = validTypeIds[0];

            var existing = user.LabTechnicianProfile.Assignments.ToList();
            _db.LabTechnicianTestAssignments.RemoveRange(existing);
            foreach (var ttId in validTypeIds)
            {
                _db.LabTechnicianTestAssignments.Add(new LabTechnicianTestAssignment
                {
                    LabTechnicianUserId = user.Id,
                    TestTypeId = ttId
                });
            }

            _db.SaveChanges();
            return GetLabTechnician(id);
        }

        public bool DeleteLabTechnician(int id)
        {
            var user = _db.Users.FirstOrDefault(u => u.Id == id && u.Role == UserRole.LabTechnician);
            if (user == null) return false;
            if (_db.LabRequestItems.Any(i => i.AssignedLabTechnicianUserId == id
                    && (i.ProgressStatusId == StatusMapper.ProgressInProgress
                        || i.ProgressStatusId == StatusMapper.ProgressToBeReviewed)
                    && i.TestRequest.RequestStatusId != StatusMapper.RequestCancelled))
                return false;
            user.IsActive = false;
            _db.SaveChanges();
            return true;
        }

        public bool RestoreLabTechnician(int id)
        {
            var user = _db.Users.FirstOrDefault(u => u.Id == id && u.Role == UserRole.LabTechnician);
            if (user == null || user.IsActive) return false;
            user.IsActive = true;
            _db.SaveChanges();
            return true;
        }

        /// <summary>Luhn-valid SA ID whose first six digits match <paramref name="dob"/>.</summary>
        private string UniquePlaceholderSaId(DateTime dob)
        {
            for (var i = 0; i < 10000; i++)
            {
                var twelve = $"{dob:yyMMdd}{i:D4}08";
                var candidate = twelve + LuhnCheckDigit(twelve);
                if (!_db.Users.Any(u => u.SAIdNumber == candidate))
                    return candidate;
            }
            throw new InvalidOperationException("Could not allocate a placeholder ID number.");
        }

        private static int LuhnCheckDigit(string twelve)
        {
            var sum = 0;
            for (var i = 0; i < 12; i++)
            {
                var d = twelve[11 - i] - '0';
                if (i % 2 == 0) { d *= 2; if (d > 9) d -= 9; }
                sum += d;
            }
            return (10 - sum % 10) % 10;
        }

        private static string Required(string? value, string label)
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new InvalidOperationException($"{label} is required.");
            return value.Trim();
        }

        private static string Words(string? value, string label)
        {
            var text = Required(value, label);
            if (!FieldRules.IsPersonName(text))
                throw new InvalidOperationException($"{label} can only contain letters. Spaces, hyphens and apostrophes are allowed.");
            return text.Trim();
        }

        private static string Label(string? value, string label, int max = 100)
        {
            var text = Required(value, label);
            if (!FieldRules.IsCatalogueName(text, max))
                throw new InvalidOperationException($"{label} must include letters and cannot be numbers only.");
            return text.Trim();
        }

        private static string Phone(string? value, string label)
        {
            var digits = FieldRules.PhoneDigits(value);
            if (digits == null)
                throw new InvalidOperationException($"{label} must be a 10-digit South African number, for example 0821234567.");
            return digits;
        }

        private static string Hpcsa(string? value)
        {
            var text = Required(value, "HPCSA number").Trim().ToUpperInvariant();
            if (!FieldRules.IsHpcsa(text))
                throw new InvalidOperationException("HPCSA number must be two letters followed by 5 to 8 digits, for example MP1234567.");
            return text;
        }

        private static string Employee(string? value)
        {
            var text = Required(value, "Employee number").Trim().ToUpperInvariant();
            if (!FieldRules.IsEmployeeNumber(text))
                throw new InvalidOperationException("Employee number must contain letters and may include digits and hyphens, for example LT-2020-014.");
            return text;
        }

        private static string? Tube(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            return Words(value, "Tube colour");
        }

        private static string Cap(string? value, int max, string label)
        {
            var text = value?.Trim() ?? string.Empty;
            if (text.Length > max)
                throw new InvalidOperationException($"{label} cannot be longer than {max} characters.");
            return text;
        }

        private static string RequiredEmail(string? value, string label = "Email address")
        {
            var email = Required(value, label);
            if (!new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(email) || !email.Contains('.'))
                throw new InvalidOperationException($"{label} is not a valid email address.");
            return email;
        }

        private static DateTime DobFromSaId(string saId)
        {
            if (!new NMB_HlabSystem_Backend_.Validation.SouthAfricanIdAttribute().IsValid(saId))
                throw new InvalidOperationException("Please enter a valid 13-digit South African ID number.");
            var yy = int.Parse(saId[..2]);
            var year = yy <= DateTime.Today.Year % 100 ? 2000 + yy : 1900 + yy;
            if (!DateTime.TryParseExact($"{year}{saId.Substring(2, 4)}", "yyyyMMdd",
                    System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var dob)
                || dob > DateTime.Today)
                throw new InvalidOperationException("The South African ID number contains an invalid birth date.");
            return dob;
        }
        public IEnumerable<ReportRow> GetReports(DateTime startDate, DateTime endDate)
        {
            var (start, endExclusive) = ReportWindow(startDate, endDate);
            return _db.LabRequestItems
                .AsNoTracking()
                .Where(i => i.CompletedAt != null
                    && i.CompletedAt >= start
                    && i.CompletedAt < endExclusive)
                .GroupBy(i => i.TestType!.Category!.CategoryName)
                .Select(g => new ReportRow
                {
                    CategoryName = g.Key,
                    TotalTestsPerformed = g.Count()
                })
                .OrderBy(r => r.CategoryName)
                .ToList();
        }

        public void PopulateReport(ReportsViewModel model)
        {
            var (start, endExclusive) = ReportWindow(model.StartDate, model.EndDate);
            model.StartDate = start;
            model.EndDate = endExclusive.AddDays(-1);
            model.GeneratedAt = DateTime.Now;
            model.ReportRows = GetReports(model.StartDate, model.EndDate).ToList();
            model.Orders = _db.Orders.AsNoTracking()
                .Where(o => o.OrderDate >= start && o.OrderDate < endExclusive)
                .OrderBy(o => o.OrderDate)
                .ThenBy(o => o.OrderNumber)
                .Select(o => new ManagerOrderLine
                {
                    OrderNumber = o.OrderNumber,
                    Supplier = o.Supplier.SupplierName,
                    OrderedOn = o.OrderDate,
                    Status = o.Status,
                    Lines = o.Items.Count,
                    Quantity = o.Items.Sum(i => (int?)i.QuantityOrdered) ?? 0
                })
                .ToList();
            model.Stock = _db.Consumables.AsNoTracking()
                .Where(c => c.IsActive && c.QuantityOnHand <= c.ReorderLevel)
                .OrderBy(c => c.ConsumableName)
                .Select(c => new ManagerStockLine
                {
                    Consumable = c.ConsumableName,
                    Supplier = c.Supplier.SupplierName,
                    OnHand = c.QuantityOnHand,
                    ReorderLevel = c.ReorderLevel
                })
                .ToList();
        }

        public byte[] GenerateReportPdf(DateTime startDate, DateTime endDate)
        {
            var model = new ReportsViewModel { StartDate = startDate, EndDate = endDate };
            PopulateReport(model);

            var pdf = new PdfBuilder(
                "Laboratory Management Report",
                $"NMB Health Laboratory  |  {model.StartDate:d MMMM yyyy} - {model.EndDate:d MMMM yyyy}");

            pdf.SubHeading("Report details");
            pdf.Text($"Period: {model.StartDate:d MMMM yyyy} - {model.EndDate:d MMMM yyyy}");
            pdf.Text($"Generated: {model.GeneratedAt:d MMMM yyyy HH:mm}");
            pdf.Text("Filters: tests completed in this period, grouped by category; purchase orders placed in this period.");
            pdf.Text("Stock at or below reorder is the current position and is not limited to the date range.");
            pdf.Text("Tests are sorted by category. Orders are sorted by order date, then order number. Stock is sorted by consumable name.");

            pdf.Heading("Summary");
            pdf.Text($"Tests completed: {model.ReportRows.Sum(r => r.TotalTestsPerformed)}");
            pdf.Text($"Categories with completed tests: {model.ReportRows.Count}");
            pdf.Text($"Purchase orders placed: {model.Orders.Count}");
            pdf.Text($"Quantity ordered: {model.Orders.Sum(o => o.Quantity)}");
            pdf.Text($"Consumables at or below reorder: {model.Stock.Count}");

            float[] categoryWidths = { 360, 139 };
            pdf.Heading("Tests completed by category");
            if (model.ReportRows.Count == 0)
            {
                pdf.Text("No records found for the selected date range.");
            }
            else
            {
                pdf.TableHeader(new[] { "Category", "Tests completed" }, categoryWidths);
                foreach (var row in model.ReportRows)
                    pdf.Row(new[] { row.CategoryName, row.TotalTestsPerformed.ToString("N0") }, categoryWidths);
                pdf.Text($"Total: {model.ReportRows.Sum(r => r.TotalTestsPerformed):N0}", bold: true);
            }

            float[] orderWidths = { 90, 155, 78, 72, 42, 62 };
            pdf.Heading("Purchase orders placed");
            if (model.Orders.Count == 0)
            {
                pdf.Text("No records found for the selected date range.");
            }
            else
            {
                pdf.TableHeader(new[] { "Order", "Supplier", "Ordered", "Status", "Lines", "Quantity" }, orderWidths);
                foreach (var order in model.Orders)
                {
                    pdf.Row(new[]
                    {
                        order.OrderNumber,
                        order.Supplier,
                        order.OrderedOn.ToString("dd MMM yyyy"),
                        order.Status,
                        order.Lines.ToString("N0"),
                        order.Quantity.ToString("N0")
                    }, orderWidths);
                }
                pdf.Text($"Total: {model.Orders.Count:N0} order(s), {model.Orders.Sum(o => o.Quantity):N0} units", bold: true);
            }

            float[] stockWidths = { 175, 150, 58, 58, 58 };
            pdf.Heading("Consumables at or below reorder");
            pdf.Text("Current stock for active consumables. This section is not limited to the report period.");
            if (model.Stock.Count == 0)
            {
                pdf.Text("No consumables are at or below their reorder level.");
            }
            else
            {
                pdf.TableHeader(new[] { "Consumable", "Supplier", "On hand", "Reorder", "Short by" }, stockWidths);
                foreach (var line in model.Stock)
                {
                    pdf.Row(new[]
                    {
                        line.Consumable,
                        line.Supplier,
                        line.OnHand.ToString("N0"),
                        line.ReorderLevel.ToString("N0"),
                        line.Shortfall.ToString("N0")
                    }, stockWidths);
                }
                pdf.Text($"Total: {model.Stock.Count:N0} consumable(s)", bold: true);
            }

            return pdf.Build();
        }

        private static (DateTime start, DateTime endExclusive) ReportWindow(DateTime startDate, DateTime endDate)
        {
            var start = startDate.Date;
            var end = endDate.Date;
            if (start > end) (start, end) = (end, start);
            return (start, end.AddDays(1));
        }
    }
}
