using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FeeLedger.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddReversals : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "reversals",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    payment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_id = table.Column<Guid>(type: "uuid", nullable: false),
                    payment_branch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reversing_branch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount = table.Column<long>(type: "bigint", nullable: false),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    reversed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    due_after = table.Column<long>(type: "bigint", nullable: false),
                    idempotency_key = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    request_fingerprint = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_reversals", x => x.id);
                    table.CheckConstraint("ck_reversals_amount_positive", "amount > 0");
                    table.CheckConstraint("ck_reversals_due_after_not_negative", "due_after >= 0");
                    table.CheckConstraint("ck_reversals_reason_length", "char_length(btrim(reason)) BETWEEN 5 AND 500");
                    table.ForeignKey(
                        name: "fk_reversals_branches_payment_branch_id",
                        column: x => x.payment_branch_id,
                        principalTable: "branches",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_reversals_branches_reversing_branch_id",
                        column: x => x.reversing_branch_id,
                        principalTable: "branches",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_reversals_payments_payment_id",
                        column: x => x.payment_id,
                        principalTable: "payments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_reversals_students_student_id",
                        column: x => x.student_id,
                        principalTable: "students",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_reversals_payment_branch_id_reversed_at",
                table: "reversals",
                columns: new[] { "payment_branch_id", "reversed_at" });

            migrationBuilder.CreateIndex(
                name: "ix_reversals_reversed_at",
                table: "reversals",
                column: "reversed_at");

            migrationBuilder.CreateIndex(
                name: "ix_reversals_reversing_branch_id",
                table: "reversals",
                column: "reversing_branch_id");

            migrationBuilder.CreateIndex(
                name: "ix_reversals_student_id",
                table: "reversals",
                column: "student_id");

            migrationBuilder.CreateIndex(
                name: "ux_reversals_idempotency_key",
                table: "reversals",
                column: "idempotency_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_reversals_payment_id",
                table: "reversals",
                column: "payment_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "reversals");
        }
    }
}
