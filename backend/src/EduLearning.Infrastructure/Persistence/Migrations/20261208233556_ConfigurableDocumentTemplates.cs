using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduLearning.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ConfigurableDocumentTemplates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_DocumentTemplate_Kind",
                table: "DocumentTemplate");

            migrationBuilder.AddColumn<string>(
                name: "Ink",
                table: "DocumentTemplate",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "#162B41");

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "DocumentTemplate",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "Paper",
                table: "DocumentTemplate",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "#FFFFFF");

            migrationBuilder.UpdateData(
                table: "DocumentTemplate",
                keyColumn: "Id",
                keyValue: new Guid("1cef7dca-fd62-4ea5-8fb7-c5c649d7e3ce"),
                columns: new[] { "Ink", "IsActive", "Paper" },
                values: new object[] { "#162B41", true, "#FFFFFF" });

            migrationBuilder.UpdateData(
                table: "DocumentTemplate",
                keyColumn: "Id",
                keyValue: new Guid("bdfe5dfb-b450-4119-85be-ab51906fd19e"),
                columns: new[] { "Ink", "IsActive", "Paper" },
                values: new object[] { "#162B41", true, "#FFFFFF" });

            migrationBuilder.CreateIndex(
                name: "IX_DocumentTemplate_Kind",
                table: "DocumentTemplate",
                column: "Kind",
                unique: true,
                filter: "[IsActive] = 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_DocumentTemplate_Kind",
                table: "DocumentTemplate");

            migrationBuilder.DropColumn(
                name: "Ink",
                table: "DocumentTemplate");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "DocumentTemplate");

            migrationBuilder.DropColumn(
                name: "Paper",
                table: "DocumentTemplate");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentTemplate_Kind",
                table: "DocumentTemplate",
                column: "Kind",
                unique: true);
        }
    }
}
