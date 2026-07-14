using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace piGOOrderTrack.UI.Migrations
{
    /// <inheritdoc />
    public partial class DefaultTableSize160x110 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<double>(
                name: "Width",
                table: "Tables",
                type: "float",
                nullable: false,
                defaultValue: 160.0,
                oldClrType: typeof(double),
                oldType: "float",
                oldDefaultValue: 120.0);

            migrationBuilder.AlterColumn<double>(
                name: "Height",
                table: "Tables",
                type: "float",
                nullable: false,
                defaultValue: 110.0,
                oldClrType: typeof(double),
                oldType: "float",
                oldDefaultValue: 80.0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<double>(
                name: "Width",
                table: "Tables",
                type: "float",
                nullable: false,
                defaultValue: 120.0,
                oldClrType: typeof(double),
                oldType: "float",
                oldDefaultValue: 160.0);

            migrationBuilder.AlterColumn<double>(
                name: "Height",
                table: "Tables",
                type: "float",
                nullable: false,
                defaultValue: 80.0,
                oldClrType: typeof(double),
                oldType: "float",
                oldDefaultValue: 110.0);
        }
    }
}
