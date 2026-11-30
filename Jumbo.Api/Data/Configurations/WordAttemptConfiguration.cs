using Jumbo.Shared.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Jumbo.Api.Data.Configurations;

public class WordAttemptConfiguration : IEntityTypeConfiguration<WordAttempt>
{
    public void Configure(EntityTypeBuilder<WordAttempt> builder)
    {
        builder.HasKey(x => x.WordAttemptId);
        builder.Property(x => x.Game).HasMaxLength(16).IsRequired();
        builder.HasIndex(x => new { x.UserId, x.At });
        builder.HasIndex(x => new { x.UserId, x.WordId });

        // no key to the word (see the entity); the rows go with the learner
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
