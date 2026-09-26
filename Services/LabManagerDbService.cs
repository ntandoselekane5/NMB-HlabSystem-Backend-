using Microsoft.EntityFrameworkCore;
using NMB_HlabSystem_Backend_.Data;
using NMB_HlabSystem_Backend_.Models;


namespace NMB_HlabSystem_Backend_.Services
{
    public class LabManagerDbService : ILabManagerService
    {
        private readonly ApplicationDbContext _db;

        public LabManagerDbService(ApplicationDbContext db)
        {
            _db = db;
        }

        // --------------------------------------------------------
        // CATEGORIES
        // --------------------------------------------------------
        public IEnumerable<TestCategory> GetCategories() =>
            _db.TestCategories.Where(c => c.IsActive).OrderBy(c => c.CategoryName).ToList();

        public TestCategory? GetCategory(int id) => _db.TestCategories.FirstOrDefault(c => c.Id == id);

        public TestCategory CreateCategory(string categoryName, string description)
        {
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

            if (_db.TestCategories.Any(x => x.IsActive && x.Id != id && x.CategoryName == categoryName))
                throw new InvalidOperationException("A category with that name already exists.");

            category.CategoryName = categoryName;
            category.Description = description;
            _db.SaveChanges();
            return category;
        }

        public bool DeleteCategory(int id)
        {
            var category = _db.TestCategories.FirstOrDefault(c => c.Id == id);
            if (category == null) return false;
            if (_db.TestTypes.Any(t => t.IsActive && t.CategoryId == id)) return false;

            category.IsActive = false;
            _db.SaveChanges();
            return true;
        }

        // --------------------------------------------------------
        // SAMPLE TYPES
        // --------------------------------------------------------
        public IEnumerable<SampleType> GetSampleTypes() =>
            _db.SampleTypes.Where(s => s.IsActive).OrderBy(s => s.Name).ToList();

        public SampleType? GetSampleType(int id) => _db.SampleTypes.FirstOrDefault(s => s.Id == id);

        public SampleType CreateSampleType(string name, string description, string? tubeColour = null)
        {
            if (_db.SampleTypes.Any(x => x.IsActive && x.Name == name))
                throw new InvalidOperationException("A sample type with that name already exists.");

            var sampleType = new SampleType
            {
                Name = name,
                Description = description,
                TubeColour = string.IsNullOrWhiteSpace(tubeColour) ? null : tubeColour.Trim(),
                IsActive = true
            };
            _db.SampleTypes.Add(sampleType);
            _db.SaveChanges();
            return sampleType;
        }

        public SampleType? UpdateSampleType(int id, string name, string description, string? tubeColour = null)
        {
            var sampleType = _db.SampleTypes.FirstOrDefault(s => s.Id == id);
            if (sampleType == null) return null;

            if (_db.SampleTypes.Any(x => x.IsActive && x.Id != id && x.Name == name))
                throw new InvalidOperationException("A sample type with that name already exists.");

            sampleType.Name = name;
            sampleType.Description = description;
            sampleType.TubeColour = string.IsNullOrWhiteSpace(tubeColour) ? null : tubeColour.Trim();
            _db.SaveChanges();
            return sampleType;
        }

        public bool DeleteSampleType(int id)
        {
            var sampleType = _db.SampleTypes.FirstOrDefault(s => s.Id == id);
            if (sampleType == null) return false;
            if (_db.TestTypes.Any(t => t.IsActive && t.SampleTypeId == id)) return false;

            sampleType.IsActive = false;
            _db.SaveChanges();
            return true;
        }

        // --------------------------------------------------------
        // TEST TYPES (With Many-To-Many Handling)
        // --------------------------------------------------------
        public IEnumerable<TestType> GetTestTypes()
        {
            return _db.TestTypes
                .AsNoTracking()
                .AsSplitQuery()
                .Where(t => t.IsActive)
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
                    ConsumableIds = t.Consumables.Select(c => c.Id).ToList(),
                    TechnicianIds = t.Technicians.Select(tech => tech.UserId).ToList()
                })
                .OrderBy(t => t.TestName)
                .ToList();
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
            t.TechnicianIds = t.Technicians.Select(tech => tech.UserId).ToList();

