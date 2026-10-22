using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NMB_HlabSystem_Backend_.Data;
using NMB_HlabSystem_Backend_.Models;
using NMB_HlabSystem_Backend_.Services;

namespace NMB_HlabSystem_Backend_.Controllers
{
    [Authorize(Roles = nameof(UserRole.LabManager))]
    public class LabManagerController : BaseProfileController
    {
        private readonly ILabManagerService _labManagerService;
        public LabManagerController(ApplicationDbContext db, ILabManagerService labManagerService)
                    : base(db)
        {
            _labManagerService = labManagerService;
        }

        protected override string LayoutPath => "~/Views/Shared/_LabManagerLayout.cshtml";

        public IActionResult Index() => RedirectToAction(nameof(Dashboard));

        public IActionResult Dashboard()
        {
            ViewBag.CategoryCount = Db.TestCategories.Count(c => c.IsActive);
            ViewBag.TestTypeCount = Db.TestTypes.Count(t => t.IsActive);
            ViewBag.SampleTypeCount = Db.SampleTypes.Count(s => s.IsActive);
            ViewBag.ConsumableCount = Db.Consumables.Count(c => c.IsActive);
            ViewBag.SupplierCount = Db.Suppliers.Count(s => s.IsActive);
            ViewBag.OrderCount = Db.Orders.Count(o => o.IsActive);
            ViewBag.DoctorCount = Db.Users.Count(u => u.IsActive && u.Role == UserRole.Doctor);
            ViewBag.TechnicianCount = Db.Users.Count(u => u.IsActive && u.Role == UserRole.LabTechnician);
            ViewBag.ConsumableAlertCount = Db.Consumables.Count(c =>
                c.IsActive && c.QuantityOnHand <= c.ReorderLevel * 1.1m);
            ViewBag.ActiveRequestCount = Db.LabTestRequests.Count(r =>
                r.RequestStatusId != StatusMapper.RequestReleased
                && r.RequestStatusId != StatusMapper.RequestCancelled);
            ViewBag.AwaitingReviewCount = Db.LabRequestItems.Count(i =>
                i.ProgressStatusId == StatusMapper.ProgressCompleted
                && i.TestRequest.RequestStatusId != StatusMapper.RequestCancelled);
            ViewBag.UrgentCount = Db.LabTestRequests.Count(r =>
                (r.Urgency == "Stat" || r.Urgency == "STAT" || r.Urgency == "Urgent")
                && r.RequestStatusId != StatusMapper.RequestReleased
                && r.RequestStatusId != StatusMapper.RequestCancelled);

            return View();
        }
        public IActionResult Consumables()
        {
            ViewBag.SupplierNames = _labManagerService.GetSuppliers(includeArchived: true)
                .ToDictionary(x => x.Id, x => x.SupplierName);

            return View("Consumables/Index", _labManagerService.GetConsumables(includeArchived: true).ToList());
        }

        public IActionResult ConsumableDetails(int id)
        {
            var model = _labManagerService.GetConsumable(id);
            if (model == null) return NotFound();
            ViewBag.SupplierNames = _labManagerService.GetSuppliers()
                .ToDictionary(x => x.Id, x => x.SupplierName);
            return View("Consumables/Details", model);
        }

