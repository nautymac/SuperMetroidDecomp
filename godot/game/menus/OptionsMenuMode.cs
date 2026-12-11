using Engine.Content;
using Engine.Core;
using Engine.Input;
using Engine.Ui;
using Game.Assists;
using Game.Data;
using Game.Filters;
using Game.Settings;
using Game.Sprites;

namespace Game.Menus;

/// <summary>
/// The Godot game's own options menu: a page for each kind of setting (graphics, controls, gameplay, audio, text),
/// each a row for each setting with what it is now set to. The tester's debug settings are a page of their own, listed
/// nowhere: item select on the pause screen opens it alone (<see cref="DebugOver"/>, #4572). It is come to from the home
/// screen, where what is set is the home layer of the settings that every new game starts from, and over the paused
/// game, where what is set is that game's own layer, which overrides the home layer for it alone and is kept with its save
/// as the menu is left, so that going back to the save keeps it (<see cref="LayeredSettings"/>, #4506). Up and down move
/// between the rows; left, right and confirm change a setting, confirm opens a page; cancel goes back a page, and from the
/// first leaves, as confirm does on the row a page is left by. Over the paused game, pause and item select leave at once.
/// What a page holds and what the presses do are the menu's; how it shows is its look's (<see cref="IOptionsLook"/>). At
/// home, and over play that is not the pause screen, its first page lists the others, drawn as lists in the look of the
/// game's own menus (<see cref="ListedOptionsLook"/>), with a picture of the game kept beneath it at home
/// (<see cref="GraphicsPreview"/>), which the Graphics page shows over the whole display, playing and changing as its rows
/// change (#4293, #4453), with blasts going off while 3D EFFECTS is chosen (#4452). As a page of the pause screen its first
/// page holds every setting, a group for each kind, drawn as a page of the pause screen (<see cref="PauseOptionsLook"/>,
/// #4692). Nothing of it is the cartridge's.
/// </summary>
public partial class OptionsMenuMode : GameMode
{
    /// <summary>The first page's heading where it lists the others.</summary>
    private const string OptionsHeading = "OPTIONS";

    /// <summary>The first page's heading as a page of the pause screen, which holds every setting.</summary>
    private const string ConfigurationHeading = "CONFIGURATION";

    /// <summary>The heading of the tester's debug page, which is shown alone or not at all.</summary>
    private const string DebugPage = "DEBUG";

    /// <summary>
    /// The groups of the first page as a page of the pause screen, in order: the tall GAMEPLAY last, so that on a wide
    /// screen the others stand in one column and it in the next.
    /// </summary>
    private static readonly string[] ConfigurationGroups = ["GRAPHICS", "CONTROLS", "AUDIO", "TEXT", "GAMEPLAY"];

    /// <summary>
    /// The warning at the foot of the first page at home (#4646): what is set there is the home layer, which every new
    /// game starts from.
    /// </summary>
    private const string HomeWarning = "DEFAULTS FOR ALL NEW SAVE FILES";

    /// <summary>The first page's row over play that leaves the game for the title.</summary>
    private const string QuitToTitle = "QUIT TO TITLE";

    /// <summary>
    /// The names, in the game's words, of the REDUX page's heading, which its row on the Gameplay page opens, and of its
    /// rows: Super Metroid Redux's physics (#4291), its Heavy Physics (#4820) and its cooldowns (#4819).
    /// </summary>
    private const string ReduxWords = "options_redux", ReduxPhysicsWords = "options_redux_physics",
        ReduxWeightWords = "options_redux_weight", ReduxCooldownWords = "options_redux_cooldown";

    /// <summary>Where a list of the Mapping page's rows stands its buttons across, clear of its longest row.</summary>
    private const int MappingValueX = 200;

    /// <summary>Where a list of a page with long names and short settings stands its settings across, clear of its longest row.</summary>
    private const int WideValueX = 216;

    /// <summary>
    /// Where the Controls page's list stands its settings across: clear of BACKGROUND INPUT, which ends where the other
    /// pages' settings begin, with its longest setting, CLASSIC, ending at the screen's edge.
    /// </summary>
    private const int ControlsValueX = 200;

    /// <summary>Where a list of the Filter page's rows stands its settings across, and how many letters of them fit on the screen.</summary>
    private const int FilterValueX = 112, FilterValueLetters = 17;

    /// <summary>How many minutes one step of the ending's time is, and the most it can be set to.</summary>
    private const int EndingStep = 60, EndingMost = 99 * 60;

    private readonly GameMode? _over;
    private readonly GraphicsPreview? _preview;
    private readonly string _room;
    private Dictionary<string, string> _writes = [];
    private OptionsPage[] _pages = [];
    private DataNode? _data;
    private IOptionsLook? _look;
    private ScreenFade? _fade;
    private Func<GameMode?>? _afterFade;

    /// <summary>The page shown, by its place among the pages; the first, at 0, is the one every other is opened under.</summary>
    private int _page;
    private int _row;

    /// <summary>The button mapping the Mapping page binds by, made as the menu is come to.</summary>
    private ButtonMapping? _mapping;

