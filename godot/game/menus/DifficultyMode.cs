using Engine.Actors.Components;
using Engine.Content;
using Engine.Core;
using Engine.Input;
using Engine.Ui;
using Game.Cinematics;
using Game.Settings;
using Godot;

namespace Game.Menus;

/// <summary>
/// The page a new game opens on, before its opening (#3038): DIFFICULTY, with NORMAL and HARD, in the look of the Godot
/// game's own menus (<see cref="OptionsMenuLook"/>). Up and down move between the two; confirm, or Start, chooses one,
/// and the opening follows, the game it begins kept on that difficulty with its file for the whole of it
/// (<see cref="HardModeRules"/>). Beneath the choices, a few lines in the small lettering say what the difficulty the cursor
/// is on is, and change as it moves (#4649). Cancel goes back to the options the game was started from. It fades in and out as the
/// options do. Under TAS SYNC no new game opens on it, as none does on the cartridge
/// (<see cref="SuperMetroid.CreateModeForNewGame"/>).
/// </summary>
public partial class DifficultyMode : GameMode
{
    /// <summary>The rows, top to bottom.</summary>
    private static readonly string[] Choices = ["NORMAL", "HARD"];

    private const int HardRow = 1;

    /// <summary>What each difficulty is, row by row, a line at a time.</summary>
    private static readonly string[][] Descriptions =
    [
        ["THE ORIGINAL DIFFICULTY"],
        ["DOUBLE DAMAGE TO SAMUS", "LAVA AND ACID HURT MORE", "HALF DAMAGE FROM HER WEAPONS", "NO ENERGY DROPS", "HALF MISSILE DROPS", "SAVE STATIONS REFILL ALL"],
    ];

    /// <summary>Where the description's first line stands, and how far apart its lines are.</summary>
    private const int DescriptionY = 104, DescriptionStep = 12;

    private readonly List<Label> _description = [];
    private ScreenLayer? _layer;

    private DataNode? _data;
    private CinematicSprite? _cursor;
    private MenuRows? _rows;
    private ScreenFade? _fade;
    private Func<GameMode>? _afterFade;
    private int _row;

    /// <inheritdoc/>
    protected override void Enter()
    {
        DataNode data = _data = Session.Content.ReadData(OptionsMenuLook.DataFile);
        (ScreenLayer layer, CinematicSprite cursor, _) = OptionsMenuLook.Lay(this, Session, data, depth: 10);
        _cursor = cursor;
        _layer = layer;
        // Its heading wrapped in the cartridge's frame over its choices in the large white lettering, as the options' (#4458).
        layer.AddChild(OptionsMenuLook.Heading(Session, data, "DIFFICULTY", 0, OptionsMenuLook.ScreenWidth));
        _rows = new MenuRows([.. Choices.Select(choice => new MenuRows.Row(choice))], OptionsMenuLook.NameX, values: null);
        layer.AddChild(_rows);

        PlaceCursor();
        _fade = new ScreenFade { Name = "Fade", Layer = 20, Levels = data.Int("fade_levels") };
        AddChild(_fade);
        _fade.FadeIn(_fade.Levels);
    }

    /// <inheritdoc/>
    public override GameMode Step(GameInput input)
    {
        (_cursor ?? throw NotShown()).Step();
        ScreenFade fade = _fade ?? throw NotShown();
        if (!fade.IsDone)
        {
            fade.Step();
            if (!fade.IsDone || _afterFade is not { } then)
                return this;
            _afterFade = null;
            return then();
        }

        // Cancel goes back to the choice of saved game, the cartridge's options not stopped at on the way (#4460).
        if (input.WasPressed(GameAction.Cancel))
        {
            Sound("select_sound");
            FadeOutTo(static () => new FileSelectMode());
            return this;
        }

        // Up wins when both are pressed, as in the options.
        int move = input.WasPressed(GameAction.MenuUp) ? Choices.Length - 1 : input.WasPressed(GameAction.MenuDown) ? 1 : 0;
        if (move != 0)
        {
            _row = (_row + move) % Choices.Length;
            Sound("move_sound");
            PlaceCursor();
            return this;
        }

        if (!input.WasPressed(GameAction.Confirm) && !input.WasPressed(GameAction.Pause))
            return this;
        Sound("select_sound");
        // The new game's layer begins as chosen for it on the file select, with the difficulty.
        var layer = new Dictionary<string, string>(Session.GameLayer);
        PlayerSettings.HardMode.Set(layer, _row == HardRow);
        FadeOutTo(() => new Intro(layer));
        return this;
    }

    private void FadeOutTo(Func<GameMode> then)
    {
        ScreenFade fade = _fade ?? throw NotShown();
        fade.FadeOut(fade.Levels);
        _afterFade = then;
    }

    private void PlaceCursor()
    {
        CinematicSprite cursor = _cursor ?? throw NotShown();
        cursor.Place = (_rows ?? throw NotShown()).Choose(_row);
        cursor.ShowPlace();
        Describe();
    }

    /// <summary>Writes beneath the choices what the difficulty the cursor is on is, each line in the middle of the screen.</summary>
    private void Describe()
    {
        ScreenLayer layer = _layer ?? throw NotShown();
        foreach (Label line in _description)
            line.QueueFree();
        _description.Clear();
        string[] lines = Descriptions[_row];
        for (int at = 0; at < lines.Length; at++)
        {
            int x = (OptionsMenuLook.ScreenWidth - OptionsMenuLook.WidthOf(lines[at], OptionsMenuLook.Lettering.Small)) / 2;
            Label line = OptionsMenuLook.Words($"Description{at}", lines[at], OptionsMenuLook.Lettering.Small, x, DescriptionY + at * DescriptionStep);
            layer.AddChild(line);
            _description.Add(line);
        }
    }

    private void Sound(string name) => Session.Sounds.Request((_data ?? throw NotShown()).Text(name), channel: "menu");

    private static InvalidOperationException NotShown() => new("The page of difficulties has not been shown.");
}
