using System.Text.RegularExpressions;
using Jumbo.Shared;

namespace Jumbo.Tests;

// The avatar frames of the books: the table of FrameGeometry must match the files made by tools/gen-book-frames.mjs (the file is Scale times as wide as the box of the avatar).
public class FrameGeometryTests
{
    private static string Root()
    {
        var root = AppContext.BaseDirectory;
        while (root is not null && !Directory.Exists(Path.Combine(root, "JumboWeb"))) root = Path.GetDirectoryName(root);
        return root ?? throw new DirectoryNotFoundException("the solution folder");
    }

    [Theory]
    [InlineData("JumboWeb/JumboWeb/wwwroot/frames")]
    [InlineData("Jumbo/Resources/Raw/frames")]
    public void The_scale_of_every_frame_matches_its_file(string folder)
    {
        for (var book = 1; book <= FrameGeometry.Books; book++)
        {
            var frame = File.ReadAllText(Path.Combine(Root(), folder, $"frame-{book:00}.svg"));
            var width = double.Parse(Regex.Match(frame, "viewBox=\"0 0 ([0-9.]+) ").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
            Assert.Equal(FrameGeometry.Scale(book), width / 200, 2);

            // the plain ring is always the size of the box
            var ring = File.ReadAllText(Path.Combine(Root(), folder, $"ring-{book:00}.svg"));
            Assert.Contains("viewBox=\"0 0 200 200\"", ring);
        }
    }

    [Theory]
    [InlineData(0, 1.14)]
    [InlineData(1, 1.14)]
    [InlineData(14, 2.0)]
    [InlineData(99, 2.0)]        // the books above 14 use the last frame
    public void Books_outside_the_range_use_the_nearest_frame(int book, double scale) => Assert.Equal(scale, FrameGeometry.Scale(book));
}
