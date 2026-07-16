using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace piGOOrderTrack.UI.Migrations
{
    /// <summary>
    /// ONE-TIME data fix for the UTC/local mix-up: all rows written before the
    /// local-time policy (IClock) were stored with DateTime.UtcNow, i.e. 3 hours
    /// behind Istanbul wall-clock time. This shifts every affected DateTime column
    /// forward by 3 hours so old and new data share the same (local) base.
    ///
    /// Idempotency: EF migrations run exactly once per database (tracked in
    /// __EFMigrationsHistory), so re-running `database update` can never apply
    /// the shift twice. Down() reverses it symmetrically.
    /// </summary>
    public partial class ShiftUtcTimestampsToLocal : Migration
    {
        private static readonly (string Table, string[] Columns)[] Targets =
        {
            ("Categories",     new[] { "CreatedAt", "UpdatedAt" }),
            ("Products",       new[] { "CreatedAt", "UpdatedAt" }),
            ("Regions",        new[] { "CreatedAt", "UpdatedAt" }),
            ("Tables",         new[] { "CreatedAt", "UpdatedAt" }),
            ("PaymentMethods", new[] { "CreatedAt", "UpdatedAt" }),
            ("StockMovements", new[] { "CreatedAt" }),
            ("Orders",         new[] { "OpenedAt", "ClosedAt", "LastEditedAt" }),
            ("OrderItems",     new[] { "CreatedAt", "CancelledAt" }),
            ("Payments",       new[] { "PaidAt", "DeletedAt" }),
        };

        protected override void Up(MigrationBuilder migrationBuilder) => Shift(migrationBuilder, +3);

        protected override void Down(MigrationBuilder migrationBuilder) => Shift(migrationBuilder, -3);

        private static void Shift(MigrationBuilder migrationBuilder, int hours)
        {
            foreach (var (table, columns) in Targets)
            {
                foreach (var column in columns)
                {
                    // NULLs stay NULL; DATEADD only touches non-null values.
                    migrationBuilder.Sql(
                        $"UPDATE [{table}] SET [{column}] = DATEADD(HOUR, {hours}, [{column}]) WHERE [{column}] IS NOT NULL;");
                }
            }
        }
    }
}