    /// <summary>What a Mapping row shows while it waits for its button.</summary>
    private const string Waiting = "...";

    /// <summary>The action of the Mapping row confirmed, whose button is the next pressed; null while no row waits for one.</summary>
    private GameAction? _binding;

    /// <summary>What the Advanced page says until CONTINUE is chosen, the owner's (#4753).</summary>
    private const string AdvancedNotice = "CONTINUING WILL CREATE A CUSTOM CONTROLLER MAPPING FOR CONTROLLERS THAT REPORT INCORRECTLY.";

    /// <summary>The layout being made for a controller from the Advanced page; null while none is.</summary>
    private ControllerSetup? _setup;

    /// <summary>The folder of presets the Filter page shows, "" for the filters folder itself; null until it is first shown.</summary>
    private string? _filterFolder;
    private bool _grantedAtEntry;

    /// <summary>The import of a sprite sheet under way, and the name of the sprite it makes; null while none is (#4757).</summary>
    private (System.Threading.Tasks.Task Making, string Name)? _import;

    /// <summary>Why the last import of a sprite sheet failed; null while none has.</summary>
    private string? _importFailure;

    /// <summary>Whether a setting of the window was changed, which over play keeps the options as they are at home.</summary>
    private bool _windowChanged;

    private OptionsMenuMode(GameMode? over, GraphicsPreview? preview, string room, bool debugOnly = false)
    {
        _debugOnly = debugOnly;
        _over = over;
        _preview = preview;
        _room = room;
    }

    /// <summary>
    /// The menu come to from the home screen, setting the home layer, and going back to the home screen; with the
    /// picture of the game its Graphics page shows kept beneath it.
    /// </summary>
    public static OptionsMenuMode AtHome() => new(over: null, new GraphicsPreview(), room: "");

    /// <summary>
    /// The menu laid over <paramref name="over"/>, a mode of the game being played, which it hands back to, setting that
    /// game's layer. The debug page names under its heading the room being played, by the scene it is made from
    /// (<paramref name="roomScene"/>), so that a tester can report where; a room made from no scene is not named.
    /// </summary>
    public static OptionsMenuMode Over(GameMode over, string roomScene)
    {
        ArgumentNullException.ThrowIfNull(over);
        ArgumentNullException.ThrowIfNull(roomScene);
        return new OptionsMenuMode(over, preview: null, RoomName(roomScene));
    }

    /// <summary>
    /// The tester's debug page alone, laid over the pause screen (<paramref name="over"/>), which item select opens and
    /// leaving hands back to; Start goes on to play, as from the options. The room being played is named under its
    /// heading, as <see cref="Over"/> names it (#4572).
    /// </summary>
    public static OptionsMenuMode DebugOver(GameMode over, string roomScene)
    {
        ArgumentNullException.ThrowIfNull(over);
        ArgumentNullException.ThrowIfNull(roomScene);
        return new OptionsMenuMode(over, preview: null, RoomName(roomScene), debugOnly: true);
    }

    /// <summary>The room a scene makes, named as the debug page names it.</summary>
    private static string RoomName(string roomScene) => System.IO.Path.GetFileNameWithoutExtension(roomScene).Replace('_', ' ');

    /// <summary>Whether it is the tester's debug page alone, opened by item select on the pause screen (#4572).</summary>
    private readonly bool _debugOnly;

    /// <summary>
    /// The screen it is a page of, whose bar it shows and whose buttons turn from it to that screen's other pages: the
    /// pause screen it is laid over, but not for the debug page, which is no page of it.
    /// </summary>
    private IPageRing? Ring => _debugOnly ? null : _over as IPageRing;

    /// <summary>What it is laid over: over play, the game; at home, the picture of the game.</summary>
    public override GameMode? Keeps => _over ?? _preview;

    private bool AtHomeScreen => _over is null;

    /// <inheritdoc/>
    protected override void Enter()
    {
        DataNode data = _data = Session.Content.ReadData(OptionsMenuLook.DataFile);
        _writes = AtHomeScreen ? Session.Options.Settings : Session.GameLayer;
        _mapping = new ButtonMapping(Session, keepsMenuDirections: false);
        _grantedAtEntry = TesterAssists.Of(Session).Settings.GrantsAllEquipment;

        // Over the pause screen and its fade, and covering both; at home, a screen of its own.
        int depth = AtHomeScreen ? 10 : 30;
        _look = Ring is { } ring ? new PauseOptionsLook(this, Session, ring, depth) : new ListedOptionsLook(this, Session, data, depth, _preview);

        // The picture of the game is drawn as the looks are set from the first.
        ShownSettings.Apply(Session);
        ShowPage(0);

        // At home it fades in and out as the options do. As a page of a screen it is turned to and from as that
        // screen's pages are, brightening from the black of the turn, and fades out over itself as Start leaves
        // it for play (#4571). The tester's debug page shows at once.
        _fade = new ScreenFade { Name = "Fade", Layer = AtHomeScreen ? 20 : 31 };
        AddChild(_fade);
        if (AtHomeScreen)
            Fade(toBlack: false, data.Int("fade_levels"), data.Int("fade_levels"));
        else if (Ring is { } turned)
            Fade(toBlack: false, turned.PageFade.Levels, turned.PageFade.InUpdates);
    }

