using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RelayFox.Api.Shared.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCollections : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "collections");

            migrationBuilder.AddColumn<Guid>(
                name: "OwnerId",
                schema: "environments",
                table: "variable_sets",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CollectionId",
                schema: "requests",
                table: "request_executions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CollectionName",
                schema: "requests",
                table: "request_executions",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "collections",
                schema: "collections",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    NormalizedName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_collections", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "folders",
                schema: "collections",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CollectionId = table.Column<Guid>(type: "uuid", nullable: false),
                    ParentFolderId = table.Column<Guid>(type: "uuid", nullable: true),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    NormalizedName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Position = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_folders", x => x.Id);
                    table.ForeignKey(
                        name: "FK_folders_collections_CollectionId",
                        column: x => x.CollectionId,
                        principalSchema: "collections",
                        principalTable: "collections",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_folders_folders_ParentFolderId",
                        column: x => x.ParentFolderId,
                        principalSchema: "collections",
                        principalTable: "folders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "collection_items",
                schema: "collections",
                columns: table => new
                {
                    SavedRequestId = table.Column<Guid>(type: "uuid", nullable: false),
                    CollectionId = table.Column<Guid>(type: "uuid", nullable: false),
                    WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                    FolderId = table.Column<Guid>(type: "uuid", nullable: true),
                    Position = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_collection_items", x => x.SavedRequestId);
                    table.ForeignKey(
                        name: "FK_collection_items_collections_CollectionId",
                        column: x => x.CollectionId,
                        principalSchema: "collections",
                        principalTable: "collections",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_collection_items_folders_FolderId",
                        column: x => x.FolderId,
                        principalSchema: "collections",
                        principalTable: "folders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ux_variable_sets_collection",
                schema: "environments",
                table: "variable_sets",
                column: "OwnerId",
                unique: true,
                filter: "\"Kind\" = 'collection'");

            migrationBuilder.CreateIndex(
                name: "IX_collection_items_CollectionId_FolderId",
                schema: "collections",
                table: "collection_items",
                columns: new[] { "CollectionId", "FolderId" });

            migrationBuilder.CreateIndex(
                name: "IX_collection_items_FolderId",
                schema: "collections",
                table: "collection_items",
                column: "FolderId");

            migrationBuilder.CreateIndex(
                name: "IX_collection_items_WorkspaceId",
                schema: "collections",
                table: "collection_items",
                column: "WorkspaceId");

            migrationBuilder.CreateIndex(
                name: "IX_collections_WorkspaceId_NormalizedName",
                schema: "collections",
                table: "collections",
                columns: new[] { "WorkspaceId", "NormalizedName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_folders_CollectionId_ParentFolderId_NormalizedName",
                schema: "collections",
                table: "folders",
                columns: new[] { "CollectionId", "ParentFolderId", "NormalizedName" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "IX_folders_ParentFolderId",
                schema: "collections",
                table: "folders",
                column: "ParentFolderId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "collection_items",
                schema: "collections");

            migrationBuilder.DropTable(
                name: "folders",
                schema: "collections");

            migrationBuilder.DropTable(
                name: "collections",
                schema: "collections");

            migrationBuilder.DropIndex(
                name: "ux_variable_sets_collection",
                schema: "environments",
                table: "variable_sets");

            migrationBuilder.DropColumn(
                name: "OwnerId",
                schema: "environments",
                table: "variable_sets");

            migrationBuilder.DropColumn(
                name: "CollectionId",
                schema: "requests",
                table: "request_executions");

            migrationBuilder.DropColumn(
                name: "CollectionName",
                schema: "requests",
                table: "request_executions");
        }
    }
}
