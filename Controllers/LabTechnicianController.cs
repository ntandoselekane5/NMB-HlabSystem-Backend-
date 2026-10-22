using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NMB_HlabSystem_Backend_.Models;
using NMB_HlabSystem_Backend_.Data;
using NMB_HlabSystem_Backend_.DTOs;
using NMB_HlabSystem_Backend_.Services;
using NMB_HlabSystem_Backend_.ViewModels;
using System.Globalization;
using System.Security.Claims;

namespace NMB_HlabSystem_Backend_.Controllers
{
    [Authorize(Roles = nameof(UserRole.LabTechnician))]
    public class LabTechnicianController : BaseProfileController
    {
        private readonly ILabTechnicianWorkflowService _lab;
        private readonly IEmailService _email;

        public LabTechnicianController(
            ApplicationDbContext db,
            ILabTechnicianWorkflowService lab,
            IEmailService email) : base(db)
        {
            _lab = lab;
            _email = email;
        }

        protected override string LayoutPath => "~/Views/Shared/_LabTechnicianLayout.cshtml";

        private string UserId => CurrentUserId.ToString();
        private string UserName => User.Identity?.Name ?? "Lab Technician";

        // -- Index --
        public IActionResult Index() => RedirectToAction(nameof(Dashboard));

        // -- Dashboard --
        public IActionResult Dashboard()
        {
            var all = _lab.RequestsForTechnician(UserId);
            var results = _lab.ResultsForTechnician(UserId);
            var inProgressId = _lab.ProgressStatusId(StatusNames.ProgressInProgress);
            var capturedId = _lab.ResultStatusId(StatusNames.ResultCaptured);
            var reviewId = _lab.ResultStatusId(StatusNames.ResultToBeReviewed);

            _lab.GenerateNotificationsForTechnician(UserId);

            var vm = new LabDashboardViewModel
            {
                SelectedByTechnician = all.Count(r => r.AssignedTechnicianUserId == UserId
                                                   && r.TestProgressStatusLookupId == inProgressId),
                WaitingToBeSelected = all.Count(IsAwaitingSelection),
                AwaitingSampleReceipt = _lab.CountAwaitingSampleReceipt(),
                AwaitingSelection = all.Count(IsAwaitingSelection),
                BlockedByStock = all.Count(r => IsAwaitingSelection(r) && !_lab.HasSufficientConsumables(r.TestTypeId)),
                QualifiedTestTypes = _lab.AssignedTestTypeIds(UserId)
                    .Select(id => _lab.TestTypeById(id)?.TestName ?? "")
                    .Where(n => !string.IsNullOrWhiteSpace(n))
                    .ToList(),
                WaitingToBeVerified = results.Count(r => r.ResultStatusLookupId == capturedId),
                WaitingToBeReviewed = results.Count(r => r.ResultStatusLookupId == reviewId && r.CapturedBy == UserName),
                UrgentTests = all.Count(r => r.IsUrgent && r.IsOpen),
                OverdueTests = all.Count(r => r.IsOverdue),
                NearingLimit = all.Count(IsNearingLimit),

                RecentNotifications = _lab.AllNotificationsForTechnician(UserId)
                    .Take(5)
                    .ToList()
                    .ConvertAll(n => new NotificationViewModel
                    {
                        NotificationId = n.NotificationId,
                        Title = n.Title,
                        Message = n.Message,
                        NotificationType = n.NotificationType,
                        CreatedAt = n.CreatedAt,
                        IsRead = n.IsRead,
                        RelatedTestRequestId = n.RelatedTestRequestId,
                    }),
                UnreadNotificationCount = _lab.UnreadNotificationsForTechnician(UserId).Count,

                CriticalConsumables = _lab.ConsumablesForTechnician(UserId)
                    .Where(c => c.QuantityInStock <= c.MinimumThreshold)
                    .ToList()
                    .ConvertAll(c => new ConsumableInventoryViewModel
                    {
                        ConsumableId = c.ConsumableId,
                        ConsumableName = c.ConsumableName,
                        Unit = c.Unit,
                        QuantityInStock = c.QuantityInStock,
                        MinimumThreshold = c.MinimumThreshold,
                    }),
            };

            vm.PipelineBreakdown = new List<ChartSliceViewModel>
            {
                new() { Label = "Awaiting receipt", Value = vm.AwaitingSampleReceipt },
                new() { Label = "Waiting selection", Value = vm.AwaitingSelection },
                new() { Label = "In my hands", Value = vm.SelectedByTechnician },
                new() { Label = "Awaiting verification", Value = vm.WaitingToBeVerified },
                new() { Label = "Re-capture", Value = vm.WaitingToBeReviewed },
            };

            var openRequests = all.Where(r => r.IsOpen).ToList();

            vm.UrgencyMix = new List<ChartSliceViewModel>
            {
                new() { Label = "STAT", Value = openRequests.Count(r => r.Urgency == "STAT") },
                new() { Label = "Urgent", Value = openRequests.Count(r => r.Urgency == "Urgent") },
                new() { Label = "Routine", Value = openRequests.Count(r => r.Urgency != "STAT" && r.Urgency != "Urgent") },
            };

            vm.WorkloadByTestType = openRequests
                .GroupBy(r => r.TestType?.TestName ?? "Unknown")
                .Select(g => new ChartSliceViewModel { Label = g.Key, Value = g.Count() })
                .OrderByDescending(s => s.Value)
                .ToList();

            vm.WeeklyThroughput = Enumerable.Range(0, 7)
                .Select(offset => DateTime.Today.AddDays(-6 + offset))
                .Select(day => new ChartSliceViewModel
                {
                    Label = day.ToString("ddd"),
                    Value = results.Count(r => r.CapturedBy == UserName
                                            && r.CapturedAt.HasValue
                                            && r.CapturedAt.Value.Date == day),
                })
                .ToList();

            ViewData["ActivePage"] = "Dashboard";
            return View(vm);
        }
        public IActionResult PendingTests() => RedirectToAction(nameof(ReceiveSamples));

        /// <summary>Requests whose samples have not been booked in yet.</summary>
        [HttpGet]
        public IActionResult ReceiveSamples(QueueFilterViewModel? filter)
        {
            var vm = BuildQueue(
                queueKey: "Receive",
                title: "Receive Samples",
                description: "Requests from all doctors waiting for their physical samples to be booked in. Open a request to see which containers to fetch and confirm their barcodes.",
                predicate: r => !r.SampleReceivedAt.HasValue,
                filter: filter ?? new QueueFilterViewModel(),
                includeAllTestTypes: true);

            ViewData["ActivePage"] = "ReceiveSamples";
            return View(vm);
        }

        /// <summary>Received samples that no technician has taken on yet.</summary>
        [HttpGet]
        public IActionResult WaitingSelection(QueueFilterViewModel? filter)
        {
            var submittedId = _lab.ProgressStatusId(StatusNames.ProgressSubmitted);
            var vm = BuildQueue(
                queueKey: "Selection",
                title: "Waiting Selection",
                description: "Samples already in the lab and available to add to your workload. Check the turnaround time before you commit to a test.",
                predicate: r => r.SampleReceivedAt.HasValue && r.TestProgressStatusLookupId == submittedId,
                filter: filter ?? new QueueFilterViewModel());

            ViewData["ActivePage"] = "WaitingSelection";
            return View(vm);
        }

        /// <summary>Detail screen reached from the Receive Samples queue - nothing is booked in automatically.</summary>
        [HttpGet]
        public IActionResult ReceiveSampleDetails(string requestNumber)
        {
            var lines = _lab.LinesForRequest(requestNumber);
            if (lines.Count == 0) return NotFound();

            var first = lines[0];

            var vm = new ReceiveSampleDetailViewModel
            {
                RequestNumber = first.RequestNumber,
                Urgency = HighestUrgency(lines),
                RequestDate = first.RequestDate,
                EarliestDue = lines.Min(l => l.DueDate),
                Patient = BuildPatientContext(first),
                AlreadyReceived = lines.All(l => l.SampleReceivedAt.HasValue),
                Tests = lines.ConvertAll(BuildTestLine),
            };

            vm.Samples = lines
                .GroupBy(l => new { Type = l.EffectiveSampleType, l.SampleBarcode })
                .Select(g => new SampleLineViewModel
                {
                    SampleType = g.Key.Type,
                    Barcode = g.Key.SampleBarcode,
                    StorageLocation = g.First().EffectiveStorageLocation,
                    TestNames = g.Select(l => l.TestType?.TestName ?? "Test").ToList(),
                    TestRequestIds = g.Select(l => l.TestRequestId).ToList(),
                    Received = g.All(l => l.SampleReceivedAt.HasValue),
                    ReceivedAt = g.Max(l => l.SampleReceivedAt),
                    ReceivedBy = g.Select(l => l.SampleReceivedBy).FirstOrDefault(s => !string.IsNullOrWhiteSpace(s)) ?? "",
                })
                .ToList();

            ViewData["ActivePage"] = "ReceiveSamples";
            return View(vm);
        }

