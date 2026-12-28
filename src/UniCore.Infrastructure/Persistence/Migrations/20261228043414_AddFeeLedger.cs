using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UniCore.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddFeeLedger : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "fee_invoices",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Reference = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    Description = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    Paid = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_fee_invoices", x => x.Id);
                    table.CheckConstraint("CK_fee_balance", "\"Amount\" > 0 AND \"Paid\" BETWEEN 0 AND \"Amount\"");
                    table.ForeignKey(
                        name: "FK_fee_invoices_students_StudentId",
                        column: x => x.StudentId,
                        principalTable: "students",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_fee_invoices_users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "fee_payments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    InvoiceId = table.Column<Guid>(type: "uuid", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    Receipt = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    RecordedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    RecordedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_fee_payments", x => x.Id);
                    table.CheckConstraint("CK_fee_payment", "\"Amount\" > 0");
                    table.ForeignKey(
                        name: "FK_fee_payments_fee_invoices_InvoiceId",
                        column: x => x.InvoiceId,
                        principalTable: "fee_invoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_fee_payments_users_RecordedBy",
                        column: x => x.RecordedBy,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_fee_invoices_CreatedBy",
                table: "fee_invoices",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_fee_invoices_StudentId_Reference",
                table: "fee_invoices",
                columns: new[] { "StudentId", "Reference" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_fee_payments_InvoiceId",
                table: "fee_payments",
                column: "InvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_fee_payments_Receipt",
                table: "fee_payments",
                column: "Receipt",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_fee_payments_RecordedBy",
                table: "fee_payments",
                column: "RecordedBy");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "fee_payments");

            migrationBuilder.DropTable(
                name: "fee_invoices");
        }
    }
}
