using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NMB_HlabSystem_Backend_.Migrations
{
    /// <inheritdoc />
    public partial class AddLabTechnicianWorkflow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Lab Manager catalogue tables were never created on some databases
            // (commented out of MergeLabManagerAndPatientModels). Ensure they exist
            // before workflow FKs reference TestTypes / SampleTypes / etc.
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[dbo].[TestCategories]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[TestCategories] (
        [Id] int NOT NULL IDENTITY(1,1),
        [CategoryName] nvarchar(max) NOT NULL,
        [Description] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_TestCategories] PRIMARY KEY ([Id])
    );
END

IF OBJECT_ID(N'[dbo].[SampleTypes]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[SampleTypes] (
        [Id] int NOT NULL IDENTITY(1,1),
        [Name] nvarchar(max) NOT NULL,
        [Description] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_SampleTypes] PRIMARY KEY ([Id])
    );
END

IF OBJECT_ID(N'[dbo].[Suppliers]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[Suppliers] (
        [Id] int NOT NULL IDENTITY(1,1),
        [SupplierName] nvarchar(max) NOT NULL,
        [ContactPerson] nvarchar(max) NOT NULL,
        [EmailAddress] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_Suppliers] PRIMARY KEY ([Id])
    );
END

IF OBJECT_ID(N'[dbo].[TestTypes]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[TestTypes] (
        [Id] int NOT NULL IDENTITY(1,1),
        [TestName] nvarchar(max) NOT NULL,
        [CategoryId] int NOT NULL,
        [SampleTypeId] int NOT NULL,
        [UnitOfMeasurement] nvarchar(max) NOT NULL,
        [NormalRangeMin] decimal(18,2) NOT NULL,
        [NormalRangeMax] decimal(18,2) NOT NULL,
        [TurnaroundTimeMinutes] int NOT NULL,
        CONSTRAINT [PK_TestTypes] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_TestTypes_TestCategories_CategoryId] FOREIGN KEY ([CategoryId]) REFERENCES [dbo].[TestCategories]([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_TestTypes_SampleTypes_SampleTypeId] FOREIGN KEY ([SampleTypeId]) REFERENCES [dbo].[SampleTypes]([Id]) ON DELETE CASCADE
    );
    CREATE INDEX [IX_TestTypes_CategoryId] ON [dbo].[TestTypes]([CategoryId]);
    CREATE INDEX [IX_TestTypes_SampleTypeId] ON [dbo].[TestTypes]([SampleTypeId]);
END

IF OBJECT_ID(N'[dbo].[Consumables]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[Consumables] (
        [Id] int NOT NULL IDENTITY(1,1),
        [ConsumableName] nvarchar(max) NOT NULL,
        [ReorderLevel] int NOT NULL,
        [QuantityOnHand] int NOT NULL,
        [SupplierId] int NOT NULL,
        CONSTRAINT [PK_Consumables] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Consumables_Suppliers_SupplierId] FOREIGN KEY ([SupplierId]) REFERENCES [dbo].[Suppliers]([Id]) ON DELETE CASCADE
    );
    CREATE INDEX [IX_Consumables_SupplierId] ON [dbo].[Consumables]([SupplierId]);
END

IF OBJECT_ID(N'[dbo].[ConsumableTestType]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[ConsumableTestType] (
        [ConsumablesId] int NOT NULL,
        [TestTypesId] int NOT NULL,
        CONSTRAINT [PK_ConsumableTestType] PRIMARY KEY ([ConsumablesId], [TestTypesId]),
        CONSTRAINT [FK_ConsumableTestType_Consumables_ConsumablesId] FOREIGN KEY ([ConsumablesId]) REFERENCES [dbo].[Consumables]([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_ConsumableTestType_TestTypes_TestTypesId] FOREIGN KEY ([TestTypesId]) REFERENCES [dbo].[TestTypes]([Id]) ON DELETE CASCADE
    );
    CREATE INDEX [IX_ConsumableTestType_TestTypesId] ON [dbo].[ConsumableTestType]([TestTypesId]);
END

IF OBJECT_ID(N'[dbo].[Orders]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[Orders] (
        [Id] int NOT NULL IDENTITY(1,1),
        [OrderNumber] nvarchar(max) NOT NULL,
        [SupplierId] int NOT NULL,
        [OrderDate] datetime2 NOT NULL,
        [Status] nvarchar(max) NOT NULL,
        [CancellationReason] nvarchar(max) NULL,
        [DateCancelled] datetime2 NULL,
        [DateCompleted] datetime2 NULL,
        CONSTRAINT [PK_Orders] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Orders_Suppliers_SupplierId] FOREIGN KEY ([SupplierId]) REFERENCES [dbo].[Suppliers]([Id]) ON DELETE CASCADE
    );
    CREATE INDEX [IX_Orders_SupplierId] ON [dbo].[Orders]([SupplierId]);
