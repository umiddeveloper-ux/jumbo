using Jumbo.Shared.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Jumbo.Api.Data.Configurations;

public class WordSynonymConfiguration : IEntityTypeConfiguration<WordSynonym>
{
    public void Configure(EntityTypeBuilder<WordSynonym> builder)
    {
        builder.HasKey(x => x.WordSynonymId);
        builder.Property(x => x.Text).HasMaxLength(100);
        builder.HasIndex(x => new { x.WordId, x.Text }).IsUnique();

        builder.HasOne<Word>()
            .WithMany()
            .HasForeignKey(x => x.WordId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