            return t;
        }

        public TestType CreateTestType(string testName, int categoryId, int sampleTypeId, string unitOfMeasurement,
            decimal minRange, decimal maxRange, int turnaroundTimeMinutes,
            IEnumerable<int> consumableIds, IEnumerable<int> technicianIds)
        {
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
                IsActive = true
            };

            var consumables = _db.Consumables.Where(c => c.IsActive && consumableIds.Contains(c.Id)).ToList();
            foreach (var c in consumables) testType.Consumables.Add(c);

            var techs = _db.LabTechnicianProfiles.Where(t => technicianIds.Contains(t.UserId)).ToList();
            foreach (var t in techs) testType.Technicians.Add(t);

            _db.TestTypes.Add(testType);
            _db.SaveChanges();

            return testType;
        }

        public TestType? UpdateTestType(int id, string testName, int categoryId, int sampleTypeId, string unitOfMeasurement,
            decimal minRange, decimal maxRange, int turnaroundTimeMinutes,
            IEnumerable<int> consumableIds, IEnumerable<int> technicianIds)
        {
            var testType = _db.TestTypes
                .Include(t => t.Consumables)
                .Include(t => t.Technicians)
                .FirstOrDefault(t => t.Id == id);

            if (testType == null) return null;
            if (_db.TestTypes.Any(x => x.IsActive && x.Id != id && x.TestName == testName))
                throw new InvalidOperationException("A test type with that name already exists.");

            testType.TestName = testName;
            testType.CategoryId = categoryId;
            testType.SampleTypeId = sampleTypeId;
            testType.UnitOfMeasurement = unitOfMeasurement;
            testType.NormalRangeMin = minRange;
            testType.NormalRangeMax = maxRange;
            testType.TurnaroundTimeMinutes = turnaroundTimeMinutes;

            // Clear and reload Many-To-Many relationships
            testType.Consumables.Clear();
            var consumables = _db.Consumables.Where(c => c.IsActive && consumableIds.Contains(c.Id)).ToList();
            foreach (var c in consumables) testType.Consumables.Add(c);

            testType.Technicians.Clear();
            var techs = _db.LabTechnicianProfiles.Where(t => technicianIds.Contains(t.UserId)).ToList();
            foreach (var t in techs) testType.Technicians.Add(t);

            _db.SaveChanges();
            return testType;
        }

        public bool DeleteTestType(int id)
        {
            var testType = _db.TestTypes.FirstOrDefault(t => t.Id == id);
            if (testType == null) return false;

            testType.IsActive = false;
            _db.SaveChanges();
            return true;
        }

        // --------------------------------------------------------
        // CONSUMABLES
        // --------------------------------------------------------
        public IEnumerable<Consumable> GetConsumables()
        {
            return _db.Consumables
                .Include(c => c.Supplier)
                .Where(c => c.IsActive)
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
                .OrderBy(c => c.ConsumableName)
                .ToList();
        }

        public Consumable? GetConsumable(int id) => _db.Consumables.Include(c => c.Supplier).FirstOrDefault(c => c.Id == id);

        public Consumable CreateConsumable(string name, int reorderLevel, int quantityOnHand, int supplierId)
        {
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

            consumable.IsActive = false;
            _db.SaveChanges();
            return true;
        }

        public bool AdjustStock(int consumableId, int value, string mode)
        {
            var consumable = _db.Consumables.FirstOrDefault(c => c.Id == consumableId);
            if (consumable == null) return false;

            if (mode.Equals("set", StringComparison.OrdinalIgnoreCase))
                consumable.QuantityOnHand = value;
            else if (mode.Equals("increase", StringComparison.OrdinalIgnoreCase))
                consumable.QuantityOnHand += value;
            else if (mode.Equals("decrease", StringComparison.OrdinalIgnoreCase))
                consumable.QuantityOnHand -= value;

            _db.SaveChanges();
            return true;
        }

        // Based on the ONP400 Spec: "Identify consumables near or below reorder level (within 10% of re-order level)"
        public IEnumerable<Consumable> GetReorderAlerts()
        {
            return _db.Consumables
                .Include(c => c.Supplier)
                .Where(c => c.IsActive && c.QuantityOnHand <= c.ReorderLevel * 1.1m)
                .OrderBy(c => c.QuantityOnHand)
                .ToList();
        }

        // --------------------------------------------------------
        // SUPPLIERS
        // --------------------------------------------------------
        public IEnumerable<Supplier> GetSuppliers() =>
            _db.Suppliers.Where(s => s.IsActive).OrderBy(s => s.SupplierName).ToList();

        public Supplier? GetSupplier(int id) => _db.Suppliers.FirstOrDefault(s => s.Id == id);

        public Supplier CreateSupplier(string supplierName, string contactPerson, string emailAddress)
        {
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

            supplier.IsActive = false;
            _db.SaveChanges();
            return true;
        }

        // --------------------------------------------------------
        // ORDERS
        // --------------------------------------------------------
        public IEnumerable<Order> GetOrders() =>
            _db.Orders.Include(o => o.Items).Where(o => o.IsActive).OrderByDescending(o => o.OrderDate).ToList();

        public Order? GetOrder(int id) => _db.Orders.Include(o => o.Items).FirstOrDefault(o => o.Id == id);

        public Order CreateOrder(int supplierId, IEnumerable<(int ConsumableId, int Quantity)> items, string? orderNumber = null)
        {
            if (!_db.Suppliers.Any(s => s.IsActive && s.Id == supplierId))
                throw new InvalidOperationException("The selected supplier does not exist.");

            var order = new Order
            {
                SupplierId = supplierId,
                OrderNumber = string.IsNullOrWhiteSpace(orderNumber) ? $"ORD-{DateTime.Today:yyyyMMdd}-{new Random().Next(1000, 9999)}" : orderNumber,
                OrderDate = DateTime.Today,
                Status = "Ordered",
                IsActive = true
            };

            foreach (var item in items)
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
            return order;
        }

        public bool DeleteOrder(int id)
        {
            var order = _db.Orders.Include(o => o.Items).FirstOrDefault(o => o.Id == id);
            if (order == null) return false;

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
            if (order == null || order.Status == "Received") return false;

            order.Status = "Received";
            order.DateCompleted = DateTime.Today;

            foreach (var item in order.Items)
            {
                item.Status = "Received";
                item.DateReceived = DateTime.Today;

                var consumable = _db.Consumables.FirstOrDefault(c => c.Id == item.ConsumableId);
                if (consumable != null)
                {
                    consumable.QuantityOnHand += item.QuantityOrdered;
                }
            }

            _db.SaveChanges();
            return true;
        }

        public bool CancelOrder(int orderId, string reason)
        {
            var order = _db.Orders.Include(o => o.Items).FirstOrDefault(o => o.Id == orderId);
            if (order == null || order.Status != "Ordered") return false;

            order.Status = "Cancelled";
            order.CancellationReason = reason;
            order.DateCancelled = DateTime.Today;

            foreach (var item in order.Items)
            {
                item.Status = "Cancelled";
                item.CancellationReason = reason;
                item.DateCancelled = DateTime.Today;
            }

            _db.SaveChanges();
            return true;
        }

        // --------------------------------------------------------
        // DOCTORS & TECHNICIANS (Mapped to System Users)
        // --------------------------------------------------------

        // Note: The ONP400 Spec mandates that users are emailed an auto-generated password that they must change on first login. 
        // In your real deployment, you must hash this password before saving to the DB.
        private static string GenerateTempPassword() => "Temp@" + Guid.NewGuid().ToString("N").Substring(0, 6).ToUpperInvariant();

        public IEnumerable<DoctorUser> GetDoctors()
        {
            return _db.Users
        .Include(u => u.DoctorProfile)
        .Where(u => u.IsActive && u.DoctorProfile != null)
        .Select(u => new DoctorUser
        {
            Id = u.Id,
            Name = u.FirstName,                 // Fixed mapping
            Surname = u.Surname,           // Fixed mapping
            EmailAddress = u.Email,
            ContactNumber = u.Phone, // Fixed mapping
            HpcsaNumber = u.DoctorProfile!.HPCSANumber
        }).ToList();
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
            if (_db.DoctorProfiles.Any(p => p.HPCSANumber == hpcsaNumber))
                throw new InvalidOperationException("A doctor with that HPCSA number already exists.");

            if (_db.Users.Any(u => u.Email == emailAddress))
                throw new InvalidOperationException("A user with that email address already exists.");

            var user = new User
            {
                Username = emailAddress,
                Email = emailAddress,
                FirstName = name,
                Surname = surname,
                Phone = contactNumber,
                Role = UserRole.Doctor,
                IsActive = true,
                PasswordHash = "TEMP_HASHED_PASSWORD"
            };

            var profile = new DoctorProfile
            {
                HPCSANumber = hpcsaNumber,
                Specialization = specialization // <-- Fixed: Now mapping the specialty correctly!
            };

            user.DoctorProfile = profile;
            _db.Users.Add(user);
            _db.SaveChanges();

            return new DoctorUser
            {
                Id = user.Id,
                Name = name,
                Surname = surname,
                EmailAddress = user.Email,
                HpcsaNumber = hpcsaNumber,
                Specialty = specialization,
                ContactNumber = contactNumber,
                Password = GenerateTempPassword()
            };
        }

        public DoctorUser? UpdateDoctor(int id, string name, string surname, string hpcsaNumber, string specialization, string emailAddress, string contactNumber)
        {
            var user = _db.Users.Include(u => u.DoctorProfile).FirstOrDefault(u => u.Id == id);
            if (user == null || user.DoctorProfile == null) return null;

            user.Email = emailAddress;
            user.Username = emailAddress;
            user.DoctorProfile.HPCSANumber = hpcsaNumber;
            user.DoctorProfile.Specialization = specialization;
            user.Phone = contactNumber;

            _db.SaveChanges();
            return GetDoctor(id);
        }

        public bool DeleteDoctor(int id)
        {
            var user = _db.Users.FirstOrDefault(u => u.Id == id);
            if (user == null) return false;
            user.IsActive = false;
            _db.SaveChanges();
            return true;
        }

        public IEnumerable<LabTechnicianUser> GetLabTechnicians()
        {
            return _db.Users
        .Include(u => u.LabTechnicianProfile)
        .Where(u => u.IsActive && u.LabTechnicianProfile != null)
        .Select(u => new LabTechnicianUser
        {
            Id = u.Id,
            Name = u.FirstName,                 // Fixed mapping
            Surname = u.Surname,           // Fixed mapping
            EmailAddress = u.Email,
            ContactNumber = u.Phone, // Fixed mapping
            SouthAfricanIdNumber = u.SAIdNumber,
            EmployeeNumber = u.LabTechnicianProfile!.EmployeeNumber
        }).ToList();
        }

        public LabTechnicianUser? GetLabTechnician(int id)
        {
            return _db.Users
                .Include(u => u.LabTechnicianProfile)
                .Where(u => u.Id == id && u.LabTechnicianProfile != null)
                .Select(u => new LabTechnicianUser
                {
                    Id = u.Id,
                    Name = u.FirstName,
                    Surname = u.Surname,
                    EmailAddress = u.Email,
                    ContactNumber = u.Phone,
                    SouthAfricanIdNumber = u.SAIdNumber,
                    EmployeeNumber = u.LabTechnicianProfile!.EmployeeNumber
                })
                .FirstOrDefault();
        }

        public LabTechnicianUser CreateLabTechnician(string name, string surname, string southAfricanIdNumber, string employeeNumber, string emailAddress, string contactNumber, IEnumerable<int> assignedTestTypeIds)
        {
            if (_db.LabTechnicianProfiles.Any(p => p.EmployeeNumber == employeeNumber))
                throw new InvalidOperationException("A technician with that employee number already exists.");

            var user = new User
            {
                Username = emailAddress,
                Email = emailAddress,
                FirstName = name,                     // Fixed mapping
                Surname = surname,               // Fixed mapping
                Phone = contactNumber,   // Fixed mapping
                SAIdNumber = southAfricanIdNumber,
                Role = UserRole.LabTechnician,   // CRITICAL: Must assign the role enum
                IsActive = true,
                PasswordHash = "TEMP_HASHED_PASSWORD" // Avoids DB null constraint on passwords
            };

            var profile = new LabTechnicianProfile
            {
                EmployeeNumber = employeeNumber
            };

            user.LabTechnicianProfile = profile;
            _db.Users.Add(user);
            _db.SaveChanges(); // Will now succeed

            return new LabTechnicianUser { Id = user.Id, EmployeeNumber = employeeNumber, Password = GenerateTempPassword() };
        }

        public LabTechnicianUser? UpdateLabTechnician(int id, string name, string surname, string southAfricanIdNumber, string employeeNumber, string emailAddress, string contactNumber, IEnumerable<int> assignedTestTypeIds)
        {
            var user = _db.Users.Include(u => u.LabTechnicianProfile).FirstOrDefault(u => u.Id == id);
            if (user == null || user.LabTechnicianProfile == null) return null;

            user.Email = emailAddress;
            user.Username = emailAddress;
            user.SAIdNumber = southAfricanIdNumber;
            user.LabTechnicianProfile.EmployeeNumber = employeeNumber;

            _db.SaveChanges();
            return GetLabTechnician(id);
        }

        public bool DeleteLabTechnician(int id)
        {
            var user = _db.Users.FirstOrDefault(u => u.Id == id);
            if (user == null) return false;
            user.IsActive = false;
            _db.SaveChanges();
            return true;
        }

        // --------------------------------------------------------
        // REPORTS
        // --------------------------------------------------------
        public IEnumerable<ReportRow> GetReports(DateTime startDate, DateTime endDate)
        {
            // You will need a TestPerformanceRecord DbSet eventually to query historical data correctly. 
            // For now, returning an empty list to satisfy the interface until you build the Technician Subsystem tracking.
            return new List<ReportRow>();
        }

        public string GenerateReportPdf(DateTime startDate, DateTime endDate)
        {
            // To fulfill the ONP400 requirement of PDF generation, you will likely implement a library like iText7 or DinkToPdf here later.
            // Returning the stub PDF string for now so the controller compiles.
            var lines = new List<string>
            {
                "%PDF-1.4",
                "1 0 obj << /Type /Catalog /Pages 2 0 R >> endobj",
                "2 0 obj << /Type /Pages /Kids [3 0 R] /Count 1 >> endobj",
                "3 0 obj << /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Contents 4 0 R /Resources << /Font << /F1 5 0 R >> >> >> endobj",
                "4 0 obj << /Length 0 >> stream\nendstream endobj",
                "5 0 obj << /Type /Font /Subtype /Type1 /BaseFont /Helvetica >> endobj"
            };
            return string.Join(Environment.NewLine, lines);
        }
    }
}
