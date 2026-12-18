using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Jumbo.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class RatingPerCourse : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "user_course_days",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    user_id = table.Column<int>(type: "integer", nullable: false),
                    date = table.Column<DateOnly>(type: "date", nullable: false),
                    study_language_id = table.Column<int>(type: "integer", nullable: false),
                    words_count = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_user_course_days", x => x.id);
                    table.ForeignKey(
                        name: "fk_user_course_days_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_user_course_days_study_language_id_date",
                table: "user_course_days",
                columns: new[] { "study_language_id", "date" });

            migrationBuilder.CreateIndex(
                name: "ix_user_course_days_user_id_study_language_id_date",
                table: "user_course_days",
                columns: new[] { "user_id", "study_language_id", "date" },
                unique: true);

            // The week that is running: the words each learner practised so far are put to the course they study now (the first days of the
            // language leaderboards; from now on the words are written per course as they are practised).
            migrationBuilder.Sql(
                "INSERT INTO user_course_days (user_id, date, study_language_id, words_count) " +
                "SELECT p.user_id, p.date, CASE WHEN u.study_language_id = 5 THEN 3 ELSE u.study_language_id END, p.words_count " +
                "FROM user_daily_progresses p JOIN users u ON u.user_id = p.user_id " +
                "WHERE p.words_count > 0 AND p.date >= CURRENT_DATE - 8;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "user_course_days");
        }
    }
}
