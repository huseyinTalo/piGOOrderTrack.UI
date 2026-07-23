using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace piGOOrderTrack.UI.Migrations
{
    /// <inheritdoc />
    public partial class mig1 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
WITH cte AS (
    SELECT Id, ROW_NUMBER() OVER (PARTITION BY CategoryId ORDER BY DisplayOrder, Name) AS rn
    FROM Products
)
UPDATE p SET DisplayOrder = cte.rn
FROM Products p JOIN cte ON cte.Id = p.Id;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