END

IF OBJECT_ID(N'[dbo].[OrderItems]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[OrderItems] (
        [Id] int NOT NULL IDENTITY(1,1),
        [OrderId] int NOT NULL,
        [ConsumableId] int NOT NULL,
        [QuantityOrdered] int NOT NULL,
        [Status] nvarchar(max) NOT NULL,
        [CancellationReason] nvarchar(max) NULL,
        [DateReceived] datetime2 NULL,
        [DateCancelled] datetime2 NULL,
        CONSTRAINT [PK_OrderItems] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_OrderItems_Orders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [dbo].[Orders]([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_OrderItems_Consumables_ConsumableId] FOREIGN KEY ([ConsumableId]) REFERENCES [dbo].[Consumables]([Id]) ON DELETE NO ACTION
    );
    CREATE INDEX [IX_OrderItems_OrderId] ON [dbo].[OrderItems]([OrderId]);
    CREATE INDEX [IX_OrderItems_ConsumableId] ON [dbo].[OrderItems]([ConsumableId]);
END

-- Optional 1:N assignment column used by current model snapshot (may not exist yet)
IF COL_LENGTH(N'dbo.LabTechnicianProfiles', N'TestTypeId') IS NULL
BEGIN
    ALTER TABLE [dbo].[LabTechnicianProfiles] ADD [TestTypeId] int NULL;
END

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_LabTechnicianProfiles_TestTypeId' AND object_id = OBJECT_ID(N'dbo.LabTechnicianProfiles'))
BEGIN
    CREATE INDEX [IX_LabTechnicianProfiles_TestTypeId] ON [dbo].[LabTechnicianProfiles]([TestTypeId]);
END

IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_LabTechnicianProfiles_TestTypes_TestTypeId')
BEGIN
    ALTER TABLE [dbo].[LabTechnicianProfiles] DROP CONSTRAINT [FK_LabTechnicianProfiles_TestTypes_TestTypeId];
END
");

            migrationBuilder.CreateTable(
                name: "LabTechnicianNotifications",
                columns: table => new
                {
                    NotificationId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    LabTechnicianUserId = table.Column<int>(type: "int", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Message = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    NotificationType = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsRead = table.Column<bool>(type: "bit", nullable: false),
                    RelatedRequestItemId = table.Column<int>(type: "int", nullable: true),
                    RelatedTestResultId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LabTechnicianNotifications", x => x.NotificationId);
                    table.ForeignKey(
                        name: "FK_LabTechnicianNotifications_LabTechnicianProfiles_LabTechnicianUserId",
                        column: x => x.LabTechnicianUserId,
                        principalTable: "LabTechnicianProfiles",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ProgressStatuses",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    StatusName = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgressStatuses", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RequestStatuses",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    StatusName = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RequestStatuses", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ResultStatuses",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    StatusName = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResultStatuses", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TestRequests",
                columns: table => new
                {
                    TestRequestId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RequestNumber = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    PatientUserId = table.Column<int>(type: "int", nullable: false),
                    DoctorUserId = table.Column<int>(type: "int", nullable: false),
                    RequestDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Urgency = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ClinicalNotes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    RequestStatusId = table.Column<int>(type: "int", nullable: false),
                    CancellationReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CancelledAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CancelledBy = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    ReleasedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ReleaseNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ReleaseMode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TestRequests", x => x.TestRequestId);
                    table.ForeignKey(
                        name: "FK_TestRequests_RequestStatuses_RequestStatusId",
                        column: x => x.RequestStatusId,
                        principalTable: "RequestStatuses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TestRequests_Users_DoctorUserId",
                        column: x => x.DoctorUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TestRequests_Users_PatientUserId",
                        column: x => x.PatientUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RequestTimelineEvents",
                columns: table => new
                {
                    EventId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TestRequestId = table.Column<int>(type: "int", nullable: false),
                    At = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Label = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ByName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    Detail = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RequestTimelineEvents", x => x.EventId);
                    table.ForeignKey(
                        name: "FK_RequestTimelineEvents_TestRequests_TestRequestId",
                        column: x => x.TestRequestId,
                        principalTable: "TestRequests",
                        principalColumn: "TestRequestId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ResultDeliveries",
                columns: table => new
                {
                    ResultDeliveryId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TestRequestId = table.Column<int>(type: "int", nullable: false),
                    RequestNumber = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    PatientName = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    Recipient = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    Subject = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Body = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AttachmentName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Attachment = table.Column<byte[]>(type: "varbinary(max)", nullable: true),
                    SentAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SentBy = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    TestCount = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResultDeliveries", x => x.ResultDeliveryId);
                    table.ForeignKey(
                        name: "FK_ResultDeliveries_TestRequests_TestRequestId",
                        column: x => x.TestRequestId,
                        principalTable: "TestRequests",
                        principalColumn: "TestRequestId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Samples",
                columns: table => new
                {
                    SampleId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TestRequestId = table.Column<int>(type: "int", nullable: false),
                    Barcode = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    SampleTypeName = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    TubeColour = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    StorageLocation = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    ReceivedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ReceivedBy = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Samples", x => x.SampleId);
                    table.ForeignKey(
                        name: "FK_Samples_TestRequests_TestRequestId",
                        column: x => x.TestRequestId,
                        principalTable: "TestRequests",
                        principalColumn: "TestRequestId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "RequestItems",
                columns: table => new
                {
                    RequestItemId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TestRequestId = table.Column<int>(type: "int", nullable: false),
                    TestTypeId = table.Column<int>(type: "int", nullable: false),
                    SampleId = table.Column<int>(type: "int", nullable: true),
                    ProgressStatusId = table.Column<int>(type: "int", nullable: false),
                    AssignedLabTechnicianUserId = table.Column<int>(type: "int", nullable: true),
                    DueDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SelectedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CompletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ResultValue = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    IsAbnormal = table.Column<bool>(type: "bit", nullable: false),
                    Flag = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    TechnicianNotes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    PerformedBy = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    VerifiedBy = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    VerifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RequestItems", x => x.RequestItemId);
                    table.ForeignKey(
                        name: "FK_RequestItems_LabTechnicianProfiles_AssignedLabTechnicianUserId",
                        column: x => x.AssignedLabTechnicianUserId,
                        principalTable: "LabTechnicianProfiles",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RequestItems_ProgressStatuses_ProgressStatusId",
                        column: x => x.ProgressStatusId,
                        principalTable: "ProgressStatuses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RequestItems_Samples_SampleId",
                        column: x => x.SampleId,
                        principalTable: "Samples",
                        principalColumn: "SampleId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RequestItems_TestRequests_TestRequestId",
                        column: x => x.TestRequestId,
                        principalTable: "TestRequests",
                        principalColumn: "TestRequestId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_RequestItems_TestTypes_TestTypeId",
                        column: x => x.TestTypeId,
                        principalTable: "TestTypes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LabTestResults",
                columns: table => new
                {
                    TestResultId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RequestItemId = table.Column<int>(type: "int", nullable: false),
                    ResultData = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CapturedBy = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    CapturedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    VerifiedBy = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    VerifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ResultStatusId = table.Column<int>(type: "int", nullable: false),
                    VerificationNotes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    AttemptNumber = table.Column<int>(type: "int", nullable: false),
                    ContextClinicalNotes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ContextConditions = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ContextAllergies = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ContextMedications = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ContextPatientSummary = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    ContextSampleBarcode = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    ContextSampleType = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LabTestResults", x => x.TestResultId);
                    table.ForeignKey(
                        name: "FK_LabTestResults_RequestItems_RequestItemId",
                        column: x => x.RequestItemId,
                        principalTable: "RequestItems",
                        principalColumn: "RequestItemId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_LabTestResults_ResultStatuses_ResultStatusId",
                        column: x => x.ResultStatusId,
                        principalTable: "ResultStatuses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RejectionLogs",
                columns: table => new
                {
                    RejectionLogId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TestResultId = table.Column<int>(type: "int", nullable: false),
                    RejectedBy = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    RejectionNotes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    PreviousResultData = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    PreviousTechnicianNotes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    RejectedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RejectionLogs", x => x.RejectionLogId);
                    table.ForeignKey(
                        name: "FK_RejectionLogs_LabTestResults_TestResultId",
                        column: x => x.TestResultId,
                        principalTable: "LabTestResults",
                        principalColumn: "TestResultId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LabTechnicianNotifications_LabTechnicianUserId",
                table: "LabTechnicianNotifications",
                column: "LabTechnicianUserId");

            migrationBuilder.CreateIndex(
                name: "IX_LabTestResults_RequestItemId",
                table: "LabTestResults",
                column: "RequestItemId");

            migrationBuilder.CreateIndex(
                name: "IX_LabTestResults_ResultStatusId",
                table: "LabTestResults",
                column: "ResultStatusId");

            migrationBuilder.CreateIndex(
                name: "IX_ProgressStatuses_StatusName",
                table: "ProgressStatuses",
                column: "StatusName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RejectionLogs_TestResultId",
                table: "RejectionLogs",
                column: "TestResultId");

            migrationBuilder.CreateIndex(
                name: "IX_RequestItems_AssignedLabTechnicianUserId",
                table: "RequestItems",
                column: "AssignedLabTechnicianUserId");

            migrationBuilder.CreateIndex(
                name: "IX_RequestItems_ProgressStatusId",
                table: "RequestItems",
                column: "ProgressStatusId");

            migrationBuilder.CreateIndex(
                name: "IX_RequestItems_SampleId",
                table: "RequestItems",
                column: "SampleId");

            migrationBuilder.CreateIndex(
                name: "IX_RequestItems_TestRequestId",
                table: "RequestItems",
                column: "TestRequestId");

            migrationBuilder.CreateIndex(
                name: "IX_RequestItems_TestTypeId",
                table: "RequestItems",
                column: "TestTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_RequestStatuses_StatusName",
                table: "RequestStatuses",
                column: "StatusName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RequestTimelineEvents_TestRequestId",
                table: "RequestTimelineEvents",
                column: "TestRequestId");

            migrationBuilder.CreateIndex(
                name: "IX_ResultDeliveries_TestRequestId",
                table: "ResultDeliveries",
                column: "TestRequestId");

            migrationBuilder.CreateIndex(
                name: "IX_ResultStatuses_StatusName",
                table: "ResultStatuses",
                column: "StatusName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Samples_Barcode",
                table: "Samples",
                column: "Barcode",
                unique: true,
                filter: "[Barcode] IS NOT NULL AND [Barcode] <> N''");

            migrationBuilder.CreateIndex(
                name: "IX_Samples_TestRequestId",
                table: "Samples",
                column: "TestRequestId");

            migrationBuilder.CreateIndex(
                name: "IX_TestRequests_DoctorUserId_RequestDate",
                table: "TestRequests",
                columns: new[] { "DoctorUserId", "RequestDate" });

            migrationBuilder.CreateIndex(
                name: "IX_TestRequests_PatientUserId",
                table: "TestRequests",
                column: "PatientUserId");

            migrationBuilder.CreateIndex(
                name: "IX_TestRequests_RequestNumber",
                table: "TestRequests",
                column: "RequestNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TestRequests_RequestStatusId",
                table: "TestRequests",
                column: "RequestStatusId");

            // Recreate optional FK only when column + TestTypes exist and FK is missing.
            migrationBuilder.Sql(@"
IF COL_LENGTH(N'dbo.LabTechnicianProfiles', N'TestTypeId') IS NOT NULL
   AND OBJECT_ID(N'dbo.TestTypes', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_LabTechnicianProfiles_TestTypes_TestTypeId')
BEGIN
    ALTER TABLE [dbo].[LabTechnicianProfiles] WITH CHECK
    ADD CONSTRAINT [FK_LabTechnicianProfiles_TestTypes_TestTypeId]
        FOREIGN KEY ([TestTypeId]) REFERENCES [dbo].[TestTypes]([Id]);
END
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_LabTechnicianProfiles_TestTypes_TestTypeId",
                table: "LabTechnicianProfiles");

            migrationBuilder.DropTable(
                name: "LabTechnicianNotifications");

            migrationBuilder.DropTable(
                name: "RejectionLogs");

            migrationBuilder.DropTable(
                name: "RequestTimelineEvents");

            migrationBuilder.DropTable(
                name: "ResultDeliveries");

            migrationBuilder.DropTable(
                name: "LabTestResults");

            migrationBuilder.DropTable(
                name: "RequestItems");

            migrationBuilder.DropTable(
                name: "ResultStatuses");

            migrationBuilder.DropTable(
                name: "ProgressStatuses");

            migrationBuilder.DropTable(
                name: "Samples");

            migrationBuilder.DropTable(
                name: "TestRequests");

            migrationBuilder.DropTable(
                name: "RequestStatuses");

            migrationBuilder.AddForeignKey(
                name: "FK_LabTechnicianProfiles_TestTypes_TestTypeId",
                table: "LabTechnicianProfiles",
                column: "TestTypeId",
                principalTable: "TestTypes",
                principalColumn: "Id");
        }
    }
}
