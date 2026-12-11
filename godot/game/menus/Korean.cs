using Engine.Content;
using Godot;

namespace Game.Menus;

/// <summary>
/// The game in Korean, a language the cartridge never had: its words (the item messages, the intro's story, the
/// ending's lines and the warnings), its menus' words, and the lettering they are drawn in. Galmuri Mono 7 draws
/// every character the cartridge's letterings lack, in 8-pixel cells beside the cartridge's own (tools/korean-cells.py),
/// and every character the menus' small lettering lacks; Galmuri 14 every character their large lettering lacks, at
/// the 15 pixels it is drawn for, with strokes a pixel wide (Galmuri Mono 7 doubled would draw them two). All of it is
/// the game's own, under <c>game/fonts/korean</c>.
/// </summary>
public static class Korean
{
    /// <summary>The language's name, as LANGUAGE names it.</summary>
    public const string Language = "korean";

    private const string Folder = "res://game/fonts/korean/";

    /// <summary>The height of the cells the Korean characters are drawn in, and their width.</summary>
    private const int Cell = 8;

    private static Dictionary<string, string>? _menus;
    private static Image? _cells;
    private static string _characters = "";
    private static FontFile? _smallLettering;
    private static FontFile? _largeLettering;

    /// <summary>The smallest size a font is drawn at that Galmuri 14 draws its Korean characters for.</summary>
    private const int LargeSize = 16;

    /// <summary>The size Galmuri 14's pixels are drawn for, and it is always drawn at.</summary>
    private const int LargeDrawn = 15;

    /// <summary>Whether the menus' words are in Korean now: LANGUAGE is KOREAN.</summary>
    public static bool InUse { get; set; }

    /// <summary>The game's words in Korean, read as the assets' words in a language are.</summary>
    public static DataNode Words() => DataNode.Parse(Folder + "korean.json", Godot.FileAccess.GetFileAsString(Folder + "korean.json"));

    /// <summary>The menus' words <paramref name="words"/>, in capitals, in Korean; null for words it has none for.</summary>
    public static string? MenuWordsFor(string words)
    {
        _menus ??= DataNode.Parse(Folder + "korean_menus.json", Godot.FileAccess.GetFileAsString(Folder + "korean_menus.json"))
            .Entries().ToDictionary(entry => entry.Key, entry => entry.Value.AsText(), StringComparer.Ordinal);
        return _menus.GetValueOrDefault(words);
    }

    /// <summary>
    /// The menus' words <paramref name="words"/>, in capitals, in Korean as far as it has them: whole, or all but a
    /// last mark after a space (a row's <see cref="OptionsRow.OpensMark"/>); as they are otherwise.
    /// </summary>
    public static string MenuWordsOf(string words)
    {
        ArgumentNullException.ThrowIfNull(words);
        if (MenuWordsFor(words) is { } whole)
            return whole;
        int last = words.LastIndexOf(' ');
        return last > 0 && MenuWordsFor(words[..last]) is { } before ? before + words[last..] : words;
    }

    /// <summary>
    /// The Korean cells for a font whose cells are <paramref name="cell"/>: eight pixels across, and eight down or a
    /// whole multiple of it, each character in the middle of a cell as tall as the font's; none for a font of another width.
    /// </summary>
    public static (Image Cells, string Characters)? CellsFor(Vector2I cell)
    {
        if (cell.X != Cell || cell.Y < Cell || cell.Y % Cell != 0)
            return null;
        if (_cells is null)
        {
            Image read = GD.Load<Texture2D>(Folder + "cells.png").GetImage();
            if (read.IsCompressed())
                read.Decompress();
            read.Convert(Image.Format.Rgba8);
            _cells = read;
            _characters = DataNode.Parse(Folder + "cells.json", Godot.FileAccess.GetFileAsString(Folder + "cells.json")).Text("characters");
        }

        if (cell.Y == Cell)
            return (_cells, _characters);
        // A taller cell holds the character as drawn, in its middle: stretched, its strokes across would be twice as thick.
        var tall = Image.CreateEmpty(_cells.GetWidth(), cell.Y, false, Image.Format.Rgba8);
        tall.BlitRect(_cells, new Rect2I(0, 0, _cells.GetWidth(), Cell), new Vector2I(0, (cell.Y - Cell) / 2));
        return (tall, _characters);
    }

    /// <summary>
    /// Has <paramref name="font"/>, drawn at <paramref name="size"/>, draw the characters it lacks a pixel at a pixel:
    /// in Galmuri 14 when it is drawn as large as the menus' large lettering, otherwise in Galmuri Mono 7. Galmuri 14
    /// stands its lines on the font's own baseline, as high above it and as deep below: its taller ascent would lower
    /// every line it draws in three pixels below the lines it draws none of, the values beside them among them.
    /// </summary>
    public static void Letter(Font font, int size)
    {
        if (font is not FontFile file)
            return;
        FontFile lettering;
        if (size >= LargeSize)
        {
            lettering = _largeLettering ??= LoadLettering("Galmuri14.ttf", LargeDrawn);
            lettering.GetAscent(size);
            lettering.SetCacheAscent(0, LargeDrawn, file.GetAscent(size));
            lettering.SetCacheDescent(0, LargeDrawn, file.GetDescent(size));
        }
        else
        {
            lettering = _smallLettering ??= LoadLettering("GalmuriMono7.ttf", Cell);
        }

        if (file.Fallbacks.Contains(lettering))
            return;
        var fallbacks = new Godot.Collections.Array<Font>(file.Fallbacks) { lettering };
        file.Fallbacks = fallbacks;
    }

    /// <summary>The lettering in <paramref name="name"/>, always drawn at <paramref name="size"/>, the size its pixels are drawn for.</summary>
    private static FontFile LoadLettering(string name, int size)
    {
        FontFile lettering = GD.Load<FontFile>(Folder + name);
        lettering.Antialiasing = TextServer.FontAntialiasing.None;
        lettering.Hinting = TextServer.Hinting.None;
        lettering.SubpixelPositioning = TextServer.SubpixelPositioning.Disabled;
        lettering.GenerateMipmaps = false;
        lettering.FixedSize = size;
        lettering.FixedSizeScaleMode = TextServer.FixedSizeScaleMode.Disable;
        return lettering;
    }
}
