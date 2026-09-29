using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NMB_HlabSystem_Backend_.Migrations
{
    /// <inheritdoc />
    public partial class SelectedRequestsToInProgress : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // A request is In Progress from the first test selection; "Selected" (3) is no longer assigned.
            migrationBuilder.Sql("UPDATE TestRequests SET RequestStatusId = 4 WHERE RequestStatusId = 3");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
