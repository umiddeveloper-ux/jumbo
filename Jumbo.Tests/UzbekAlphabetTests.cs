using Jumbo.Shared;

namespace Jumbo.Tests;

// The new Uzbek alphabet: o‘ → ö, g‘ → ğ, sh → ş, ch → ç and nothing else.
public class UzbekAlphabetTests
{
    [Theory]
    [InlineData("O‘zbekiston", "Özbekiston")]
    [InlineData("ko‘rishamiz", "körişamiz")]
    [InlineData("tog‘", "toğ")]                                     // a word that ends in g‘
    [InlineData("o‘g‘il", "öğil")]
    [InlineData("Shanba", "Şanba")]
    [InlineData("SHANBA", "ŞANBA")]
    [InlineData("chiroyli", "çiroyli")]
    [InlineData("Chiroyli", "Çiroyli")]
    [InlineData("CHEKLOV", "ÇEKLOV")]
    [InlineData("O‘ZBEK", "ÖZBEK")]
    [InlineData("G‘alaba", "Ğalaba")]
    [InlineData("kechirasiz", "keçirasiz")]
    [InlineData("Lug‘at", "Luğat")]                                // the dictionary of the tab bar
    [InlineData("📖 Lug‘at", "📖 Luğat")]
    [InlineData("Salom! Men Tomman.", "Salom! Men Tomman.")]    // nothing to change
    public void The_letters_become_one_sign(string old, string expected) => Assert.Equal(expected, UzbekAlphabet.ToNew(old));

    [Theory]
    [InlineData("so'zlar", "sözlar")]                              // the plain apostrophe after o
    [InlineData("To'g'ri", "Töğri")]
    [InlineData("O`rganish", "Örganiş")]                           // the backtick of the language name
    [InlineData("go'zal", "gözal")]
    [InlineData("Oʻzbek", "Özbek")]
    public void Every_spelling_of_the_turned_comma_counts(string old, string expected) => Assert.Equal(expected, UzbekAlphabet.ToNew(old));

    [Theory]
    [InlineData("ma’lumot")]          // the tutuq after a vowel stays
    [InlineData("ba’zan")]
    [InlineData("Ma'lumotlar")]
    [InlineData("ma‘no")]
    [InlineData("e’lon")]
    public void The_tutuq_after_a_vowel_is_not_touched(string text) => Assert.Equal(text, UzbekAlphabet.ToNew(text));

    [Theory]
    [InlineData("yangi qalam xona")]                  // ng, q, x stay: only the four letters change
    [InlineData("jiyda, zamin, yo‘l")]
    public void Other_letters_stay(string text)
    {
        var converted = UzbekAlphabet.ToNew(text);
        Assert.DoesNotContain("ñ", converted);
        Assert.Equal(text.Replace("o‘", "ö"), converted);
    }

    [Theory]
    [InlineData("<a href=\"/privacy?lang=uz\">Shaxsiy</a>", "<a href=\"/privacy?lang=uz\">Şaxsiy</a>")]     // the tag is kept, the text is converted
    [InlineData("<strong>Choy</strong> <b>sho‘rva</b>", "<strong>Çoy</strong> <b>şörva</b>")]
    [InlineData("Bu yerda {0} ta so‘z va {1} ta jumla", "Bu yerda {0} ta söz va {1} ta jumla")]
    [InlineData("Ochish: https://jumbo.uz/choose?x=sh", "Oçiş: https://jumbo.uz/choose?x=sh")]
    [InlineData("Yozing: shikoyat@jumbo.uz", "Yozing: shikoyat@jumbo.uz")]
    [InlineData("Chrome brauzerida ochiladi", "Chrome brauzerida oçiladi")]                                    // a foreign name is kept
    [InlineData("&nbsp;Shu", "&nbsp;Şu")]
    public void What_is_not_uzbek_text_is_left_alone(string old, string expected) => Assert.Equal(expected, UzbekAlphabet.ToNew(old));

    [Fact]
    public void Empty_and_null_are_safe()
    {
        Assert.Equal(string.Empty, UzbekAlphabet.ToNew(null));
        Assert.Equal(string.Empty, UzbekAlphabet.ToNew(string.Empty));
        Assert.Equal("   ", UzbekAlphabet.ToNew("   "));
    }

