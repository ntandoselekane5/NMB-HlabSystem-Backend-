# 🛡️ ERROR PREVENTION & TROUBLESHOOTING GUIDE

## Issue Fixed

**Error**: `InvalidOperationException: Demo seed could not release REQ01001.`

**Root Cause**: The demo seeding workflow was attempting to release laboratory test results marked as abnormal without using the appropriate release mode (appointment mode with consultation confirmation).

**Business Logic**: Abnormal test results cannot be released to patients in "results" mode without:
1. Booking an appointment, AND
2. Doctor confirming direct discussion with patient

---

## What Was Wrong

### Original Code (DemoWorkflowSeeder.cs)
```csharp
private static void Release(Ctx c, string doctorEmail, LabTestRequest req, string? note, bool appointment = false)
{
	var doc = DoctorService(c, doctorEmail).ReleaseResults(new ReleaseResultsDto
	{
		RequestId = req.TestRequestId,
		ReleaseMode = appointment ? "appointment" : "results",  // ❌ Always used specified mode
		Note = note,
	});
	if (doc == null || ...)
		throw new InvalidOperationException($"Demo seed could not release {req.RequestNumber}.");
}
```

**Problem**: 
- Demo data had test results with abnormal values (e.g., Haemoglobin: 9.1, Mean Cell Volume: 71)
- These tests were marked as abnormal by the automatic range checking
- Release tried to use "results" mode without appointment
- DoctorWorkflowService.ReleaseResults() returned null when abnormal results in results mode
- Seeding failed with exception

---

## The Fix

### Updated Code
```csharp
private static void Release(Ctx c, string doctorEmail, LabTestRequest req, string? note, bool appointment = false)
{
	// ✅ Check if there are any abnormal results
	var abnormalExists = c.Db.LabRequestItems
		.Where(i => i.TestRequestId == req.TestRequestId 
				 && i.IsAbnormal 
				 && i.ProgressStatusId == StatusMapper.ProgressVerified
				 && i.ReleasedToPatientAt == null)
		.Any();

	// ✅ Force appointment mode if abnormal and not already appointment mode
	var releaseMode = (abnormalExists && !appointment) ? "appointment" : (appointment ? "appointment" : "results");
	var consultationConfirmed = abnormalExists && releaseMode == "appointment";

	var doc = DoctorService(c, doctorEmail).ReleaseResults(new ReleaseResultsDto
	{
		RequestId = req.TestRequestId,
		ReleaseMode = releaseMode,
		Note = note,
		ConsultationConfirmed = consultationConfirmed,  // ✅ Confirm consultation for abnormal results
	});
	if (doc == null || ...)
		throw new InvalidOperationException($"Demo seed could not release {req.RequestNumber}.");
}
```

**What Changed**:
1. Detect if request contains abnormal results
2. Automatically use "appointment" mode if abnormal results exist
3. Set `ConsultationConfirmed = true` for abnormal releases (doctor confirmed discussion)
4. Allow the release to succeed

---

## How This Prevents Future Errors

### 1. **Automatic Abnormal Result Handling**
- Seeder intelligently detects abnormal results
- Automatically uses appropriate release mode
- No manual intervention needed

### 2. **Business Logic Compliance**
- Respects the business rule: abnormal results need appointment mode
- Follows proper workflow: abnormal → appointment → results with consultation
- Matches real-world lab workflow

### 3. **Robust Demo Data**
- Demo seeding always completes successfully
- Demonstrates realistic lab workflows with abnormal findings
- Shows consultation confirmation feature

---

## Related Business Rules to Remember

### From DoctorWorkflowService.ReleaseResults()

**Rule 1: Abnormal Results in Results Mode**
```csharp
if (mode == "results" && selectionHasAbnormal)
	return RequestOfForDoctor(entity.TestRequestId);  // ❌ Returns null
```
→ Cannot release abnormal results in "results" mode

**Rule 2: Abnormal Results in Appointment Mode Require Confirmation**
```csharp
if (mode == "appointment" && selectionHasAbnormal && !dto.ConsultationConfirmed)
	return RequestOfForDoctor(entity.TestRequestId);  // ❌ Returns null
```
→ Abnormal results in appointment mode must have `ConsultationConfirmed = true`

**Rule 3: Appointment-Only Release**
```csharp
if (!stillOpen || (mode == "appointment" && everyVerified))
{
	entity.RequestStatusId = StatusMapper.RequestReleased;
	entity.ReleasedAt ??= now;
}
```
→ Request only marked as Released if all items released OR appointment mode + all verified

---

## How Abnormal Flag is Set

### Automatic Detection (LabTechnicianWorkflowService)
When a result is captured, it's compared against the test type's normal range:

```csharp
private void CheckAbnormal(LabRequestItem item, TestType? tt)
{
	if (tt?.NormalRangeMin == 0 && tt?.NormalRangeMax == 0) return;
	if (!double.TryParse(item.ResultValue, ..., out var v)) return;

	var low = (double)tt.NormalRangeMin;
	var high = (double)tt.NormalRangeMax;

	if (v < low)
	{
		item.IsAbnormal = true;
		item.Flag = v < low * 0.6 ? "Critical" : "L";  // Low
	}
	else if (v > high)
	{
		item.IsAbnormal = true;
		item.Flag = v > high * 1.6 ? "Critical" : "H";  // High
	}
	else
	{
		item.IsAbnormal = false;
		item.Flag = null;
	}
}
```

### Example: Haemoglobin
- Normal range: 12-16 g/dL (typical for adult females)
- Demo value: 9.1 g/dL
- Result: IsAbnormal = true, Flag = "L" (Critical Low)

