using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace piGOOrderTrack.UI.Migrations
{
    /// <inheritdoc />
    public partial class AddDisplayOrderAndColor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Color",
                table: "Products",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DisplayOrder",
                table: "Products",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "Color",
                table: "Categories",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DisplayOrder",
                table: "Categories",
                type: "int",
                nullable: false,
                defaultValue: 0);

            // Seed initial DisplayOrder from the current alphabetical order
            // (rows keep a stable, meaningful order until the user drags them).
            migrationBuilder.Sql(@"
;WITH ranked AS (SELECT Id, ROW_NUMBER() OVER (ORDER BY Name) AS rn FROM Categories)
UPDATE c SET DisplayOrder = r.rn FROM Categories c JOIN ranked r ON r.Id = c.Id;");
            migrationBuilder.Sql(@"
;WITH ranked AS (SELECT Id, ROW_NUMBER() OVER (ORDER BY Name) AS rn FROM Products)
UPDATE p SET DisplayOrder = r.rn FROM Products p JOIN ranked r ON r.Id = p.Id;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Color",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "DisplayOrder",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "Color",
                table: "Categories");

            migrationBuilder.DropColumn(
                name: "DisplayOrder",
                table: "Categories");
        }
    }
}
