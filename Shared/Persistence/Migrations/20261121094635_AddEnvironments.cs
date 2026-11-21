using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RelayFox.Api.Shared.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddEnvironments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "environments");

            migrationBuilder.AddColumn<string>(
                name: "Spec_BodyEncoding",
                schema: "requests",
                table: "saved_requests",
                type: "character varying(8)",
                maxLength: 8,
                nullable: false,
                defaultValue: "text");

            migrationBuilder.AddColumn<string>(
                name: "EnvironmentName",
                schema: "requests",
                table: "request_executions",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Request_BodyEncoding",
                schema: "requests",
                table: "request_executions",
                type: "character varying(8)",
                maxLength: 8,
                nullable: false,
                defaultValue: "text");

            migrationBuilder.AddColumn<byte[]>(
                name: "Template_Body",
                schema: "requests",
                table: "request_executions",
                type: "bytea",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Template_BodyEncoding",
                schema: "requests",
                table: "request_executions",
                type: "character varying(8)",
                maxLength: 8,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Template_ContentType",
                schema: "requests",
                table: "request_executions",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Template_FollowRedirects",
                schema: "requests",
                table: "request_executions",
                type: "boolean",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Template_Headers",
                schema: "requests",
                table: "request_executions",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Template_Method",
                schema: "requests",
                table: "request_executions",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Template_Query",
                schema: "requests",
                table: "request_executions",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Template_TimeoutMs",
                schema: "requests",
                table: "request_executions",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Template_Url",
                schema: "requests",
                table: "request_executions",
                type: "character varying(4096)",
                maxLength: 4096,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "variable_sets",
                schema: "environments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    NormalizedName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Variables = table.Column<string>(type: "jsonb", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_variable_sets", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "ux_variable_sets_env_name",
                schema: "environments",
                table: "variable_sets",
                columns: new[] { "WorkspaceId", "NormalizedName" },
                unique: true,
                filter: "\"Kind\" = 'environment'");

            migrationBuilder.CreateIndex(
                name: "ux_variable_sets_global",
                schema: "environments",
                table: "variable_sets",
                column: "WorkspaceId",
                unique: true,
                filter: "\"Kind\" = 'global'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "variable_sets",
                schema: "environments");

            migrationBuilder.DropColumn(
                name: "Spec_BodyEncoding",
                schema: "requests",
                table: "saved_requests");

            migrationBuilder.DropColumn(
                name: "EnvironmentName",
                schema: "requests",
                table: "request_executions");

            migrationBuilder.DropColumn(
                name: "Request_BodyEncoding",
                schema: "requests",
                table: "request_executions");

            migrationBuilder.DropColumn(
                name: "Template_Body",
                schema: "requests",
                table: "request_executions");

            migrationBuilder.DropColumn(
                name: "Template_BodyEncoding",
                schema: "requests",
                table: "request_executions");

            migrationBuilder.DropColumn(
                name: "Template_ContentType",
                schema: "requests",
                table: "request_executions");

            migrationBuilder.DropColumn(
                name: "Template_FollowRedirects",
                schema: "requests",
                table: "request_executions");

            migrationBuilder.DropColumn(
                name: "Template_Headers",
                schema: "requests",
                table: "request_executions");

            migrationBuilder.DropColumn(
                name: "Template_Method",
                schema: "requests",
                table: "request_executions");

            migrationBuilder.DropColumn(
                name: "Template_Query",
                schema: "requests",
                table: "request_executions");

            migrationBuilder.DropColumn(
                name: "Template_TimeoutMs",
                schema: "requests",
                table: "request_executions");

            migrationBuilder.DropColumn(
                name: "Template_Url",
                schema: "requests",
                table: "request_executions");
        }
    }
}
