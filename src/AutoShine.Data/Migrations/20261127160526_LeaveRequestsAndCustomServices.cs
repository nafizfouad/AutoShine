using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace AutoShine.Data.Migrations
{
    /// <inheritdoc />
    public partial class LeaveRequestsAndCustomServices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Bookings_Packages_PackageId",
                table: "Bookings");

            migrationBuilder.RenameColumn(
                name: "Date",
                table: "EmployeeLeaves",
                newName: "StartDate");

            migrationBuilder.RenameIndex(
                name: "IX_EmployeeLeaves_EmployeeId_Date",
                table: "EmployeeLeaves",
                newName: "IX_EmployeeLeaves_EmployeeId_StartDate");

            migrationBuilder.AddColumn<decimal>(
                name: "HourlyRate",
                table: "Users",
                type: "numeric(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "UnitPrice",
                table: "InventoryItems",
                type: "numeric(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<DateTime>(
                name: "EndDate",
                table: "EmployeeLeaves",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<string>(
                name: "ReviewNote",
                table: "EmployeeLeaves",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ReviewedAt",
                table: "EmployeeLeaves",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "EmployeeLeaves",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Approved");

            migrationBuilder.AlterColumn<int>(
                name: "PackageId",
                table: "Bookings",
                type: "integer",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "integer");

            migrationBuilder.AddColumn<string>(
                name: "CustomDescription",
                table: "Bookings",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "LaborCost",
                table: "Bookings",
                type: "numeric(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PartsCost",
                table: "Bookings",
                type: "numeric(18,2)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "BookingItems",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    BookingId = table.Column<int>(type: "integer", nullable: false),
                    InventoryItemId = table.Column<int>(type: "integer", nullable: false),
                    Quantity = table.Column<int>(type: "integer", nullable: false),
                    UnitPrice = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BookingItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BookingItems_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalTable: "Bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_BookingItems_InventoryItems_InventoryItemId",
                        column: x => x.InventoryItemId,
                        principalTable: "InventoryItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeLeaves_Status",
                table: "EmployeeLeaves",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_BookingItems_BookingId",
                table: "BookingItems",
                column: "BookingId");

            migrationBuilder.CreateIndex(
                name: "IX_BookingItems_InventoryItemId",
                table: "BookingItems",
                column: "InventoryItemId");

            migrationBuilder.AddForeignKey(
                name: "FK_Bookings_Packages_PackageId",
                table: "Bookings",
                column: "PackageId",
                principalTable: "Packages",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // Existing leave rows cover a single day.
            migrationBuilder.Sql(@"UPDATE ""EmployeeLeaves"" SET ""EndDate"" = ""StartDate"";");

            // Prices for the catalogue items seeded with the app, so custom services work straight away.
            migrationBuilder.Sql(@"
UPDATE ""InventoryItems"" SET ""UnitPrice"" = v.price
FROM (VALUES ('SOAP-001', 4.00), ('TOWEL-001', 2.50), ('OIL-5W30', 9.00), ('FILTER-OIL-001', 12.00),
             ('FILTER-AIR-001', 18.00), ('FLUID-BRAKE-001', 11.00), ('BRAKE-PAD-001', 45.00), ('WAX-001', 15.00))
     AS v(sku, price)
WHERE ""InventoryItems"".""SKU"" = v.sku AND ""InventoryItems"".""UnitPrice"" = 0;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Bookings_Packages_PackageId",
                table: "Bookings");

            migrationBuilder.DropTable(
                name: "BookingItems");

            migrationBuilder.DropIndex(
                name: "IX_EmployeeLeaves_Status",
                table: "EmployeeLeaves");

            migrationBuilder.DropColumn(
                name: "HourlyRate",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "UnitPrice",
                table: "InventoryItems");

            migrationBuilder.DropColumn(
                name: "EndDate",
                table: "EmployeeLeaves");

            migrationBuilder.DropColumn(
                name: "ReviewNote",
                table: "EmployeeLeaves");

            migrationBuilder.DropColumn(
                name: "ReviewedAt",
                table: "EmployeeLeaves");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "EmployeeLeaves");

            migrationBuilder.DropColumn(
                name: "CustomDescription",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "LaborCost",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "PartsCost",
                table: "Bookings");

            migrationBuilder.RenameColumn(
                name: "StartDate",
                table: "EmployeeLeaves",
                newName: "Date");

            migrationBuilder.RenameIndex(
                name: "IX_EmployeeLeaves_EmployeeId_StartDate",
                table: "EmployeeLeaves",
                newName: "IX_EmployeeLeaves_EmployeeId_Date");

            migrationBuilder.AlterColumn<int>(
                name: "PackageId",
                table: "Bookings",
                type: "integer",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Bookings_Packages_PackageId",
                table: "Bookings",
                column: "PackageId",
                principalTable: "Packages",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
