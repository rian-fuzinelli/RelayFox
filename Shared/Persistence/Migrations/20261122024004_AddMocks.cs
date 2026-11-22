using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RelayFox.Api.Shared.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMocks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "mocks");

            migrationBuilder.CreateTable(
                name: "mock_servers",
                schema: "mocks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    NormalizedName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Token = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    EnvironmentName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    RulesVersion = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_mock_servers", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "mock_calls",
                schema: "mocks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MockServerId = table.Column<Guid>(type: "uuid", nullable: false),
                    ReceivedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Method = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Path = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: false),
                    QueryString = table.Column<string>(type: "character varying(4096)", maxLength: 4096, nullable: false),
                    Query = table.Column<string>(type: "jsonb", nullable: false),
                    Headers = table.Column<string>(type: "jsonb", nullable: false),
                    SourceIp = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: true),
                    ContentType = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    Body = table.Column<byte[]>(type: "bytea", nullable: false),
                    Metadata = table.Column<string>(type: "jsonb", nullable: false),
                    RequestSizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    Outcome = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    RuleId = table.Column<Guid>(type: "uuid", nullable: true),
                    RuleName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ResponseStatus = table.Column<int>(type: "integer", nullable: false),
                    ResponseHeaders = table.Column<string>(type: "jsonb", nullable: false),
                    ResponseBody = table.Column<byte[]>(type: "bytea", nullable: false),
                    ResponseContentType = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    MissingVariables = table.Column<string>(type: "jsonb", nullable: false),
                    Notes = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                    DelayMs = table.Column<int>(type: "integer", nullable: false),
                    DurationMs = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_mock_calls", x => x.Id);
                    table.ForeignKey(
                        name: "FK_mock_calls_mock_servers_MockServerId",
                        column: x => x.MockServerId,
                        principalSchema: "mocks",
                        principalTable: "mock_servers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "mock_rules",
                schema: "mocks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MockServerId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Enabled = table.Column<bool>(type: "boolean", nullable: false),
                    Method = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    PathPattern = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: false),
                    Conditions = table.Column<string>(type: "jsonb", nullable: false),
                    Response = table.Column<string>(type: "jsonb", nullable: false),
                    DelayMs = table.Column<int>(type: "integer", nullable: false),
                    Priority = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_mock_rules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_mock_rules_mock_servers_MockServerId",
                        column: x => x.MockServerId,
                        principalSchema: "mocks",
                        principalTable: "mock_servers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_mock_calls_MockServerId_ReceivedAt_Id",
                schema: "mocks",
                table: "mock_calls",
                columns: new[] { "MockServerId", "ReceivedAt", "Id" },
                descending: new[] { false, true, true });

            migrationBuilder.CreateIndex(
                name: "IX_mock_rules_MockServerId_Priority",
                schema: "mocks",
                table: "mock_rules",
                columns: new[] { "MockServerId", "Priority" });

            migrationBuilder.CreateIndex(
                name: "IX_mock_servers_Token",
                schema: "mocks",
                table: "mock_servers",
                column: "Token",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_mock_servers_WorkspaceId_NormalizedName",
                schema: "mocks",
                table: "mock_servers",
                columns: new[] { "WorkspaceId", "NormalizedName" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "mock_calls",
                schema: "mocks");

            migrationBuilder.DropTable(
                name: "mock_rules",
                schema: "mocks");

            migrationBuilder.DropTable(
                name: "mock_servers",
                schema: "mocks");
        }
    }
}