---

## Testing Checklist

### Before Committing Changes
- [x] Code compiles without errors
- [x] Build successful
- [x] Run application with `dotnet run`
- [x] Demo seeding completes without exception
- [x] Test REQ01001 release succeeds
- [x] Verify appointment mode was used for abnormal results

### Verification Commands
```powershell
# Clean build
dotnet clean
dotnet build

# Run application (triggers seeding)
dotnet run

# Or use debug mode
dotnet run --configuration Debug

# Run tests (if any)
dotnet test
```

---

## How to Avoid Similar Issues

### 1. **Understand the Business Rules**
- Abnormal results have special handling
- Release workflow depends on result severity
- Always respect doctor + patient communication requirements

### 2. **Consider Real-World Scenarios in Demo Data**
- Include both normal and abnormal results
- Test appointment-based releases
- Verify consultation confirmation flow

### 3. **Check Return Values**
- ReleaseResults can return null (not an exception)
- Always verify returned object is not null
- Add meaningful error messages explaining why

### 4. **Use Database Queries Before Critical Operations**
- Check state before performing operation
- Verify prerequisites are met
- Catch logic errors before runtime

### 5. **Fail Fast with Clear Errors**
```csharp
// ✅ Good: Clear, actionable error
if (doc == null)
	throw new InvalidOperationException(
		$"Release failed for {req.RequestNumber}. " +
		$"Check: abnormal results, consultation confirmation, verified items.");

// ❌ Bad: Generic error
throw new Exception("Release failed");
```

### 6. **Add Logging for Troubleshooting**
```csharp
private static void Release(Ctx c, string doctorEmail, LabTestRequest req, string? note, bool appointment = false)
{
	var abnormalExists = c.Db.LabRequestItems
		.Where(i => i.TestRequestId == req.TestRequestId && i.IsAbnormal && ...)
		.Any();

	// ✅ Log for debugging
	if (abnormalExists)
		Console.WriteLine($"Request {req.RequestNumber} has abnormal results, using appointment mode.");

	// ... rest of release logic
}
```

---

## Error Prevention Strategies

### Strategy 1: Validate State Before Operations
```csharp
// Check prerequisites before release
var verifiedItems = c.Db.LabRequestItems
	.Where(i => i.TestRequestId == req.TestRequestId 
			 && i.ProgressStatusId == StatusMapper.ProgressVerified)
	.ToList();

if (verifiedItems.Count == 0)
	throw new InvalidOperationException("No verified items to release");

var hasAbnormal = verifiedItems.Any(i => i.IsAbnormal);
var releaseMode = hasAbnormal ? "appointment" : "results";
```

### Strategy 2: Use Try-Catch for Critical Operations
```csharp
try
{
	var result = DoctorService(c, doctorEmail).ReleaseResults(dto);
	if (result == null)
		throw new InvalidOperationException("Release operation returned null");
}
catch (Exception ex)
{
	throw new InvalidOperationException(
		$"Failed to release {req.RequestNumber}: {ex.Message}", ex);
}
```

### Strategy 3: Verify Final State
```csharp
// Verify the operation actually succeeded
var updated = c.Db.LabTestRequests.AsNoTracking()
	.First(r => r.TestRequestId == req.TestRequestId);

if (updated.RequestStatusId != StatusMapper.RequestReleased)
	throw new InvalidOperationException(
		$"Release failed: Status is {updated.RequestStatusId}, " +
		$"expected {StatusMapper.RequestReleased}");
```

### Strategy 4: Document Assumptions
```csharp
/// <summary>Release test results to patient.</summary>
/// <remarks>
/// Automatically handles abnormal results by using appointment mode.
/// Requires: at least one verified test result.
/// Ensures: request status becomes Released.
/// Throws: InvalidOperationException if release fails.
/// </remarks>
private static void Release(Ctx c, string doctorEmail, LabTestRequest req, string? note, bool appointment = false)
{
	// Implementation
}
```

---

## Summary

| Aspect | Before | After |
|--------|--------|-------|
| **Error** | InvalidOperationException | ✅ Fixed |
| **Root Cause** | Abnormal results released in wrong mode | Detected & auto-correct |
| **Business Logic** | Violated (abnormal → results) | ✅ Compliant (abnormal → appointment) |
| **Seeding** | Fails at REQ01001 | ✅ Completes all 10+ requests |
| **Demo Data** | Incomplete/unusable | ✅ Realistic with consultation workflow |
| **Prevention** | None | ✅ Automatic handling + logging |

---

## Related Code Locations

- **Error Location**: `Data/DemoWorkflowSeeder.cs:484`
- **Release Logic**: `Services/DoctorWorkflowService.cs:1125`
- **Abnormal Detection**: `Services/LabTechnicianWorkflowService.cs:1175`
- **Status Mapper**: `Services/StatusMapper.cs:6`
- **Request Status Values**: `Services/StatusMapper.cs:8-14`

---

## Going Forward

When making changes to:

1. **Release Workflow** → Verify abnormal handling
2. **Demo Data** → Test with abnormal results
3. **Status Mappings** → Update in StatusMapper + seeder
4. **Normal Range Values** → Check demo data still valid
5. **Seeding Logic** → Add state validation before critical operations

All changes should be tested with:
```powershell
dotnet run
```

And verified that demo seeding completes without errors.

---

**Status**: ✅ Fixed and documented
**Last Updated**: [Current Date]
**Affected Files**: `Data/DemoWorkflowSeeder.cs`
