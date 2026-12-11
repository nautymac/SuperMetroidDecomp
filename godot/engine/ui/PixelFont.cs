using Engine.Content;
using Godot;

namespace Engine.Ui;

/// <summary>
/// A font of pictures: every character it has is one cell of a picture, all cells the same size, side by side in
/// one row in the order the font lists its characters. A space is a cell that shows nothing.
/// </summary>
/// <remarks>
/// <code>
/// { "picture": "text/fonts/small.png", "cell": { "width": 8, "height": 8 }, "characters": "ABCDEFG0123.,'!" }
/// </code>
/// A font may give "line_height", how far apart its lines lie, when that is not its cell's height.
/// </remarks>
public sealed class PixelFont
{
    private readonly string _file;
    private readonly Dictionary<char, int> _cells;

    private PixelFont(string file, Texture2D picture, Vector2I cell, int lineHeight, Dictionary<char, int> cells)
    {
        _file = file;
        Picture = picture;
        Cell = cell;
        LineHeight = lineHeight;
        _cells = cells;
    }

    /// <summary>The picture its characters are cells of.</summary>
    public Texture2D Picture { get; }

    /// <summary>The width and height of one character's cell, in pixels.</summary>
    public Vector2I Cell { get; }

    /// <summary>How far below one line the next begins, in pixels.</summary>
    public int LineHeight { get; }

    /// <summary>Reads the font in the data file at <paramref name="file"/>, a path within the assets tree.</summary>
    /// <exception cref="ContentException">The file is missing something, or its picture is not as wide as its characters need.</exception>
    public static PixelFont Read(ContentLibrary content, string file)
    {
        ArgumentNullException.ThrowIfNull(content);
        DataNode data = content.ReadData(file);
        var cell = new Vector2I(data.Get("cell").Int("width"), data.Get("cell").Int("height"));
        if (cell.X <= 0 || cell.Y <= 0)
            throw data.Get("cell").Problem("must be a positive number of pixels each way");
        string characters = data.Text("characters");
        var cells = new Dictionary<char, int>();
        for (int index = 0; index < characters.Length; index++)
        {
            if (!cells.TryAdd(characters[index], index))
                throw data.Get("characters").Problem($"lists the character \"{characters[index]}\" twice");
        }

        Texture2D picture = content.LoadTexture(data.Text("picture"));
        if (picture.GetWidth() < cell.X * characters.Length || picture.GetHeight() < cell.Y)
            throw data.Problem($"lists {characters.Length} characters of {cell.X} by {cell.Y}, which its picture is too small to hold");
        int lineHeight = data.Has("line_height") ? data.Int("line_height") : cell.Y;
        if (lineHeight <= 0)
            throw data.Get("line_height").Problem("must be a positive number of pixels");
        if (Supplement?.Invoke(cell) is { } more)
            picture = Supplemented(picture, cell, cells, more.Cells, more.Characters);
        return new PixelFont(file, picture, cell, lineHeight, cells);
    }

    /// <summary>
    /// Characters the game adds to every font of a cell's size, beyond the ones its pictures hold: given the size, a
    /// picture of white cells of that size side by side in one row and the characters they are, in that order; or
    /// none for a size it adds none to. Each is drawn in the colour of the font it is added to, and a character the
    /// font has already keeps its own cell. Asked as each font is read.
    /// </summary>
    public static Func<Vector2I, (Image Cells, string Characters)?>? Supplement { get; set; }

    /// <summary>
    /// <paramref name="picture"/> with <paramref name="more"/>'s cells laid after its own, each in the colour the
    /// picture draws most in, and <paramref name="cells"/> given those of <paramref name="characters"/> it lacks.
    /// </summary>
    private static Texture2D Supplemented(Texture2D picture, Vector2I cell, Dictionary<char, int> cells, Image more, string characters)
    {
        Image own = picture.GetImage();
        if (own.IsCompressed())
            own.Decompress();
        own.Convert(Image.Format.Rgba8);
        Color ink = InkOf(own);
        int first = (own.GetWidth() + cell.X - 1) / cell.X;
        int count = Math.Min(characters.Length, more.GetWidth() / cell.X);
        var whole = Image.CreateEmpty((first + count) * cell.X, Math.Max(own.GetHeight(), cell.Y), false, Image.Format.Rgba8);
        whole.BlitRect(own, new Rect2I(0, 0, own.GetWidth(), own.GetHeight()), Vector2I.Zero);
        for (int index = 0; index < count; index++)
        {
            if (!cells.TryAdd(characters[index], first + index))
                continue;
            for (int y = 0; y < cell.Y && y < more.GetHeight(); y++)
            {
                for (int x = 0; x < cell.X; x++)
                {
                    if (more.GetPixel(index * cell.X + x, y).A > 0.5f)
                        whole.SetPixel((first + index) * cell.X + x, y, ink);
                }
            }
        }

        return ImageTexture.CreateFromImage(whole);
    }

    /// <summary>The colour <paramref name="picture"/> draws most of its solid pixels in.</summary>
    private static Color InkOf(Image picture)
    {
        var counts = new Dictionary<Color, int>();
        for (int y = 0; y < picture.GetHeight(); y++)
        {
            for (int x = 0; x < picture.GetWidth(); x++)
            {
                Color colour = picture.GetPixel(x, y);
                if (colour.A > 0.5f)
                    counts[colour] = counts.GetValueOrDefault(colour) + 1;
            }
        }

        return counts.Count == 0 ? Colors.White : counts.MaxBy(count => count.Value).Key;
    }

    /// <summary>Whether the font can show <paramref name="character"/>: it has a cell for it, or it is a space.</summary>
    public bool Has(char character) => character == ' ' || _cells.ContainsKey(character);

    /// <summary>The part of the picture that is <paramref name="character"/>; null for a space, which shows nothing.</summary>
    /// <exception cref="ContentException">The font has no such character.</exception>
    public Rect2? RegionOf(char character)
    {
        if (character == ' ')
            return null;
        if (!_cells.TryGetValue(character, out int cell))
            throw new ContentException(_file, $"has no character \"{character}\" (U+{(int)character:X4}).");
        return new Rect2(cell * Cell.X, 0, Cell.X, Cell.Y);
    }
}
