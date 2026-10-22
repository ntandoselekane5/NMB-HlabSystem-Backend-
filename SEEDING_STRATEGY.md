# Data Seeding Strategy for IIS Publishing

## Overview

This document explains the data seeding architecture designed to ensure safe, consistent data for IIS deployments. The system uses layered validation and repair mechanisms to maintain referential integrity across all tables.

## Architecture

### Three-Tier Seeding System

```
┌─────────────────────────────────────────────────────────┐
│ DbInitializer.cs - Main Orchestrator                   │
│ • SeedInitialAdminAsync - Admin account creation        │
│ • SeedLabWorkflowStatusesAsync - Lookup tables          │
│ • SeedDemoDataAsync - Demo users and business data      │
│ • ValidateAndRepairAsync - Integrity checks             │
└─────────────────────────────────────────────────────────┘
							↓
┌─────────────────────────────────────────────────────────┐
│ IisSafeSeeder.cs - Production-Safe Operations          │
│ • EnsureWorkflowStatusesExistAsync                      │
│ • RepairUserProfilesAsync                               │
│ • RepairLabWorkflowReferencesAsync                      │
│ • GetOrCreateAsync (idempotent operations)              │
└─────────────────────────────────────────────────────────┘
							↓
┌─────────────────────────────────────────────────────────┐
│ SeedingDataValidator.cs - Comprehensive Validation      │
│ • ValidateUserProfilesAsync                             │
│ • ValidatePatientClinicalDataAsync                      │
│ • ValidateLabWorkflowAsync                              │
│ • ValidateTestCatalogAsync                              │
│ • ValidateOrdersAsync                                   │
└─────────────────────────────────────────────────────────┘
```

## Data Flow & Dependencies

### Phase 1: Migrations & Lookup Tables
```
Migrations Created
	↓
RequestStatus, ProgressStatus, ResultStatus created (fixed IDs)
	↓
These are CRITICAL for all workflow entities
```

**Why Fixed IDs?**
- StatusMapper.cs references these by ID throughout the application
- Foreign key constraints require these to exist before any lab requests
- Ensures consistency across all environments

### Phase 2: User & Profile Creation
```
Admin User → AdminProfile (one-to-one cascade)
Doctor User → DoctorProfile (one-to-one cascade)
Patient User → PatientProfile (one-to-one cascade)
LabTechnician User → LabTechnicianProfile (one-to-one cascade)
LabManager User → LabManagerProfile (one-to-one cascade)
```

**Repair Process:**
- Identifies users missing profiles
- Creates default profiles with appropriate defaults
- Ensures no orphaned users exist

### Phase 3: Clinical Data
```
PatientCondition → Patient + MedicalCondition (must exist first)
PatientAllergy → Patient + Allergy (must exist first)
PatientMedication → Patient + Medication (must exist first)
```

### Phase 4: Lab Workflow
```
LabTestRequest 
	→ DoctorUser (must be a doctor, must exist)
	→ PatientUser (must be a patient, must exist)
	→ RequestStatus (must exist, default ID=1)

LabSample → LabTestRequest (cascades with delete)

LabRequestItem
	→ LabTestRequest (cascades with delete)
	→ ProgressStatus (must exist, default ID=1)
	→ TestType (must exist)

LabTestResult
	→ LabRequestItem (must exist)
	→ ResultStatus (must exist, default ID=1)
```

### Phase 5: Catalog Data
```
TestType
	→ TestCategory (must exist, OnDelete: Restrict)
	→ SampleType (must exist, OnDelete: Restrict)
	→ TestTypeConsumables (many-to-many)

Consumable
	→ Supplier (if SupplierId > 0, OnDelete: Restrict)

Order
	→ Supplier (must exist, OnDelete: Restrict)

OrderItem
	→ Order (cascades with delete)
	→ Consumable (must exist)
```

## Seeding Sequence (Program.cs)

### Development Environment (with --reseed-demo)
```csharp
await db.Database.MigrateAsync();
await DbInitializer.SeedInitialAdminAsync(db, emailService, config, logger);
await DbInitializer.SeedLabWorkflowStatusesAsync(db, logger);
await DbInitializer.SeedDemoDataAsync(db, config, logger, forceReseed: true);
await DbInitializer.ValidateAndRepairAsync(db, logger);  // ← NEW
```

### Production Deployment (IIS)
```csharp
await db.Database.MigrateAsync();  // Ensures schema is current
await DbInitializer.SeedInitialAdminAsync(db, emailService, config, logger);
await DbInitializer.SeedLabWorkflowStatusesAsync(db, logger);
await DbInitializer.SeedDemoDataAsync(db, config, logger);  // Idempotent
await DbInitializer.ValidateAndRepairAsync(db, logger);  // ← Safety check
```

## Key Safety Features