        [HttpGet]
        public IActionResult CreateConsumable()
        {
            ViewBag.Suppliers = _labManagerService.GetSuppliers().ToList();
            return View("Consumables/Create");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult CreateConsumable(IFormCollection form)
        {
            try
            {
                var name = GetValue(form, "ConsumableName", "Name");
                var reorderLevel = int.Parse(GetValue(form, "ReorderLevel", "Reorder") ?? "0");
                var quantityOnHand = int.Parse(GetValue(form, "QuantityOnHand", "Quantity") ?? "0");
                var supplierId = int.Parse(GetValue(form, "SupplierId", "Supplier") ?? "0");
                _labManagerService.CreateConsumable(name ?? string.Empty, reorderLevel, quantityOnHand, supplierId);
                TempData["StatusMessage"] = "Consumable created.";
                return RedirectToAction(nameof(Consumables));
            }
            catch (Exception ex)
            {
                TempData["StatusMessage"] = Friendly(ex, "Unable to create consumable. Please verify your values.");
                return RedirectToAction(nameof(Consumables));
            }
        }

        [HttpGet]
        public IActionResult EditConsumable(int id)
        {
            var model = _labManagerService.GetConsumable(id);
            if (model == null) return NotFound();
            ViewBag.Suppliers = _labManagerService.GetSuppliers().ToList();
            return View("Consumables/Edit", model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult EditConsumable(IFormCollection form)
        {
            try
            {
                var id = ReadInt(form, "ConsumableId", "Consumable");
                var name = form["ConsumableName"].ToString();
                var supplierId = ReadInt(form, "SupplierId", "Supplier");
                var reorderLevel = ReadInt(form, "ReorderLevel", "Reorder level");
                var quantityOnHand = ReadInt(form, "QuantityOnHand", "Quantity on hand");

                TempData["StatusMessage"] = _labManagerService.UpdateConsumable(id, name, reorderLevel, quantityOnHand, supplierId) == null
                    ? "That consumable no longer exists."
                    : "Consumable updated successfully.";
                return RedirectToAction(nameof(Consumables));
            }
            catch (Exception ex)
            {
                TempData["StatusMessage"] = Friendly(ex, "Unable to update consumable. Please verify your values.");
                return RedirectToAction(nameof(Consumables));
            }
        }

        [HttpGet]
        public IActionResult DeleteConsumable(int id)
        {
            var consumable = _labManagerService.GetConsumable(id);
            if (consumable == null)
            {
                return NotFound();
            }

            var supplier = _labManagerService.GetSupplier(consumable.SupplierId);

            var viewModel = new NMB_HlabSystem_Backend_.ViewModels.DeleteConsumableViewModel
            {
                Id = consumable.Id,
                ConsumableName = consumable.ConsumableName,
                SupplierName = supplier?.SupplierName ?? "Unknown Supplier",
                ReorderLevel = consumable.ReorderLevel,
                QuantityOnHand = consumable.QuantityOnHand
            };
            return View("Consumables/Delete", viewModel);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult DeleteConsumable(int id, int? consumableId)
        {
            var deleteId = consumableId ?? id;
            TempData["StatusMessage"] = _labManagerService.DeleteConsumable(deleteId)
                ? "Consumable archived."
                : "Unable to archive this consumable. It may not exist, or active test types still use it.";
            return RedirectToAction(nameof(Consumables));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult RestoreConsumable(int id)
        {
            TempData["StatusMessage"] = _labManagerService.RestoreConsumable(id)
                ? "Consumable restored."
                : "Unable to restore this consumable. Restore its supplier first, or another active consumable already uses that name.";
            return RedirectToAction(nameof(Consumables));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult IncreaseStock(IFormCollection form)
        {
            try
            {
                var consumableId = int.Parse(GetValue(form, "ConsumableId", "ConsumableID") ?? "0");
                var adjustAmount = int.Parse(GetValue(form, "AdjustAmount", "AdjustmentValue") ?? "0");
                var success = consumableId > 0 && adjustAmount > 0 && _labManagerService.AdjustStock(consumableId, adjustAmount, "increase");
                TempData["StatusMessage"] = success ? "Stock increased successfully." : "Unable to increase stock.";
                return RedirectToAction(nameof(ConsumableDetails), new { id = consumableId });
            }
            catch (Exception)
            {
                TempData["StatusMessage"] = "Unable to increase stock.";
                return RedirectToAction(nameof(Consumables));
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult DecreaseStock(IFormCollection form)
        {
            try
            {
                var consumableId = int.Parse(GetValue(form, "ConsumableId", "ConsumableID") ?? "0");
                var adjustAmount = int.Parse(GetValue(form, "AdjustAmount", "AdjustmentValue") ?? "0");
                var success = consumableId > 0 && adjustAmount > 0 && _labManagerService.AdjustStock(consumableId, adjustAmount, "decrease");
                TempData["StatusMessage"] = success ? "Stock decreased successfully." : "Unable to decrease stock. The amount must be positive and cannot exceed the quantity on hand.";
                return RedirectToAction(nameof(ConsumableDetails), new { id = consumableId });
            }
            catch (Exception)
            {
                TempData["StatusMessage"] = "Unable to decrease stock.";
                return RedirectToAction(nameof(Consumables));
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult SetStock(IFormCollection form)
        {
            try
            {
                var consumableId = int.Parse(GetValue(form, "ConsumableId", "ConsumableID") ?? "0");
                var newQuantity = int.Parse(GetValue(form, "NewQuantity", "NewValue") ?? "0");
                var success = consumableId > 0 && _labManagerService.AdjustStock(consumableId, newQuantity, "set");
                TempData["StatusMessage"] = success ? "Stock level updated." : "Unable to set stock level. The quantity cannot be negative.";
                return RedirectToAction(nameof(ConsumableDetails), new { id = consumableId });
            }
            catch (Exception)
            {
                TempData["StatusMessage"] = "Unable to set stock level.";
                return RedirectToAction(nameof(Consumables));
            }
        }

        [HttpGet]
        public IActionResult TestTypes()
        {
            var testTypes = _labManagerService.GetTestTypes(includeArchived: true);
            var categories = _labManagerService.GetCategories(includeArchived: true);
            var sampleTypes = _labManagerService.GetSampleTypes(includeArchived: true);

            var viewModels = testTypes.Select(t => new NMB_HlabSystem_Backend_.ViewModels.TestTypeDetailsViewModel
            {
                Id = t.Id,
                TestName = t.TestName,
                CategoryName = categories.FirstOrDefault(c => c.Id == t.CategoryId)?.CategoryName ?? "Unknown",
                SampleTypeName = sampleTypes.FirstOrDefault(s => s.Id == t.SampleTypeId)?.Name ?? "Unknown",
                UnitOfMeasurement = t.UnitOfMeasurement,
                NormalRangeMin = t.NormalRangeMin,
                NormalRangeMax = t.NormalRangeMax,
                TurnaroundTimeMinutes = t.TurnaroundTimeMinutes,
                IsActive = t.IsActive
            }).ToList();

            return View("TestTypes/Index", viewModels);
        }

        public IActionResult TestTypeDetails(int id)
        {
            var model = _labManagerService.GetTestType(id);
            if (model == null) return NotFound();
            var category = _labManagerService.GetCategory(model.CategoryId);
            var sampleType = _labManagerService.GetSampleType(model.SampleTypeId);
            var consumables = _labManagerService.GetConsumables()
                .Where(c => model.ConsumableIds.Contains(c.Id))
                .ToList();
            ViewBag.Consumables = consumables;
            var technicians = _labManagerService.GetLabTechnicians()
                .Where(t => model.TechnicianIds.Contains(t.Id))
                .ToList();
            ViewBag.Technicians = technicians;
            var viewModel = new NMB_HlabSystem_Backend_.ViewModels.TestTypeDetailsViewModel
            {
                Id = model.Id,
                TestName = model.TestName,
                CategoryName = category?.CategoryName ?? "Unknown",
                SampleTypeName = sampleType?.Name ?? "Unknown",
                UnitOfMeasurement = model.UnitOfMeasurement,
                NormalRangeMin = model.NormalRangeMin,
                NormalRangeMax = model.NormalRangeMax,
                TurnaroundTimeMinutes = model.TurnaroundTimeMinutes,
                ConsumableNames = consumables.Select(c =>
                {
                    var qty = model.ConsumableQuantities.TryGetValue(c.Id, out var q) && q > 0 ? q : 1;
                    return $"{c.ConsumableName} x {qty}";
                }).ToList(),
                TechnicianNames = technicians.Select(t => $"{t.Name} {t.Surname}").ToList(),
                EquipmentNames = _labManagerService.GetBenchEquipment()
                    .Where(e => model.BenchEquipmentIds.Contains(e.Id))
                    .Select(e => e.Name)
                    .ToList()
            };
            return View("TestTypes/Details", viewModel);
        }

        [HttpGet]
        public IActionResult CreateTestType()
        {
            ViewBag.Categories = _labManagerService.GetCategories().ToList();
            ViewBag.SampleTypes = _labManagerService.GetSampleTypes().ToList();
            ViewBag.Consumables = _labManagerService.GetConsumables().ToList();
            ViewBag.Technicians = _labManagerService.GetLabTechnicians()
                .OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(t => t.Surname, StringComparer.OrdinalIgnoreCase)
                .ToList();
            ViewBag.Equipment = _labManagerService.GetBenchEquipment().ToList();
            return View("TestTypes/Create");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult CreateTestType(IFormCollection form)
        {
            try
            {
                // Safe parsing of standard fields
                var testName = form["TestName"].ToString();
                var categoryId = ReadInt(form, "CategoryId", "Category");
                var sampleTypeId = ReadInt(form, "SampleTypeId", "Sample type");
                var unitOfMeasurement = form["UnitOfMeasurement"].ToString();
                var minRange = ReadDecimal(form, "NormalRangeMin", "Normal range minimum");
                var maxRange = ReadDecimal(form, "NormalRangeMax", "Normal range maximum");
                var turnaroundTime = ReadInt(form, "TurnaroundTimeMinutes", "Turnaround time");
                var consumableQuantities = ReadConsumableQuantities(form);
                var technicianIds = ReadIds(form, "TechnicianIds");
                var equipmentIds = ReadIds(form, "EquipmentIds");
                var viability = ReadOptionalInt(form, "SpecimenViabilityMinutes", "Specimen viability override");
                var refrigerated = ReadOptionalInt(form, "RefrigeratedStabilityMinutes", "Refrigerated stability override");

                _labManagerService.CreateTestType(
                    testName, categoryId, sampleTypeId, unitOfMeasurement,
                    minRange, maxRange, turnaroundTime, consumableQuantities, technicianIds,
                    equipmentIds, viability, refrigerated
                );

                TempData["StatusMessage"] = "Test type successfully created.";
                return RedirectToAction(nameof(TestTypes));
            }
            catch (Exception ex)
            {
                // If it fails (like a duplicate name), output exactly why
                TempData["StatusMessage"] = Friendly(ex, "Unable to create test type.");
                return RedirectToAction(nameof(TestTypes));
            }
        }

        [HttpGet]
        public IActionResult EditTestType(int id)
        {
            var testType = _labManagerService.GetTestType(id);
            if (testType == null) return NotFound();

            var allConsumables = _labManagerService.GetConsumables();
            var consumableCheckboxes = allConsumables.Select(c => new NMB_HlabSystem_Backend_.ViewModels.CheckboxItemViewModel
            {
                Id = c.Id,
                Name = c.ConsumableName,
                IsSelected = testType.ConsumableQuantities.ContainsKey(c.Id) || testType.ConsumableIds.Contains(c.Id),
                Quantity = testType.ConsumableQuantities.TryGetValue(c.Id, out var qty) ? qty : 1
            }).ToList();

            var allTechnicians = _labManagerService.GetLabTechnicians()
                .OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(t => t.Surname, StringComparer.OrdinalIgnoreCase);
            var technicianCheckboxes = allTechnicians.Select(t => new NMB_HlabSystem_Backend_.ViewModels.CheckboxItemViewModel
            {
                Id = t.Id,
                Name = $"{t.Name} {t.Surname}",
                IsSelected = testType.TechnicianIds.Contains(t.Id)
            }).ToList();

            var viewModel = new NMB_HlabSystem_Backend_.ViewModels.EditTestTypeViewModel
            {
                Id = testType.Id,
                TestName = testType.TestName,
                CategoryId = testType.CategoryId,
                SampleTypeId = testType.SampleTypeId,
                UnitOfMeasurement = testType.UnitOfMeasurement,
                NormalRangeMin = testType.NormalRangeMin,
                NormalRangeMax = testType.NormalRangeMax,
                TurnaroundTimeMinutes = testType.TurnaroundTimeMinutes,
                AvailableCategories = _labManagerService.GetCategories().ToList(),
                AvailableSampleTypes = _labManagerService.GetSampleTypes().ToList(),
                AvailableConsumables = consumableCheckboxes,
                AvailableTechnicians = technicianCheckboxes,
                AvailableEquipment = _labManagerService.GetBenchEquipment().Select(e => new NMB_HlabSystem_Backend_.ViewModels.CheckboxItemViewModel
                {
                    Id = e.Id,
                    Name = e.Name,
                    IsSelected = testType.BenchEquipmentIds.Contains(e.Id)
                }).ToList(),
                SpecimenViabilityMinutes = testType.SpecimenViabilityMinutes,
                RefrigeratedStabilityMinutes = testType.RefrigeratedStabilityMinutes
            };

            return View("TestTypes/Edit", viewModel);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult EditTestType(IFormCollection form)
        {
            try
            {
                // Safe parsing: defaults to 0 instead of crashing if the form data is missing
                var id = ReadInt(form, "TestTypeID", "Test type");
                var testName = form["TestName"].ToString();
                var categoryId = ReadInt(form, "CategoryId", "Category");
                var sampleTypeId = ReadInt(form, "SampleTypeId", "Sample type");
                var unitOfMeasurement = form["UnitOfMeasurement"].ToString();
                var minRange = ReadDecimal(form, "NormalRangeMin", "Normal range minimum");
                var maxRange = ReadDecimal(form, "NormalRangeMax", "Normal range maximum");
                var turnaroundTime = ReadInt(form, "TurnaroundTimeMinutes", "Turnaround time");
                var consumableQuantities = ReadConsumableQuantities(form);

                var technicianIds = ReadIds(form, "TechnicianIds");
                var equipmentIds = ReadIds(form, "EquipmentIds");
                var viability = ReadOptionalInt(form, "SpecimenViabilityMinutes", "Specimen viability override");
                var refrigerated = ReadOptionalInt(form, "RefrigeratedStabilityMinutes", "Refrigerated stability override");

                _labManagerService.UpdateTestType(
                    id, testName, categoryId, sampleTypeId, unitOfMeasurement,
                    minRange, maxRange, turnaroundTime, consumableQuantities, technicianIds,
                    equipmentIds, viability, refrigerated
                );

                return RedirectToAction(nameof(TestTypes));
            }
            catch (Exception ex)
            {
                TempData["StatusMessage"] = Friendly(ex, "Unable to update test type.");
                return RedirectToAction(nameof(TestTypes));
            }
        }

        [HttpGet]
        public IActionResult DeleteTestType(int id)
        {
            var testType = _labManagerService.GetTestType(id);
            if (testType == null)
            {
                return NotFound();
            }

            var category = _labManagerService.GetCategory(testType.CategoryId);
            var sampleType = _labManagerService.GetSampleType(testType.SampleTypeId);

            var viewModel = new NMB_HlabSystem_Backend_.ViewModels.DeleteTestTypeViewModel
            {
                Id = testType.Id,
                TestName = testType.TestName,
                CategoryName = category?.CategoryName ?? "Unknown",
                SampleTypeName = sampleType?.Name ?? "Unknown",
                TurnaroundTimeMinutes = testType.TurnaroundTimeMinutes
            };

            return View("TestTypes/Delete", viewModel);
        }

        [HttpPost, ActionName("DeleteTestType")]
        [ValidateAntiForgeryToken]
        public IActionResult DeleteTestTypeConfirmed(int id)
        {
            try
            {
                var success = _labManagerService.DeleteTestType(id);

                if (success)
                {
                    TempData["StatusMessage"] = "Test type archived.";
                }
                else
                {
                    TempData["StatusMessage"] = "Unable to archive this test type. It may not exist, or it still has open lab requests.";
                }

                return RedirectToAction(nameof(TestTypes));
            }
            catch (Exception ex)
            {
                TempData["StatusMessage"] = Friendly(ex, "Unable to archive this test type.");
                return RedirectToAction(nameof(TestTypes));
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult RestoreTestType(int id)
        {
            TempData["StatusMessage"] = _labManagerService.RestoreTestType(id)
                ? "Test type restored."
                : "Unable to restore this test type. Restore its category first, or another active test already uses that name.";
            return RedirectToAction(nameof(TestTypes));
        }

        public IActionResult TestCategories()
        {
            return View("TestCategories/Index", _labManagerService.GetCategories(includeArchived: true).ToList());
        }

        public IActionResult TestCategoryDetails(int id)
        {
            var category = _labManagerService.GetCategory(id);
            if (category == null) return NotFound();
            return View("TestCategories/Details", category);
        }

        [HttpGet]
        public IActionResult CreateTestCategory()
        {
            return View("TestCategories/Create");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult CreateTestCategory(IFormCollection form)
        {
            try
            {
                var categoryName = GetValue(form, "CategoryName", "Name");
                var description = GetValue(form, "Description");
                _labManagerService.CreateCategory(categoryName, description);
                return RedirectToAction(nameof(TestCategories));
            }
            catch (Exception ex)
            {
                TempData["StatusMessage"] = Friendly(ex, "Unable to create category.");
                return RedirectToAction(nameof(TestCategories));
            }
        }

        [HttpGet]
        public IActionResult EditTestCategory(int id)
        {
            var category = _labManagerService.GetCategory(id);
            ViewBag.categories = _labManagerService.GetCategories().ToList();
            if (category == null) return NotFound();
            return View("TestCategories/Edit", category);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult EditTestCategory(int id, TestCategory category)
        {
            if (id != category.Id)
            {
                return NotFound();
            }
            // Only the name is required, matching CreateTestCategory.
            foreach (var key in ModelState.Keys.Where(k => k != nameof(TestCategory.CategoryName)).ToList())
                ModelState.Remove(key);
            category.Description ??= string.Empty;
            if (string.IsNullOrWhiteSpace(category.CategoryName))
                ModelState.AddModelError(nameof(TestCategory.CategoryName), "Category name is required.");
            if (ModelState.IsValid)
            {
                try
                {
                    _labManagerService.UpdateCategory(category.Id, category.CategoryName.Trim(), category.Description.Trim());

                    TempData["StatusMessage"] = "Category updated successfully.";
                    return RedirectToAction(nameof(TestCategories));
                }
                catch (InvalidOperationException ex)
                {
                    ModelState.AddModelError(string.Empty, ex.Message);
                }
                catch (Exception)
                {
                    ModelState.AddModelError(string.Empty, "Unable to update category.");
                }
            }
            return View("TestCategories/Edit", category);
        }

        [HttpGet]
        public IActionResult DeleteTestCategory(int id)
        {
            var category = _labManagerService.GetCategory(id);
            if (category == null) return NotFound();
            return View("TestCategories/Delete", category);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult DeleteTestCategory(int id, int? testCategoryId)
        {
            var deleteId = testCategoryId ?? id;
            TempData["StatusMessage"] = _labManagerService.DeleteCategory(deleteId)
                ? "Category archived. Its test types were deactivated with it."
                : "Unable to archive this category.";
            return RedirectToAction(nameof(TestCategories));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult RestoreTestCategory(int id)
        {
            TempData["StatusMessage"] = _labManagerService.RestoreCategory(id)
                ? "Category restored, and the test types archived with it are active again."
                : "Unable to restore this category.";
            return RedirectToAction(nameof(TestCategories));
        }

        public IActionResult Suppliers()
        {
            return View("Suppliers/Index", _labManagerService.GetSuppliers(includeArchived: true).ToList());
        }

        public IActionResult SupplierDetails(int id)
        {
            var model = _labManagerService.GetSupplier(id);
            if (model == null) return NotFound();
            return View("Suppliers/Details", model);
        }

        [HttpGet]
        public IActionResult CreateSupplier()
        {
            return View("Suppliers/Create");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult CreateSupplier(IFormCollection form)
        {
            try
            {
                var supplierName = GetValue(form, "SupplierName", "Name");
                var contactPerson = GetValue(form, "ContactPerson");
                var emailAddress = GetValue(form, "EmailAddress");
                _labManagerService.CreateSupplier(supplierName, contactPerson, emailAddress);
                return RedirectToAction(nameof(Suppliers));
            }
            catch (Exception ex)
            {
                TempData["StatusMessage"] = Friendly(ex, "Unable to create supplier.");
                return RedirectToAction(nameof(Suppliers));
            }
        }

        [HttpGet]
        public IActionResult EditSupplier(int id)
        {
            var model = _labManagerService.GetSupplier(id);
            if (model == null) return NotFound();
            return View("Suppliers/Edit", model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult EditSupplier(int id, IFormCollection form)
        {
            try
            {
                var supplierName = GetValue(form, "SupplierName", "Name");
                var contactPerson = GetValue(form, "ContactPerson");
                var emailAddress = GetValue(form, "EmailAddress");
                _labManagerService.UpdateSupplier(id, supplierName, contactPerson, emailAddress);
                return RedirectToAction(nameof(Suppliers));
            }
            catch (Exception ex)
            {
                TempData["StatusMessage"] = Friendly(ex, "Unable to update supplier.");
                return RedirectToAction(nameof(Suppliers));
            }
        }

        [HttpGet]
        public IActionResult DeleteSupplier(int id)
        {
            var model = _labManagerService.GetSupplier(id);
            if (model == null) return NotFound();
            return View("Suppliers/Delete", model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult DeleteSupplier(int id, int? supplierId)
        {
            var deleteId = supplierId ?? id;
            TempData["StatusMessage"] = _labManagerService.DeleteSupplier(deleteId)
                ? "Supplier archived."
                : "Unable to archive this supplier. It may not exist, active consumables are still supplied by it, or an open order still uses it.";
            return RedirectToAction(nameof(Suppliers));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult RestoreSupplier(int id)
        {
            TempData["StatusMessage"] = _labManagerService.RestoreSupplier(id)
                ? "Supplier restored."
                : "Unable to restore this supplier. Another active supplier already uses that name.";
            return RedirectToAction(nameof(Suppliers));
        }

        public IActionResult Doctors()
        {
            return View("Doctors/Index", _labManagerService.GetDoctors(includeArchived: true).ToList());
        }

        public IActionResult DoctorDetails(int id)
        {
            var model = _labManagerService.GetDoctor(id);
            if (model == null) return NotFound();
            return View("Doctors/Details", model);
        }

        [HttpGet]
        public IActionResult CreateDoctor()
        {
            return View("Doctors/Create");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult CreateDoctor(IFormCollection form)
        {
            try
            {
                _labManagerService.CreateDoctor(
                    form["Name"].ToString(),
                    form["Surname"].ToString(),
                    form["HpcsaNumber"].ToString(),
                    form["Specialty"].ToString(),
                    form["EmailAddress"].ToString(),
                    form["ContactNumber"].ToString()
                );

                TempData["StatusMessage"] = "Doctor registered. Temporary password emailed - they must change it on first login.";
                return RedirectToAction(nameof(Doctors));
            }
            catch (Exception ex)
            {
                TempData["StatusMessage"] = Friendly(ex, "Unable to create doctor user.");
                return RedirectToAction(nameof(Doctors));
            }
        }

        [HttpGet]
        public IActionResult EditDoctor(int id)
        {
            var model = _labManagerService.GetDoctor(id);
            if (model == null) return NotFound();
            return View("Doctors/Edit", model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult EditDoctor(int id, IFormCollection form)
        {
            try
            {
                var name = GetValue(form, "Name");
                var surname = GetValue(form, "Surname");
                var hpcsaNumber = GetValue(form, "HpcsaNumber");
                var specialty = GetValue(form, "Specialty");
                var emailAddress = GetValue(form, "EmailAddress");
                var contactNumber = GetValue(form, "ContactNumber");
                _labManagerService.UpdateDoctor(id, name, surname, hpcsaNumber, specialty, emailAddress, contactNumber);
                return RedirectToAction(nameof(Doctors));
            }
            catch (Exception ex)
            {
                TempData["StatusMessage"] = Friendly(ex, "Unable to update doctor user.");
                return RedirectToAction(nameof(Doctors));
            }
        }

        [HttpGet]
        public IActionResult DeleteDoctor(int id)
        {
            var model = _labManagerService.GetDoctor(id);
            if (model == null) return NotFound();
            return View("Doctors/Delete", model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult DeleteDoctor(int id, int? doctorId)
        {
            var deleteId = doctorId ?? id;
            TempData["StatusMessage"] = _labManagerService.DeleteDoctor(deleteId)
                ? "Doctor archived. They can no longer sign in."
                : "Unable to archive this doctor. The account may not exist, or the doctor still has open lab requests.";
            return RedirectToAction(nameof(Doctors));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult RestoreDoctor(int id)
        {
            TempData["StatusMessage"] = _labManagerService.RestoreDoctor(id)
                ? "Doctor restored. They can sign in again."
                : "Unable to restore this doctor.";
            return RedirectToAction(nameof(Doctors));
        }

        public IActionResult LabTechnicians()
        {
            return View("LabTechnicians/Index", _labManagerService.GetLabTechnicians(includeArchived: true).ToList());
        }

        public IActionResult LabTechnicianDetails(int id)
        {
            var tech = _labManagerService.GetLabTechnician(id);
            if (tech == null) return NotFound();

            // Fetch the actual names of the tests assigned to this technician
            var allTestTypes = _labManagerService.GetTestTypes();
            var assignedTestNames = allTestTypes
                .Where(t => tech.AssignedTestTypeIds.Contains(t.Id))
                .Select(t => t.TestName)
                .ToList();

            var viewModel = new NMB_HlabSystem_Backend_.ViewModels.TechnicianDetailsViewModel
            {
                Id = tech.Id,
                Name = tech.Name,
                Surname = tech.Surname,
                SouthAfricanIdNumber = tech.SouthAfricanIdNumber,
                EmployeeNumber = tech.EmployeeNumber,
                EmailAddress = tech.EmailAddress,
                ContactNumber = tech.ContactNumber,
                AssociatedTests = assignedTestNames
            };

            return View("LabTechnicians/Details", viewModel);
        }

        [HttpGet]
        public IActionResult CreateLabTechnician()
        {
            ViewBag.TestTypes = _labManagerService.GetTestTypes().ToList();
            ViewBag.Categories = _labManagerService.GetCategories().ToList();
            ViewBag.SelectedTestTypeIds = Array.Empty<int>();
            return View("LabTechnicians/Create");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult CreateLabTechnician(IFormCollection form)
        {
            try
            {
                var name = GetValue(form, "Name");
                var surname = GetValue(form, "Surname");
                var southAfricanIdNumber = GetValue(form, "SouthAfricanIdNumber");
                var employeeNumber = GetValue(form, "EmployeeNumber");
                var emailAddress = GetValue(form, "EmailAddress");
                var contactNumber = GetValue(form, "ContactNumber");
                var assignedTestTypeIds = GetIntList(form, "AssignedTestTypeIds", "TestTypes");
                _labManagerService.CreateLabTechnician(name, surname, southAfricanIdNumber, employeeNumber, emailAddress, contactNumber, assignedTestTypeIds);
                TempData["StatusMessage"] = "Technician registered. Temporary password emailed - they must change it on first login.";
                return RedirectToAction(nameof(LabTechnicians));
            }
            catch (Exception ex)
            {
                TempData["StatusMessage"] = Friendly(ex, "Unable to create technician.");
                return RedirectToAction(nameof(LabTechnicians));
            }
        }

        [HttpGet]
        public IActionResult EditLabTechnician(int id)
        {
            var model = _labManagerService.GetLabTechnician(id);
            if (model == null) return NotFound();
            ViewBag.TestTypes = _labManagerService.GetTestTypes().ToList();
            ViewBag.Categories = _labManagerService.GetCategories().ToList();
            ViewBag.SelectedTestTypeIds = model.AssignedTestTypeIds;
            return View("LabTechnicians/Edit", model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult EditLabTechnician(int id, IFormCollection form)
        {
            try
            {
                var name = GetValue(form, "Name");
                var surname = GetValue(form, "Surname");
                var southAfricanIdNumber = GetValue(form, "SouthAfricanIdNumber");
                var employeeNumber = GetValue(form, "EmployeeNumber");
                var emailAddress = GetValue(form, "EmailAddress");
                var contactNumber = GetValue(form, "ContactNumber");
                var assignedTestTypeIds = GetIntList(form, "AssignedTestTypeIds", "TestTypes");
                _labManagerService.UpdateLabTechnician(id, name, surname, southAfricanIdNumber, employeeNumber, emailAddress, contactNumber, assignedTestTypeIds);
                return RedirectToAction(nameof(LabTechnicians));
            }
            catch (Exception ex)
            {
                TempData["StatusMessage"] = Friendly(ex, "Unable to update technician.");
                return RedirectToAction(nameof(LabTechnicians));
            }
        }

        [HttpGet]
        public IActionResult DeleteLabTechnician(int id)
        {
            var model = _labManagerService.GetLabTechnician(id);
            if (model == null) return NotFound();
            return View("LabTechnicians/Delete", model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult DeleteLabTechnician(int id, int? technicianId)
        {
            var deleteId = technicianId ?? id;
            TempData["StatusMessage"] = _labManagerService.DeleteLabTechnician(deleteId)
                ? "Lab technician archived. They can no longer sign in."
                : "Unable to archive this technician. The account may not exist, or tests are still in progress or awaiting their recapture.";
            return RedirectToAction(nameof(LabTechnicians));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult RestoreLabTechnician(int id)
        {
            TempData["StatusMessage"] = _labManagerService.RestoreLabTechnician(id)
                ? "Lab technician restored. They can sign in again."
                : "Unable to restore this technician.";
            return RedirectToAction(nameof(LabTechnicians));
        }

        public IActionResult SampleTypes()
        {
            return View("SampleTypes/Index", _labManagerService.GetSampleTypes(includeArchived: true).ToList());
        }

        public IActionResult SampleTypeDetails(int id)
        {
            var model = _labManagerService.GetSampleType(id);
            if (model == null) return NotFound();
            return View("SampleTypes/Details", model);
        }

        [HttpGet]
        public IActionResult CreateSampleType()
        {
            return View("SampleTypes/Create");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult CreateSampleType(IFormCollection form)
        {
            try
            {
                var name = GetValue(form, "Name", "SampleTypeName");
                var description = GetValue(form, "Description");
                var tubeColour = GetValue(form, "TubeColour");
                var viability = ReadInt(form, "SpecimenViabilityMinutes", "Specimen viability");
                var refrigerated = ReadInt(form, "RefrigeratedStabilityMinutes", "Refrigerated stability");
                _labManagerService.CreateSampleType(name, description, tubeColour, viability, refrigerated);
                return RedirectToAction(nameof(SampleTypes));
            }
            catch (Exception ex)
            {
                TempData["StatusMessage"] = Friendly(ex, "Unable to create sample type.");
                return RedirectToAction(nameof(SampleTypes));
            }
        }

        [HttpGet]
        public IActionResult EditSampleType(int id)
        {
            var model = _labManagerService.GetSampleType(id);
            if (model == null) return NotFound();
            return View("SampleTypes/Edit", model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult EditSampleType(int id, IFormCollection form)
        {
            try
            {
                var name = GetValue(form, "Name", "SampleTypeName");
                var description = GetValue(form, "Description");
                var tubeColour = GetValue(form, "TubeColour");
                var viability = ReadInt(form, "SpecimenViabilityMinutes", "Specimen viability");
                var refrigerated = ReadInt(form, "RefrigeratedStabilityMinutes", "Refrigerated stability");
                _labManagerService.UpdateSampleType(id, name, description, tubeColour, viability, refrigerated);
                return RedirectToAction(nameof(SampleTypes));
            }
            catch (Exception ex)
            {
                TempData["StatusMessage"] = Friendly(ex, "Unable to update sample type.");
                return RedirectToAction(nameof(SampleTypes));
            }
        }

        [HttpGet]
        public IActionResult DeleteSampleType(int id)
        {
            var sampleType = _labManagerService.GetSampleType(id);
            if (sampleType == null) return NotFound();

            // Safety check: See if any test types are currently using this sample type
            bool isUsed = _labManagerService.GetTestTypes().Any(t => t.SampleTypeId == id);
            ViewBag.CanDelete = !isUsed;

            return View("SampleTypes/Delete", sampleType);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult DeleteSampleTypeConfirmed(int id)
        {
            try
            {
                TempData["StatusMessage"] = _labManagerService.DeleteSampleType(id)
                    ? "Sample type archived."
                    : "Unable to archive this sample type. It may not exist, or active test types still use it.";
                return RedirectToAction(nameof(SampleTypes));
            }
            catch (Exception ex)
            {
                TempData["StatusMessage"] = Friendly(ex, "Unable to archive this sample type.");
                return RedirectToAction(nameof(SampleTypes));
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult RestoreSampleType(int id)
        {
            TempData["StatusMessage"] = _labManagerService.RestoreSampleType(id)
                ? "Sample type restored."
                : "Unable to restore this sample type. Another active sample type already uses that name.";
            return RedirectToAction(nameof(SampleTypes));
        }

        [HttpGet]
        public IActionResult Orders()
        {
            var orders = _labManagerService.GetOrders().OrderByDescending(o => o.OrderDate).ToList();
            var suppliers = _labManagerService.GetSuppliers();

            // Same 10% rule as GetReorderAlerts
            ViewBag.LowStockItems = _labManagerService.GetReorderAlerts().ToList();

            // Pass suppliers as a dictionary for easy name lookups
            ViewBag.SupplierDict = suppliers.ToDictionary(s => s.Id, s => s.SupplierName);

            return View("Orders/Index", orders);
        }

        public IActionResult OrderDetails(int id)
        {
            // Fetch the order
            var order = _labManagerService.GetOrder(id);
            if (order == null) return NotFound();

            // Fetch the supplier name
            var supplier = _labManagerService.GetSupplier(order.SupplierId);
            ViewBag.SupplierName = supplier?.SupplierName ?? "Unknown";

            // Fetch consumable names into a fast lookup dictionary
            var consumables = _labManagerService.GetConsumables().ToDictionary(c => c.Id, c => c.ConsumableName);
            ViewBag.ConsumableDict = consumables;
            return View("Orders/Details", order);
        }

        [HttpGet]
        public IActionResult CreateOrder()
        {
            ViewBag.Suppliers = _labManagerService.GetSuppliers().ToList();
            ViewBag.Consumables = _labManagerService.GetConsumables().ToList();
            return View("Orders/Create");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult CreateOrder(IFormCollection form)
        {
            try
            {
                string randomSuffix = new Random().Next(1000, 9999).ToString();
                var orderNumber = $"ORD-{DateTime.Now:yyyyMMdd}-{randomSuffix}";

                var supplierId = int.Parse(form["SupplierId"]);

                // Create a list of tuples to hold (ConsumableId, Quantity)
                var orderedItems = new List<(int consumableId, int quantity)>();

                // Grab the checked checkboxes
                if (!string.IsNullOrWhiteSpace(form["ConsumableIds"]))
                {
                    var selectedIds = form["ConsumableIds"].ToString().Split(',');

                    foreach (var idString in selectedIds)
                    {
                        if (int.TryParse(idString, out int consumableId))
                        {
                            // Look up the specific quantity field for THIS consumable ID
                            string quantityFieldName = $"Quantity_{consumableId}";

                            if (!int.TryParse(form[quantityFieldName], out int quantity) || quantity < 1 || quantity > 100_000)
                                throw new InvalidOperationException("Enter a whole number from 1 to 100 000 for each selected consumable.");
                            orderedItems.Add((consumableId, quantity));
                        }
                    }
                }

                if (!orderedItems.Any())
                {
                    throw new Exception("You must select at least one consumable and provide a valid quantity.");
                }

                // Pass the successfully parsed items to your LabManagerService
                _labManagerService.CreateOrder(supplierId, orderedItems.ToArray(), orderNumber);

                TempData["StatusMessage"] = "Order successfully created.";
                return RedirectToAction("Orders");
            }
            catch (Exception ex)
            {
                TempData["StatusMessage"] = Friendly(ex, "Failed to create order.");
                return RedirectToAction("CreateOrder");
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult DeleteOrder(int id)
        {
            TempData["StatusMessage"] = _labManagerService.DeleteOrder(id)
                ? "Order deleted."
                : "This order cannot be deleted. Orders with received stock must be kept; cancel it instead if items are still outstanding.";
            return RedirectToAction(nameof(Orders));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult ReceiveOrder(int id)
        {
            try
            {
                TempData["StatusMessage"] = _labManagerService.ReceiveOrder(id)
                    ? "Order marked complete. Inventory quantities have been updated automatically."
                    : "This order cannot be received. It may not exist, or it is already complete or cancelled.";
                return RedirectToAction(nameof(Orders));
            }
            catch (Exception ex)
            {
                TempData["StatusMessage"] = Friendly(ex, "Failed to receive order.");
                return RedirectToAction(nameof(Orders));
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult ReceiveOrderItem(int id, int itemId)
        {
            try
            {
                if (_labManagerService.ReceiveOrderItem(id, itemId))
                    TempData["StatusMessage"] = "Item marked received and stock updated.";
                else
                    TempData["StatusMessage"] = "Could not receive that item.";
                return RedirectToAction(nameof(OrderDetails), new { id });
            }
            catch (Exception ex)
            {
                TempData["StatusMessage"] = Friendly(ex, "Failed to receive item.");
                return RedirectToAction(nameof(OrderDetails), new { id });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult CancelOrder(int id, string cancellationReason)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(cancellationReason))
                {
                    throw new Exception("You must provide a reason for cancellation.");
                }

                var success = _labManagerService.CancelOrder(id, cancellationReason);

                if (success)
                {
                    TempData["StatusMessage"] = "Order was successfully cancelled.";
                }
                else
                {
                    TempData["StatusMessage"] = "This order can no longer be cancelled as a whole. Cancel the items that have not been received.";
                }

                return RedirectToAction(nameof(Orders)); // Send them back to the dashboard
            }
            catch (Exception ex)
            {
                TempData["StatusMessage"] = Friendly(ex, "Failed to cancel order.");
                return RedirectToAction(nameof(OrderDetails), new { id = id });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult CancelOrderItem(int id, int itemId, string cancellationReason)
        {
            try
            {
                if (_labManagerService.CancelOrderItem(id, itemId, cancellationReason))
                    TempData["StatusMessage"] = "That item was cancelled.";
                else
                    TempData["StatusMessage"] = "That item can no longer be cancelled.";
                return RedirectToAction(nameof(OrderDetails), new { id });
            }
            catch (Exception ex)
            {
                TempData["StatusMessage"] = Friendly(ex, "Failed to cancel the item.");
                return RedirectToAction(nameof(OrderDetails), new { id });
            }
        }

        [HttpGet]
        public IActionResult ReorderAlerts()
        {
            return View("Orders/ReorderAlerts", _labManagerService.GetReorderAlerts().ToList());
        }

        public IActionResult Reports(DateTime? startDate, DateTime? endDate)
        {
            var model = new ReportsViewModel
            {
                StartDate = startDate ?? DateTime.Today.AddDays(-30),
                EndDate = endDate ?? DateTime.Today
            };
            _labManagerService.PopulateReport(model);
            return View("Reports", model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Reports(ReportsViewModel model)
        {
            _labManagerService.PopulateReport(model);
            return View("Reports", model);
        }

        [HttpGet]
        public IActionResult ExportReportPdf(DateTime startDate, DateTime endDate)
        {
            var pdf = _labManagerService.GenerateReportPdf(startDate, endDate);
            return File(pdf, "application/pdf", $"lab-manager-report-{startDate:yyyyMMdd}-{endDate:yyyyMMdd}.pdf");
        }

        private List<(int ConsumableId, int Quantity)> ParseOrderItems(IFormCollection form)
        {
            var rawItems = GetValue(form, "OrderItems", "Items");
            if (!string.IsNullOrWhiteSpace(rawItems))
            {
                return rawItems.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(line => line.Split(':', StringSplitOptions.TrimEntries))
                    .Where(parts => parts.Length >= 2 && int.TryParse(parts[0], out _) && int.TryParse(parts[1], out _))
                    .Select(parts => (int.Parse(parts[0]), int.Parse(parts[1])))
                    .Where(item => item.Item1 > 0 && item.Item2 > 0)
                    .ToList();
            }

            var consumableIds = GetIntList(form, "ConsumableIds", "Consumables");
            var quantities = GetIntList(form, "Quantities", "Quantity");
            return consumableIds.Zip(quantities.DefaultIfEmpty(0), (consumableId, quantity) => (consumableId, quantity))
                .Where(item => item.consumableId > 0 && item.quantity > 0)
                .ToList();
        }

        /// <summary>Validation messages from the service are user-facing; anything else is not.</summary>
        private static List<int> ReadIds(IFormCollection form, string key)
        {
            var ids = new List<int>();
            if (string.IsNullOrWhiteSpace(form[key])) return ids;
            foreach (var val in form[key].ToString().Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                if (int.TryParse(val, out var parsed)) ids.Add(parsed);
            }
            return ids;
        }

        private static int? ReadOptionalInt(IFormCollection form, string key, string label)
        {
            var raw = form[key].ToString().Trim();
            if (string.IsNullOrEmpty(raw)) return null;
            if (!int.TryParse(raw, out var value))
                throw new InvalidOperationException($"{label} must be a whole number.");
            return value;
        }

        private static int ReadInt(IFormCollection form, string key, string label)
        {
            var raw = form[key].ToString().Trim();
            if (!int.TryParse(raw, out var value))
                throw new InvalidOperationException($"{label} must be a whole number.");
            return value;
        }

        private static decimal ReadDecimal(IFormCollection form, string key, string label)
        {
            var raw = form[key].ToString().Trim();
            if (!decimal.TryParse(raw, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var value)
                && !decimal.TryParse(raw, out value))
                throw new InvalidOperationException($"{label} must be a number.");
            return value;
        }

        private static Dictionary<int, int> ReadConsumableQuantities(IFormCollection form)
        {
            var result = new Dictionary<int, int>();
            if (string.IsNullOrWhiteSpace(form["ConsumableIds"])) return result;
            foreach (var val in form["ConsumableIds"].ToString().Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (!int.TryParse(val, out var id)) continue;
                var raw = form[$"UseQuantity_{id}"].ToString().Trim();
                if (!int.TryParse(raw, out var qty) || qty < 1 || qty > 1000)
                    throw new InvalidOperationException("Enter a quantity from 1 to 1000 for each selected consumable.");
                result[id] = qty;
            }
            return result;
        }

        private static string Friendly(Exception ex, string fallback) =>
            ex is InvalidOperationException or FormatException
                ? (ex is FormatException ? "Please enter whole numbers in the numeric fields." : ex.Message)
                : fallback;

        private static string GetValue(IFormCollection form, params string[] keys)
        {
            foreach (var key in keys)
            {
                var value = form[key].FirstOrDefault();
                if (!string.IsNullOrWhiteSpace(value)) return value;
            }
            return string.Empty;
        }

        private static List<int> GetIntList(IFormCollection form, params string[] keys)
        {
            foreach (var key in keys)
            {
                var values = form[key];
                if (values.Any())
                {
                    return values.Where(v => int.TryParse(v, out _)).Select(int.Parse).ToList();
                }
            }
            return new List<int>();
        }
    }
}
