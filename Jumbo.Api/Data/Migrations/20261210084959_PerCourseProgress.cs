using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Jumbo.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class PerCourseProgress : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_user_subject_progresses_user_id_subject_id",
                table: "user_subject_progresses");

            migrationBuilder.DropIndex(
                name: "ix_user_book_unlocks_user_id_book_number",
                table: "user_book_unlocks");

            migrationBuilder.DropIndex(
                name: "ix_game_progress_user_id_game_subject_id",
                table: "game_progress");

            migrationBuilder.AddColumn<int>(
                name: "study_language_id",
                table: "user_subject_progresses",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "study_language_id",
                table: "user_book_unlocks",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "study_language_id",
                table: "game_progress",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            // What a learner has done so far belongs to the course they study now (both Uzbek alphabets are one course: 5 counts as 3).
            foreach (var table in new[] { "user_subject_progresses", "user_book_unlocks", "game_progress" })
                migrationBuilder.Sql(
                    $"UPDATE {table} AS t SET study_language_id = CASE WHEN u.study_language_id = 5 THEN 3 ELSE u.study_language_id END " +
                    "FROM users AS u WHERE u.user_id = t.user_id");

            migrationBuilder.CreateIndex(
                name: "ix_user_subject_progresses_user_id_study_language_id_subject_id",
                table: "user_subject_progresses",
                columns: new[] { "user_id", "study_language_id", "subject_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_user_book_unlocks_user_id_study_language_id_book_number",
                table: "user_book_unlocks",
                columns: new[] { "user_id", "study_language_id", "book_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_game_progress_user_id_study_language_id_game_subject_id",
                table: "game_progress",
                columns: new[] { "user_id", "study_language_id", "game", "subject_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_user_subject_progresses_user_id_study_language_id_subject_id",
                table: "user_subject_progresses");

            migrationBuilder.DropIndex(
                name: "ix_user_book_unlocks_user_id_study_language_id_book_number",
                table: "user_book_unlocks");

            migrationBuilder.DropIndex(
                name: "ix_game_progress_user_id_study_language_id_game_subject_id",
                table: "game_progress");

            migrationBuilder.DropColumn(
                name: "study_language_id",
                table: "user_subject_progresses");

            migrationBuilder.DropColumn(
                name: "study_language_id",
                table: "user_book_unlocks");

            migrationBuilder.DropColumn(
                name: "study_language_id",
                table: "game_progress");

            migrationBuilder.CreateIndex(
                name: "ix_user_subject_progresses_user_id_subject_id",
                table: "user_subject_progresses",
                columns: new[] { "user_id", "subject_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_user_book_unlocks_user_id_book_number",
                table: "user_book_unlocks",
                columns: new[] { "user_id", "book_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_game_progress_user_id_game_subject_id",
                table: "game_progress",
                columns: new[] { "user_id", "game", "subject_id" },
                unique: true);
        }
    }
}
