using Microsoft.EntityFrameworkCore.Migrations;

namespace CartApi.Infrastructure.Migrations;

public partial class InitialCreate : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Carts",
            columns: table => new
            {
                UserId = table.Column<string>(type: "TEXT", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                Status = table.Column<string>(type: "TEXT", nullable: false),
                CheckoutCancelledAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                ReminderConsent = table.Column<bool>(type: "INTEGER", nullable: false),
                RemindersSent = table.Column<int>(type: "INTEGER", nullable: false),
                LastReminderAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                Version = table.Column<long>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Carts", x => x.UserId);
            });

        migrationBuilder.CreateTable(
            name: "CartItems",
            columns: table => new
            {
                UserId = table.Column<string>(type: "TEXT", nullable: false),
                ProductId = table.Column<string>(type: "TEXT", nullable: false),
                Quantity = table.Column<int>(type: "INTEGER", nullable: false),
                UnitPrice = table.Column<decimal>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CartItems", x => new { x.UserId, x.ProductId });
                table.ForeignKey(
                    name: "FK_CartItems_Carts_UserId",
                    column: x => x.UserId,
                    principalTable: "Carts",
                    principalColumn: "UserId",
                    onDelete: ReferentialAction.Cascade);
            });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "CartItems");
        migrationBuilder.DropTable(name: "Carts");
    }
}
