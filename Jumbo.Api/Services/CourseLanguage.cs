using Jumbo.Api.Data;
using Jumbo.Shared;
using Jumbo.Shared.Entities;
using Microsoft.EntityFrameworkCore;

namespace Jumbo.Api.Services;

/// <summary>
/// Every study language is a course of its own: the topics won, the books opened and the games left half way are kept per course (see <see cref="IPerCourse"/>),
/// so what a learner does in English never shows in Russian. The course of a learner is the language they study NOW (both Uzbek alphabets are one course).
/// </summary>
public static class CourseLanguage
{
    /// <summary>The course a learner studies now.</summary>
    public static async Task<int> OfAsync(AppDbContext db, int userId) =>
        Languages.Course(await db.Users.AsNoTracking().Where(u => u.UserId == userId).Select(u => u.StudyLanguageId).SingleOrDefaultAsync());

    /// <summary>Only the rows of the course each owner studies now (one query, for one learner or for many).</summary>
    public static IQueryable<T> InStudiedCourse<T>(this IQueryable<T> rows, AppDbContext db) where T : class, IPerCourse =>
        rows.Where(r => db.Users.Any(u => u.UserId == r.UserId
            && (u.StudyLanguageId == Languages.UzbekNew ? Languages.Uzbek : u.StudyLanguageId) == r.StudyLanguageId));
}
