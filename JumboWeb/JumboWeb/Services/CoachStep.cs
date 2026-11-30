namespace JumboWeb.Services;

/// <summary>One spotlight of a set of hints (see wwwroot/coach.js): the element(s) to light and the text key (Hint_...) of the bubble.</summary>
/// <param name="Selector">CSS selector; all the visible matches are lit together.</param>
/// <param name="TextKey">Resource key of the text.</param>
/// <param name="First">Light only the first match (e.g. the first topic of the snake).</param>
/// <param name="Until">Selector of an element whose appearance ends this step by itself.</param>
/// <param name="Wait">The step stays hidden until its element exists (the cards of "Remember the order" come after the words).</param>
public record CoachStep(string Selector, string TextKey, bool First = false, string? Until = null, bool Wait = false);