    /// <summary>Begins the fade of the menu's own screen, in <paramref name="levels"/> levels over <paramref name="updates"/> updates.</summary>
    private void Fade(bool toBlack, int levels, int updates)
    {
        ScreenFade fade = _fade ?? throw NotShown();
        fade.Levels = levels;
        if (toBlack)
            fade.FadeOut(updates);
        else
            fade.FadeIn(updates);
    }

    /// <summary>The options' own fade out, as Start leaves for play and as the menu goes home or to the title.</summary>
    private void FadeOutAsOptions()
    {
        int levels = (_data ?? throw NotShown()).Int("fade_levels");
        Fade(toBlack: true, levels, levels);
    }

    /// <summary>
    /// Turns from the menu as a page of <paramref name="ring"/>: it darkens as that screen's pages do, then hands over to
    /// the screen, turning on to the page <paramref name="forward"/> or back of it, or (null) to the one beneath.
    /// </summary>
    private OptionsMenuMode TurnAway(IPageRing ring, bool? forward)
    {
        Fade(toBlack: true, ring.PageFade.Levels, ring.PageFade.OutUpdates);
        _afterFade = () => ring.TurnedFromOptions(forward);
        return this;
    }

    /// <summary>
    /// The pages as the settings now stand, the first page first: the debug page alone; or as a page of the pause screen,
    /// every setting on the first page, a group for each kind, with the pages it opens; or the first page listing the
    /// others. A page with no rows is left out.
    /// </summary>
    private OptionsPage[] Pages()
    {
        OptionsPage[] made = [.. MakePages().Where(page => page.Rows.Length > 0)];
        if (_debugOnly)
            return [made.Single(page => page.Heading == DebugPage)];

        OptionsPage[] kinds = [.. made.Where(page => page.Within is null && page.Heading != DebugPage)];
        OptionsPage[] under = [.. made.Where(page => page.Within is not null)];
        OptionsRow[] quit = AtHomeScreen ? [] : [new OptionsRow(QuitToTitle, () => "", OnConfirm: LeaveForTitle)];
        if (Ring is not null)
        {
            OptionsRow[] grouped = [.. ConfigurationGroups.SelectMany(group => kinds.Single(kind => kind.Heading == group).Rows.Select(row => row with { Group = group }))];
            return [new OptionsPage(ConfigurationHeading, [.. grouped, .. quit]), .. under.Select(page => page with { Within = ConfigurationHeading })];
        }

        OptionsRow[] listing = [.. kinds.Select(kind => new OptionsRow(kind.Heading, () => "", Opens: kind.Heading))];
        return
        [
            new OptionsPage(OptionsHeading, [.. listing, .. quit], Footnote: AtHomeScreen ? HomeWarning : null),
            .. kinds.Select(kind => kind with { Within = OptionsHeading }),
            .. under,
        ];
    }

