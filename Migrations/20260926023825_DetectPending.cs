using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NMB_HlabSystem_Backend_.Migrations
{
    /// <inheritdoc />
    public partial class DetectPending : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Soft-delete flags for Lab Manager catalogue. Default TRUE so existing rows stay usable.
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'dbo.TestTypes', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.TestTypes', N'IsActive') IS NULL
    ALTER TABLE [dbo].[TestTypes] ADD [IsActive] bit NOT NULL CONSTRAINT [DF_TestTypes_IsActive] DEFAULT (1);

IF OBJECT_ID(N'dbo.TestCategories', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.TestCategories', N'IsActive') IS NULL
    ALTER TABLE [dbo].[TestCategories] ADD [IsActive] bit NOT NULL CONSTRAINT [DF_TestCategories_IsActive] DEFAULT (1);

IF OBJECT_ID(N'dbo.Suppliers', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.Suppliers', N'IsActive') IS NULL
    ALTER TABLE [dbo].[Suppliers] ADD [IsActive] bit NOT NULL CONSTRAINT [DF_Suppliers_IsActive] DEFAULT (1);

IF OBJECT_ID(N'dbo.SampleTypes', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.SampleTypes', N'IsActive') IS NULL
    ALTER TABLE [dbo].[SampleTypes] ADD [IsActive] bit NOT NULL CONSTRAINT [DF_SampleTypes_IsActive] DEFAULT (1);

IF OBJECT_ID(N'dbo.Orders', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.Orders', N'IsActive') IS NULL
    ALTER TABLE [dbo].[Orders] ADD [IsActive] bit NOT NULL CONSTRAINT [DF_Orders_IsActive] DEFAULT (1);

IF OBJECT_ID(N'dbo.Consumables', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.Consumables', N'IsActive') IS NULL
    ALTER TABLE [dbo].[Consumables] ADD [IsActive] bit NOT NULL CONSTRAINT [DF_Consumables_IsActive] DEFAULT (1);
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF COL_LENGTH(N'dbo.TestTypes', N'IsActive') IS NOT NULL ALTER TABLE [dbo].[TestTypes] DROP CONSTRAINT [DF_TestTypes_IsActive];
IF COL_LENGTH(N'dbo.TestTypes', N'IsActive') IS NOT NULL ALTER TABLE [dbo].[TestTypes] DROP COLUMN [IsActive];
IF COL_LENGTH(N'dbo.TestCategories', N'IsActive') IS NOT NULL ALTER TABLE [dbo].[TestCategories] DROP CONSTRAINT [DF_TestCategories_IsActive];
IF COL_LENGTH(N'dbo.TestCategories', N'IsActive') IS NOT NULL ALTER TABLE [dbo].[TestCategories] DROP COLUMN [IsActive];
IF COL_LENGTH(N'dbo.Suppliers', N'IsActive') IS NOT NULL ALTER TABLE [dbo].[Suppliers] DROP CONSTRAINT [DF_Suppliers_IsActive];
IF COL_LENGTH(N'dbo.Suppliers', N'IsActive') IS NOT NULL ALTER TABLE [dbo].[Suppliers] DROP COLUMN [IsActive];
IF COL_LENGTH(N'dbo.SampleTypes', N'IsActive') IS NOT NULL ALTER TABLE [dbo].[SampleTypes] DROP CONSTRAINT [DF_SampleTypes_IsActive];
IF COL_LENGTH(N'dbo.SampleTypes', N'IsActive') IS NOT NULL ALTER TABLE [dbo].[SampleTypes] DROP COLUMN [IsActive];
IF COL_LENGTH(N'dbo.Orders', N'IsActive') IS NOT NULL ALTER TABLE [dbo].[Orders] DROP CONSTRAINT [DF_Orders_IsActive];
IF COL_LENGTH(N'dbo.Orders', N'IsActive') IS NOT NULL ALTER TABLE [dbo].[Orders] DROP COLUMN [IsActive];
IF COL_LENGTH(N'dbo.Consumables', N'IsActive') IS NOT NULL ALTER TABLE [dbo].[Consumables] DROP CONSTRAINT [DF_Consumables_IsActive];
IF COL_LENGTH(N'dbo.Consumables', N'IsActive') IS NOT NULL ALTER TABLE [dbo].[Consumables] DROP COLUMN [IsActive];
");
        }
    }
}
