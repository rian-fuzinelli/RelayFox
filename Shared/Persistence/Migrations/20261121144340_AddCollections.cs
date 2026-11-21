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
            migrationBuilder.AddColumn<Guid>(
                name: "OwnerId",
                schema: "environments",
                table: "variable_sets",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ux_variable_sets_collection",
                schema: "environments",
                table: "variable_sets",
                column: "OwnerId",
                unique: true,
                filter: "\"Kind\" = 'collection'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_variable_sets_collection",
                schema: "environments",
                table: "variable_sets");

            migrationBuilder.DropColumn(
                name: "OwnerId",
                schema: "environments",
                table: "variable_sets");
        }
    }
}