    /// <summary>
    /// The pages of settings, each with its rows: graphics, controls, gameplay, audio, text and debug, and the Mapping
    /// page under controls, the Filter page under graphics and the Redux page under gameplay.
    /// </summary>
    private OptionsPage[] MakePages()
    {
        LayeredSettings settings = Session.Settings;
        AssistSettings assists = TesterAssists.Of(Session).Settings;
        var presets = new Lazy<IReadOnlyList<string>>(FilterPresets.All);
        return
        [
            new("GRAPHICS",
            [
                Flag("ENABLE LIGHTS", PlayerSettings.Lights),
                // The darkness, the visor's light and the effects in depth are the lighting's sub-items: with it off they
                // are held, the darkness at none and the effects off, the effects being lit by the lighting (#4517).
                new("DARKNESS", () => LightsOff() ? "0" : $"{PlayerSettings.Darkness.In(settings)}",
                    by => PlayerSettings.Darkness.Set(_writes, PlayerSettings.Darkness.In(settings) + by * PlayerSettings.Darkness.Step), LightsOff,
                    Sub: true, Level: () => LightsOff() ? 0 : PlayerSettings.Darkness.Share(settings)),
                Level("VISOR LIGHT", PlayerSettings.VisorLight) with { Locked = LightsOff, Sub = true },
                Toggle("3D EFFECTS", () => !LightsOff() && PlayerSettings.Effects3D.In(settings), on => PlayerSettings.Effects3D.Set(_writes, on)) with { Locked = LightsOff, Blasts = true, Sub = true },
                new("FILTER", () => PlayerSettings.Filter.In(settings) is null ? "OFF" : "ON", Opens: "FILTER"),
                .. WindowRows(),
                new("STEREO 3D", () => PlayerSettings.Stereo3D.In(settings), Opens: "STEREO 3D"),
                new("SPRITES", () => "", Opens: "SPRITES"),
            ], Previews: true),
            new("CONTROLS",
            [
                // The Mapping page's rows go by the style, so MAPPING is the style's sub-item (#4454).
                // Under TAS SYNC the style is the cartridge's, CLASSIC, whatever is set (#4825).
                new("STYLE", () => HeldToCartridge() ? PlayerSettings.ControlStyle.Choices[0] : PlayerSettings.ControlStyle.In(settings),
                    by => PlayerSettings.ControlStyle.Step(settings, _writes, by), Locked: HeldToCartridge),
                new("MAPPING", () => "", Opens: "MAPPING", Sub: true),
                PlayFlag("AUTO RUN", PlayerSettings.AutoRun),
                Level("DEADZONE", PlayerSettings.Deadzone),
                Level("DIAGONAL", PlayerSettings.Diagonal),
                Flag("BACKGROUND INPUT", PlayerSettings.BackgroundInput),

                // A layout of the player's own for a controller Godot reads wrongly, made on Windows alone (#4753).
                .. (OptionsRow[])(Godot.OS.GetName() == "Windows" ? [new("ADVANCED", () => "", Opens: "ADVANCED")] : []),
            ], Values: ControlsValueX),
            new("GAMEPLAY",
            [
                // The cartridge's special settings, which it keeps with each file (#4460).
                Flag("ICON CANCEL", PlayerSettings.IconCancel),
                Flag("MOONWALK", PlayerSettings.Moonwalk),
                Flag("TAS SYNC", PlayerSettings.TasSync),
                Flag("ACCURATE TIME", PlayerSettings.AccurateTime),
                PlayFlag("FAST DOORS", PlayerSettings.FastDoors),
                PlayFlag("FAST ELEVATORS", PlayerSettings.FastElevators),
                PlayFlag("NO ITEM FANFARE", PlayerSettings.NoItemFanfare),
                PlayFlag("RESPIN", PlayerSettings.Respin),
                PlayFlag("SPEEDKEEP", PlayerSettings.Speedkeep),
                PlayFlag("INFINITE SPACE JUMP", PlayerSettings.InfiniteSpaceJump),
                new(Session.Text.Get(ReduxWords), () => "", Opens: Session.Text.Get(ReduxWords)),
                PlayFlag("CHARGE SAW", PlayerSettings.ChargeSaw),
            ], Values: WideValueX),
            new("AUDIO",
            [
                // The music (BGM) and the sound effects (SFX), named short to leave a slider room (#4692).
                Level("BGM", PlayerSettings.MusicVolume),
                Level("SFX", PlayerSettings.SoundVolume),
                Flag("STEREO", PlayerSettings.Stereo),
            ]),
            new("TEXT",
            [
                // The language of the game's words, the cartridge's ENGLISH TEXT and JAPANESE TEXT (#4460).
                new("LANGUAGE", () => PlayerSettings.Language.In(settings), by => PlayerSettings.Language.Step(settings, _writes, by)),
                // The item messages' descriptions, or the cartridge's words (#4787).
                Flag("ITEM DESCRIPTIONS", PlayerSettings.ItemDescriptions),
            ], Values: WideValueX),
            new(DebugPage,
            [
                Toggle("INVINCIBILITY", () => assists.Invincible, on => assists.Invincible = on),
                Toggle("INFINITE AMMO", () => assists.AmmoNeverRunsOut, on => assists.AmmoNeverRunsOut = on),
                Toggle("ALL EQUIPMENT", () => assists.GrantsAllEquipment, on => assists.GrantsAllEquipment = on),
                Toggle("UNLOCK TOURIAN", () => assists.TourianOpen, on => assists.TourianOpen = on),
                Toggle("RESET BOSSES", () => assists.ResetsBossesOnLoad, on => assists.ResetsBossesOnLoad = on),
                Toggle("HOLD COUNTDOWN", () => assists.CountdownHolds, on => assists.CountdownHolds = on),
                new("REVEAL MAP",
                    () => assists.MapReveal switch { MapReveal.AsPlayed => "OFF", MapReveal.Charted => "PUBLIC", _ => "SECRET" },
                    by => assists.MapReveal = (MapReveal)(((int)assists.MapReveal + by + 3) % 3)),

                // The clear time the ending takes, a tester's tool for reaching each of its endings (#4447).
                new("ENDING TIME", () => PlayerSettings.EndingTime.In(settings) is { } minutes ? $"{minutes / 60}.{minutes % 60:00}" : "OFF", StepEndingTime),

                // The glitch beams, each switched on here, no more than one at a time (#4585).
                .. GlitchBeams.All.Select(glitch => Toggle(glitch.Name, () => GlitchBeams.IsOn(Session.Player.Inventory, glitch.Beams),
                    on => GlitchBeams.Switch(Session.Player.Inventory, glitch.Beams, on))),
            ], Subheading: _room.Length > 0 ? _room : null),
            new("MAPPING",
            [
                .. ButtonMapping.Rows(PlayerSettings.ControlStyle.In(settings))
                    .Select(row => new OptionsRow(row.Name, () => _binding == row.Action ? Waiting : Mapping().ButtonOf(row.Action), Binds: row.Action)),
                new("RESET TO DEFAULT", () => "", OnConfirm: () => Mapping().Reset()),
            ], Within: "CONTROLS", Values: MappingValueX),
            new("ADVANCED",
            [
                new("CONTINUE", () => "", OnConfirm: BeginSetup),
            ], Within: "CONTROLS", Notice: _setup?.Saying ?? AdvancedNotice, LeftBy: "EXIT"),
            new(Session.Text.Get(ReduxWords),
            [
                PlayFlag(Session.Text.Get(ReduxPhysicsWords), PlayerSettings.ReduxPhysics),
                PlayFlag(Session.Text.Get(ReduxWeightWords), PlayerSettings.ReduxWeight),
                PlayFlag(Session.Text.Get(ReduxCooldownWords), PlayerSettings.ReduxCooldown),
            ], Within: "GAMEPLAY", Values: WideValueX),
            new("FILTER",
            [
                new("FOLDER", () => FolderShown(presets.Value), by => StepFilterFolder(presets.Value, by)),
                new("PRESET", () => Fitted(PlayerSettings.Filter.In(settings) is { } preset ? FilterPresets.NameOf(preset) : "OFF"),
                    by => StepPreset(presets.Value, by)),
                new("STATUS", FilterStatus),
            ], Within: "GRAPHICS", Values: FilterValueX),
            new("STEREO 3D",
            [
                new("MODE", () => PlayerSettings.Stereo3D.In(settings), by => PlayerSettings.Stereo3D.Step(settings, _writes, by)),
                Level("DEPTH", PlayerSettings.StereoDepth),
                Flag("SWAP EYES", PlayerSettings.StereoSwap),
            ], Within: "GRAPHICS", Values: FilterValueX),
            SpritesPage(),
        ];
    }

