using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace piGOOrderTrack.UI.Migrations
{
    /// <inheritdoc />
    public partial class AddRegionGridStarredAndClosedEditStamp : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "GridHeight",
                table: "Regions",
                type: "float",
                nullable: false,
                defaultValue: 400.0);

            migrationBuilder.AddColumn<double>(
                name: "GridWidth",
                table: "Regions",
                type: "float",
                nullable: false,
                defaultValue: 600.0);

            migrationBuilder.AddColumn<bool>(
                name: "IsStarred",
                table: "Products",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "LastEditedAt",
                table: "Orders",
                type: "datetime2",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "GridHeight",
                table: "Regions");

            migrationBuilder.DropColumn(
                name: "GridWidth",
                table: "Regions");

            migrationBuilder.DropColumn(
                name: "IsStarred",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "LastEditedAt",
                table: "Orders");
        }
    }
}
