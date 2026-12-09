using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduLearning.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AuditedPurchaseRevocation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "RevocationReason",
                table: "PurchaseEntitlements",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RevokedBy",
                table: "PurchaseEntitlements",
                type: "uniqueidentifier",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RevocationReason",
                table: "PurchaseEntitlements");

            migrationBuilder.DropColumn(
                name: "RevokedBy",
                table: "PurchaseEntitlements");
        }
    }
}
