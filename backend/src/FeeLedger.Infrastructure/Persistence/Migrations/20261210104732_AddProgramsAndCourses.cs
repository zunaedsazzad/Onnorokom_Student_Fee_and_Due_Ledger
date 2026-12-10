using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FeeLedger.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddProgramsAndCourses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "programs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_programs", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "courses",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    program_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    fee = table.Column<long>(type: "bigint", nullable: false),
                    position = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_courses", x => x.id);
                    table.CheckConstraint("ck_courses_fee_range", "fee BETWEEN 0 AND 10000000");
                    table.ForeignKey(
                        name: "fk_courses_programs_program_id",
                        column: x => x.program_id,
                        principalTable: "programs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "course_fee_changes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    course_id = table.Column<Guid>(type: "uuid", nullable: false),
                    old_fee = table.Column<long>(type: "bigint", nullable: false),
                    new_fee = table.Column<long>(type: "bigint", nullable: false),
                    changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_course_fee_changes", x => x.id);
                    table.CheckConstraint("ck_course_fee_changes_fee_changed", "old_fee <> new_fee");
                    table.CheckConstraint("ck_course_fee_changes_fees_range", "old_fee BETWEEN 0 AND 10000000 AND new_fee BETWEEN 0 AND 10000000");
                    table.ForeignKey(
                        name: "fk_course_fee_changes_courses_course_id",
                        column: x => x.course_id,
                        principalTable: "courses",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_course_fee_changes_course_id_changed_at",
                table: "course_fee_changes",
                columns: new[] { "course_id", "changed_at" });

            migrationBuilder.CreateIndex(
                name: "ux_courses_program_id_position",
                table: "courses",
                columns: new[] { "program_id", "position" },
                unique: true);

            // Case-insensitive uniqueness; EF Core cannot model expression indexes.
            migrationBuilder.Sql("CREATE UNIQUE INDEX ux_programs_name_lower ON programs (lower(name));");
            migrationBuilder.Sql("CREATE UNIQUE INDEX ux_courses_program_id_name_lower ON courses (program_id, lower(name));");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX IF EXISTS ux_courses_program_id_name_lower;");
            migrationBuilder.Sql("DROP INDEX IF EXISTS ux_programs_name_lower;");

            migrationBuilder.DropTable(
                name: "course_fee_changes");

            migrationBuilder.DropTable(
                name: "courses");

            migrationBuilder.DropTable(
                name: "programs");
        }
    }
}
