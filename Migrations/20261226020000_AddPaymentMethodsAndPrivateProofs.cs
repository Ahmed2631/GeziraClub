using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GeziraClubDine.Migrations
{
    /// <inheritdoc />
    public partial class AddPaymentMethodsAndPrivateProofs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "InstaPayAccountHolderName",
                table: "Restaurants",
                type: "TEXT",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InstaPayAddress",
                table: "Restaurants",
                type: "TEXT",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InstaPayNumber",
                table: "Restaurants",
                type: "TEXT",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WalletAccountHolderName",
                table: "Restaurants",
                type: "TEXT",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WalletNumber",
                table: "Restaurants",
                type: "TEXT",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ClientAccessToken",
                table: "ClubOrders",
                type: "TEXT",
                maxLength: 80,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PaymentProofs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ClubOrderId = table.Column<int>(type: "INTEGER", nullable: false),
                    StoredFileName = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                    OriginalFileName = table.Column<string>(type: "TEXT", maxLength: 255, nullable: false),
                    ContentType = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false),
                    FileSizeBytes = table.Column<long>(type: "INTEGER", nullable: false),
                    UploadedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false),
                    DeletedBy = table.Column<string>(type: "TEXT", maxLength: 160, nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    DeleteReason = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentProofs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PaymentProofs_ClubOrders_ClubOrderId",
                        column: x => x.ClubOrderId,
                        principalTable: "ClubOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentProofs_ClubOrderId",
                table: "PaymentProofs",
                column: "ClubOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentProofs_IsDeleted",
                table: "PaymentProofs",
                column: "IsDeleted");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "PaymentProofs");

            migrationBuilder.DropColumn(name: "ClientAccessToken", table: "ClubOrders");
            migrationBuilder.DropColumn(name: "InstaPayAccountHolderName", table: "Restaurants");
            migrationBuilder.DropColumn(name: "InstaPayAddress", table: "Restaurants");
            migrationBuilder.DropColumn(name: "InstaPayNumber", table: "Restaurants");
            migrationBuilder.DropColumn(name: "WalletAccountHolderName", table: "Restaurants");
            migrationBuilder.DropColumn(name: "WalletNumber", table: "Restaurants");
        }
    }
}
