using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GeziraClubDine.Migrations
{
    /// <inheritdoc />
    public partial class AddVenueAccountsAndOrderDeleteAudit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DeleteReason",
                table: "ClubOrders",
                type: "TEXT",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DeletedByRole",
                table: "ClubOrders",
                type: "TEXT",
                maxLength: 40,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AdminUsers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Email = table.Column<string>(type: "TEXT", maxLength: 160, nullable: false),
                    NormalizedEmail = table.Column<string>(type: "TEXT", maxLength: 160, nullable: false),
                    PasswordHash = table.Column<string>(type: "TEXT", maxLength: 300, nullable: false),
                    Role = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdminUsers", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "OrderDeletionLogs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ClubOrderId = table.Column<int>(type: "INTEGER", nullable: false),
                    OrderNumber = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    RestaurantId = table.Column<int>(type: "INTEGER", nullable: false),
                    RestaurantName = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                    OrderTotalEGP = table.Column<decimal>(type: "decimal(10,2)", nullable: false),
                    DeletedBy = table.Column<string>(type: "TEXT", maxLength: 160, nullable: false),
                    DeletedByRole = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Reason = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderDeletionLogs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "VenueAccounts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    RestaurantId = table.Column<int>(type: "INTEGER", nullable: false),
                    Email = table.Column<string>(type: "TEXT", maxLength: 160, nullable: false),
                    NormalizedEmail = table.Column<string>(type: "TEXT", maxLength: 160, nullable: false),
                    PasswordHash = table.Column<string>(type: "TEXT", maxLength: 300, nullable: false),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VenueAccounts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VenueAccounts_Restaurants_RestaurantId",
                        column: x => x.RestaurantId,
                        principalTable: "Restaurants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AdminUsers_NormalizedEmail",
                table: "AdminUsers",
                column: "NormalizedEmail",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrderDeletionLogs_ClubOrderId",
                table: "OrderDeletionLogs",
                column: "ClubOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_OrderDeletionLogs_RestaurantId",
                table: "OrderDeletionLogs",
                column: "RestaurantId");

            migrationBuilder.CreateIndex(
                name: "IX_VenueAccounts_NormalizedEmail",
                table: "VenueAccounts",
                column: "NormalizedEmail",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_VenueAccounts_RestaurantId",
                table: "VenueAccounts",
                column: "RestaurantId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "AdminUsers");
            migrationBuilder.DropTable(name: "OrderDeletionLogs");
            migrationBuilder.DropTable(name: "VenueAccounts");

            migrationBuilder.DropColumn(name: "DeleteReason", table: "ClubOrders");
            migrationBuilder.DropColumn(name: "DeletedByRole", table: "ClubOrders");
        }
    }
}
