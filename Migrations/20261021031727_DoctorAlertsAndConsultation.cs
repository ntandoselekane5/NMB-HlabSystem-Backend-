using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NMB_HlabSystem_Backend_.Migrations
{
    /// <inheritdoc />
    public partial class DoctorAlertsAndConsultation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ConsultationConfirmedByUserId",
                table: "TestRequests",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "DoctorAlertReads",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    DoctorUserId = table.Column<int>(type: "int", nullable: false),
                    AlertKey = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    ReadAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DoctorAlertReads", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DoctorAlertReads_DoctorUserId_AlertKey",
                table: "DoctorAlertReads",
                columns: new[] { "DoctorUserId", "AlertKey" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DoctorAlertReads");

            migrationBuilder.DropColumn(
                name: "ConsultationConfirmedByUserId",
                table: "TestRequests");
        }
    }
}
