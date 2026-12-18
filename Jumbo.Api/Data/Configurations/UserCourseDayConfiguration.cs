using Jumbo.Shared.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Jumbo.Api.Data.Configurations;

public class UserCourseDayConfiguration : IEntityTypeConfiguration<UserCourseDay>
{
    public void Configure(EntityTypeBuilder<UserCourseDay> builder)
    {
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.UserId, x.StudyLanguageId, x.Date }).IsUnique();
        builder.HasIndex(x => new { x.StudyLanguageId, x.Date });

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
