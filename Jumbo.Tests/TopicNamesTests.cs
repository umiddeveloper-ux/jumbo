using Jumbo.Shared;

namespace Jumbo.Tests;

// The names of the topics: Turkish for a Turkish interface and for a learner of Turkish, English otherwise.
public class TopicNamesTests
{
    private const string English = "Hello and Goodbye";
    private const string Turkish = "Merhaba ve Hoşça Kal";

    [Theory]
    [InlineData(2, 4, Turkish)]       // Russian interface, studies Turkish: the Turkish topic titles (this was the bug: English)
    [InlineData(3, 4, Turkish)]       // Uzbek interface, studies Turkish
    [InlineData(1, 4, Turkish)]
    [InlineData(4, 1, Turkish)]       // Turkish interface, studies English
    [InlineData(4, 4, Turkish)]
    [InlineData(1, 1, English)]       // everybody else keeps the English name
    [InlineData(2, 1, English)]
    [InlineData(3, 1, English)]
    public void A_topic_is_named_in_Turkish_for_a_Turkish_interface_or_a_learner_of_Turkish(int appLanguageId, int studyLanguageId, string expected)
        => Assert.Equal(expected, TopicNames.ForLearner(appLanguageId, studyLanguageId, 1, 1, English));

    [Theory]
    [InlineData("tr", 1, Turkish)]
    [InlineData("ru", 4, Turkish)]
    [InlineData("uz", 4, Turkish)]
    [InlineData("ru", 1, English)]
    [InlineData("en", 1, English)]
    public void The_app_asks_with_the_language_code(string appLanguageCode, int studyLanguageId, string expected)
        => Assert.Equal(expected, TopicNames.ForLearner(appLanguageCode, studyLanguageId, 1, 1, English));

    [Theory]
    [InlineData(0, 1)]
    [InlineData(11, 1)]
    [InlineData(1, 0)]
    [InlineData(1, 99)]
    public void A_topic_that_has_no_Turkish_name_keeps_the_English_one(int book, int sequence)
        => Assert.Equal(English, TopicNames.ForLearner(4, 4, book, sequence, English));

    [Fact]
    public void Every_topic_of_the_ten_books_has_a_Turkish_name()
    {
        for (var book = 1; book <= 10; book++)
            for (var sequence = 1; sequence <= 20; sequence++)
                Assert.NotEqual("x", TopicNames.ForLearner(2, 4, book, sequence, "x"));      // "x" is returned only when no Turkish name exists
    }
}
