using Engine.Tests;
using Game.Menus;
using Godot;

namespace Game.Tests;

/// <summary>Korean: every word of it can be drawn, and its words name what the assets' English words name.</summary>
public sealed class KoreanChecks
{
    /// <summary>
    /// Every character the Korean words and menu words use has a cell of its own among the Korean cells, which
    /// tools/korean-cells.py makes again whenever the words change: a character with none would stop the game the first
    /// time a lettering without it drew it.
    /// </summary>
    [Check]
    public void EveryCharacterOfTheKoreanWordsHasACell()
    {
        (Image _, string characters) = Korean.CellsFor(new Vector2I(8, 8)) ?? throw new CheckFailedException("there are no Korean cells for 8 by 8 letterings");
        var drawn = new HashSet<char>(characters);
        string words = string.Concat(Korean.Words().Entries().Select(entry => entry.Value.AsText()));
        foreach (char character in words.Where(character => !char.IsWhiteSpace(character) && character is not '{' and not '}'))
            Expect.True(drawn.Contains(character), $"the Korean words' \"{character}\" has no cell");
        Expect.True(Korean.MenuWordsOf("FILTER >") == "필터 >", "a row that opens a page is not named in Korean");
        Expect.Equal(16, Korean.CellsFor(new Vector2I(8, 16))!.Value.Cells.GetHeight());
        Expect.True(Korean.CellsFor(new Vector2I(16, 16)) is null, "a 16-pixel-wide lettering is given 8-pixel cells");
    }

    /// <summary>The Korean words name every word the assets' English words name, and nothing else.</summary>
    [Check]
    public void TheKoreanWordsNameWhatTheEnglishWordsName()
    {
        var korean = Korean.Words().Entries().Select(entry => entry.Key).ToHashSet();
        string english = Godot.FileAccess.GetFileAsString("res://assets/text/english.json");
        if (english.Length == 0)
            return;
        var names = System.Text.Json.JsonDocument.Parse(english).RootElement.EnumerateObject().Select(property => property.Name).ToHashSet();
        Expect.True(names.SetEquals(korean), $"Korean names {string.Join(", ", korean.Except(names))} and lacks {string.Join(", ", names.Except(korean))}");
    }
}
