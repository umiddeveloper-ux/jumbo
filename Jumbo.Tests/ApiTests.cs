using System.Net;
using System.Net.Http.Json;
using Jumbo.Shared;
using Jumbo.Shared.Dtos;
using Jumbo.Shared.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Jumbo.Tests;

// The rules that the clients rely on, checked against the real API and database. These are the places that broke before.
public class ApiTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private static LoginRequest Login(string user, string password) => new() { Username = user, Password = password };

    [Fact]
    public async Task Register_then_login_gives_the_same_token_and_a_taken_login_is_refused()
    {
        var (_, userId, login, password) = await api.NewUserAsync();

        var anon = api.CreateClient();
        var ok = await anon.PostAsJsonAsync("/api/users/login", Login(login.ToUpperInvariant(), password));   // the case of the login does not matter
        ok.EnsureSuccessStatusCode();
        Assert.Equal(userId, (await ok.Content.ReadFromJsonAsync<RegisterUserResponse>())!.UserId);

        var again = await anon.PostAsJsonAsync("/api/users/register", new RegisterUserRequest
        {
            FirstName = "A", LastName = "B", AppLanguageId = 1, StudyLanguageId = 1, TranslationLanguageId = 3, Username = login, Password = password,
        });
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);

        Assert.False(await anon.GetFromJsonAsync<bool>($"/api/users/username-available?username={login}"));
        Assert.True(await anon.GetFromJsonAsync<bool>("/api/users/username-available?username=nobody-" + Guid.NewGuid().ToString("N")));
    }

    [Fact]
    public async Task A_wrong_password_is_refused_and_five_in_a_row_lock_the_account()
    {
        var (_, _, login, password) = await api.NewUserAsync();
        var anon = api.CreateClient();

        for (var i = 0; i < 4; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await anon.PostAsJsonAsync("/api/users/login", Login(login, "wrong"))).StatusCode);

        Assert.Equal(HttpStatusCode.TooManyRequests, (await anon.PostAsJsonAsync("/api/users/login", Login(login, "wrong"))).StatusCode);
        // locked: even the right password is not tried
        Assert.Equal(HttpStatusCode.TooManyRequests, (await anon.PostAsJsonAsync("/api/users/login", Login(login, password))).StatusCode);
    }

    [Fact]
    public async Task Me_needs_a_token()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.CreateClient().GetAsync("/api/users/me")).StatusCode);
        var (client, _, _, _) = await api.NewUserAsync();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/users/me")).StatusCode);
    }

    [Theory]
    [InlineData(UserRole.Learner, HttpStatusCode.Forbidden)]
    [InlineData(UserRole.Teacher, HttpStatusCode.Forbidden)]
    [InlineData(UserRole.Director, HttpStatusCode.Forbidden)]
    [InlineData(UserRole.Admin, HttpStatusCode.OK)]
    public async Task The_level_test_editor_is_for_the_admin_only(UserRole role, HttpStatusCode expected)
    {
        var (client, _, _, _) = await api.NewUserAsync(role);
        Assert.Equal(expected, (await client.GetAsync("/api/admin/cefr")).StatusCode);
    }

    [Fact]
    public async Task The_level_test_editor_without_a_token_is_401()
        => Assert.Equal(HttpStatusCode.Unauthorized, (await api.CreateClient().GetAsync("/api/admin/cefr")).StatusCode);

    // The check that opens a book plays "Build the phrase" over the previous book: only words with an example of two words or more come back.
    [Fact]
    public async Task The_words_of_a_book_can_be_asked_for_with_an_example_sentence_only()
    {
        var client = api.CreateClient();
        await client.GetAsync("/api/subjects/by-book/1");        // the book is loaded from the seed data on its first request

        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Jumbo.Api.Data.AppDbContext>();
        var ids = await db.Words.Where(w => w.LanguageId == 1 && db.Subjects.Any(s => s.SubjectId == w.SubjectId && s.BookId == 1)).OrderBy(w => w.WordId).Take(3).Select(w => w.WordId).ToListAsync();
        Assert.Equal(3, ids.Count);
        try
        {
            await db.Words.Where(w => w.WordId == ids[0]).ExecuteUpdateAsync(s => s.SetProperty(w => w.Example, "I like this book."));
            await db.Words.Where(w => w.WordId == ids[1]).ExecuteUpdateAsync(s => s.SetProperty(w => w.Example, "Book"));          // one word: not a phrase

            var words = await client.GetFromJsonAsync<List<Jumbo.Shared.Entities.Word>>("/api/words/by-book?bookNumber=1&languageId=1&count=60&withExample=true");
            Assert.Contains(words!, w => w.WordId == ids[0]);
            Assert.DoesNotContain(words!, w => w.WordId == ids[1]);
            Assert.All(words!, w => Assert.Contains(" ", w.Example ?? string.Empty));
        }
        finally
        {
            await db.Words.Where(w => ids.Contains(w.WordId)).ExecuteUpdateAsync(s => s.SetProperty(w => w.Example, (string?)null));
        }
    }

    [Fact]
    public async Task A_learner_can_delete_the_account_and_the_token_stops_working()
    {
        var (client, _, login, password) = await api.NewUserAsync();
        // holding the token is not enough: the password must be given too
        var refused = await client.PostAsJsonAsync("/api/users/me/delete", new DeleteAccountRequest { CurrentPassword = "not-the-password" });
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/users/me")).StatusCode);

        var response = await client.PostAsJsonAsync("/api/users/me/delete", new DeleteAccountRequest { CurrentPassword = password });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/users/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.CreateClient().PostAsJsonAsync("/api/users/login", Login(login, password))).StatusCode);
    }
}
