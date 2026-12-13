using Jumbo.Shared.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Jumbo.Api.Data.Configurations;

public class TelegramFollowerConfiguration : IEntityTypeConfiguration<TelegramFollower>
{
    public void Configure(EntityTypeBuilder<TelegramFollower> builder)
    {
        builder.HasKey(x => x.TelegramFollowerId);
        builder.Property(x => x.Kind).HasMaxLength(10);
        builder.Property(x => x.Phone).HasMaxLength(9);
        builder.Property(x => x.TelegramName).HasMaxLength(100);
        builder.Property(x => x.Lang).HasMaxLength(4);
        builder.HasIndex(x => new { x.ChatId, x.Kind }).IsUnique();
        builder.HasIndex(x => x.Phone);
    }
}
