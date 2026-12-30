using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GeziraClubDine.Migrations
{
    /// <inheritdoc />
    public partial class AddOrderPaymentConfirmationAndAnalyticsIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "PaymentConfirmedAt",
                table: "ClubOrders",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PaymentConfirmedBy",
                table: "ClubOrders",
                type: "TEXT",
                maxLength: 160,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PaymentStatus",
                table: "ClubOrders",
                type: "TEXT",
                maxLength: 30,
                nullable: false,
                defaultValue: "Unpaid");

            // Preserve historical revenue for pre-existing non-cancelled, non-deleted orders
            migrationBuilder.Sql(
                """
                UPDATE "ClubOrders"
                SET "PaymentStatus" = 'Confirmed',
                    "PaymentConfirmedAt" = "CreatedAt",
                    "PaymentConfirmedBy" = 'Legacy Migration'
                WHERE "IsDeleted" = 0
                  AND LOWER("Status") NOT IN ('cancelled', 'canceled');
                """);

            migrationBuilder.CreateIndex(
                name: "IX_ClubOrders_CreatedAt",
                table: "ClubOrders",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ClubOrders_PaymentStatus",
                table: "ClubOrders",
                column: "PaymentStatus");

            migrationBuilder.CreateIndex(
                name: "IX_ClubOrders_RestaurantId_CreatedAt",
                table: "ClubOrders",
                columns: new[] { "RestaurantId", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ClubOrders_CreatedAt",
                table: "ClubOrders");

            migrationBuilder.DropIndex(
                name: "IX_ClubOrders_PaymentStatus",
                table: "ClubOrders");

            migrationBuilder.DropIndex(
                name: "IX_ClubOrders_RestaurantId_CreatedAt",
                table: "ClubOrders");

            migrationBuilder.DropColumn(
                name: "PaymentConfirmedAt",
                table: "ClubOrders");

            migrationBuilder.DropColumn(
                name: "PaymentConfirmedBy",
                table: "ClubOrders");

            migrationBuilder.DropColumn(
                name: "PaymentStatus",
                table: "ClubOrders");
        }
    }
}
