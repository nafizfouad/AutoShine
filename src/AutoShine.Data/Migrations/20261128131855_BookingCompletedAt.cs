using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoShine.Data.Migrations
{
    /// <inheritdoc />
    public partial class BookingCompletedAt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "CompletedAt",
                table: "Bookings",
                type: "timestamp with time zone",
                nullable: true);

            // Jobs completed before this column existed: their last update is when they were completed.
            migrationBuilder.Sql(@"UPDATE ""Bookings"" SET ""CompletedAt"" = ""UpdatedAt"" WHERE ""Status"" = 'Completed' AND ""CompletedAt"" IS NULL;");

            // Package bookings saved without a price (by a version that didn't store one) get the package's price.
            migrationBuilder.Sql(@"
UPDATE ""Bookings"" AS b SET ""Price"" = p.""Price""
FROM ""Packages"" AS p
WHERE b.""PackageId"" = p.""Id"" AND b.""Price"" = 0;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CompletedAt",
                table: "Bookings");
        }
    }
}
