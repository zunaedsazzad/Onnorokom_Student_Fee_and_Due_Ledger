using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FeeLedger.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPaymentMethodAndCashiers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "cashier_id",
                table: "reversals",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "cashier_name",
                table: "reversals",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "cashier_id",
                table: "payments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "cashier_name",
                table: "payments",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "method",
                table: "payments",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Cash");

            migrationBuilder.AddColumn<string>(
                name: "transaction_id",
                table: "payments",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "cashiers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    branch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cashiers", x => x.id);
                    table.ForeignKey(
                        name: "fk_cashiers_branches_branch_id",
                        column: x => x.branch_id,
                        principalTable: "branches",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_reversals_cashier_id",
                table: "reversals",
                column: "cashier_id");

            migrationBuilder.CreateIndex(
                name: "ix_payments_cashier_id",
                table: "payments",
                column: "cashier_id");

            migrationBuilder.CreateIndex(
                name: "ux_payments_method_transaction_id",
                table: "payments",
                columns: new[] { "method", "transaction_id" },
                unique: true,
                filter: "transaction_id IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_payments_method",
                table: "payments",
                sql: "method IN ('Cash', 'bKash', 'Nagad', 'Rocket', 'Card', 'Bank')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_payments_transaction_id",
                table: "payments",
                sql: "(method = 'Cash') = (transaction_id IS NULL)");

            migrationBuilder.CreateIndex(
                name: "ix_cashiers_branch_id",
                table: "cashiers",
                column: "branch_id");

            migrationBuilder.AddForeignKey(
                name: "fk_payments_cashiers_cashier_id",
                table: "payments",
                column: "cashier_id",
                principalTable: "cashiers",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_reversals_cashiers_cashier_id",
                table: "reversals",
                column: "cashier_id",
                principalTable: "cashiers",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            // Case-insensitive cashier names per branch; EF Core cannot model expression indexes.
            migrationBuilder.Sql("CREATE UNIQUE INDEX ux_cashiers_branch_id_name_lower ON cashiers (branch_id, lower(name));");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX IF EXISTS ux_cashiers_branch_id_name_lower;");

            migrationBuilder.DropForeignKey(
                name: "fk_payments_cashiers_cashier_id",
                table: "payments");

            migrationBuilder.DropForeignKey(
                name: "fk_reversals_cashiers_cashier_id",
                table: "reversals");

            migrationBuilder.DropTable(
                name: "cashiers");

            migrationBuilder.DropIndex(
                name: "ix_reversals_cashier_id",
                table: "reversals");

            migrationBuilder.DropIndex(
                name: "ix_payments_cashier_id",
                table: "payments");

            migrationBuilder.DropIndex(
                name: "ux_payments_method_transaction_id",
                table: "payments");

            migrationBuilder.DropCheckConstraint(
                name: "ck_payments_method",
                table: "payments");

            migrationBuilder.DropCheckConstraint(
                name: "ck_payments_transaction_id",
                table: "payments");

            migrationBuilder.DropColumn(
                name: "cashier_id",
                table: "reversals");

            migrationBuilder.DropColumn(
                name: "cashier_name",
                table: "reversals");

            migrationBuilder.DropColumn(
                name: "cashier_id",
                table: "payments");

            migrationBuilder.DropColumn(
                name: "cashier_name",
                table: "payments");

            migrationBuilder.DropColumn(
                name: "method",
                table: "payments");

            migrationBuilder.DropColumn(
                name: "transaction_id",
                table: "payments");
        }
    }
}