        /// <summary>Confirmation screen shown before a test joins the technician's workload.</summary>
        [HttpGet]
        public IActionResult SelectTestConfirm(int requestId)
        {
            var request = _lab.GetWorkLine(requestId);
            if (request == null) return NotFound();

            var myWork = MyActiveTests();

            var vm = new SelectTestConfirmViewModel
            {
                TestRequestId = request.TestRequestId,
                RequestNumber = request.RequestNumber,
                TestName = request.TestType?.TestName ?? "Test",
                Category = request.TestType?.TestCategory?.CategoryName ?? "",
                Urgency = request.Urgency,
                Status = request.RequestStatus?.StatusName ?? "",
                DueDate = request.DueDate,
                IsOverdue = request.IsOverdue,
                TurnaroundMinutes = request.TurnaroundMinutes,
                Patient = BuildPatientContext(request),
                Consumables = BuildConsumables(request.TestTypeId),
                IsQualified = _lab.IsQualifiedFor(UserId, request.TestTypeId),
                SampleReceived = request.SampleReceivedAt.HasValue,
                MyCurrentWorkload = myWork.Count,
                MyCurrentWorkloadMinutes = myWork.Sum(r => r.TurnaroundMinutes),
                ViabilityMinutes = request.TestType?.SpecimenViabilityMinutes ?? 0,
                RefrigeratedMinutes = request.TestType?.RefrigeratedStabilityMinutes ?? 0,
                Equipment = MapEquipment(request.TestTypeId),
                OtherTestsOnRequest = _lab.LinesForRequest(request.RequestNumber)
                    .Where(l => l.TestRequestId != request.TestRequestId)
                    .Select(l => l.TestType?.TestName ?? "Test")
                    .ToList(),
            };

            ViewData["ActivePage"] = "WaitingSelection";
            return View(vm);
        }

        // -- Selected Tests --
        public IActionResult SelectedTests()
        {
            ViewData["ActivePage"] = "SelectedTests";
            var tests = MyActiveTests().ToList();
            var photos = new Dictionary<int, List<EquipmentImageViewModel>>();
            foreach (var typeId in tests.Select(t => t.TestTypeId).Distinct())
            {
                var bench = MapEquipment(typeId);
                photos[typeId] = bench.Count > 0
                    ? bench
                    : TestEquipment.ForCategory(tests.First(t => t.TestTypeId == typeId).TestType?.TestCategory?.CategoryName);
            }
            ViewBag.BenchPhotos = photos;
            return View(tests);
        }

        // -- Urgent Tests --
        public IActionResult UrgentTests()
        {
            var list = _lab.RequestsForTechnician(UserId)
                               .Where(r => r.IsUrgent && r.IsOpen)
                               .ToList();
            ViewData["ActivePage"] = "UrgentTests";
            return View(list);
        }

        // -- Overdue Tests --
        public IActionResult OverdueTests()
        {
            var list = _lab.RequestsForTechnician(UserId)
                               .Where(r => r.IsOverdue)
                               .ToList();
            ViewData["ActivePage"] = "OverdueTests";
            return View(list);
        }

        // -- Nearing Limit --
        public IActionResult NearingLimit()
        {
            var list = _lab.RequestsForTechnician(UserId)
                               .Where(IsNearingLimit)
                               .ToList();
            ViewData["ActivePage"] = "NearingLimit";
            return View("TestRequests", list);
        }

        // -- All Test Requests --
        public IActionResult TestRequests()
        {
            ViewData["ActivePage"] = "TestRequests";
            return View(_lab.RequestsForTechnician(UserId));
        }

        // -- Tasks --
        public IActionResult Tasks()
        {
            var list = _lab.RequestsForTechnician(UserId)
                               .Where(r => r.IsOpen)
                               .ToList();
            ViewData["ActivePage"] = "Tasks";
            return View(list);
        }

        // -- Test Results --
        public IActionResult TestResults()
        {
            ViewData["ActivePage"] = "TestResults";
            return View(_lab.ResultsForTechnician(UserId));
        }

        // -- Verify Tests --
        public IActionResult VerifyTests()
        {
            var capturedId = _lab.ResultStatusId(StatusNames.ResultCaptured);
            var list = _lab.ResultsForTechnician(UserId)
                               .Where(r => r.ResultStatusLookupId == capturedId)
                               .ToList();
            ViewData["ActivePage"] = "VerifyTests";
            return View("TestResults", list);
        }

        // -- Review Tests --
        public IActionResult ReviewTests()
        {
            var reviewId = _lab.ResultStatusId(StatusNames.ResultToBeReviewed);
            var list = _lab.ResultsForTechnician(UserId)
                               .Where(r => r.ResultStatusLookupId == reviewId && r.CapturedBy == UserName)
                               .ToList();
            ViewData["ActivePage"] = "ReviewTests";
            return View("TestResults", list);
        }

        // -- Confirm Sample Receipt (POST) --
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult ConfirmReceiveSamples(string requestNumber, string[]? testRequestIdGroups, string[]? barcodes, bool allowBarcodeCorrection = false)
        {
            if (_lab.LinesForRequest(requestNumber).Count == 0) return NotFound();

            var outcome = _lab.ConfirmReceiveSamples(new ConfirmReceiveDto
            {
                RequestNumber = requestNumber,
                IdGroups = testRequestIdGroups ?? Array.Empty<string>(),
                Barcodes = barcodes ?? Array.Empty<string>(),
                TechnicianName = UserName,
                AllowBarcodeCorrection = allowBarcodeCorrection,
            });

            ApplyMutationResult(outcome);

            if (!outcome.Success)
                return RedirectToAction(nameof(ReceiveSampleDetails), new { requestNumber });

            return RedirectToAction(nameof(WaitingSelection));
        }

        /// <summary>Laboratory cancellation (e.g. rejected sample); the requesting doctor is emailed.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CancelRequest(string requestNumber, string cancellationReason)
        {
            if (_lab.LinesForRequest(requestNumber).Count == 0) return NotFound();

            var outcome = _lab.CancelRequest(requestNumber, cancellationReason, UserId);
            ApplyMutationResult(outcome);
            if (!outcome.Success)
                return RedirectToAction(nameof(ReceiveSampleDetails), new { requestNumber });

            var doctor = await Db.LabTestRequests
                .Where(r => r.RequestNumber == requestNumber)
                .Select(r => new { r.DoctorUser.Email, r.DoctorUser.Surname })
                .FirstOrDefaultAsync();
            if (doctor != null && !string.IsNullOrWhiteSpace(doctor.Email))
            {
                try
                {
                    var body = $"<p>Dear Dr {System.Net.WebUtility.HtmlEncode(doctor.Surname)},</p>" +
                               $"<p>Test request <strong>{System.Net.WebUtility.HtmlEncode(requestNumber)}</strong> was cancelled by the laboratory ({System.Net.WebUtility.HtmlEncode(UserName)}).</p>" +
                               $"<p>Reason: {System.Net.WebUtility.HtmlEncode(cancellationReason)}</p>";
                    await _email.SendAsync(doctor.Email, $"Request {requestNumber} cancelled by the laboratory", body);
                }
                catch
                {
                    TempData["Warning"] = "Request cancelled, but the doctor notification email could not be sent.";
                }
            }

            return RedirectToAction(nameof(ReceiveSamples));
        }

        /// <summary>Cancels one test, or the tests on one tube. The last open test closes the request.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CancelTests(string requestNumber, int[]? testRequestIds, string cancellationReason)
        {
            if (_lab.LinesForRequest(requestNumber).Count == 0) return NotFound();

            var ids = testRequestIds ?? Array.Empty<int>();
            var outcome = _lab.CancelTests(ids, cancellationReason, UserId);
            ApplyMutationResult(outcome);
            if (!outcome.Success)
                return RedirectToAction(nameof(ReceiveSampleDetails), new { requestNumber });

            var doctor = await Db.LabTestRequests
                .Where(r => r.RequestNumber == requestNumber)
                .Select(r => new { r.DoctorUser.Email, r.DoctorUser.Surname })
                .FirstOrDefaultAsync();
            if (doctor != null && !string.IsNullOrWhiteSpace(doctor.Email))
            {
                try
                {
                    var closed = outcome.ConfirmationId == "request";
                    var body = closed
                        ? $"<p>Dear Dr {System.Net.WebUtility.HtmlEncode(doctor.Surname)},</p>" +
                          $"<p>Test request <strong>{System.Net.WebUtility.HtmlEncode(requestNumber)}</strong> was cancelled by the laboratory ({System.Net.WebUtility.HtmlEncode(UserName)}) because the last open test was cancelled.</p>" +
                          $"<p>Reason: {System.Net.WebUtility.HtmlEncode(cancellationReason)}</p>"
                        : $"<p>Dear Dr {System.Net.WebUtility.HtmlEncode(doctor.Surname)},</p>" +
                          $"<p>{System.Net.WebUtility.HtmlEncode(outcome.Message)}</p>" +
                          $"<p>Reason: {System.Net.WebUtility.HtmlEncode(cancellationReason)}</p>";
                    var subject = closed
                        ? $"Request {requestNumber} cancelled by the laboratory"
                        : $"A test on {requestNumber} was cancelled by the laboratory";
                    await _email.SendAsync(doctor.Email, subject, body);
                }
                catch
                {
                    TempData["Warning"] = "The cancellation was saved, but the doctor notification email could not be sent.";
                }
            }

            return outcome.ConfirmationId == "request"
                ? RedirectToAction(nameof(ReceiveSamples))
                : RedirectToAction(nameof(ReceiveSampleDetails), new { requestNumber });
        }