### 1. Idempotent Operations
All seeding methods check for existing data first:
```csharp
if (await db.RequestStatuses.AnyAsync())
	return;  // Already seeded
```

**Benefit:** Safe to re-run without duplicating data.

### 2. Cascading Foreign Keys
User profiles use `OnDelete: DeleteBehavior.Cascade`:
- Deleting a User automatically deletes related Profile
- Prevents orphaned profile records

Lab workflow uses `OnDelete: DeleteBehavior.Cascade`:
- Deleting a LabTestRequest cascades to Samples, Items, Results
- Maintains referential integrity

### 3. Repair Mechanisms

**UserProfileRepair:**
```csharp
await IisSafeSeeder.RepairUserProfilesAsync(db, logger);
```
- Finds all users missing profiles
- Creates default profiles
- Logs all repairs for audit trail

**WorkflowReferenceRepair:**
```csharp
await IisSafeSeeder.RepairLabWorkflowReferencesAsync(db, logger);
```
- Fixes invalid status references
- Ensures LabTestRequests point to valid RequestStatus
- Ensures LabRequestItems point to valid ProgressStatus
- Ensures LabTestResults point to valid ResultStatus

### 4. Comprehensive Validation

Validation checks include:
- All required statuses exist
- All user profiles are linked correctly
- No orphaned patient clinical data
- Lab workflow entities are fully referenced
- Test catalog is consistent
- Orders reference valid suppliers

## IIS Deployment Checklist

Before publishing to IIS:

- [ ] Run `dotnet ef database update` (or let app do it at startup)
- [ ] Check logs for warnings during `ValidateAndRepairAsync`
- [ ] Verify no validation errors reported
- [ ] Confirm user counts match expected numbers
- [ ] Test data navigation: click through doctor → patient → conditions/allergies
- [ ] Verify lab workflow: create a test request → check status flow

## Configuration

### appsettings.json
```json
{
  "DemoSeed:Enabled": true,
  "DemoSeed:ClearBusinessData": true,
  "DemoSeed:Password": "Password1!",
  "InitialAdmin:Email": "admin@nmblab.local",
  "InitialAdmin:FirstName": "Admin",
  "InitialAdmin:Surname": "User"
}
```

### Development Only - Full Reset
```bash
cd C:\path\to\NMB-HlabSystem-Backend-
dotnet run -- --reset-database
```

This:
1. Backs up existing admin accounts
2. Drops entire database
3. Recreates from migrations
4. Restores admin accounts (passwords preserved)
5. Reseeds demo data
6. Validates all references

### Production - Repair Only
The application startup automatically calls `ValidateAndRepairAsync` which:
1. Ensures lookup statuses exist
2. Repairs missing user profiles (non-destructive)
3. Fixes invalid workflow status references
4. Logs a detailed validation report
5. Does NOT delete or clear any data

## Troubleshooting

### Issue: "LabTestRequest.RequestStatusId is invalid"
```
Cause: Status lookup table not seeded before workflow data
Fix: Ensure SeedLabWorkflowStatusesAsync runs before SeedDemoDataAsync
```

### Issue: "Cannot insert NULL into DoctorProfile"
```
Cause: Doctor user created but profile wasn't linked
Fix: RepairUserProfilesAsync will fix this automatically
```

### Issue: "Foreign key constraint violated on Orders.SupplierId"
```
Cause: Order references non-existent Supplier
Fix: Ensure all suppliers are seeded before orders
Review SeedOrdersAndStockAsync in DemoWorkflowSeeder
```

### Issue: Multiple validation failures reported
```
Steps:
1. Check logs for specific error messages
2. Review which foreign key is broken
3. Identify missing parent entity
4. Add it to appropriate seed method
5. Run --reset-database to rebuild from scratch
```

## Testing

### Unit Test Template
```csharp
[Test]
public async Task SeedingMaintainsReferentialIntegrity()
{
	using var db = new ApplicationDbContext(options);

	// Seed data
	await DbInitializer.SeedLabWorkflowStatusesAsync(db, _logger);
	await DbInitializer.SeedDemoDataAsync(db, _config, _logger);

	// Validate
	var report = await SeedingDataValidator.ValidateAsync(db, _logger);

	// Assert
	Assert.That(report.IsValid, Is.True, 
		string.Join("; ", report.Errors));
}
```

## Performance Considerations

- Lookup tables have fixed IDs (no identity generation delay)
- Seeding is transactional (all or nothing)
- Validation runs after all seeding (won't slow down inserts)
- For large datasets, consider batch operations

## Related Files

- `DbInitializer.cs` - Main seeding orchestrator
- `IisSafeSeeder.cs` - Production-safe helpers
- `SeedingDataValidator.cs` - Validation engine
- `DemoWorkflowSeeder.cs` - Demo data builder
- `DemoPeople.cs` - Demo user definitions
- `Program.cs` - Startup integration
