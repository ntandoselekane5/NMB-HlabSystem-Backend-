using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NMB_HlabSystem_Backend_.Migrations
{
    /// <inheritdoc />
    public partial class SpecimenStabilityAndBenchEquipment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "RefrigeratedStabilityMinutes",
                table: "TestTypes",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SpecimenViabilityMinutes",
                table: "TestTypes",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RefrigeratedStabilityMinutes",
                table: "SampleTypes",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "SpecimenViabilityMinutes",
                table: "SampleTypes",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "BenchEquipments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Purpose = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ImageFileName = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BenchEquipments", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TestTypeBenchEquipment",
                columns: table => new
                {
                    TestTypesId = table.Column<int>(type: "int", nullable: false),
                    BenchEquipmentsId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TestTypeBenchEquipment", x => new { x.BenchEquipmentsId, x.TestTypesId });
                    table.ForeignKey(
                        name: "FK_TestTypeBenchEquipment_BenchEquipments_BenchEquipmentsId",
                        column: x => x.BenchEquipmentsId,
                        principalTable: "BenchEquipments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TestTypeBenchEquipment_TestTypes_TestTypesId",
                        column: x => x.TestTypesId,
                        principalTable: "TestTypes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TestTypeBenchEquipment_TestTypesId",
                table: "TestTypeBenchEquipment",
                column: "TestTypesId");

            migrationBuilder.Sql("""
                IF NOT EXISTS (SELECT 1 FROM ProgressStatuses WHERE Id = 6)
                    INSERT INTO ProgressStatuses (Id, StatusName) VALUES (6, N'Cancelled');

                UPDATE SampleTypes SET SpecimenViabilityMinutes = 1440, RefrigeratedStabilityMinutes = 2880 WHERE Name = N'Whole Blood (EDTA)';
                UPDATE SampleTypes SET SpecimenViabilityMinutes = 240, RefrigeratedStabilityMinutes = 240 WHERE Name = N'Citrated Plasma';
                UPDATE SampleTypes SET SpecimenViabilityMinutes = 180, RefrigeratedStabilityMinutes = 240 WHERE Name = N'Bone Marrow Aspirate';
                UPDATE SampleTypes SET SpecimenViabilityMinutes = 240, RefrigeratedStabilityMinutes = 1440 WHERE Name = N'Whole Blood (ESR)';
                UPDATE SampleTypes SET SpecimenViabilityMinutes = 1440 WHERE SpecimenViabilityMinutes < 1;
                UPDATE SampleTypes SET RefrigeratedStabilityMinutes = 1440 WHERE RefrigeratedStabilityMinutes < 1;

                INSERT INTO BenchEquipments (Name, Purpose, ImageFileName, IsActive) VALUES
                    (N'Analyser sample cups', N'Load the aliquot for the analyser', N'900020_full.webp', 1),
                    (N'Field Stain A', N'Stain the blood film before microscopy', N'HAE101-A-Field-Stain-A.jpg', 1),
                    (N'Streck Para 12 controls', N'Run the control set before patient samples', N'Streck-Para-Extend-2.png', 1),
                    (N'Cover glass 24x24mm', N'Mount the slide for the microscope', N'yyd2ex2mpxlkdqrvla9p_2400x2400.webp', 1),
                    (N'Diluent C', N'Dilute the sample to the working concentration', N'BioThema_Diluent-C-scaled-1.avif', 1);

                INSERT INTO TestTypeBenchEquipment (TestTypesId, BenchEquipmentsId)
                SELECT t.Id, e.Id
                FROM TestTypes t
                INNER JOIN TestCategories c ON c.Id = t.CategoryId
                INNER JOIN BenchEquipments e ON
                    (c.CategoryName IN (N'Full Blood Count', N'Differential Count', N'Special Haematology') AND e.Name IN (N'Analyser sample cups', N'Streck Para 12 controls'))
                    OR (c.CategoryName = N'Peripheral Blood Film' AND e.Name IN (N'Field Stain A', N'Cover glass 24x24mm'))
                    OR (c.CategoryName = N'Coagulation Studies' AND e.Name IN (N'Analyser sample cups', N'Streck Para 12 controls', N'Diluent C'))
                    OR (c.CategoryName = N'Bone Marrow Studies' AND e.Name IN (N'Field Stain A', N'Cover glass 24x24mm'));

                UPDATE i
                SET i.DueDate = DATEADD(minute,
                    CASE
                        WHEN w.v > 0 AND w.f > 0 AND w.v < w.f THEN w.v
                        WHEN w.v > 0 AND w.f > 0 THEN w.f
                        WHEN w.v > w.f THEN w.v
                        ELSE w.f
                    END, s.ReceivedAt)
                FROM RequestItems i
                INNER JOIN Samples s ON s.SampleId = i.SampleId
                INNER JOIN TestTypes t ON t.Id = i.TestTypeId
                INNER JOIN SampleTypes st ON st.Id = t.SampleTypeId
                CROSS APPLY (SELECT
                    COALESCE(t.SpecimenViabilityMinutes, st.SpecimenViabilityMinutes) AS v,
                    COALESCE(t.RefrigeratedStabilityMinutes, st.RefrigeratedStabilityMinutes) AS f) w
                WHERE s.ReceivedAt IS NOT NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TestTypeBenchEquipment");

            migrationBuilder.DropTable(
                name: "BenchEquipments");

            migrationBuilder.DropColumn(
                name: "RefrigeratedStabilityMinutes",
                table: "TestTypes");

            migrationBuilder.DropColumn(
                name: "SpecimenViabilityMinutes",
                table: "TestTypes");

            migrationBuilder.DropColumn(
                name: "RefrigeratedStabilityMinutes",
                table: "SampleTypes");

            migrationBuilder.DropColumn(
                name: "SpecimenViabilityMinutes",
                table: "SampleTypes");
        }
    }
}