        /// <summary>Corrects a barcode without changing the workflow status.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult UpdateBarcode(int requestId, string barcode, string returnUrl)
        {
            if (_lab.GetWorkLine(requestId) == null) return NotFound();

            ApplyMutationResult(_lab.UpdateBarcode(requestId, barcode));

            return !string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)
                ? Redirect(returnUrl)
                : RedirectToAction(nameof(WaitingSelection));
        }

        // -- Select Test (POST) --
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult SelectTest(int requestId)
        {
            if (_lab.GetWorkLine(requestId) == null) return NotFound();

            var outcome = _lab.SelectTest(requestId, UserId);
            ApplyMutationResult(outcome);

            if (!outcome.Success)
            {
                if (outcome.Message.Contains("booked in", StringComparison.OrdinalIgnoreCase))
                    return RedirectToAction(nameof(ReceiveSamples));
                return RedirectToAction(nameof(WaitingSelection));
            }

            return RedirectToAction(nameof(SelectedTests));
        }

        /// <summary>Sends a notification link to the page that matches the test's current stage.</summary>
        [HttpGet]
        public IActionResult OpenTest(int requestId)
        {
            var line = _lab.GetWorkLine(requestId);
            if (line == null) return NotFound();

            var mine = line.AssignedTechnicianUserId == UserId;
            return line.TestProgressStatusLookupId switch
            {
                StatusMapper.ProgressInProgress when mine => RedirectToAction(nameof(CaptureResultForm), new { requestId }),
                StatusMapper.ProgressToBeReviewed => RedirectToAction(nameof(RejectedForRecapture)),
                StatusMapper.ProgressCompleted => RedirectToAction(nameof(VerifyTests)),
                _ => RedirectToAction(nameof(FilteredTests), new { requestNumberFilter = line.RequestNumber })
            };
        }

        // -- Capture Result Form (GET) --
        [HttpGet]
        public IActionResult CaptureResultForm(int requestId, bool isRecapture = false)
        {
            var request = _lab.GetWorkLine(requestId);
            if (request == null) return NotFound();

            if (request.AssignedTechnicianUserId != UserId ||
                request.TestProgressStatusLookupId is not (StatusMapper.ProgressInProgress or StatusMapper.ProgressToBeReviewed))
            {
                TempData["Error"] = request.AssignedTechnicianUserId == UserId
                    ? "This test is no longer awaiting a result, so it cannot be edited."
                    : "This test is not on your workload. Select it from Waiting Selection before capturing a result.";
                return RedirectToAction(nameof(SelectedTests));
            }

            var tt = request.TestType;

            var vm = new ResultCaptureViewModel
            {
                TestRequestId = request.TestRequestId,
                RequestNumber = request.RequestNumber,
                PatientName = request.PatientName,
                TestName = tt?.TestName ?? "Assay",
                UnitOfMeasurement = tt?.UnitOfMeasurement ?? "g/dL",
                MinNormalRange = ParseRange(tt?.MinNormalRange),
                MaxNormalRange = ParseRange(tt?.MaxNormalRange),
                ClinicalNotes = request.ClinicalNotes ?? "No clinical notes.",
                MedicalConditions = SplitSnapshot(request.PatientConditionsSnapshot),
                Allergies = SplitSnapshot(request.PatientAllergiesSnapshot),
                CurrentMedications = SplitSnapshot(request.PatientMedicationsSnapshot),
                IsOverdue = request.IsOverdue,
                IsRecapture = isRecapture,
                Patient = BuildPatientContext(request),
                Category = tt?.TestCategory?.CategoryName ?? "",
                TurnaroundMinutes = request.TurnaroundMinutes,
                DueDate = request.DueDate,
                Equipment = MapEquipment(request.TestTypeId),
            };

            var consumableReqs = _lab.ConsumablesForTestType(request.TestTypeId);
            vm.RequiredConsumables = consumableReqs.ConvertAll(r => new ConsumableRequirementViewModel
            {
                RequirementId = r.RequirementId,
                TestTypeId = r.TestTypeId,
                TestName = r.TestType?.TestName ?? "",
                ConsumableId = r.ConsumableId,
                ConsumableName = r.Consumable?.ConsumableName ?? "",
                QuantityRequired = r.QuantityRequired,
                Unit = r.Consumable?.Unit ?? "",
                AvailableQuantity = r.Consumable?.QuantityInStock ?? 0,
            });

            ViewData["ActivePage"] = "Tasks";
            return View(vm);
        }

        // -- Capture Result (POST) --
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult CaptureResult(ResultCaptureViewModel model)
        {
            if (!ModelState.IsValid)
            {
                var line = _lab.GetWorkLine(model.TestRequestId);
                if (line != null) model.Equipment = MapEquipment(line.TestTypeId);
                return View("CaptureResultForm", model);
            }

            var outcome = _lab.CaptureResult(new CaptureResultDto
            {
                RequestItemId = model.TestRequestId,
                ResultData = model.ResultData,
                Notes = model.TechnicianNotes,
                TechnicianExternalKey = UserId,
                TechnicianName = UserName,
            });

            ApplyMutationResult(outcome);

            if (!outcome.Success)
            {
                if (outcome.Message.Contains("not on your workload", StringComparison.OrdinalIgnoreCase))
                    return RedirectToAction(nameof(WaitingSelection));
                if (outcome.Message.Contains("booked in", StringComparison.OrdinalIgnoreCase))
                    return RedirectToAction(nameof(ReceiveSamples));
                if (outcome.Message.Contains("already on file", StringComparison.OrdinalIgnoreCase))
                    return RedirectToAction(nameof(TestResults));
                if (outcome.Message.Contains("numeric", StringComparison.OrdinalIgnoreCase))
                    return RedirectToAction(nameof(CaptureResultForm), new { requestId = model.TestRequestId });
                if (outcome.Message.Contains("not found", StringComparison.OrdinalIgnoreCase))
                    return NotFound();
                return RedirectToAction(nameof(SelectedTests));
            }

            return RedirectToAction(nameof(TestResults));
        }

        // -- Verify Result Form (GET) --
        [HttpGet]
        public IActionResult VerifyResultForm(int resultId)
        {
            var res = _lab.GetResult(resultId);
            if (res == null) return NotFound();

            var req = _lab.GetWorkLine(res.TestRequestId);
            if (req == null || !_lab.IsQualifiedFor(UserId, req.TestTypeId))
            {
                TempData["Error"] = "You are not assigned to this test type, so you cannot verify its results.";
                return RedirectToAction(nameof(VerifyTests));
            }
            var tt = _lab.TestTypeById(req.TestTypeId);

            var minVal = ParseRange(tt?.MinNormalRange);
            var maxVal = ParseRange(tt?.MaxNormalRange);

            var vm = new ResultVerificationViewModel
            {
                TestResultId = res.TestResultId,
                RequestNumber = req?.RequestNumber,
                PatientName = req?.PatientName,
                TestName = tt?.TestName ?? "Assay",
                CapturedByTechnician = res.CapturedBy,
                ResultData = res.ResultData,
                MinNormalRange = minVal,
                MaxNormalRange = maxVal,
                UnitOfMeasurement = tt?.UnitOfMeasurement ?? "",
                IsOutOfRange = IsOutOfRange(res.ResultData, minVal, maxVal),
                TechnicianNotes = res.Notes,
                CapturedAt = res.CapturedAt,
                AttemptNumber = res.AttemptNumber,
                IsOwnResult = string.Equals(res.CapturedBy, UserName, StringComparison.OrdinalIgnoreCase),
                CapturedContext = BuildHistoricalContext(res, req),
                AttemptHistory = BuildAttemptHistory(res),
            };

            ViewData["ActivePage"] = "VerifyTests";
            return View(vm);
        }

