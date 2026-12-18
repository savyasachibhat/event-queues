using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderEvents.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Orders",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CustomerName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    TotalAmount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    InventoryStatus = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    InventoryProcessedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    NotificationStatus = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    NotificationProcessedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PaymentStatus = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    PaymentProcessedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PaymentAttemptCount = table.Column<int>(type: "int", nullable: false),
                    PaymentErrorMessage = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    SimulatePaymentFailuresBeforeSuccess = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Orders", x => x.Id);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Orders");
        }
    }
}
