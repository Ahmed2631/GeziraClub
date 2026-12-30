using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GeziraClubDine.Migrations
{
    /// <inheritdoc />
    public partial class AddPaymentAuditLogs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PaymentProofDeletionLogs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    PaymentProofId = table.Column<int>(type: "INTEGER", nullable: false),
                    ClubOrderId = table.Column<int>(type: "INTEGER", nullable: false),
                    OrderNumber = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    RestaurantId = table.Column<int>(type: "INTEGER", nullable: false),
                    RestaurantName = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                    StoredFileName = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                    DeletedBy = table.Column<string>(type: "TEXT", maxLength: 160, nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Reason = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentProofDeletionLogs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "VenuePaymentSettingLogs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    RestaurantId = table.Column<int>(type: "INTEGER", nullable: false),
                    RestaurantName = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                    FieldName = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false),
                    OldValue = table.Column<string>(type: "TEXT", maxLength: 160, nullable: true),
                    NewValue = table.Column<string>(type: "TEXT", maxLength: 160, nullable: true),
                    ChangedBy = table.Column<string>(type: "TEXT", maxLength: 160, nullable: false),
                    ChangedByRole = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    ChangedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VenuePaymentSettingLogs", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentProofDeletionLogs_ClubOrderId",
                table: "PaymentProofDeletionLogs",
                column: "ClubOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentProofDeletionLogs_DeletedAt",
                table: "PaymentProofDeletionLogs",
                column: "DeletedAt");

            migrationBuilder.CreateIndex(
                name: "IX_VenuePaymentSettingLogs_ChangedAt",
                table: "VenuePaymentSettingLogs",
                column: "ChangedAt");

            migrationBuilder.CreateIndex(
                name: "IX_VenuePaymentSettingLogs_RestaurantId",
                table: "VenuePaymentSettingLogs",
                column: "RestaurantId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "PaymentProofDeletionLogs");
            migrationBuilder.DropTable(name: "VenuePaymentSettingLogs");
        }
    }
}
