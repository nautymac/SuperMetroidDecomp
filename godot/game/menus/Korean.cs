using Engine.Content;
using Godot;

namespace Game.Menus;

/// <summary>
/// The game in Korean, a language the cartridge never had: its words (the item messages, the intro's story, the
/// ending's lines and the warnings), its menus' words, and the lettering they are drawn in. Galmuri Mono 7 draws
/// every character the cartridge's letterings lack, in 8-pixel cells beside the cartridge's own (tools/korean-cells.py),
/// and every character the menus' fonts lack. All of it is the game's own, under <c>game/fonts/korean</c>.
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
    private static FontFile? _lettering;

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
    /// whole multiple of it, each drawn as tall as the font's cells; none for a font of another width.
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
        var tall = (Image)_cells.Duplicate();
        tall.Resize(tall.GetWidth(), cell.Y, Image.Interpolation.Nearest);
        return (tall, _characters);
    }

    /// <summary>Has <paramref name="font"/> draw the characters it lacks in Galmuri Mono 7, a pixel at a pixel.</summary>
    public static void Letter(Font font)
    {
        if (font is not FontFile file)
            return;
        _lettering ??= LoadLettering();
        if (file.Fallbacks.Contains(_lettering))
            return;
        var fallbacks = new Godot.Collections.Array<Font>(file.Fallbacks) { _lettering };
        file.Fallbacks = fallbacks;
    }

    private static FontFile LoadLettering()
    {
        FontFile lettering = GD.Load<FontFile>(Folder + "GalmuriMono7.ttf");
        lettering.Antialiasing = TextServer.FontAntialiasing.None;
        lettering.Hinting = TextServer.Hinting.None;
        lettering.SubpixelPositioning = TextServer.SubpixelPositioning.Disabled;
        lettering.GenerateMipmaps = false;
        return lettering;
    }
}
