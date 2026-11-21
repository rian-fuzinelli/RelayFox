using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RelayFox.Api.Shared.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkspacesAndRequests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "requests");

            migrationBuilder.EnsureSchema(
                name: "workspaces");

            migrationBuilder.CreateTable(
                name: "request_executions",
                schema: "requests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                    SavedRequestId = table.Column<Guid>(type: "uuid", nullable: true),
                    Outcome = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ErrorMessage = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: true),
                    Redirects = table.Column<string>(type: "jsonb", nullable: false),
                    StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    DurationMs = table.Column<long>(type: "bigint", nullable: false),
                    Request_Body = table.Column<byte[]>(type: "bytea", nullable: false),
                    Request_ContentType = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    Request_FollowRedirects = table.Column<bool>(type: "boolean", nullable: false),
                    Request_Headers = table.Column<string>(type: "jsonb", nullable: false),
                    Request_Method = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Request_Query = table.Column<string>(type: "jsonb", nullable: false),
                    Request_TimeoutMs = table.Column<int>(type: "integer", nullable: true),
                    Request_Url = table.Column<string>(type: "character varying(4096)", maxLength: 4096, nullable: false),
                    Response_Body = table.Column<byte[]>(type: "bytea", nullable: true),
                    Response_ContentEncoding = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    Response_ContentType = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    Response_FinalUrl = table.Column<string>(type: "character varying(4096)", maxLength: 4096, nullable: true),
                    Response_Headers = table.Column<string>(type: "jsonb", nullable: true),
                    Response_HttpVersion = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true),
                    Response_ReasonPhrase = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    Response_SizeBytes = table.Column<long>(type: "bigint", nullable: true),
                    Response_StatusCode = table.Column<int>(type: "integer", nullable: true),
                    Response_Truncated = table.Column<bool>(type: "boolean", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_request_executions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "saved_requests",
                schema: "requests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Spec_Body = table.Column<byte[]>(type: "bytea", nullable: false),
                    Spec_ContentType = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    Spec_FollowRedirects = table.Column<bool>(type: "boolean", nullable: false),
                    Spec_Headers = table.Column<string>(type: "jsonb", nullable: false),
                    Spec_Method = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Spec_Query = table.Column<string>(type: "jsonb", nullable: false),
                    Spec_TimeoutMs = table.Column<int>(type: "integer", nullable: true),
                    Spec_Url = table.Column<string>(type: "character varying(4096)", maxLength: 4096, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_saved_requests", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "workspaces",
                schema: "workspaces",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Token = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_workspaces", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_request_executions_WorkspaceId_StartedAt_Id",
                schema: "requests",
                table: "request_executions",
                columns: new[] { "WorkspaceId", "StartedAt", "Id" },
                descending: new[] { false, true, true });

            migrationBuilder.CreateIndex(
                name: "IX_saved_requests_WorkspaceId_Name",
                schema: "requests",
                table: "saved_requests",
                columns: new[] { "WorkspaceId", "Name" });

            migrationBuilder.CreateIndex(
                name: "IX_workspaces_Token",
                schema: "workspaces",
                table: "workspaces",
                column: "Token",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "request_executions",
                schema: "requests");

            migrationBuilder.DropTable(
                name: "saved_requests",
                schema: "requests");

            migrationBuilder.DropTable(
                name: "workspaces",
                schema: "workspaces");
        }
    }
}
