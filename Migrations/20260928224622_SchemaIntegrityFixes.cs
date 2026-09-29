using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NMB_HlabSystem_Backend_.Migrations
{
    /// <inheritdoc />
    public partial class SchemaIntegrityFixes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Consumables_Suppliers_SupplierId",
                table: "Consumables");

            migrationBuilder.DropForeignKey(
                name: "FK_LabTechnicianProfiles_TestTypes_TestTypeId",
                table: "LabTechnicianProfiles");

            migrationBuilder.DropForeignKey(
                name: "FK_LabTechnicianTestAssignments_TestTypes_TestTypeId",
                table: "LabTechnicianTestAssignments");

            migrationBuilder.DropForeignKey(
                name: "FK_Orders_Suppliers_SupplierId",
                table: "Orders");

            migrationBuilder.DropForeignKey(
                name: "FK_ResultConsents_PatientTestResults_ResultId",
                table: "ResultConsents");

            migrationBuilder.DropForeignKey(
                name: "FK_TestTypes_SampleTypes_SampleTypeId",
                table: "TestTypes");

            migrationBuilder.DropForeignKey(
                name: "FK_TestTypes_TestCategories_CategoryId",
                table: "TestTypes");

            migrationBuilder.AlterColumn<string>(
                name: "TestName",
                table: "TestTypes",
                type: "nvarchar(450)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<string>(
                name: "CategoryName",
                table: "TestCategories",
                type: "nvarchar(450)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<string>(
                name: "SupplierName",
                table: "Suppliers",
                type: "nvarchar(450)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "SampleTypes",
                type: "nvarchar(450)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<string>(
                name: "OrderNumber",
                table: "Orders",
                type: "nvarchar(450)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<string>(
                name: "ConsumableName",
                table: "Consumables",
                type: "nvarchar(450)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.CreateIndex(
                name: "IX_TestTypes_TestName",
                table: "TestTypes",
                column: "TestName",
                unique: true,
                filter: "[IsActive] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_TestCategories_CategoryName",
                table: "TestCategories",
                column: "CategoryName",
                unique: true,
                filter: "[IsActive] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_Suppliers_SupplierName",
                table: "Suppliers",
                column: "SupplierName",
                unique: true,
                filter: "[IsActive] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_SampleTypes_Name",
                table: "SampleTypes",
                column: "Name",
                unique: true,
                filter: "[IsActive] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_Orders_OrderNumber",
                table: "Orders",
                column: "OrderNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Consumables_ConsumableName",
                table: "Consumables",
                column: "ConsumableName",
                unique: true,
                filter: "[IsActive] = 1");

            migrationBuilder.AddForeignKey(
                name: "FK_Consumables_Suppliers_SupplierId",
                table: "Consumables",
                column: "SupplierId",
                principalTable: "Suppliers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_LabTechnicianProfiles_TestTypes_TestTypeId",
                table: "LabTechnicianProfiles",
                column: "TestTypeId",
                principalTable: "TestTypes",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_LabTechnicianTestAssignments_TestTypes_TestTypeId",
                table: "LabTechnicianTestAssignments",
                column: "TestTypeId",
                principalTable: "TestTypes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Orders_Suppliers_SupplierId",
                table: "Orders",
                column: "SupplierId",
                principalTable: "Suppliers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ResultConsents_PatientTestResults_ResultId",
                table: "ResultConsents",
                column: "ResultId",
                principalTable: "PatientTestResults",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TestTypes_SampleTypes_SampleTypeId",
                table: "TestTypes",
                column: "SampleTypeId",
                principalTable: "SampleTypes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TestTypes_TestCategories_CategoryId",
                table: "TestTypes",
                column: "CategoryId",
                principalTable: "TestCategories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Consumables_Suppliers_SupplierId",
                table: "Consumables");

            migrationBuilder.DropForeignKey(
                name: "FK_LabTechnicianProfiles_TestTypes_TestTypeId",
                table: "LabTechnicianProfiles");

            migrationBuilder.DropForeignKey(
                name: "FK_LabTechnicianTestAssignments_TestTypes_TestTypeId",
                table: "LabTechnicianTestAssignments");

            migrationBuilder.DropForeignKey(
                name: "FK_Orders_Suppliers_SupplierId",
                table: "Orders");

            migrationBuilder.DropForeignKey(
                name: "FK_ResultConsents_PatientTestResults_ResultId",
                table: "ResultConsents");

            migrationBuilder.DropForeignKey(
                name: "FK_TestTypes_SampleTypes_SampleTypeId",
                table: "TestTypes");

            migrationBuilder.DropForeignKey(
                name: "FK_TestTypes_TestCategories_CategoryId",
                table: "TestTypes");

            migrationBuilder.DropIndex(
                name: "IX_TestTypes_TestName",
                table: "TestTypes");

            migrationBuilder.DropIndex(
                name: "IX_TestCategories_CategoryName",
                table: "TestCategories");

            migrationBuilder.DropIndex(
                name: "IX_Suppliers_SupplierName",
                table: "Suppliers");

            migrationBuilder.DropIndex(
                name: "IX_SampleTypes_Name",
                table: "SampleTypes");

            migrationBuilder.DropIndex(
                name: "IX_Orders_OrderNumber",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_Consumables_ConsumableName",
                table: "Consumables");

            migrationBuilder.AlterColumn<string>(
                name: "TestName",
                table: "TestTypes",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(450)");

            migrationBuilder.AlterColumn<string>(
                name: "CategoryName",
                table: "TestCategories",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(450)");

            migrationBuilder.AlterColumn<string>(
                name: "SupplierName",
                table: "Suppliers",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(450)");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "SampleTypes",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(450)");

            migrationBuilder.AlterColumn<string>(
                name: "OrderNumber",
                table: "Orders",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(450)");

            migrationBuilder.AlterColumn<string>(
                name: "ConsumableName",
                table: "Consumables",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(450)");

            migrationBuilder.AddForeignKey(
                name: "FK_Consumables_Suppliers_SupplierId",
                table: "Consumables",
                column: "SupplierId",
                principalTable: "Suppliers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_LabTechnicianProfiles_TestTypes_TestTypeId",
                table: "LabTechnicianProfiles",
                column: "TestTypeId",
                principalTable: "TestTypes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_LabTechnicianTestAssignments_TestTypes_TestTypeId",
                table: "LabTechnicianTestAssignments",
                column: "TestTypeId",
                principalTable: "TestTypes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Orders_Suppliers_SupplierId",
                table: "Orders",
                column: "SupplierId",
                principalTable: "Suppliers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ResultConsents_PatientTestResults_ResultId",
                table: "ResultConsents",
                column: "ResultId",
                principalTable: "PatientTestResults",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_TestTypes_SampleTypes_SampleTypeId",
                table: "TestTypes",
                column: "SampleTypeId",
                principalTable: "SampleTypes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_TestTypes_TestCategories_CategoryId",
                table: "TestTypes",
                column: "CategoryId",
                principalTable: "TestCategories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
