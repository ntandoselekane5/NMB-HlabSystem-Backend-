using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NMB_HlabSystem_Backend_.Data;
using NMB_HlabSystem_Backend_.Models;
using NMB_HlabSystem_Backend_.Utilities;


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

        public IEnumerable<TestCategory> GetCategories() =>
            _db.TestCategories
                .Include(c => c.TestTypes)
                .Where(c => c.IsActive)
                .OrderBy(c => c.CategoryName)
                .ToList();

        public TestCategory? GetCategory(int id) =>
            _db.TestCategories.Include(c => c.TestTypes).FirstOrDefault(c => c.Id == id);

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
                    TechnicianIds = _db.LabTechnicianTestAssignments
                        .Where(a => a.TestTypeId == t.Id)
                        .Select(a => a.LabTechnicianUserId)
                        .Distinct()
                        .ToList()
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
            var fromAssignments = _db.LabTechnicianTestAssignments
                .Where(a => a.TestTypeId == t.Id)
                .Select(a => a.LabTechnicianUserId)
                .ToList();
            t.TechnicianIds = fromAssignments.Count > 0
                ? fromAssignments.Distinct().ToList()
                : t.Technicians.Select(tech => tech.UserId).ToList();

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

            SyncTestTypeAssignments(testType.Id, techs.Select(t => t.UserId));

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
            SyncTestTypeAssignments(testType.Id, techs.Select(t => t.UserId));
            return testType;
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

            testType.IsActive = false;
            _db.SaveChanges();
            return true;
        }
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
        public IEnumerable<Consumable> GetReorderAlerts()
        {
            return _db.Consumables
                .Include(c => c.Supplier)
                .Where(c => c.IsActive && c.QuantityOnHand <= c.ReorderLevel * 1.1m)
                .OrderBy(c => c.QuantityOnHand)
                .ToList();
        }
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
                return $"<li>{name} &mdash; qty {i.QuantityOrdered}</li>";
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
            if (order.Status is not ("Ordered" or "Partially complete")) return false;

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

        public IEnumerable<DoctorUser> GetDoctors()
        {
            return _db.Users
        .Include(u => u.DoctorProfile)
        .Where(u => u.IsActive && u.DoctorProfile != null)
        .Select(u => new DoctorUser
        {
            Id = u.Id,
            Name = u.FirstName,
            Surname = u.Surname,
            EmailAddress = u.Email,
            ContactNumber = u.Phone,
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

            emailAddress = emailAddress.Trim();
            if (_db.Users.Any(u => u.Email.ToLower() == emailAddress.ToLower() || u.Username.ToLower() == emailAddress.ToLower()))
                throw new InvalidOperationException("A user with that email address already exists.");

            var tempPassword = SecureTokenGenerator.GenerateTemporaryPassword();
            var user = new User
            {
                Username = emailAddress,
                Email = emailAddress,
                FirstName = name.Trim(),
                Surname = surname.Trim(),
                Phone = contactNumber.Trim(),
                SAIdNumber = UniquePlaceholderSaId("90"),
                DateOfBirth = new DateTime(1985, 1, 1),
                Address = "NMB Clinic",
                Role = UserRole.Doctor,
                IsActive = true,
                MustChangePassword = true
            };
            user.PasswordHash = _hasher.HashPassword(user, tempPassword);

            var specialty = string.IsNullOrWhiteSpace(specialization) ? "General" : specialization.Trim();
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
            var user = _db.Users.Include(u => u.DoctorProfile).FirstOrDefault(u => u.Id == id);
            if (user == null || user.DoctorProfile == null) return null;

            emailAddress = emailAddress.Trim();
            user.FirstName = name.Trim();
            user.Surname = surname.Trim();
            user.Email = emailAddress;
            user.Username = emailAddress;
            user.Phone = contactNumber.Trim();
            user.DoctorProfile.HPCSANumber = hpcsaNumber.Trim();
            user.DoctorProfile.Specialization = string.IsNullOrWhiteSpace(specialization) ? user.DoctorProfile.Specialization : specialization.Trim();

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
            var techs = _db.Users
                .Include(u => u.LabTechnicianProfile)!
                .ThenInclude(p => p!.Assignments)
                .Where(u => u.IsActive && u.LabTechnicianProfile != null)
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
                AssignedTestTypeIds = AssignedIdsFor(u.LabTechnicianProfile!)
            }).ToList();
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

            if (_db.LabTechnicianProfiles.Any(p => p.EmployeeNumber == employeeNumber))
                throw new InvalidOperationException("A technician with that employee number already exists.");

            emailAddress = emailAddress.Trim();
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
                FirstName = name.Trim(),
                Surname = surname.Trim(),
                Phone = contactNumber.Trim(),
                SAIdNumber = southAfricanIdNumber.Trim(),
                DateOfBirth = new DateTime(1990, 1, 1),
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

            emailAddress = emailAddress.Trim();
            user.FirstName = name.Trim();
            user.Surname = surname.Trim();
            user.Email = emailAddress;
            user.Username = emailAddress;
            user.SAIdNumber = southAfricanIdNumber.Trim();
            user.Phone = contactNumber.Trim();
            user.LabTechnicianProfile.EmployeeNumber = employeeNumber.Trim();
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
            var user = _db.Users.FirstOrDefault(u => u.Id == id);
            if (user == null) return false;
            user.IsActive = false;
            _db.SaveChanges();
            return true;
        }

        private string UniquePlaceholderSaId(string prefix2)
        {
            for (var i = 0; i < 500; i++)
            {
                var candidate = $"{prefix2}0101{i:D4}008";
                if (candidate.Length > 13) candidate = candidate[..13];
                while (candidate.Length < 13) candidate += "0";
                if (!_db.Users.Any(u => u.SAIdNumber == candidate))
                    return candidate;
            }
            return Guid.NewGuid().ToString("N")[..13];
        }
        public IEnumerable<ReportRow> GetReports(DateTime startDate, DateTime endDate)
        {
            var end = endDate.Date.AddDays(1);
            return _db.LabRequestItems
                .AsNoTracking()
                .Include(i => i.TestType)!
                .ThenInclude(t => t!.Category)
                .Where(i => i.CompletedAt != null
                    && i.CompletedAt >= startDate.Date
                    && i.CompletedAt < end)
                .AsEnumerable()
                .GroupBy(i => i.TestType?.Category?.CategoryName ?? "Uncategorised")
                .Select(g => new ReportRow
                {
                    CategoryName = g.Key,
                    TotalTestsPerformed = g.Count()
                })
                .OrderBy(r => r.CategoryName)
                .ToList();
        }

        public byte[] GenerateReportPdf(DateTime startDate, DateTime endDate)
        {
            var rows = GetReports(startDate, endDate).ToList();
            var pdf = new PdfBuilder(
                "Tests performed by category",
                $"NMB Haematology Lab  |  {startDate:dd MMM yyyy} ? {endDate:dd MMM yyyy}");

            pdf.Text($"Total completed tests: {rows.Sum(r => r.TotalTestsPerformed)}");

            float[] widths = { 360, 140 };
            pdf.Heading("By category");
            pdf.TableHeader(new[] { "Category", "Total tests" }, widths);
            foreach (var row in rows)
                pdf.Row(new[] { row.CategoryName, row.TotalTestsPerformed.ToString() }, widths);

            if (rows.Count == 0)
                pdf.Text("No completed tests in this date range.");

            return pdf.Build();
        }
    }
}
