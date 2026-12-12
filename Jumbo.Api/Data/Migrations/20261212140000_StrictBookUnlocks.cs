using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Jumbo.Api.Data.Migrations
{
    // Data only (the model does not change). A book is open only when it has a row in user_book_unlocks (or it is book 1): the old
    // rule "every book up to the one the learner already plays in" is gone. So that nobody loses a book, the books 2..N that the old rule
    // opened are written down here, once, for every learner and every course they have progress in (a won game, or a practised word of
    // the course they study now).
    [DbContext(typeof(AppDbContext))]
    [Migration("20261212140000_StrictBookUnlocks")]
    public partial class StrictBookUnlocks : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
INSERT INTO user_book_unlocks (user_id, book_number, study_language_id, unlocked_at)
SELECT t.user_id, g.book, t.course, now() AT TIME ZONE 'utc'
FROM (
    SELECT user_id, course, MAX(book) AS book
    FROM (
        SELECT p.user_id, p.study_language_id AS course, s.book_id AS book
        FROM user_subject_progresses p
        JOIN subjects s ON s.subject_id = p.subject_id
        WHERE p.find_me_won OR p.sequence_won OR p.listen_won OR p.steps_won OR p.phrase_won
        UNION ALL
        SELECT uw.user_id, CASE WHEN u.study_language_id = 5 THEN 3 ELSE u.study_language_id END, s.book_id
        FROM users_words uw
        JOIN words w ON w.word_id = uw.word_id
        JOIN subjects s ON s.subject_id = w.subject_id
        JOIN users u ON u.user_id = uw.user_id
        WHERE (CASE WHEN w.language_id = 5 THEN 3 ELSE w.language_id END) = (CASE WHEN u.study_language_id = 5 THEN 3 ELSE u.study_language_id END)
    ) x
    GROUP BY user_id, course
) t
CROSS JOIN LATERAL generate_series(2, t.book) AS g(book)
WHERE NOT EXISTS (
    SELECT 1 FROM user_book_unlocks b
    WHERE b.user_id = t.user_id AND b.study_language_id = t.course AND b.book_number = g.book);");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // nothing to undo: the rows written here are ordinary unlocks
        }
    }
}
