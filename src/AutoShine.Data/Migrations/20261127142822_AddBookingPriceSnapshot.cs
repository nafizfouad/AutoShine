using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoShine.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddBookingPriceSnapshot : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "Price",
                table: "Bookings",
                type: "numeric(18,2)",
                nullable: false,
                defaultValue: 0m);

            // Existing bookings take their package's current price.
            migrationBuilder.Sql(
                "UPDATE \"Bookings\" AS b SET \"Price\" = p.\"Price\" FROM \"Packages\" AS p WHERE b.\"PackageId\" = p.\"Id\";");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Price",
                table: "Bookings");
        }
    }
}