    [Fact]
    public void Converting_twice_changes_nothing_more()
    {
        const string text = "O‘zbekcha: shirin chiroyli to‘g‘ri so‘z";
        var once = UzbekAlphabet.ToNew(text);
        Assert.Equal(once, UzbekAlphabet.ToNew(once));
    }

    [Fact]
    public void Old_letters_are_found()
    {
        Assert.True(UzbekAlphabet.HasOldLetters("shirin"));
        Assert.True(UzbekAlphabet.HasOldLetters("o‘rdak"));
        Assert.False(UzbekAlphabet.HasOldLetters("şirin"));
        Assert.False(UzbekAlphabet.HasOldLetters("salom"));
        Assert.False(UzbekAlphabet.HasOldLetters(null));
    }

    // The 3000 words and examples of the ten books: after the conversion no old digraph and no oʻ/gʻ stays.
    [Fact]
    public void The_books_have_no_old_letters_left_after_the_conversion()
    {
        var dir = Path.Combine(FindRoot(), "Jumbo.Api", "SeedData", "Books");
        var files = Directory.GetFiles(dir, "book_*.json").Where(f => !f.Contains("_tr")).ToList();
        if (files.Count == 0) return;                       // the book files are not on every machine (they are big)

        var checkedTexts = 0;
        foreach (var file in files)
        {
            using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(file));
            foreach (var w in doc.RootElement.GetProperty("words").EnumerateArray())
                foreach (var key in new[] { "uz", "example_uz" })
                {
                    if (!w.TryGetProperty(key, out var p) || p.GetString() is not { Length: > 0 } text) continue;
                    var converted = UzbekAlphabet.ToNew(text);
                    checkedTexts++;
                    Assert.DoesNotContain("o‘", converted);
                    Assert.DoesNotContain("g‘", converted);
                    Assert.DoesNotMatch("(?i)sh|ch", converted);
                }
        }
        Assert.True(checkedTexts > 1000);
    }

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "Jumbo.Api", "SeedData"))) dir = dir.Parent;
        return dir?.FullName ?? AppContext.BaseDirectory;
    }
}

// The language next to the old Uzbek: where the clients and the bot treat it.
public class UzbekNewLanguageTests
{
    [Fact]
    public void The_new_alphabet_is_language_5_and_counts_as_uzbek()
    {
        Assert.Equal(5, Languages.UzbekNew);
        Assert.True(Languages.IsUzbek(3));
        Assert.True(Languages.IsUzbek(5));
        Assert.False(Languages.IsUzbek(4));
        Assert.Equal("uzn", Languages.Code(5));
        Assert.Equal(5, Languages.Id("uzn"));
        Assert.Equal(3, Languages.Id("uz"));
        Assert.Equal(1, Languages.Id("nonsense"));
    }

    [Fact]
    public void The_voice_and_the_videos_of_the_new_alphabet_are_the_uzbek_ones()
    {
        Assert.Equal(SpeechLanguages.Code(3), SpeechLanguages.Code(5));
        Assert.Equal(SpeechLanguages.Prefix(3), SpeechLanguages.Prefix(5));
        Assert.Equal("uz", TopicVideoPaths.LanguageCode(5));
    }

    [Fact]
    public void The_numbers_of_book_zero_are_written_in_the_new_alphabet()
    {
        var old = BookZeroData.NumberTranslation(6, 3)!;
        var converted = BookZeroData.NumberTranslation(6, 5)!;
        Assert.Equal(UzbekAlphabet.ToNew(old), converted);
        Assert.DoesNotContain("sh", converted);
    }

    [Fact]
    public void The_bot_speaks_the_new_alphabet_but_names_of_people_and_schools_stay_as_written()
    {
        var old = Jumbo.Api.Services.Telegram.TelegramTexts.Get("uz", "connected", "Shahar maktabi");
        var text = Jumbo.Api.Services.Telegram.TelegramTexts.Get("uzn", "connected", "Shahar maktabi");
        Assert.Contains("Shahar maktabi", text);                                     // the school keeps its own spelling
        Assert.Contains(UzbekAlphabet.ToNew("ta'lim muassasasi ulandi"), text);       // the sentence around it is converted
        Assert.NotEqual(old, text);
    }
}