        // -- Approve Result (POST) --
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult ApproveResult(int resultId)
        {
            if (_lab.GetResult(resultId) == null) return NotFound();

            var outcome = _lab.ApproveResult(new VerifyResultDto
            {
                TestResultId = resultId,
                TechnicianName = UserName,
                TechnicianExternalKey = UserId,
            });

            if (!outcome.Success)
            {
                ApplyMutationResult(outcome);
                return RedirectToAction(nameof(VerifyTests));
            }

            var res = _lab.GetResult(resultId);
            var req = res != null ? _lab.GetWorkLine(res.TestRequestId) : null;
            if (req != null && _lab.AllTestsVerified(req.RequestNumber))
            {
                var delivery = NotifyRequestingDoctor(req.RequestNumber);
                TempData["Success"] = $"Result verified. All tests on {req.RequestNumber} are now verified - " +
                                      $"results were emailed to {delivery.Recipient} with {delivery.AttachmentName} attached.";
                TempData["ConfirmationId"] = $"#{req.RequestNumber}";
            }
            else
            {
                ApplyMutationResult(outcome);
            }

            return RedirectToAction(nameof(VerifyTests));
        }

        // -- Reject Result (POST) --
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult RejectResult(int resultId, string validationNotes)
        {
            if (_lab.GetResult(resultId) == null) return NotFound();

            var outcome = _lab.RejectResult(new VerifyResultDto
            {
                TestResultId = resultId,
                TechnicianName = UserName,
                TechnicianExternalKey = UserId,
                ValidationNotes = validationNotes,
            });

            ApplyMutationResult(outcome);

            if (!outcome.Success && string.IsNullOrWhiteSpace(validationNotes))
                return RedirectToAction(nameof(VerifyResultForm), new { resultId });

            return RedirectToAction(nameof(VerifyTests));
        }

        // -- Rejection History --
        public IActionResult RejectionHistory(int resultId)
        {
            var logs = _lab.GetRejectionLogs(resultId);
            ViewData["ActivePage"] = "TestResults";
            return View(logs);
        }
        [HttpGet]
        public IActionResult Reports(DateTime? fromDate, DateTime? toDate)
        {
            var from = fromDate?.Date ?? DateTime.Today.AddDays(-30);
            var to = toDate?.Date ?? DateTime.Today;

            var vm = BuildProductivityReport(from, to);
            ViewData["ActivePage"] = "Reports";
            return View(vm);
        }

        [HttpGet]
        public IActionResult ProductivityReport(DateTime? fromDate, DateTime? toDate)
        {
            var from = fromDate?.Date ?? DateTime.Today.AddDays(-30);
            var to = toDate?.Date ?? DateTime.Today;

            var report = BuildProductivityReport(from, to);
            var pdf = RenderProductivityPdf(report);

            return File(pdf, "application/pdf",
                        $"technician-report-{from:yyyyMMdd}-{to:yyyyMMdd}.pdf");
        }

