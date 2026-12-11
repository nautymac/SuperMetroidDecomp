using Engine.Actors.Components;
using Engine.Content;
using Engine.Core;
using Engine.Shared;
using Engine.Ui;
using Godot;

namespace Game.Menus;

/// <summary>
/// The look of the Godot game's own menus, the options menu (<see cref="OptionsMenuMode"/>) and the page of
/// difficulties (<see cref="DifficultyMode"/>): the options' backdrop, background and cursor, a heading wrapped in the
/// cartridge's heading frame, and words in the cartridge's white lettering, large and small, drawn as text in fonts made of
/// it (<c>game/fonts/</c>, credited in <c>CREDITS.md</c>), with its shadow.
/// </summary>
public static class OptionsMenuLook
{
    /// <summary>The data file of the options, whose background, cursor, fades and sounds these menus use.</summary>
    public const string DataFile = "menus/options.json";

    /// <summary>The two sizes of the menus' white lettering, as the cartridge's file select has them.</summary>
    public enum Lettering
    {
        /// <summary>A page's main entries, as the file select's SAMUS DATA: a character 8 pixels by 16.</summary>
        Large,

        /// <summary>An entry's sub-items, as the file select's DATA CLEAR: a character 8 pixels by 8.</summary>
        Small,
    }

    /// <summary>How wide a character of either lettering is.</summary>
    public const int CellWidth = 8;

    /// <summary>The standard screen's width, which the menus are laid out on, and where the names of a page's rows stand across.</summary>
    public const int ScreenWidth = 256, NameX = 56;

    /// <summary>
    /// How far a heading's words stand in from either end of their frame, and below its top, as the cartridge's own pages
    /// wrap theirs; and how far in from its edges the frame's corners reach.
    /// </summary>
    private const int HeadingPadding = 16, HeadingY = 8, FrameCorner = 8;

    private static readonly LabelSettings LargeLettering = GD.Load<LabelSettings>("res://game/menus/lettering_large.tres");
    private static readonly LabelSettings SmallLettering = GD.Load<LabelSettings>("res://game/menus/lettering_small.tres");

    /// <summary>Both letterings draw the characters the cartridge's lack, Korean's among them, in Galmuri Mono 7.</summary>
    static OptionsMenuLook()
    {
        Korean.Letter(LargeLettering.Font, LargeLettering.FontSize);
        Korean.Letter(SmallLettering.Font, SmallLettering.FontSize);
    }

    /// <summary>
    /// How many pixels across <paramref name="words"/> take in <paramref name="lettering"/>, on the grid of the
    /// characters: a cell for each of the cartridge's characters, and as many as a character drawn wider needs.
    /// </summary>
    public static int WidthOf(string words, Lettering lettering)
    {
        LabelSettings settings = lettering == Lettering.Large ? LargeLettering : SmallLettering;
        int width = 0;
        foreach (char character in Shown(settings.Font, words))
        {
            width += character < 0x80 ? CellWidth
                : Math.Max(1, (int)Math.Ceiling(settings.Font.GetCharSize(character, settings.FontSize).X / CellWidth)) * CellWidth;
        }

        return width;
    }

    /// <summary>
    /// <paramref name="words"/> broken into lines of no more than <paramref name="most"/> characters, between words; a
    /// word longer than a line has a line to itself.
    /// </summary>
    public static IReadOnlyList<string> Wrapped(string words, int most)
    {
        ArgumentNullException.ThrowIfNull(words);
        var lines = new List<string>();
        foreach (string word in words.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (lines.Count > 0 && lines[^1].Length + 1 + word.Length <= most)
                lines[^1] += " " + word;
            else
                lines.Add(word);
        }

        return lines;
    }

    /// <summary>How tall a character of <paramref name="lettering"/> is.</summary>
    public static int CellHeight(Lettering lettering) => lettering == Lettering.Large ? 16 : 8;

    /// <summary>
    /// Words in <paramref name="lettering"/>, the corner of their first character's cell at (<paramref name="x"/>,
    /// <paramref name="y"/>): the large font's letters stand two rows into their cell, as the cartridge draws them, and
    /// its line begins at its letters' tops.
    /// </summary>
    public static Label Words(string name, string words, Lettering lettering, int x, int y)
    {
        LabelSettings settings = lettering == Lettering.Large ? LargeLettering : SmallLettering;
        return new Label
        {
            Name = name, Text = Shown(settings.Font, words), LabelSettings = settings, MouseFilter = Control.MouseFilterEnum.Ignore,
            Position = PlaceOf(lettering, x, y),
        };
    }