    /// <summary>
    /// On a computer, the rows of the window (#4446): its RESOLUTION, held while it fills the screen, and FULL SCREEN.
    /// They are the machine's, as the buttons are: set in the home layer, over play too, and kept with the options.
    /// </summary>
    private OptionsRow[] WindowRows()
    {
        if (!GameLoop.WindowIsSettable)
            return [];
        LayeredSettings settings = Session.Settings;
        return
        [
            // The shape holds in full screen too (#4645); the size there is the screen's own.
            new("ASPECT RATIO", () => PlayerSettings.AspectRatio.In(settings),
                by => SetWindow(() => PlayerSettings.AspectRatio.Step(settings, Session.Options.Settings, by))),
            new("RESOLUTION", () => PlayerSettings.ResolutionOf(settings).In(settings),
                by => SetWindow(() => PlayerSettings.ResolutionOf(settings).Step(settings, Session.Options.Settings, by)),
                () => PlayerSettings.FullScreen.In(settings)),
            Toggle("FULL SCREEN", () => PlayerSettings.FullScreen.In(settings),
                on => SetWindow(() => PlayerSettings.FullScreen.Set(Session.Options.Settings, on))),
        ];
    }

    /// <summary>Sets a setting of the window, noting that the options are to be kept.</summary>
    private void SetWindow(Action set)
    {
        set();
        _windowChanged = true;
    }

    /// <summary>The folders that hold presets, the filters folder itself first, whether or not it holds any.</summary>
    private static string[] FoldersOf(IReadOnlyList<string> presets) =>
        ["", .. presets.Select(FilterPresets.FolderOf).Where(folder => folder.Length > 0).Distinct()];

    /// <summary>The folder the Filter page shows: at first, the one the preset chosen is in.</summary>
    private string FilterFolder(IReadOnlyList<string> presets)
    {
        _filterFolder ??= PlayerSettings.Filter.In(Session.Settings) is { } preset ? FilterPresets.FolderOf(preset) : "";
        if (!FoldersOf(presets).Contains(_filterFolder))
            _filterFolder = "";
        return _filterFolder;
    }

    /// <summary>The folder shown by its own name, the filters folder by "FILTERS", and "NONE" while there are no presets.</summary>
    private string FolderShown(IReadOnlyList<string> presets)
    {
        if (presets.Count == 0)
            return "NONE";
        string folder = FilterFolder(presets);
        return Fitted(folder.Length == 0 ? "FILTERS" : folder[(folder.LastIndexOf('/') + 1)..]);
    }

    /// <summary>Shows the next or the last folder of presets, round again past either end; the preset chosen stays.</summary>
    private void StepFilterFolder(IReadOnlyList<string> presets, int by)
    {
        string[] folders = FoldersOf(presets);
        int at = Array.IndexOf(folders, FilterFolder(presets));
        _filterFolder = folders[(((at + by) % folders.Length) + folders.Length) % folders.Length];
    }

    /// <summary>Chooses the next or the last of the shown folder's presets, off before the first, round again past either end.</summary>
    private void StepPreset(IReadOnlyList<string> presets, int by)
    {
        string folder = FilterFolder(presets);
        string?[] choices = [null, .. presets.Where(preset => FilterPresets.FolderOf(preset) == folder)];
        int at = Math.Max(0, Array.IndexOf(choices, PlayerSettings.Filter.In(Session.Settings)));
        PlayerSettings.Filter.Set(_writes, choices[(((at + by) % choices.Length) + choices.Length) % choices.Length]);
    }

