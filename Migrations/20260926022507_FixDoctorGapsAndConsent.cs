using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NMB_HlabSystem_Backend_.Migrations
{
    /// <inheritdoc />
    public partial class FixDoctorGapsAndConsent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // SampleTypes may have been created in the previous migration without TubeColour.
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'dbo.SampleTypes', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.SampleTypes', N'TubeColour') IS NULL
BEGIN
    ALTER TABLE [dbo].[SampleTypes] ADD [TubeColour] nvarchar(40) NULL;
END

IF COL_LENGTH(N'dbo.DoctorProfiles', N'City') IS NULL
BEGIN
    ALTER TABLE [dbo].[DoctorProfiles] ADD [City] nvarchar(80) NULL;
END

IF COL_LENGTH(N'dbo.DoctorProfiles', N'PostalCode') IS NULL
BEGIN
    ALTER TABLE [dbo].[DoctorProfiles] ADD [PostalCode] nvarchar(20) NULL;
END

IF OBJECT_ID(N'dbo.ConsentAccessRequests', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[ConsentAccessRequests] (
        [Id] int NOT NULL IDENTITY(1,1),
        [DoctorUserId] int NOT NULL,
        [PatientUserId] int NOT NULL,
        [RequestedAtUtc] datetime2 NOT NULL,
        [Message] nvarchar(500) NULL,
        [Status] nvarchar(20) NOT NULL,
        CONSTRAINT [PK_ConsentAccessRequests] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ConsentAccessRequests_DoctorProfiles_DoctorUserId]
            FOREIGN KEY ([DoctorUserId]) REFERENCES [dbo].[DoctorProfiles]([UserId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ConsentAccessRequests_PatientProfiles_PatientUserId]
            FOREIGN KEY ([PatientUserId]) REFERENCES [dbo].[PatientProfiles]([UserId]) ON DELETE CASCADE
    );
    CREATE INDEX [IX_ConsentAccessRequests_DoctorUserId_PatientUserId_Status]
        ON [dbo].[ConsentAccessRequests]([DoctorUserId], [PatientUserId], [Status]);
    CREATE INDEX [IX_ConsentAccessRequests_PatientUserId]
        ON [dbo].[ConsentAccessRequests]([PatientUserId]);
END

IF OBJECT_ID(N'dbo.DoctorPatientCares', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[DoctorPatientCares] (
        [DoctorUserId] int NOT NULL,
        [PatientUserId] int NOT NULL,
        [AssignedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_DoctorPatientCares] PRIMARY KEY ([DoctorUserId], [PatientUserId]),
        CONSTRAINT [FK_DoctorPatientCares_DoctorProfiles_DoctorUserId]
            FOREIGN KEY ([DoctorUserId]) REFERENCES [dbo].[DoctorProfiles]([UserId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_DoctorPatientCares_PatientProfiles_PatientUserId]
            FOREIGN KEY ([PatientUserId]) REFERENCES [dbo].[PatientProfiles]([UserId]) ON DELETE CASCADE
    );
    CREATE INDEX [IX_DoctorPatientCares_PatientUserId]
        ON [dbo].[DoctorPatientCares]([PatientUserId]);
END
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ConsentAccessRequests");

            migrationBuilder.DropTable(
                name: "DoctorPatientCares");

            migrationBuilder.DropColumn(
                name: "TubeColour",
                table: "SampleTypes");

            migrationBuilder.DropColumn(
                name: "City",
                table: "DoctorProfiles");

            migrationBuilder.DropColumn(
                name: "PostalCode",
                table: "DoctorProfiles");
        }
    }
}