    /// <summary>
    /// Words in the small lettering in one colour, <paramref name="colour"/>, without its shadow, as words lettered on a
    /// field are, the corner of their first character's cell at (<paramref name="x"/>, <paramref name="y"/>).
    /// </summary>
    public static Label Lettered(string name, string words, Color colour, int x, int y) => new()
    {
        Name = name, Text = Shown(SmallLettering.Font, words), MouseFilter = Control.MouseFilterEnum.Ignore, Position = PlaceOf(Lettering.Small, x, y),
        LabelSettings = new LabelSettings { Font = SmallLettering.Font, FontSize = SmallLettering.FontSize, FontColor = colour },
    };

    /// <summary>Where words in <paramref name="lettering"/> stand, the corner of their first character's cell at (<paramref name="x"/>, <paramref name="y"/>).</summary>
    public static Vector2 PlaceOf(Lettering lettering, int x, int y) => new(x, y + (lettering == Lettering.Large ? 2 : 0));

    /// <summary>Writes <paramref name="words"/> in place of what <paramref name="label"/>, made by <see cref="Words"/>, says.</summary>
    public static void Rewrite(Label label, string words)
    {
        ArgumentNullException.ThrowIfNull(label);
        label.Text = Shown(label.LabelSettings.Font, words);
    }

    /// <summary>
    /// A page's heading, in the large lettering wrapped in the cartridge's heading frame (<c>heading_frame</c> of the
    /// options' data) drawn as wide as the words need, at the screen's top and in the middle of the stretch
    /// <paramref name="width"/> wide from <paramref name="left"/>, on the grid of the characters.
    /// </summary>
    public static Control Heading(GameSession session, DataNode data, string words, int left, int width)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(words);
        Texture2D frame = session.Content.LoadTexture(data.Text("heading_frame"));
        int frameWidth = WidthOf(words, Lettering.Large) + 2 * HeadingPadding;
        var heading = new Control
        {
            Name = "Heading", MouseFilter = Control.MouseFilterEnum.Ignore,
            Position = new Vector2(left + (width - frameWidth) / 2 / CellWidth * CellWidth, 0),
        };
        heading.AddChild(new NinePatchRect
        {
            Name = "Frame", Texture = frame, TextureFilter = CanvasItem.TextureFilterEnum.Nearest, MouseFilter = Control.MouseFilterEnum.Ignore,
            PatchMarginLeft = FrameCorner, PatchMarginTop = FrameCorner, PatchMarginRight = FrameCorner, PatchMarginBottom = FrameCorner,
            Size = new Vector2(frameWidth, frame.GetHeight()),
        });
        heading.AddChild(Words("Words", words, Lettering.Large, HeadingPadding, HeadingY));
        return heading;
    }

    /// <summary>
    /// Words as <paramref name="font"/> can show them: in capitals, in Korean where the game is (<see cref="Korean"/>),
    /// with a space for each character it has not.
    /// </summary>
    private static string Shown(Font font, string words)
    {
        ArgumentNullException.ThrowIfNull(words);
        string capitals = words.ToUpperInvariant();
        if (Korean.InUse)
            capitals = Korean.MenuWordsOf(capitals);
        return string.Concat(capitals.Select(character => character == ' ' || font.HasChar(character) ? character : ' '));
    }

    /// <summary>
    /// Lays the menus' screen over <paramref name="owner"/>, at <paramref name="depth"/> among the screen's layers: the
    /// options' backdrop and background, within a backing that can be hidden as a whole, and their cursor, which it
    /// gives back with the layer and the backing.
    /// </summary>
    public static (ScreenLayer Layer, CinematicSprite Cursor, Node2D Backing) Lay(Node owner, GameSession session, DataNode data, int depth)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(data);
        var layer = new ScreenLayer { Name = "Screen", Layer = depth };
        owner.AddChild(layer);
        var backing = new Node2D { Name = "Backing" };
        layer.AddChild(backing);
        backing.AddChild(new ScreenCover { Name = "Backdrop", Color = new Color(data.Text("backdrop")) });
        backing.AddChild(new WidePicture
        {
            Name = "Background", Centered = false, Texture = session.Content.LoadTexture(data.Text("background")),
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest, RepeatedBeyond = SidesBeyond.Left | SidesBeyond.Right,
            RepeatedWidth = data.Int("background_stars_width"),
        });
        CinematicSprite cursor = CinematicSprite.Of(session.Content, TimelineSet.ReadFrom(data).Get("cursor"), PixelPosition.Origin);
        cursor.Name = "Cursor";
        layer.AddChild(cursor);
        return (layer, cursor, backing);
    }
}