    /// <summary>Whether the picture is drawn through the preset chosen: OFF with none, ON, or CAN'T USE when it cannot be.</summary>
    private string FilterStatus()
    {
        ShownSettings shown = Session.Service<ShownSettings>();
        if (shown.Filter(Session) is not null)
            return "ON";
        return shown.FilterFailure is null ? "OFF" : "CAN'T USE";
    }

    /// <summary>
    /// The Sprites page (#4757): the sprites imported, above the assets' own and the import of another, the one chosen
    /// saying so after its name.
    /// </summary>
    private OptionsPage SpritesPage() => new("SPRITES",
    [
        .. SamusSprites.All().Select(sprite => SpriteRow(sprite.Replace('_', ' ').ToUpperInvariant(), sprite)),
        SpriteRow("DEFAULT", null),
        new("IMPORT", () => _import is null ? "" : Waiting, OnConfirm: ChooseSheet),
    ], Within: "GRAPHICS", ValuesFollowNames: true, Notice: _importFailure);

    /// <summary>A row of the Sprites page that chooses <paramref name="sprite"/>, or the assets' own with none.</summary>
    private OptionsRow SpriteRow(string name, string? sprite) =>
        new(name, () => PlayerSettings.Sprite.In(Session.Settings) == sprite ? "ON" : "", OnConfirm: () =>
        {
            PlayerSettings.Sprite.Set(_writes, sprite);
            ShownSettings.Apply(Session);
        });

    /// <summary>Opens the system's file chooser for a sprite sheet to import; one import at a time.</summary>
    private void ChooseSheet()
    {
        if (_import is not null)
            return;
        Godot.Error shown = Godot.DisplayServer.FileDialogShow(
            "Choose a sprite sheet", "", "", false, Godot.DisplayServer.FileDialogMode.OpenFile, ["*.png"], Godot.Callable.From<bool, string[], int>(SheetChosen));
        if (shown != Godot.Error.Ok)
            FailImport($"The file chooser could not be shown: {shown}.");
    }

    /// <summary>Imports the sheet the player chose, apart from play, into the sprite named for it, which is not chosen while it is made anew.</summary>
    private void SheetChosen(bool chose, string[] files, int filter)
    {
        if (!chose || files.Length == 0)
            return;
        byte[] sheet = Godot.FileAccess.GetFileAsBytes(files[0]);
        if (sheet.Length == 0)
        {
            FailImport($"The sheet {files[0]} could not be read: {Godot.FileAccess.GetOpenError()}.");
            return;
        }

        string name = SamusSprites.NameOf(files[0]);
        if (PlayerSettings.Sprite.In(Session.Settings) == name)
        {
            PlayerSettings.Sprite.Set(_writes, null);
            ShownSettings.Apply(Session);
        }

        _importFailure = null;
        string folder = SamusSprites.FolderOf(name);
        _import = (System.Threading.Tasks.Task.Run(() => SamusSpriteImport.Make(sheet, new ContentLibrary(ContentLibrary.ProjectFolder), folder)), name);
        ShowPage(_page, _row);
    }

    /// <summary>Chooses the sprite an import made once it is made, or says why it was not.</summary>
    private void StepImport()
    {
        if (_import is not { Making.IsCompleted: true } import)
            return;
        _import = null;
        if (import.Making.Exception is { } failed)
        {
            FailImport(failed.InnerException?.Message ?? failed.Message);
            Godot.GD.PushError($"The sprite sheet could not be imported: {failed}");
            return;
        }

        PlayerSettings.Sprite.Set(_writes, import.Name);
        ShownSettings.Apply(Session);
        ShowPage(_page, _row);
    }

    /// <summary>Shows why a sprite sheet was not imported on the Sprites page.</summary>
    private void FailImport(string why)
    {
        _importFailure = why.ToUpperInvariant();
        ShowPage(_page, _row);
    }

    /// <summary>As much of a name as fits on the Filter page.</summary>
    private static string Fitted(string name) => name.Length <= FilterValueLetters ? name : name[..FilterValueLetters];

    private ButtonMapping Mapping() => _mapping ?? throw NotShown();

    /// <summary>Where the page headed <paramref name="heading"/> lies among the pages.</summary>
    private int PageNamed(string heading)
    {
        int at = Array.FindIndex(_pages, page => page.Heading == heading);
        return at >= 0 ? at : throw new InvalidOperationException($"The options menu has no page \"{heading}\".");
    }

    /// <summary>Goes back from the page shown to the one it was opened from, the cursor on the row that opened it.</summary>
    private void Back()
    {
        OptionsPage shown = _pages[_page];
        int parent = PageNamed(shown.Within ?? throw new InvalidOperationException("The first page has no page to go back to."));
        ShowPage(parent, Array.FindIndex(_pages[parent].Rows, row => row.Opens == shown.Heading));
    }

    /// <summary>Whether the lights are off, which holds the darkness at none and the 3D effects off (#4517).</summary>
    private bool LightsOff() => !PlayerSettings.Lights.In(Session.Settings);

