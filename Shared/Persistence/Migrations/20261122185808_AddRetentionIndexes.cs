using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RelayFox.Api.Shared.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRetentionIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_request_executions_StartedAt",
                schema: "requests",
                table: "request_executions",
                column: "StartedAt");

            migrationBuilder.CreateIndex(
                name: "IX_replays_CreatedAt",
                schema: "replay",
                table: "replays",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_mock_calls_ReceivedAt",
                schema: "mocks",
                table: "mock_calls",
                column: "ReceivedAt");

            migrationBuilder.CreateIndex(
                name: "IX_inboxes_ExpiresAt",
                schema: "webhooks",
                table: "inboxes",
                column: "ExpiresAt");

            migrationBuilder.CreateIndex(
                name: "IX_entries_OccurredAt",
                schema: "timeline",
                table: "entries",
                column: "OccurredAt");

            migrationBuilder.CreateIndex(
                name: "IX_collection_runs_StartedAt",
                schema: "replay",
                table: "collection_runs",
                column: "StartedAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_request_executions_StartedAt",
                schema: "requests",
                table: "request_executions");

            migrationBuilder.DropIndex(
                name: "IX_replays_CreatedAt",
                schema: "replay",
                table: "replays");

            migrationBuilder.DropIndex(
                name: "IX_mock_calls_ReceivedAt",
                schema: "mocks",
                table: "mock_calls");

            migrationBuilder.DropIndex(
                name: "IX_inboxes_ExpiresAt",
                schema: "webhooks",
                table: "inboxes");

            migrationBuilder.DropIndex(
                name: "IX_entries_OccurredAt",
                schema: "timeline",
                table: "entries");

            migrationBuilder.DropIndex(
                name: "IX_collection_runs_StartedAt",
                schema: "replay",
                table: "collection_runs");
        }
    }
}
