using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace EduLearning.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AcademicDocuments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DocumentTemplate",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Issuer = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Heading = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Accent = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Note = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    LogoId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SignatureId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentTemplate", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "IssuedDocument",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AcademicVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AcademicVersion = table.Column<int>(type: "int", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Recipient = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Issuer = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    TemplateId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TemplateVersion = table.Column<int>(type: "int", nullable: false),
                    IssuedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Average = table.Column<decimal>(type: "decimal(9,5)", precision: 9, scale: 5, nullable: true),
                    Pdf = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    RevokedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RevokedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RevocationReason = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IssuedDocument", x => x.Id);
                });

            migrationBuilder.InsertData(
                table: "DocumentTemplate",
                columns: new[] { "Id", "Accent", "Heading", "Issuer", "Kind", "LogoId", "Note", "SignatureId", "Version" },
                values: new object[,]
                {
                    { new Guid("1cef7dca-fd62-4ea5-8fb7-c5c649d7e3ce"), "#174D81", "Certificado de taller", "Coach Inmobiliario E-Learning", "WorkshopCertificate", null, "", null, 1 },
                    { new Guid("bdfe5dfb-b450-4119-85be-ab51906fd19e"), "#174D81", "Diploma de finalización", "Coach Inmobiliario E-Learning", "IndividualCourseDiploma", null, "", null, 1 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_DocumentTemplate_Kind",
                table: "DocumentTemplate",
                column: "Kind",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IssuedDocument_Code",
                table: "IssuedDocument",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IssuedDocument_UserId_Kind_AcademicVersionId",
                table: "IssuedDocument",
                columns: new[] { "UserId", "Kind", "AcademicVersionId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DocumentTemplate");

            migrationBuilder.DropTable(
                name: "IssuedDocument");
        }
    }
}
