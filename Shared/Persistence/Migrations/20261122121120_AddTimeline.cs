using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RelayFox.Api.Shared.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTimeline : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "timeline");

            migrationBuilder.CreateTable(
                name: "entries",
                schema: "timeline",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    SourceId = table.Column<Guid>(type: "uuid", nullable: false),
                    ParentId = table.Column<Guid>(type: "uuid", nullable: true),
                    InboxToken = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    OccurredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Summary = table.Column<string>(type: "jsonb", nullable: false),
                    IsFailure = table.Column<bool>(type: "boolean", nullable: false),
                    RecordedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_entries", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "inbox_links",
                schema: "webhooks",
                columns: table => new
                {
                    InboxId = table.Column<Guid>(type: "uuid", nullable: false),
                    WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                    LinkedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_inbox_links", x => x.InboxId);
                    table.ForeignKey(
                        name: "FK_inbox_links_inboxes_InboxId",
                        column: x => x.InboxId,
                        principalSchema: "webhooks",
                        principalTable: "inboxes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "entry_links",
                schema: "timeline",
                columns: table => new
                {
                    EntryId = table.Column<Guid>(type: "uuid", nullable: false),
                    TargetKind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    TargetId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_entry_links", x => new { x.EntryId, x.TargetKind, x.TargetId });
                    table.ForeignKey(
                        name: "FK_entry_links_entries_EntryId",
                        column: x => x.EntryId,
                        principalSchema: "timeline",
                        principalTable: "entries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_entries_Kind_SourceId",
                schema: "timeline",
                table: "entries",
                columns: new[] { "Kind", "SourceId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_entries_WorkspaceId_Kind_OccurredAt_Id",
                schema: "timeline",
                table: "entries",
                columns: new[] { "WorkspaceId", "Kind", "OccurredAt", "Id" },
                descending: new[] { false, false, true, true });

            migrationBuilder.CreateIndex(
                name: "IX_entries_WorkspaceId_OccurredAt_Id",
                schema: "timeline",
                table: "entries",
                columns: new[] { "WorkspaceId", "OccurredAt", "Id" },
                descending: new[] { false, true, true });

            migrationBuilder.CreateIndex(
                name: "IX_entry_links_TargetKind_TargetId",
                schema: "timeline",
                table: "entry_links",
                columns: new[] { "TargetKind", "TargetId" });

            migrationBuilder.CreateIndex(
                name: "IX_inbox_links_WorkspaceId",
                schema: "webhooks",
                table: "inbox_links",
                column: "WorkspaceId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "entry_links",
                schema: "timeline");

            migrationBuilder.DropTable(
                name: "inbox_links",
                schema: "webhooks");

            migrationBuilder.DropTable(
                name: "entries",
                schema: "timeline");
        }
    }
}