    /// <summary>A row for one of the settings that is on or off: any step changes it to the other, in the layer this menu sets.</summary>
    private OptionsRow Flag(string name, FlagSetting setting) => Toggle(name, () => setting.In(Session.Settings), on => setting.Set(_writes, on));

    /// <summary>
    /// A row for an option that changes play, which TAS SYNC sets aside (<see cref="CartridgePlay"/>): while play is held
    /// to the cartridge's it is held, and shows OFF, as it does nothing then whatever it is set to (#4825).
    /// </summary>
    private OptionsRow PlayFlag(string name, FlagSetting setting) =>
        Toggle(name, () => CartridgePlay.Allows(Session, setting), on => setting.Set(_writes, on)) with { Locked = HeldToCartridge };

    /// <summary>Whether play is held to the cartridge's now, TAS SYNC setting aside the options that change it.</summary>
    private bool HeldToCartridge() => CartridgePlay.Holds(Session);

    /// <summary>Begins making a layout for a controller, the Advanced page saying what it asks for.</summary>
    private void BeginSetup()
    {
        // With no controller to ask there is nothing to lay out, and the page stays as it is.
        var setup = new ControllerSetup(Session.Options);
        _setup = setup.IsDone ? null : setup;
        ShowPage(_page, _row);
    }

    /// <summary>A row for one of the settings that is a level: each step moves it a step up or down, in the layer this menu sets.</summary>
    private OptionsRow Level(string name, LevelSetting setting) =>
        new(name, () => $"{setting.In(Session.Settings)}", by => setting.Set(_writes, setting.In(Session.Settings) + by * setting.Step),
            Level: () => setting.Share(Session.Settings));

    /// <summary>A row that is on or off: any step changes it to the other.</summary>
    private static OptionsRow Toggle(string name, Func<bool> isOn, Action<bool> set) =>
        new(name, () => isOn() ? "ON" : "OFF", _ => set(!isOn()), IsOn: isOn);

    /// <summary>The ending's time one step on or back: off, then from nothing up by the hour, and round again.</summary>
    private void StepEndingTime(int by)
    {
        int steps = EndingMost / EndingStep + 2;
        int at = PlayerSettings.EndingTime.In(Session.Settings) is { } minutes ? minutes / EndingStep + 1 : 0;
        at = (at + by + steps) % steps;
        PlayerSettings.EndingTime.Set(_writes, at == 0 ? null : (at - 1) * EndingStep);
    }

    /// <summary>
    /// The rows of the page shown, and under them the row it is left by where it has one: every page but the first over
    /// play, which leaves by the pause screen's bar or its own QUIT TO TITLE instead (#4464); EXIT on the first page at
    /// home, BACK on the others and on the debug page shown alone. It goes in the group of the row above it.
    /// </summary>
    private OptionsRow[] Rows
    {
        get
        {
            OptionsRow[] rows = _pages[_page].Rows;
            if (!AtHomeScreen && _page == 0 && !_debugOnly)
                return rows;
            string leave = _pages[_page].LeftBy ?? (_page == 0 && !_debugOnly ? "EXIT" : "BACK");
            return [.. rows, new OptionsRow(leave, () => "", Group: rows.Length > 0 ? rows[^1].Group : null, Leaves: true)];
        }
    }

    /// <summary>Shows <paramref name="page"/>, the cursor on <paramref name="row"/>.</summary>
    private void ShowPage(int page, int row = 0)
    {
        // The pages are made again as the settings now stand: the Mapping page's rows go by the control style.
        _pages = Pages();
        _page = page;
        if (_pages[page].Rows.Any(each => each.Binds is not null))
            Mapping().BeginTaking();
        _row = row;
        (_look ?? throw NotShown()).Show(_pages[page], Rows, row);
    }

