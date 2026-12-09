using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduLearning.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MercadoPagoOrdersIdentifiers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "ProviderPaymentId",
                table: "PaymentWebhookEvents",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: false,
                oldClrType: typeof(long),
                oldType: "bigint");

            migrationBuilder.DropPrimaryKey("PK_Payments", "Payments");
            migrationBuilder.AlterColumn<string>(
                name: "ProviderPaymentId",
                table: "Payments",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: false,
                oldClrType: typeof(long),
                oldType: "bigint");
            migrationBuilder.AddPrimaryKey("PK_Payments", "Payments", "ProviderPaymentId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<long>(
                name: "ProviderPaymentId",
                table: "PaymentWebhookEvents",
                type: "bigint",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(64)",
                oldMaxLength: 64);

            migrationBuilder.DropPrimaryKey("PK_Payments", "Payments");
            migrationBuilder.AlterColumn<long>(
                name: "ProviderPaymentId",
                table: "Payments",
                type: "bigint",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(64)",
                oldMaxLength: 64);
            migrationBuilder.AddPrimaryKey("PK_Payments", "Payments", "ProviderPaymentId");
        }
    }
}
