using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NMB_HlabSystem_Backend_.Data;

#nullable disable

namespace NMB_HlabSystem_Backend_.Data.Migrations
{
    /// <summary>
    /// PatientTestResults / ResultConsents had a shadow PatientProfileUserId FK while
    /// application code only set PatientUserId (often leaving the shadow column at 0).
    /// Collapse to a single FK on PatientUserId.
    /// </summary>
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20260926172000_FixPatientTestResultProfileFk")]
    public partial class FixPatientTestResultProfileFk : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
-- Drop any default constraints on a column (SQL Server auto-names DF__*).
DECLARE @sql nvarchar(max);

-- ========== PatientTestResults ==========
IF COL_LENGTH(N'dbo.PatientTestResults', N'PatientProfileUserId') IS NOT NULL
BEGIN
    IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_PatientTestResults_PatientProfiles_PatientProfileUserId')
        ALTER TABLE [dbo].[PatientTestResults] DROP CONSTRAINT [FK_PatientTestResults_PatientProfiles_PatientProfileUserId];

    IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_PatientTestResults_PatientProfileUserId' AND object_id = OBJECT_ID(N'dbo.PatientTestResults'))
        DROP INDEX [IX_PatientTestResults_PatientProfileUserId] ON [dbo].[PatientTestResults];

    SELECT @sql = STRING_AGG(
        CAST(N'ALTER TABLE [dbo].[PatientTestResults] DROP CONSTRAINT [' + dc.name + N'];' AS nvarchar(max)),
        NCHAR(10))
    FROM sys.default_constraints dc
    INNER JOIN sys.columns c
        ON c.default_object_id = dc.object_id
       AND c.object_id = dc.parent_object_id
    WHERE dc.parent_object_id = OBJECT_ID(N'dbo.PatientTestResults')
      AND c.name = N'PatientProfileUserId';
    IF @sql IS NOT NULL EXEC sp_executesql @sql;

    UPDATE [dbo].[PatientTestResults]
    SET [PatientUserId] = [PatientProfileUserId]
    WHERE [PatientProfileUserId] <> 0
      AND ([PatientUserId] = 0 OR [PatientUserId] <> [PatientProfileUserId]);

    ALTER TABLE [dbo].[PatientTestResults] DROP COLUMN [PatientProfileUserId];
END

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_PatientTestResults_PatientUserId'
      AND object_id = OBJECT_ID(N'dbo.PatientTestResults'))
BEGIN
    CREATE INDEX [IX_PatientTestResults_PatientUserId]
        ON [dbo].[PatientTestResults] ([PatientUserId]);
END

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_PatientTestResults_PatientProfiles_PatientUserId')
AND COL_LENGTH(N'dbo.PatientTestResults', N'PatientUserId') IS NOT NULL
BEGIN
    ALTER TABLE [dbo].[PatientTestResults] WITH CHECK
    ADD CONSTRAINT [FK_PatientTestResults_PatientProfiles_PatientUserId]
        FOREIGN KEY ([PatientUserId]) REFERENCES [dbo].[PatientProfiles] ([UserId]) ON DELETE CASCADE;
END

-- ========== ResultConsents ==========
SET @sql = NULL;
IF COL_LENGTH(N'dbo.ResultConsents', N'PatientProfileUserId') IS NOT NULL
BEGIN
    IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ResultConsents_PatientProfiles_PatientProfileUserId')
        ALTER TABLE [dbo].[ResultConsents] DROP CONSTRAINT [FK_ResultConsents_PatientProfiles_PatientProfileUserId];

    IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ResultConsents_PatientProfileUserId' AND object_id = OBJECT_ID(N'dbo.ResultConsents'))
        DROP INDEX [IX_ResultConsents_PatientProfileUserId] ON [dbo].[ResultConsents];

    SELECT @sql = STRING_AGG(
        CAST(N'ALTER TABLE [dbo].[ResultConsents] DROP CONSTRAINT [' + dc.name + N'];' AS nvarchar(max)),
        NCHAR(10))
    FROM sys.default_constraints dc
    INNER JOIN sys.columns c
        ON c.default_object_id = dc.object_id
       AND c.object_id = dc.parent_object_id
    WHERE dc.parent_object_id = OBJECT_ID(N'dbo.ResultConsents')
      AND c.name = N'PatientProfileUserId';
    IF @sql IS NOT NULL EXEC sp_executesql @sql;

    UPDATE [dbo].[ResultConsents]
    SET [PatientUserId] = [PatientProfileUserId]
    WHERE [PatientProfileUserId] <> 0
      AND ([PatientUserId] = 0 OR [PatientUserId] <> [PatientProfileUserId]);

    ALTER TABLE [dbo].[ResultConsents] DROP COLUMN [PatientProfileUserId];
END

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ResultConsents_PatientProfiles_PatientUserId')
AND COL_LENGTH(N'dbo.ResultConsents', N'PatientUserId') IS NOT NULL
BEGIN
    ALTER TABLE [dbo].[ResultConsents] WITH CHECK
    ADD CONSTRAINT [FK_ResultConsents_PatientProfiles_PatientUserId]
        FOREIGN KEY ([PatientUserId]) REFERENCES [dbo].[PatientProfiles] ([UserId]) ON DELETE CASCADE;
END

-- Backfill missing PatientProfiles for any Patient-role users (fixes release FK failures).
INSERT INTO [dbo].[PatientProfiles] ([UserId], [EmergencyContactName], [EmergencyContactPhone])
SELECT u.[Id], N'', ISNULL(u.[Phone], N'')
FROM [dbo].[Users] u
WHERE u.[Role] = N'Patient'
  AND NOT EXISTS (SELECT 1 FROM [dbo].[PatientProfiles] p WHERE p.[UserId] = u.[Id]);
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Irreversible cleanup - leave schema as PatientUserId FK.
        }
    }
}