        private ProductivityReportViewModel BuildProductivityReport(DateTime from, DateTime to)
        {
            var end = to.Date.AddDays(1);

            var mine = _lab.ResultsForTechnician(UserId)
                .Where(r => string.Equals(r.CapturedBy, UserName, StringComparison.OrdinalIgnoreCase)
                         && r.CapturedAt.HasValue
                         && r.CapturedAt.Value >= from.Date
                         && r.CapturedAt.Value < end)
                .ToList();

            var vm = new ProductivityReportViewModel
            {
                TechnicianName = UserName,
                FromDate = from.Date,
                ToDate = to.Date,
            };

            foreach (var group in mine
                .Select(r => new { Result = r, Type = _lab.TestTypeById(r.TestTypeId) })
                .GroupBy(x => x.Type?.TestCategory?.CategoryName ?? "Uncategorised")
                .OrderBy(g => g.Key))
            {
                var category = new ReportCategoryViewModel { CategoryName = group.Key };

                foreach (var item in group)
                {
                    var request = _lab.GetWorkLine(item.Result.TestRequestId);
                    var status = _lab.ResultStatusById(item.Result.ResultStatusLookupId)?.StatusName ?? "";

                    category.Tests.Add(new ReportLineViewModel
                    {
                        RequestNumber = request?.RequestNumber ?? "",
                        PatientName = request?.PatientName ?? "",
                        TestName = item.Type?.TestName ?? "Test",
                        ResultValue = $"{item.Result.ResultData} {item.Type?.UnitOfMeasurement}".Trim(),
                        CompletedAt = item.Result.CapturedAt,
                        Status = status,
                        Urgency = request?.Urgency ?? "Routine",
                        VerifiedBy = status == StatusNames.ResultVerified ? item.Result.VerifiedBy : "",
                    });
                }

                category.Tests = category.Tests
                    .OrderBy(t => t.CompletedAt)
                    .ThenBy(t => t.RequestNumber, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(t => t.TestName, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                vm.Categories.Add(category);
            }

            return vm;
        }

        private static byte[] RenderProductivityPdf(ProductivityReportViewModel report)
        {
            var pdf = new PdfBuilder(
                "Lab Technician Productivity Report",
                $"{report.TechnicianName}  |  {report.FromDate:d MMMM yyyy} - {report.ToDate:d MMMM yyyy}");

            pdf.SubHeading("Report details");
            pdf.Text($"Technician: {report.TechnicianName}");
            pdf.Text($"Period: {report.FromDate:d MMMM yyyy} - {report.ToDate:d MMMM yyyy}");
            pdf.Text($"Generated: {DateTime.Now:d MMMM yyyy HH:mm}");
            pdf.Text("Filter: tests captured by this technician during the period above.");
            pdf.Text("Sorted by category, then by the time the result was captured.");
            pdf.Text("Status is Verified, Awaiting verification, or Returned for review.");

            pdf.Heading("Summary");
            pdf.Text($"Tests completed: {report.TotalTests}");
            pdf.Text($"Verified by a peer: {report.VerifiedCount}");
            pdf.Text($"Awaiting verification: {report.AwaitingVerificationCount}");
            pdf.Text($"Returned for review: {report.ToBeReviewedCount}");

            if (report.TotalTests == 0)
            {
                pdf.Space();
                pdf.Text("No records found for the selected date range.");
                return pdf.Build();
            }

            float[] widths = { 68, 90, 92, 70, 46, 72, 61 };

            foreach (var category in report.Categories)
            {
                pdf.Heading(category.CategoryName);
                pdf.TableHeader(new[] { "Request", "Patient", "Test", "Result", "Urgency", "Completed", "Status" }, widths);

                foreach (var line in category.Tests)
                {
                    pdf.Row(new[]
                    {
                        line.RequestNumber,
                        line.PatientName,
                        line.TestName,
                        line.ResultValue,
                        line.Urgency,
                        line.CompletedAt?.ToString("dd MMM yyyy HH:mm") ?? "",
                        ReportStatus(line)
                    }, widths, size: 8f);
                }

                pdf.Text($"Subtotal: {category.Tests.Count} test(s)", bold: true);
            }

            pdf.Space();
            pdf.Text($"Total tests completed: {report.TotalTests}", bold: true);

            return pdf.Build();
        }

        private static string ReportStatus(ViewModels.ReportLineViewModel line) => line.Status switch
        {
            "Verified" => "Verified",
            "To Be Reviewed" => "Returned",
            _ => "Awaiting"
        };
        private StubResultDelivery NotifyRequestingDoctor(string requestNumber)
        {
            var lines = _lab.LinesForRequest(requestNumber);
            var first = lines[0];

            var pdf = ResultReportPdf.Build(requestNumber, lines, DateTime.Now, line => _lab.ResultsForTechnician(UserId)
                .Where(r => r.TestRequestId == line.TestRequestId)
                .OrderByDescending(r => r.CapturedAt)
                .FirstOrDefault());
            var attachmentName = $"{requestNumber}-results.pdf";
            var recipient = string.IsNullOrWhiteSpace(first.RequestingDoctorEmail)
                ? "doctor@nmbhdl.co.za"
                : first.RequestingDoctorEmail;
            var subject = $"Verified laboratory results - {first.PatientName} ({requestNumber})";
            var body = $"All {lines.Count} test(s) on request {requestNumber} for {first.PatientName} " +
                       $"have been captured and independently verified. The full report is attached as a PDF.";

            _ = _email.SendAsync(
                recipient,
                subject,
                $"<p>{body}</p>",
                attachmentName,
                pdf);

            return _lab.RecordDelivery(new DeliveryDto
            {
                RequestNumber = requestNumber,
                PatientName = first.PatientName,
                Recipient = recipient,
                Subject = subject,
                Body = body,
                AttachmentName = attachmentName,
                Attachment = pdf,
                SentAt = DateTime.Now,
                SentBy = UserName,
                TestCount = lines.Count,
            });
        }

        [HttpGet]
        public IActionResult SentResultPdf(string requestNumber)
        {
            var delivery = _lab.DeliveryFor(requestNumber);
            if (delivery == null) return NotFound();

            return File(delivery.Attachment, "application/pdf", delivery.AttachmentName);
        }

        [HttpGet]
        public IActionResult SentResults()
        {
            ViewData["ActivePage"] = "SentResults";
            return View(_lab.GetDeliveries());
        }
        private TechnicianQueueViewModel BuildQueue(string queueKey, string title, string description,
                                                    Func<StubTestRequest, bool> predicate, QueueFilterViewModel filter,
                                                    bool includeAllTestTypes = false)
        {
            var qualifiedTypeIds = _lab.AssignedTestTypeIds(UserId);

            // Any technician may book samples in; qualification only limits which tests they can select.
            var source = includeAllTestTypes || filter.ShowUnqualified
                ? _lab.AllRequests()
                : _lab.RequestsForTechnician(UserId);
            var matching = source.Where(predicate).ToList();

            filter.AvailableCategories = matching
                .Select(r => r.TestType?.TestCategory?.CategoryName ?? "")
                .Where(c => !string.IsNullOrWhiteSpace(c)).Distinct().OrderBy(c => c).ToList();
            filter.AvailableTestTypes = matching
                .Select(r => r.TestType?.TestName ?? "")
                .Where(t => !string.IsNullOrWhiteSpace(t)).Distinct().OrderBy(t => t).ToList();

            var filtered = matching.AsEnumerable();

            if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
            {
                var term = filter.SearchTerm.Trim();
                filtered = filtered.Where(r =>
                    r.RequestNumber.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    r.PatientName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    r.PatientNumber.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    r.SampleBarcode.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    (r.TestType?.TestName ?? "").Contains(term, StringComparison.OrdinalIgnoreCase));
            }

            if (!string.IsNullOrWhiteSpace(filter.UrgencyFilter))
                filtered = filtered.Where(r => r.Urgency == filter.UrgencyFilter);

            if (!string.IsNullOrWhiteSpace(filter.CategoryFilter))
                filtered = filtered.Where(r => r.TestType?.TestCategory?.CategoryName == filter.CategoryFilter);

            if (!string.IsNullOrWhiteSpace(filter.TestTypeFilter))
                filtered = filtered.Where(r => r.TestType?.TestName == filter.TestTypeFilter);

            if (filter.InStockOnly)
                filtered = filtered.Where(r => _lab.HasSufficientConsumables(r.TestTypeId));

            filtered = filter.DueWindow switch
            {
                "overdue" => filtered.Where(r => r.IsOverdue),
                "2h" => filtered.Where(r => r.DueDate.HasValue && r.DueDate.Value <= DateTime.Now.AddHours(2)),
                "8h" => filtered.Where(r => r.DueDate.HasValue && r.DueDate.Value <= DateTime.Now.AddHours(8)),
                "today" => filtered.Where(r => r.DueDate.HasValue && r.DueDate.Value.Date == DateTime.Today),
                "48h" => filtered.Where(r => r.DueDate.HasValue && r.DueDate.Value <= DateTime.Now.AddHours(48)),
                _ => filtered,
            };

            var groups = filtered
                .GroupBy(r => r.RequestNumber)
                .Select(g =>
                {
                    var first = g.First();
                    return new RequestGroupViewModel
                    {
                        RequestNumber = g.Key,
                        PatientName = first.PatientName,
                        PatientNumber = first.PatientNumber,
                        PatientAge = first.PatientAge,
                        PatientGender = first.PatientGender,
                        RequestingDoctor = first.RequestingDoctorEmail,
                        ClinicalNotes = first.ClinicalNotes,
                        Urgency = HighestUrgency(g.ToList()),
                        RequestDate = g.Min(r => r.RequestDate),
                        EarliestDue = g.Min(r => r.DueDate),
                        Tests = g.OrderBy(r => r.TestType?.TestName).Select(BuildTestLine).ToList(),
                    };
                })
                .ToList();

            groups = SortGroups(groups, filter);

            return new TechnicianQueueViewModel
            {
                QueueKey = queueKey,
                Title = title,
                Description = description,
                Groups = groups,
                Filter = filter,
                TotalTests = matching.Count,
                QualifiedTestTypes = qualifiedTypeIds
                    .Select(id => _lab.TestTypeById(id)?.TestName ?? "")
                    .Where(n => !string.IsNullOrWhiteSpace(n)).ToList(),
            };
        }

        private static List<RequestGroupViewModel> SortGroups(List<RequestGroupViewModel> groups, QueueFilterViewModel filter)
        {
            var descending = string.Equals(filter.SortOrder, "desc", StringComparison.OrdinalIgnoreCase);

            IOrderedEnumerable<RequestGroupViewModel> ordered = filter.SortBy switch
            {
                "Due" => descending
                    ? groups.OrderByDescending(g => g.EarliestDue ?? DateTime.MaxValue)
                    : groups.OrderBy(g => g.EarliestDue ?? DateTime.MaxValue),
                "Requested" => descending
                    ? groups.OrderByDescending(g => g.RequestDate)
                    : groups.OrderBy(g => g.RequestDate),
                "Patient" => descending
                    ? groups.OrderByDescending(g => g.PatientName)
                    : groups.OrderBy(g => g.PatientName),
                "Turnaround" => descending
                    ? groups.OrderByDescending(g => g.TotalTurnaroundMinutes)
                    : groups.OrderBy(g => g.TotalTurnaroundMinutes),
                _ => descending
                    ? groups.OrderByDescending(g => g.UrgencyRank).ThenByDescending(g => g.EarliestDue ?? DateTime.MaxValue)
                    : groups.OrderBy(g => g.UrgencyRank).ThenBy(g => g.EarliestDue ?? DateTime.MaxValue),
            };

            return ordered.ToList();
        }

        private RequestTestLineViewModel BuildTestLine(StubTestRequest r) => new()
        {
            TestRequestId = r.TestRequestId,
            TestTypeId = r.TestTypeId,
            TestName = r.TestType?.TestName ?? "Test",
            Category = r.TestType?.TestCategory?.CategoryName ?? "",
            Urgency = r.Urgency,
            Status = r.RequestStatus?.StatusName ?? "",
            ProgressStatus = r.TestProgressStatus?.StatusName ?? "",
            DueDate = r.DueDate,
            IsOverdue = r.IsOverdue,
            TurnaroundMinutes = r.TurnaroundMinutes,
            ViabilityMinutes = r.TestType?.SpecimenViabilityMinutes ?? 0,
            RefrigeratedMinutes = r.TestType?.RefrigeratedStabilityMinutes ?? 0,
            SampleType = r.EffectiveSampleType,
            SampleBarcode = r.SampleBarcode,
            StorageLocation = r.EffectiveStorageLocation,
            SampleReceivedAt = r.SampleReceivedAt,
            SampleReceivedBy = r.SampleReceivedBy,
            IsQualified = _lab.IsQualifiedFor(UserId, r.TestTypeId),
            IsAssignedToMe = r.AssignedTechnicianUserId == UserId,
            Consumables = BuildConsumables(r.TestTypeId),
        };

        private List<EquipmentImageViewModel> MapEquipment(int testTypeId) =>
            _lab.EquipmentForTestType(testTypeId).ConvertAll(e => new EquipmentImageViewModel
            {
                FileName = e.ImageFileName,
                Name = e.Name,
                Purpose = e.Purpose
            });

        private List<ConsumableRequirementViewModel> BuildConsumables(int testTypeId) =>
            _lab.ConsumablesForTestType(testTypeId).ConvertAll(r => new ConsumableRequirementViewModel
            {
                RequirementId = r.RequirementId,
                TestTypeId = r.TestTypeId,
                TestName = r.TestType?.TestName ?? "",
                ConsumableId = r.ConsumableId,
                ConsumableName = r.Consumable?.ConsumableName ?? "",
                QuantityRequired = r.QuantityRequired,
                Unit = r.Consumable?.Unit ?? "",
                AvailableQuantity = r.Consumable?.QuantityInStock ?? 0,
            });

        private static PatientContextViewModel BuildPatientContext(StubTestRequest r) => new()
        {
            PatientName = r.PatientName,
            PatientNumber = r.PatientNumber,
            Age = r.PatientAge,
            Gender = r.PatientGender,
            RequestingDoctor = r.RequestingDoctorEmail,
            ClinicalNotes = string.IsNullOrWhiteSpace(r.ClinicalNotes) ? "No clinical notes." : r.ClinicalNotes,
            Allergies = SplitSnapshot(r.PatientAllergiesSnapshot),
            CurrentMedications = SplitSnapshot(r.PatientMedicationsSnapshot),
            MedicalConditions = SplitSnapshot(r.PatientConditionsSnapshot),
            SampleType = r.EffectiveSampleType,
            SampleBarcode = r.SampleBarcode,
            StorageLocation = r.EffectiveStorageLocation,
        };

        private PatientContextViewModel BuildHistoricalContext(StubTestResult res, StubTestRequest? req)
        {
            var context = req != null ? BuildPatientContext(req) : new PatientContextViewModel();

            context.IsHistorical = true;
            context.HistoricalLabel = res.CapturedAt.HasValue
                ? $"As captured by {res.CapturedBy} on {res.CapturedAt:g}"
                : $"As captured by {res.CapturedBy}";

            if (!string.IsNullOrWhiteSpace(res.ContextClinicalNotes)) context.ClinicalNotes = res.ContextClinicalNotes;
            if (!string.IsNullOrWhiteSpace(res.ContextConditions)) context.MedicalConditions = SplitSnapshot(res.ContextConditions);
            if (!string.IsNullOrWhiteSpace(res.ContextAllergies)) context.Allergies = SplitSnapshot(res.ContextAllergies);
            if (!string.IsNullOrWhiteSpace(res.ContextMedications)) context.CurrentMedications = SplitSnapshot(res.ContextMedications);
            if (!string.IsNullOrWhiteSpace(res.ContextSampleBarcode)) context.SampleBarcode = res.ContextSampleBarcode;
            if (!string.IsNullOrWhiteSpace(res.ContextSampleType)) context.SampleType = res.ContextSampleType;

            return context;
        }

        private List<ResultAttemptViewModel> BuildAttemptHistory(StubTestResult res)
        {
            var attempts = new List<ResultAttemptViewModel>
            {
                new()
                {
                    AttemptNumber = res.AttemptNumber,
                    ResultData = res.ResultData,
                    TechnicianNotes = res.Notes,
                    CapturedBy = res.CapturedBy,
                    CapturedAt = res.CapturedAt,
                    VerifiedBy = res.VerifiedBy,
                    VerifiedAt = res.VerifiedAt,
                    VerificationNotes = res.VerificationNotes,
                    Outcome = _lab.ResultStatusById(res.ResultStatusLookupId)?.StatusName ?? "Captured",
                },
            };

            var logs = _lab.GetRejectionLogs(res.TestResultId)
                               .Where(l => l.PreviousResultData != res.ResultData)
                               .OrderByDescending(l => l.RejectedAt)
                               .ToList();

            var attemptNumber = res.AttemptNumber;
            foreach (var log in logs)
            {
                attemptNumber--;
                attempts.Add(new ResultAttemptViewModel
                {
                    AttemptNumber = Math.Max(1, attemptNumber),
                    ResultData = log.PreviousResultData,
                    TechnicianNotes = log.PreviousTechnicianNotes,
                    CapturedBy = res.CapturedBy,
                    VerifiedBy = log.RejectedBy,
                    VerifiedAt = log.RejectedAt,
                    VerificationNotes = log.RejectionNotes,
                    Outcome = "Rejected",
                });
            }

            return attempts.OrderByDescending(a => a.AttemptNumber).ToList();
        }

        private static string HighestUrgency(List<StubTestRequest> lines) =>
            lines.Exists(l => l.Urgency == "STAT") ? "STAT"
            : lines.Exists(l => l.Urgency == "Urgent") ? "Urgent"
            : "Routine";

        private bool IsAwaitingSelection(StubTestRequest r) =>
            r.IsOpen
            && r.SampleReceivedAt.HasValue
            && r.TestProgressStatusLookupId == _lab.ProgressStatusId(StatusNames.ProgressSubmitted);

        private static bool IsNearingLimit(StubTestRequest r)
        {
            if (!r.IsOpen || !r.DueDate.HasValue || r.DueDate.Value < DateTime.Now) return false;

            var remaining = r.DueDate.Value - DateTime.Now;
            // Last quarter of the turnaround window (minimum 15 minutes).
            return remaining <= TimeSpan.FromMinutes(Math.Max(15, r.TurnaroundMinutes * 0.25));
        }

        private List<StubTestRequest> MyActiveTests()
        {
            var inProgressId = _lab.ProgressStatusId(StatusNames.ProgressInProgress);
            return _lab.RequestsForTechnician(UserId)
                           .Where(r => r.AssignedTechnicianUserId == UserId
                                    && r.TestProgressStatusLookupId == inProgressId)
                           .ToList();
        }

        private void ApplyMutationResult(SelectTestResultDto result)
        {
            if (result.Success)
            {
                TempData["Success"] = result.Message;
                if (!string.IsNullOrWhiteSpace(result.ConfirmationId))
                    TempData["ConfirmationId"] = result.ConfirmationId;
            }
            else
            {
                TempData["Error"] = result.Message;
            }
        }

        private static double ParseRange(string? value) =>
            double.TryParse(value, NumberStyles.Float | NumberStyles.AllowThousands,
                            CultureInfo.InvariantCulture, out var v) ? v : 0;

        private static bool IsOutOfRange(string? value, double min, double max)
        {
            if (!double.TryParse(value?.Replace(',', '.'), NumberStyles.Float | NumberStyles.AllowThousands,
                                 CultureInfo.InvariantCulture, out var v)) return false;
            return v < min || v > max;
        }

        private static bool IsOutOfRange(string? value, StubTestType? type) =>
            type != null && IsOutOfRange(value, ParseRange(type.MinNormalRange), ParseRange(type.MaxNormalRange));

        private static bool IsValidEmail(string mail)
        {
            if (mail.Length > 254) return false;

            try
            {
                var parsed = new System.Net.Mail.MailAddress(mail);
                if (!string.Equals(parsed.Address, mail, StringComparison.Ordinal))
                    return false;
            }
            catch
            {
                return false;
            }

            var at = mail.LastIndexOf('@');
            if (at < 1 || at == mail.Length - 1) return false;

            var domain = mail[(at + 1)..];
            return domain.Contains('.') && !domain.StartsWith('.') && !domain.EndsWith('.');
        }

        // -- Settings / Profile (persist to User via Db) --
        [HttpGet]
        public IActionResult Settings()
            => RedirectToAction(nameof(ProfileSettings));

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateSettings(string displayName, string email, string phone, string currentPassword)
        {
            var user = await Db.Users.FindAsync(CurrentUserId);
            if (user == null) return NotFound();

            if (string.IsNullOrWhiteSpace(displayName))
            {
                TempData["Error"] = "Display name is required.";
                return RedirectToAction(nameof(Settings));
            }

            if (string.IsNullOrWhiteSpace(email) || !IsValidEmail(email.Trim()))
            {
                TempData["Error"] = "Enter a valid email address (for example name@nmbhdl.co.za).";
                return RedirectToAction(nameof(Settings));
            }

            if (string.IsNullOrWhiteSpace(currentPassword))
            {
                TempData["Error"] = "Current password is required to save profile changes.";
                return RedirectToAction(nameof(Settings));
            }

            var verify = PasswordHasher.VerifyHashedPassword(user, user.PasswordHash, currentPassword);
            if (verify == PasswordVerificationResult.Failed)
            {
                TempData["Error"] = "Current password is incorrect. Your details were not updated.";
                return RedirectToAction(nameof(Settings));
            }

            var parts = displayName.Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            var firstName = parts.Length > 0 ? parts[0] : user.FirstName;
            var surname = parts.Length > 1 ? parts[1] : (parts.Length == 1 ? user.Surname : user.Surname);

            bool emailChanged = !string.Equals(user.Email, email.Trim(), StringComparison.OrdinalIgnoreCase);
            if (emailChanged)
            {
                bool emailTaken = await Db.Users.AnyAsync(u =>
                    u.Id != user.Id && u.Email.ToLower() == email.Trim().ToLower());
                if (emailTaken)
                {
                    TempData["Error"] = "That email address is already in use by another account.";
                    return RedirectToAction(nameof(Settings));
                }
            }

            user.FirstName = firstName.Trim();
            user.Surname = surname.Trim();
            user.Phone = (phone ?? "").Trim();
            user.Email = email.Trim();
            if (emailChanged)
                user.Username = user.Email;
            await Db.SaveChangesAsync();
            await RefreshUserClaimsAsync(user);

            TempData["Success"] = "Your profile settings have been updated successfully.";
            TempData["ConfirmationId"] = $"#SET-{DateTime.Now:HHmmss}";
            return RedirectToAction(nameof(Settings));
        }

        [HttpGet]
        public IActionResult ChangePassword()
            => RedirectToAction(nameof(ProfileSettings), null, null, "password");

        private static List<string> SplitSnapshot(string? value) =>
            string.IsNullOrWhiteSpace(value)
                ? new List<string>()
                : value.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        public IActionResult Notifications()
        {
            _lab.GenerateNotificationsForTechnician(UserId);
            var notifs = _lab.AllNotificationsForTechnician(UserId);

            var vm = new NotificationCenterViewModel
            {
                Notifications = notifs.ConvertAll(n => new NotificationViewModel
                {
                    NotificationId = n.NotificationId,
                    Title = n.Title,
                    Message = n.Message,
                    NotificationType = n.NotificationType,
                    CreatedAt = n.CreatedAt,
                    IsRead = n.IsRead,
                    RelatedTestRequestId = n.RelatedTestRequestId,
                    RelatedTestResultId = n.RelatedTestResultId,
                }),
                UnreadCount = _lab.UnreadNotificationsForTechnician(UserId).Count,
            };

            ViewData["ActivePage"] = "Notifications";
            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult MarkNotificationRead(int notificationId)
        {
            if (notificationId <= 0)
                return Json(new { success = true });
            if (!Db.LabTechnicianNotifications.Any(n => n.NotificationId == notificationId && n.LabTechnicianUserId == CurrentUserId))
                return NotFound(new { success = false });
            _lab.MarkNotificationAsRead(notificationId);
            return Json(new { success = true });
        }

        [HttpGet]
        public IActionResult GetUnreadNotificationCount()
        {
            var count = _lab.UnreadNotificationsForTechnician(UserId).Count;
            return Json(new { unreadCount = count });
        }
        public IActionResult ConsumableInventory()
        {
            var consumables = _lab.ConsumablesForTechnician(UserId);

            var vm = new List<ConsumableInventoryViewModel>();
            foreach (var c in consumables)
            {
                vm.Add(new ConsumableInventoryViewModel
                {
                    ConsumableId = c.ConsumableId,
                    ConsumableName = c.ConsumableName,
                    Unit = c.Unit,
                    QuantityInStock = c.QuantityInStock,
                    MinimumThreshold = c.MinimumThreshold,
                });
            }

            ViewData["ActivePage"] = "Consumables";
            return View(vm.OrderBy(c => c.IsLow ? 0 : 1).ToList());
        }

        [HttpGet]
        public IActionResult RequiredConsumables(int testTypeId)
        {
            var reqs = _lab.ConsumablesForTestType(testTypeId);
            var testType = _lab.TestTypeById(testTypeId);

            var vm = new ConsumableTrackingViewModel
            {
                TestTypeId = testTypeId,
                TestName = testType?.TestName ?? "Unknown Test",
                Requirements = reqs.ConvertAll(r => new ConsumableRequirementViewModel
                {
                    RequirementId = r.RequirementId,
                    TestTypeId = r.TestTypeId,
                    TestName = r.TestType?.TestName ?? "",
                    ConsumableId = r.ConsumableId,
                    ConsumableName = r.Consumable?.ConsumableName ?? "",
                    QuantityRequired = r.QuantityRequired,
                    Unit = r.Consumable?.Unit ?? "",
                    AvailableQuantity = r.Consumable?.QuantityInStock ?? 0,
                }),
                AllConsumablesAvailable = reqs.All(r => (r.Consumable?.QuantityInStock ?? 0) >= r.QuantityRequired),
            };

            ViewData["ActivePage"] = "Tasks";
            return View(vm);
        }
        public IActionResult RejectedForRecapture()
        {
            var reviewId = _lab.ResultStatusId(StatusNames.ResultToBeReviewed);
            var results = _lab.ResultsForTechnician(UserId)
                                 .Where(r => r.ResultStatusLookupId == reviewId && r.CapturedBy == UserName)
                                 .ToList();

            var vm = new List<RejectionHistoryViewModel>();
            foreach (var res in results)
            {
                var rejection = _lab.GetRejectionLogs(res.TestResultId)
                    .OrderByDescending(l => l.RejectedAt)
                    .FirstOrDefault();

                var req = res.TestRequest ?? _lab.GetWorkLine(res.TestRequestId);
                var testType = req != null ? _lab.TestTypeById(req.TestTypeId) : null;

                vm.Add(new RejectionHistoryViewModel
                {
                    RejectionLogId = rejection?.RejectionLogId ?? 0,
                    TestResultId = res.TestResultId,
                    TestRequestId = res.TestRequestId,
                    RequestNumber = req?.RequestNumber ?? "",
                    PatientName = req?.PatientName ?? "",
                    TestName = req?.TestType?.TestName ?? "",
                    RejectedBy = rejection?.RejectedBy ?? res.VerifiedBy,
                    RejectionNotes = rejection?.RejectionNotes ?? res.VerificationNotes,
                    PreviousResultData = rejection?.PreviousResultData ?? "",
                    PreviousTechnicianNotes = rejection?.PreviousTechnicianNotes ?? "",
                    RejectedAt = rejection?.RejectedAt ?? res.VerifiedAt ?? DateTime.Now,
                    CanRecapture = true,

                    Patient = BuildHistoricalContext(res, req),
                    Category = testType?.TestCategory?.CategoryName ?? "",
                    Urgency = req?.Urgency ?? "",
                    DueDate = req?.DueDate,
                    OriginalCapturedBy = res.CapturedBy,
                    OriginalCapturedAt = res.CapturedAt,
                    VerificationNotes = string.IsNullOrWhiteSpace(res.VerificationNotes)
                        ? rejection?.RejectionNotes ?? ""
                        : res.VerificationNotes,
                    OriginalResultData = res.ResultData,
                    OriginalTechnicianNotes = res.Notes,
                    NormalRange = $"{testType?.MinNormalRange} - {testType?.MaxNormalRange} {testType?.UnitOfMeasurement}",
                    TurnaroundMinutes = testType?.TurnaroundTimeMinutes ?? 60,
                    AttemptHistory = BuildAttemptHistory(res),
                    Consumables = req != null ? BuildConsumables(req.TestTypeId) : new(),
                });
            }

            ViewData["ActivePage"] = "ReviewTests";
            return View(vm);
        }

        [HttpGet]
        public IActionResult RecaptureForm(int testResultId)
        {
            var result = _lab.GetResult(testResultId);
            if (result == null) return NotFound();

            var reviewId = _lab.ResultStatusId(StatusNames.ResultToBeReviewed);
            if (result.ResultStatusLookupId != reviewId)
            {
                TempData["Error"] = "Only rejected results can be re-captured.";
                return RedirectToAction(nameof(RejectedForRecapture));
            }

            var request = _lab.GetWorkLine(result.TestRequestId);
            if (request == null) return NotFound();

            if (!_lab.IsQualifiedFor(UserId, request.TestTypeId) ||
                string.Equals(result.VerifiedBy, UserName, StringComparison.OrdinalIgnoreCase))
            {
                TempData["Error"] = _lab.IsQualifiedFor(UserId, request.TestTypeId)
                    ? "You rejected this result, so a different technician must re-capture it."
                    : "You are not assigned to this test type, so you cannot re-capture its result.";
                return RedirectToAction(nameof(RejectedForRecapture));
            }

            var testType = request.TestType;

            var rejection = _lab.GetRejectionLogs(testResultId)
                .OrderByDescending(l => l.RejectedAt)
                .FirstOrDefault();

            var vm = new RecaptureFormViewModel
            {
                TestResultId = testResultId,
                TestRequestId = request.TestRequestId,
                RequestNumber = request.RequestNumber,
                PatientName = request.PatientName,
                TestName = testType?.TestName ?? "",
                Category = testType?.TestCategory?.CategoryName ?? "",
                UnitOfMeasurement = testType?.UnitOfMeasurement ?? "",
                MinNormalRange = ParseRange(testType?.MinNormalRange),
                MaxNormalRange = ParseRange(testType?.MaxNormalRange),
                ClinicalNotes = request.ClinicalNotes ?? "",
                RejectedBy = rejection?.RejectedBy ?? result.VerifiedBy,
                RejectionNotes = string.IsNullOrWhiteSpace(result.VerificationNotes)
                    ? rejection?.RejectionNotes ?? ""
                    : result.VerificationNotes,
                RejectedAt = rejection?.RejectedAt ?? result.VerifiedAt,
                PreviousResultData = rejection?.PreviousResultData ?? result.ResultData,
                PreviousTechnicianNotes = rejection?.PreviousTechnicianNotes ?? result.Notes,
                PreviousCapturedBy = result.CapturedBy,
                PreviousCapturedAt = result.CapturedAt,
                MedicalConditions = SplitSnapshot(request.PatientConditionsSnapshot),
                Allergies = SplitSnapshot(request.PatientAllergiesSnapshot),
                CurrentMedications = SplitSnapshot(request.PatientMedicationsSnapshot),

                OriginalContext = BuildHistoricalContext(result, request),
                AttemptHistory = BuildAttemptHistory(result),
                RequiredConsumables = BuildConsumables(request.TestTypeId),
                SampleBarcode = request.SampleBarcode,
                SampleType = request.EffectiveSampleType,
                StorageLocation = request.EffectiveStorageLocation,
                Urgency = request.Urgency,
                DueDate = request.DueDate,
                TurnaroundMinutes = request.TurnaroundMinutes,
                Equipment = MapEquipment(request.TestTypeId),
            };

            ViewData["ActivePage"] = "ReviewTests";
            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult SubmitRecapture(RecaptureFormViewModel model)
        {
            if (!ModelState.IsValid)
                return View("RecaptureForm", model);

            var outcome = _lab.SubmitRecapture(new RecaptureDto
            {
                TestResultId = model.TestResultId,
                NewResultData = model.NewResultData,
                NewNotes = model.NewTechnicianNotes,
                TechnicianName = UserName,
                TechnicianExternalKey = UserId,
            });

            ApplyMutationResult(outcome);

            if (!outcome.Success)
            {
                if (outcome.Message.Contains("numeric", StringComparison.OrdinalIgnoreCase))
                    return RedirectToAction(nameof(RecaptureForm), new { testResultId = model.TestResultId });
                if (outcome.Message.Contains("not found", StringComparison.OrdinalIgnoreCase))
                    return NotFound();
                return RedirectToAction(nameof(RejectedForRecapture));
            }

            return RedirectToAction(nameof(RejectedForRecapture));
        }
        [HttpGet]
        public IActionResult FilteredTests(string? searchTerm = null, string? urgencyFilter = null,
                                           string? statusFilter = null, string? categoryFilter = null,
                                           string? requestNumberFilter = null, string? dueWindowFilter = null,
                                           DateTime? fromDate = null, DateTime? toDate = null,
                                           string? sortBy = "DueDate", string? sortOrder = "asc")
        {
            var all = _lab.RequestsForTechnician(UserId);

            var filtered = all.AsEnumerable();

            if (!string.IsNullOrWhiteSpace(searchTerm))
                filtered = filtered.Where(r => r.RequestNumber.Contains(searchTerm, StringComparison.OrdinalIgnoreCase) ||
                                               r.PatientName.Contains(searchTerm, StringComparison.OrdinalIgnoreCase) ||
                                               (r.TestType?.TestName ?? "").Contains(searchTerm, StringComparison.OrdinalIgnoreCase));

            if (!string.IsNullOrWhiteSpace(urgencyFilter))
                filtered = filtered.Where(r => r.Urgency == urgencyFilter);

            if (!string.IsNullOrWhiteSpace(statusFilter))
                filtered = filtered.Where(r => r.RequestStatus?.StatusName == statusFilter);

            if (!string.IsNullOrWhiteSpace(categoryFilter))
                filtered = filtered.Where(r => r.TestType?.TestCategory?.CategoryName == categoryFilter);

            if (!string.IsNullOrWhiteSpace(requestNumberFilter))
                filtered = filtered.Where(r => r.RequestNumber.Equals(requestNumberFilter, StringComparison.OrdinalIgnoreCase));

            filtered = dueWindowFilter switch
            {
                "overdue" => filtered.Where(r => r.IsOverdue),
                "nearing" => filtered.Where(IsNearingLimit),
                "2h" => filtered.Where(r => r.DueDate.HasValue && r.DueDate.Value <= DateTime.Now.AddHours(2)),
                "today" => filtered.Where(r => r.DueDate.HasValue && r.DueDate.Value.Date == DateTime.Today),
                "48h" => filtered.Where(r => r.DueDate.HasValue && r.DueDate.Value <= DateTime.Now.AddHours(48)),
                _ => filtered,
            };

            if (fromDate.HasValue)
                filtered = filtered.Where(r => r.RequestDate >= fromDate.Value);

            if (toDate.HasValue)
                filtered = filtered.Where(r => r.RequestDate <= toDate.Value);

            filtered = (sortOrder?.ToLower() == "desc")
                ? filtered.OrderByDescending(GetSortExpression(sortBy))
                : filtered.OrderBy(GetSortExpression(sortBy));

            var filteredList = filtered.ToList();

            var categories = all.Select(r => r.TestType?.TestCategory?.CategoryName)
                               .Distinct()
                               .Where(c => c != null)
                               .OrderBy(c => c)
                               .ToList();

            var techNames = Db.LabTechnicianProfiles.AsNoTracking()
                .Select(t => new { t.UserId, Name = t.User.FirstName + " " + t.User.Surname })
                .ToDictionary(t => t.UserId.ToString(), t => t.Name);

            var vm = new FilteredTestListViewModel
            {
                Tests = filteredList.ConvertAll(r =>
                {
                    var row = new TestListItemViewModel
                    {
                        TestRequestId = r.TestRequestId,
                        RequestNumber = r.RequestNumber,
                        PatientName = r.PatientName,
                        TestName = r.TestType?.TestName ?? "",
                        Urgency = r.Urgency,
                        Status = r.RequestStatus?.StatusName ?? "",
                        Category = r.TestType?.TestCategory?.CategoryName ?? "",
                        DueDate = r.DueDate,
                        RequestDate = r.RequestDate,
                        IsOverdue = r.IsOverdue,
                        ItemStatus = r.TestProgressStatus?.StatusName ?? "",
                    };
                    ApplyRowAction(row, r, techNames);
                    return row;
                }),
                CurrentFilter = new TableFilterViewModel
                {
                    SearchTerm = searchTerm,
                    UrgencyFilter = urgencyFilter,
                    StatusFilter = statusFilter,
                    CategoryFilter = categoryFilter,
                    RequestNumberFilter = requestNumberFilter,
                    DueWindowFilter = dueWindowFilter,
                    FromDate = fromDate,
                    ToDate = toDate,
                    SortBy = sortBy,
                    SortOrder = sortOrder,
                    AvailableStatuses = new List<string>
                    {
                        StatusNames.Pending,
                        StatusNames.SamplesReceived,
                        StatusNames.InProgress,
                        StatusNames.Completed,
                    },
                    AvailableCategories = categories!,
                    AvailableRequestNumbers = all.Select(r => r.RequestNumber).Distinct().OrderBy(n => n).ToList(),
                },
                TotalCount = all.Count,
                FilteredCount = filteredList.Count,
            };

            ViewData["ActivePage"] = "FilteredTests";
            return View(vm);
        }

        /// <summary>
        /// Decides what, if anything, the current technician may do with a search row.
        /// Only lines on their own workload can be edited; everything else is read-only.
        /// </summary>
        private void ApplyRowAction(TestListItemViewModel row, StubTestRequest line, IReadOnlyDictionary<string, string> techNames)
        {
            var assignedTo = line.AssignedTechnicianUserId;
            var mine = assignedTo == UserId;
            var owner = !string.IsNullOrEmpty(assignedTo) && techNames.TryGetValue(assignedTo, out var n) ? n : null;
            var latest = line.TestResults.OrderByDescending(t => t.AttemptNumber).FirstOrDefault();

            if (line.RequestStatusLookupId is StatusMapper.RequestCancelled or StatusMapper.RequestReleased)
            {
                row.LockReason = $"Request {row.Status.ToLowerInvariant()}";
                return;
            }

            switch (line.TestProgressStatusLookupId)
            {
                case StatusMapper.ProgressSubmitted when line.SampleReceivedAt == null:
                    row.Action = "Receive";
                    return;
                case StatusMapper.ProgressSubmitted when string.IsNullOrEmpty(assignedTo):
                    row.Action = "Select";
                    return;
                case StatusMapper.ProgressInProgress when mine:
                    row.Action = "Capture";
                    return;
                case StatusMapper.ProgressToBeReviewed when latest != null
                        && !string.Equals(latest.VerifiedBy, UserName, StringComparison.OrdinalIgnoreCase):
                    row.Action = "Recapture";
                    row.ResultId = latest.TestResultId;
                    return;
                case StatusMapper.ProgressCompleted when latest != null
                        && latest.ResultStatusLookupId == StatusMapper.ResultCaptured
                        && !string.Equals(latest.CapturedBy, UserName, StringComparison.OrdinalIgnoreCase):
                    row.Action = "Verify";
                    row.ResultId = latest.TestResultId;
                    return;
            }

            row.LockReason = line.TestProgressStatusLookupId switch
            {
                StatusMapper.ProgressVerified => "Verified",
                StatusMapper.ProgressCompleted => "Your result – awaiting a peer",
                StatusMapper.ProgressToBeReviewed => "You rejected this result",
                _ when owner != null && !mine => $"Assigned to {owner}",
                _ => "Not on your workload"
            };
        }

        private static Func<StubTestRequest, object> GetSortExpression(string? sortBy) => sortBy?.ToLower() switch
        {
            "urgency" => r => r.Urgency,
            "patient" => r => r.PatientName,
            "testname" => r => r.TestType?.TestName ?? "",
            "requestdate" => r => r.RequestDate,
            "duedate" => r => r.DueDate ?? DateTime.MaxValue,
            _ => r => r.DueDate ?? DateTime.MaxValue,
        };
    }
}

