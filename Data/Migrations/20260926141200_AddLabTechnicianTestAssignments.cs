using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NMB_HlabSystem_Backend_.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddLabTechnicianTestAssignments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[dbo].[LabTechnicianTestAssignments]', N'U') IS NULL
BEGIN
    CREATE TABLE [LabTechnicianTestAssignments] (
        [LabTechnicianUserId] int NOT NULL,
        [TestTypeId] int NOT NULL,
        CONSTRAINT [PK_LabTechnicianTestAssignments] PRIMARY KEY ([LabTechnicianUserId], [TestTypeId]),
        CONSTRAINT [FK_LabTechnicianTestAssignments_LabTechnicianProfiles_LabTechnicianUserId]
            FOREIGN KEY ([LabTechnicianUserId]) REFERENCES [LabTechnicianProfiles] ([UserId]) ON DELETE CASCADE,
        CONSTRAINT [FK_LabTechnicianTestAssignments_TestTypes_TestTypeId]
            FOREIGN KEY ([TestTypeId]) REFERENCES [TestTypes] ([Id]) ON DELETE NO ACTION
    );
END

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_LabTechnicianTestAssignments_TestTypeId'
      AND object_id = OBJECT_ID(N'[dbo].[LabTechnicianTestAssignments]'))
BEGIN
    CREATE INDEX [IX_LabTechnicianTestAssignments_TestTypeId]
        ON [LabTechnicianTestAssignments] ([TestTypeId]);
END
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[dbo].[LabTechnicianTestAssignments]', N'U') IS NOT NULL
    DROP TABLE [LabTechnicianTestAssignments];
");
        }
    }
}