    /// <inheritdoc/>
    public override GameMode Step(GameInput input)
    {
        // What is held is noted for Samus, who plays none of these updates, as on the pause screen.
        if (!AtHomeScreen)
            Session.Player.NoteHeld(input);
        IOptionsLook look = _look ?? throw NotShown();
        look.Step(_row);
        StepImport();
        if (_fade is { } fade && !fade.IsDone)
        {
            fade.Step();
            if (!fade.IsDone || _afterFade is not { } then)
                return this;
            _afterFade = null;
            return then() ?? this;
        }

        // A layout being made for a controller takes every update until it is made, and every press is the controller's
        // (#4753); the page says what it asks for as it goes on.
        if (_setup is { } setup)
        {
            if (setup.Step())
            {
                if (setup.IsDone)
                    _setup = null;
                ShowPage(_page, _row);
            }

            return this;
        }

        // A Mapping row confirmed takes the next button pressed, the menus' directions too, which can be given to
        // actions of play (#4747); Start stops it waiting.
        ButtonMapping mapping = Mapping();
        mapping.NoteDevice(input);
        OptionsRow[] shown = Rows;
        if (_binding is { } binding)
        {
            if (input.WasPressed(GameAction.Pause))
                _binding = null;
            else if (mapping.Pressed(input) is { } pressed && mapping.Bind(binding, pressed))
            {
                _binding = null;
                Sound("select_sound");
            }

            look.ShowValues();
            return this;
        }

        // Laid over a screen it is a page of, Start fades it out and goes on to play, not back to that screen (#4571).
        if (_over is IPageRing leaving && input.WasPressed(GameAction.Pause))
        {
            Keep();
            FadeOutAsOptions();
            _afterFade = leaving.ResumesPlayFromOptions;
            return this;
        }
        if (!AtHomeScreen && (input.WasPressed(GameAction.Pause) || input.WasPressed(Actions.ItemSelect)))
            return Leave();

        // Laid over a screen it is a page of, that screen's own buttons turn from it to its other pages.
        if (Ring is { } ring && ring.TurnsFromOptions(input) is { } forward)
        {
            Keep();
            return TurnAway(ring, forward);
        }
        // Cancel goes back a page; on the first, it leaves, but for a page of the pause screen, which cancel does not
        // leave while the game is paused (the owner's, 2026-12-08: "B doesn't leave menus when in the pause state", #4752).
        if (input.WasPressed(GameAction.Cancel) && (_page != 0 || Ring is null))
        {
            Sound("select_sound");
            if (_page != 0)
            {
                Back();
                return this;
            }

            return Leave();
        }

        // Up wins when both are pressed, as in the options.
        int move = input.WasPressed(GameAction.MenuUp) ? shown.Length - 1 : input.WasPressed(GameAction.MenuDown) ? 1 : 0;
        if (move != 0)
        {
            _row = (_row + move) % shown.Length;
            Sound("move_sound");
            look.Choose(_row);
            return this;
        }

        // At home, pause confirms, as on the cartridge's menus.
        bool confirm = input.WasPressed(GameAction.Confirm) || (AtHomeScreen && input.WasPressed(GameAction.Pause));
        int by = confirm || input.WasPressed(GameAction.MenuRight) ? 1 : input.WasPressed(GameAction.MenuLeft) ? -1 : 0;
        if (by == 0)
            return this;
        OptionsRow row = shown[_row];
        if (row.Binds is { } binds)
        {
            if (!confirm)
                return this;
            Sound("select_sound");
            _binding = binds;
            mapping.BeginTaking();
            look.ShowValues();
            return this;
        }

        if (row.Leaves)
        {
            if (!confirm)
                return this;
            Sound("select_sound");
            if (_page != 0)
            {
                Back();
                return this;
            }

            return Leave();
        }

        if (row.Opens is { } page)
        {
            if (!confirm)
                return this;
            Sound("select_sound");
            ShowPage(PageNamed(page));
            return this;
        }

        if (row.OnConfirm is { } act)
        {
            if (!confirm)
                return this;
            Sound("select_sound");
            act();
            look.ShowValues();
            return this;
        }

        if (row.Locked?.Invoke() == true || row.Changes is not { } changes)
            return this;
        changes(by);

        // A look changed shows changed at once, over the paused game too.
        ShownSettings.Apply(Session);
        Sound("select_sound");
        look.ShowValues();
        return this;
    }

    /// <summary>
    /// Keeps what was set and leaves: over play, gives the full inventory if it was switched on here and hands back to
    /// what the menu was laid over, as a page of it turned back to the page beneath; at home, fades out to the home
    /// screen.
    /// </summary>
    private GameMode Leave()
    {
        Keep();
        if (AtHomeScreen)
        {
            Session.Options.Save();
            FadeOutAsOptions();
            _afterFade = static () => new TitleMode(TitleMode.Beginning.FromOptions);
            return this;
        }

        if (Ring is { } ring)
            return TurnAway(ring, forward: null);
        return _over ?? throw NotShown();
    }

    /// <summary>
    /// Keeps what was set, as leaving does, and fades out to the title, as a game over that is not continued goes to it.
    /// </summary>
    private void LeaveForTitle()
    {
        Keep();
        FadeOutAsOptions();
        _afterFade = static () => new TitleMode();
    }

    /// <summary>
    /// Keeps what was set: the tester's settings saved, and over play, the game's settings kept with its save and the
    /// full inventory given if it was switched on here.
    /// </summary>
    private void Keep()
    {
        TesterAssists assists = TesterAssists.Of(Session);
        assists.Save();

        // Buttons bound and the window set over play are kept as they are at home: they are the machine's, not the game's.
        if (!AtHomeScreen && (_mapping is { Changed: true } || _windowChanged))
            Session.Options.Save();

        // The game's settings set over play are kept with its save as the menu is left, and only then: going back to
        // the save, as a death does, keeps them (#4506). A game not saved yet has no save to keep them with; its first
        // save writes them with the rest of it (#4561).
        if (!AtHomeScreen && Session.Saves.Has(Session.Slot))
            Session.Saves.KeepSettings(Session.Slot, Session.GameLayer);
        if (!AtHomeScreen && assists.Settings.GrantsAllEquipment && !_grantedAtEntry)
            TesterAssists.GrantEquipment(Session);
    }

    private void Sound(string name) => Session.Sounds.Request((_data ?? throw NotShown()).Text(name), channel: "menu");

    private static InvalidOperationException NotShown() => new("The options menu has not been shown.");
}
