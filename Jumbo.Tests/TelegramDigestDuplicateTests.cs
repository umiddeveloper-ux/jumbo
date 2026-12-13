using Jumbo.Api.Data;
using Jumbo.Api.Services.Telegram;
using Jumbo.Shared.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Jumbo.Tests;

// A chat linked to the same school twice (the personal link of the director and a recipient link) got the school report twice.
public class TelegramDigestDuplicateTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private static string Code() => Convert.ToBase64String(Guid.NewGuid().ToByteArray()).Replace('+', '-').Replace('/', '_').TrimEnd('=');

    [Fact]
    public async Task The_weekly_job_leaves_out_the_recipient_link_of_a_chat_that_is_linked_as_the_director_of_the_same_school()
    {
        var (_, directorId, _, _) = await api.NewUserAsync(UserRole.Director);
        var (_, teacherId, _, _) = await api.NewUserAsync(UserRole.Teacher);
        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var school = new School { Region = "tashkent", Name = "dup-" + Guid.NewGuid().ToString("N")[..8] };
        var other = new School { Region = "tashkent", Name = "dup2-" + Guid.NewGuid().ToString("N")[..8] };
        db.Schools.AddRange(school, other);
        await db.SaveChangesAsync();

        long chat = Random.Shared.NextInt64(4_000_000_000, 5_000_000_000);
        long teacherChat = chat + 1;
        // the director's chat: personal link (did get its report a minute ago, so it is not due) + a recipient link of the same school and of another one
        db.TelegramConnections.AddRange(
            new TelegramConnection { SchoolId = school.SchoolId, UserId = directorId, ChatId = chat, Code = Code(), LastDigestAt = DateTime.UtcNow },
            new TelegramConnection { SchoolId = school.SchoolId, UserId = null, ChatId = chat, Code = Code() },
            new TelegramConnection { SchoolId = other.SchoolId, UserId = null, ChatId = chat, Code = Code() },
            // a teacher's chat with a recipient link of the same school: the teacher's personal digest is a different message, so both stay
            new TelegramConnection { SchoolId = school.SchoolId, UserId = teacherId, ChatId = teacherChat, Code = Code() },
            new TelegramConnection { SchoolId = school.SchoolId, UserId = null, ChatId = teacherChat, Code = Code() });
        await db.SaveChangesAsync();

        var due = await db.TelegramConnections.Where(c => c.ChatId == chat || c.ChatId == teacherChat && c.UserId == null).ToListAsync();
        Assert.Equal(4, due.Count);

        var bot = scope.ServiceProvider.GetRequiredService<TelegramBotService>();
        var kept = await bot.WithoutDuplicateDigestsAsync(due);

        Assert.DoesNotContain(kept, c => c.ChatId == chat && c.UserId == null && c.SchoolId == school.SchoolId);   // the duplicate is gone
        Assert.Contains(kept, c => c.ChatId == chat && c.UserId == null && c.SchoolId == other.SchoolId);          // another school stays
        Assert.Contains(kept, c => c.ChatId == teacherChat && c.UserId == null);                                    // a teacher's recipient link stays
    }
}
