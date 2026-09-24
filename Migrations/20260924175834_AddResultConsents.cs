using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NMB_HlabSystem_Backend_.Migrations
{
    /// <inheritdoc />
    public partial class AddResultConsents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PatientTestResults",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PatientUserId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Category = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ResultDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsPublished = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PatientTestResults", x => x.Id);
                    table.UniqueConstraint("AK_PatientTestResults_Id_PatientUserId", x => new { x.Id, x.PatientUserId });
                    table.ForeignKey(
                        name: "FK_PatientTestResults_PatientProfiles_PatientUserId",
                        column: x => x.PatientUserId,
                        principalTable: "PatientProfiles",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ResultConsents",
                columns: table => new
                {
                    PatientUserId = table.Column<int>(type: "int", nullable: false),
                    DoctorUserId = table.Column<int>(type: "int", nullable: false),
                    ResultId = table.Column<int>(type: "int", nullable: false),
                    GrantedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResultConsents", x => new { x.PatientUserId, x.DoctorUserId, x.ResultId });
                    table.ForeignKey(
                        name: "FK_ResultConsents_DoctorProfiles_DoctorUserId",
                        column: x => x.DoctorUserId,
                        principalTable: "DoctorProfiles",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ResultConsents_PatientProfiles_PatientUserId",
                        column: x => x.PatientUserId,
                        principalTable: "PatientProfiles",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ResultConsents_PatientTestResults_ResultId_PatientUserId",
                        columns: x => new { x.ResultId, x.PatientUserId },
                        principalTable: "PatientTestResults",
                        principalColumns: new[] { "Id", "PatientUserId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PatientTestResults_PatientUserId",
                table: "PatientTestResults",
                column: "PatientUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ResultConsents_DoctorUserId",
                table: "ResultConsents",
                column: "DoctorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ResultConsents_ResultId_PatientUserId",
                table: "ResultConsents",
                columns: new[] { "ResultId", "PatientUserId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ResultConsents");

            migrationBuilder.DropTable(
                name: "PatientTestResults");
        }
    }
}
