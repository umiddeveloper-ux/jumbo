namespace Jumbo.Shared.Entities;

/// <summary>Something a learner has done in one course (one study language): the progress of the topics, the books opened, the games left half way.</summary>
public interface IPerCourse
{
    int UserId { get; }

    /// <summary>The course (see <see cref="Languages.Course"/>).</summary>
    int StudyLanguageId { get; }
}
