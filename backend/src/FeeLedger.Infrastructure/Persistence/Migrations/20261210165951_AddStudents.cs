using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FeeLedger.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddStudents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "branch_registration_counters",
                columns: table => new
                {
                    branch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    year = table.Column<short>(type: "smallint", nullable: false),
                    last_serial = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_branch_registration_counters", x => new { x.branch_id, x.year });
                    table.CheckConstraint("ck_branch_registration_counters_last_serial_range", "last_serial BETWEEN 1 AND 99999");
                    table.CheckConstraint("ck_branch_registration_counters_year_range", "year BETWEEN 2000 AND 2099");
                    table.ForeignKey(
                        name: "fk_branch_registration_counters_branches_branch_id",
                        column: x => x.branch_id,
                        principalTable: "branches",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "students",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    registration_no = table.Column<string>(type: "character(10)", fixedLength: true, maxLength: 10, nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    mobile = table.Column<string>(type: "character varying(11)", maxLength: 11, nullable: false),
                    program_id = table.Column<Guid>(type: "uuid", nullable: false),
                    admission_branch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    discount_percent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    total_fee = table.Column<long>(type: "bigint", nullable: false),
                    total_discount = table.Column<long>(type: "bigint", nullable: false),
                    total_payable = table.Column<long>(type: "bigint", nullable: false),
                    paid_amount = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    due = table.Column<long>(type: "bigint", nullable: false, computedColumnSql: "total_payable - paid_amount", stored: true),
                    admitted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_students", x => x.id);
                    table.CheckConstraint("ck_students_discount_percent_range", "discount_percent BETWEEN 0 AND 100");
                    table.CheckConstraint("ck_students_mobile_format", "mobile ~ '^01[3-9][0-9]{8}$'");
                    table.CheckConstraint("ck_students_paid_amount_range", "paid_amount BETWEEN 0 AND total_payable");
                    table.CheckConstraint("ck_students_registration_no_format", "registration_no ~ '^[0-9]{10}$'");
                    table.CheckConstraint("ck_students_totals", "total_fee >= 0 AND total_discount BETWEEN 0 AND total_fee AND total_payable = total_fee - total_discount");
                    table.ForeignKey(
                        name: "fk_students_branches_admission_branch_id",
                        column: x => x.admission_branch_id,
                        principalTable: "branches",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_students_programs_program_id",
                        column: x => x.program_id,
                        principalTable: "programs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "student_courses",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_id = table.Column<Guid>(type: "uuid", nullable: false),
                    course_id = table.Column<Guid>(type: "uuid", nullable: false),
                    position = table.Column<int>(type: "integer", nullable: false),
                    course_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    fee = table.Column<long>(type: "bigint", nullable: false),
                    discount = table.Column<long>(type: "bigint", nullable: false),
                    payable = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_student_courses", x => x.id);
                    table.CheckConstraint("ck_student_courses_amounts", "fee BETWEEN 0 AND 10000000 AND discount BETWEEN 0 AND fee AND payable = fee - discount");
                    table.ForeignKey(
                        name: "fk_student_courses_courses_course_id",
                        column: x => x.course_id,
                        principalTable: "courses",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_student_courses_students_student_id",
                        column: x => x.student_id,
                        principalTable: "students",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_student_courses_course_id",
                table: "student_courses",
                column: "course_id");

            migrationBuilder.CreateIndex(
                name: "ux_student_courses_student_id_course_id",
                table: "student_courses",
                columns: new[] { "student_id", "course_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_students_admission_branch_id_program_id",
                table: "students",
                columns: new[] { "admission_branch_id", "program_id" });

            migrationBuilder.CreateIndex(
                name: "ix_students_admitted_at",
                table: "students",
                column: "admitted_at");

            migrationBuilder.CreateIndex(
                name: "ix_students_due",
                table: "students",
                column: "due");

            migrationBuilder.CreateIndex(
                name: "ix_students_program_id_mobile",
                table: "students",
                columns: new[] { "program_id", "mobile" });

            migrationBuilder.CreateIndex(
                name: "ux_students_registration_no",
                table: "students",
                column: "registration_no",
                unique: true);

            // Case-insensitive partial search on name and partial search on mobile (NFR-06).
            migrationBuilder.Sql("CREATE INDEX ix_students_name_trgm ON students USING gin (lower(name) gin_trgm_ops);");
            migrationBuilder.Sql("CREATE INDEX ix_students_mobile_trgm ON students USING gin (mobile gin_trgm_ops);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX IF EXISTS ix_students_mobile_trgm;");
            migrationBuilder.Sql("DROP INDEX IF EXISTS ix_students_name_trgm;");

            migrationBuilder.DropTable(
                name: "branch_registration_counters");

            migrationBuilder.DropTable(
                name: "student_courses");

            migrationBuilder.DropTable(
                name: "students");
        }
    }
}
