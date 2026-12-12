namespace Jumbo.Shared;

/// <summary>
/// The avatar frames of the books (frame-NN.svg, made by tools/gen-book-frames.mjs from the drawn frames). The clear middle of a frame is the avatar; the wings and the laurel
/// stand out over it, so the square of a file is wider than the box of the avatar: the file is <see cref="Scale"/> times as wide as the box and is drawn round the same centre.
/// The plain rings (ring-NN.svg) always have the size of the box.
/// </summary>
public static class FrameGeometry
{
    public const int Books = 14;

    // by book 1..14 (the values printed by tools/gen-book-frames.mjs)
    private static readonly double[] Scales = [1.14, 1.14, 1.18, 1.26, 1.36, 1.3, 1.34, 1.56, 1.56, 1.52, 1.44, 1.56, 1.84, 2];

    /// <summary>How many times wider than the box of the avatar the file frame-NN.svg is (books above 14 use the last one).</summary>
    public static double Scale(int book) => Scales[Math.Clamp(book, 1, Books) - 1];
}
