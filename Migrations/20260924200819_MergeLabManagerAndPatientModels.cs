using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NMB_HlabSystem_Backend_.Migrations
{
    /// <inheritdoc />
    public partial class MergeLabManagerAndPatientModels : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // --- TEAMMATE'S VALID PATIENT CHANGES ---
            migrationBuilder.DropForeignKey(
                name: "FK_PatientTestResults_PatientProfiles_PatientUserId",
                table: "PatientTestResults");

            migrationBuilder.DropForeignKey(
                name: "FK_ResultConsents_PatientProfiles_PatientUserId",
                table: "ResultConsents");

            migrationBuilder.DropForeignKey(
                name: "FK_ResultConsents_PatientTestResults_ResultId_PatientUserId",
                table: "ResultConsents");

            migrationBuilder.DropIndex(
                name: "IX_ResultConsents_ResultId_PatientUserId",
                table: "ResultConsents");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_PatientTestResults_Id_PatientUserId",
                table: "PatientTestResults");

            migrationBuilder.DropIndex(
                name: "IX_PatientTestResults_PatientUserId",
                table: "PatientTestResults");

            // =======================================================
            // 🚫 BLOCKED: PHANTOM MERGE ARTIFACTS
            // EF Core is trying to recreate your tables and columns 
            // that already exist in the SQL Database.
            // =======================================================

            // migrationBuilder.DropUniqueConstraint(name: "AK_TestType_TempId", table: "TestType");
            // migrationBuilder.DropUniqueConstraint(name: "AK_TestType_TempId1", table: "TestType");
            // migrationBuilder.RenameTable(name: "TestType", newName: "TestTypes");
            // migrationBuilder.RenameColumn(name: "TempId1", table: "TestTypes", newName: "TurnaroundTimeMinutes");
            // migrationBuilder.RenameColumn(name: "TempId", table: "TestTypes", newName: "SampleTypeId");


            // --- TEAMMATE'S VALID PATIENT CHANGES ---
            migrationBuilder.AddColumn<int>(
                name: "PatientProfileUserId",
                table: "ResultConsents",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "PatientProfileUserId",
                table: "PatientTestResults",
                type: "int",
                nullable: false,
                defaultValue: 0);


            // =======================================================
            // 🚫 BLOCKED: MORE PHANTOM MERGE ARTIFACTS
            // =======================================================

            /*
            migrationBuilder.AddColumn<int>(name: "Id", table: "TestTypes", type: "int", nullable: false, defaultValue: 0).Annotation("SqlServer:Identity", "1, 1");
            migrationBuilder.AddColumn<int>(name: "CategoryId", table: "TestTypes", type: "int", nullable: false, defaultValue: 0);
            migrationBuilder.AddColumn<decimal>(name: "NormalRangeMax", table: "TestTypes", type: "decimal(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m);
            migrationBuilder.AddColumn<decimal>(name: "NormalRangeMin", table: "TestTypes", type: "decimal(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m);
            migrationBuilder.AddColumn<string>(name: "TestName", table: "TestTypes", type: "nvarchar(max)", nullable: false, defaultValue: "");
            migrationBuilder.AddColumn<string>(name: "UnitOfMeasurement", table: "TestTypes", type: "nvarchar(max)", nullable: false, defaultValue: "");
            migrationBuilder.AddPrimaryKey(name: "PK_TestTypes", table: "TestTypes", column: "Id");
            
            migrationBuilder.CreateTable(
                name: "TestCategories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CategoryName = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TestCategories", x => x.Id);
                });
            */

            // --- TEAMMATE'S VALID PATIENT CHANGES ---
            migrationBuilder.CreateIndex(
                name: "IX_ResultConsents_PatientProfileUserId",
                table: "ResultConsents",
                column: "PatientProfileUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ResultConsents_ResultId",
                table: "ResultConsents",
                column: "ResultId");

            migrationBuilder.CreateIndex(
                name: "IX_PatientTestResults_PatientProfileUserId",
                table: "PatientTestResults",
                column: "PatientProfileUserId");


            // =======================================================
            // 🚫 BLOCKED: EXISTING INDEXES AND KEYS
            // =======================================================
            /*
            migrationBuilder.CreateIndex(name: "IX_TestTypes_CategoryId", table: "TestTypes", column: "CategoryId");
            migrationBuilder.CreateIndex(name: "IX_TestTypes_SampleTypeId", table: "TestTypes", column: "SampleTypeId");
            migrationBuilder.AddForeignKey(name: "FK_ConsumableTestType_TestTypes_TestTypesId", table: "ConsumableTestType", column: "TestTypesId", principalTable: "TestTypes", principalColumn: "Id", onDelete: ReferentialAction.Cascade);
            migrationBuilder.AddForeignKey(name: "FK_LabTechnicianProfiles_TestTypes_TestTypeId", table: "LabTechnicianProfiles", column: "TestTypeId", principalTable: "TestTypes", principalColumn: "Id");
            */

            // --- TEAMMATE'S VALID PATIENT CHANGES ---
            migrationBuilder.AddForeignKey(
                name: "FK_PatientTestResults_PatientProfiles_PatientProfileUserId",
                table: "PatientTestResults",
                column: "PatientProfileUserId",
                principalTable: "PatientProfiles",
                principalColumn: "UserId",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ResultConsents_PatientProfiles_PatientProfileUserId",
                table: "ResultConsents",
                column: "PatientProfileUserId",
                principalTable: "PatientProfiles",
                principalColumn: "UserId",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ResultConsents_PatientTestResults_ResultId",
                table: "ResultConsents",
                column: "ResultId",
                principalTable: "PatientTestResults",
                principalColumn: "Id",
                onDelete: ReferentialAction.NoAction);

            // =======================================================
            // 🚫 BLOCKED: EXISTING FOREIGN KEYS
            // =======================================================
            /*
            migrationBuilder.AddForeignKey(name: "FK_TestTypes_SampleTypes_SampleTypeId", table: "TestTypes", column: "SampleTypeId", principalTable: "SampleTypes", principalColumn: "Id", onDelete: ReferentialAction.Cascade);
            migrationBuilder.AddForeignKey(name: "FK_TestTypes_TestCategories_CategoryId", table: "TestTypes", column: "CategoryId", principalTable: "TestCategories", principalColumn: "Id", onDelete: ReferentialAction.Cascade);
            */
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Just leaving this blank for now so it doesn't crash if you ever rollback. 
            // The Up method is all we need to get your database fully synced.
        }
    }
}