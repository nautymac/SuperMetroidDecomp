using Engine.Core;
using Engine.World;
using Game.Filters;
using Godot;

namespace Game.Settings;

/// <summary>
/// What the game's own settings do that is not one line where they are asked: the session's looks shown as they set
/// them, every update of play and at once as the options menu changes them, and the filter the picture is drawn through,
/// which is the tube's of old while the mode in control is shown on one (<see cref="IShownOnCrt"/>). It keeps the filters
/// it makes, and frees one it makes no more.
/// </summary>
public sealed class ShownSettings : ISessionService
{
    /// <summary>The preset the filter was last made for, and the filter made, if it could be.</summary>
    private string? _preset;
    private RetroArchFilter? _filter;

    /// <summary>The tube's filter while a mode is shown on it.</summary>
    private CrtFilter? _crt;

    /// <summary>Why the preset the settings name cannot be drawn through, if it cannot; the picture is then shown as it is.</summary>
    public string? FilterFailure { get; private set; }

    /// <summary>
    /// The filter the picture is drawn through: the preset the settings name, made once as it is chosen. A preset that
    /// cannot be read or drawn leaves the picture as it is, its reason logged and kept (<see cref="FilterFailure"/>)
    /// for the options menu to show.
    /// </summary>
    public PictureFilter? Filter(GameSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.Mode is IShownOnCrt { ShownOnCrt: true } tube)
        {
            _crt ??= new CrtFilter { Name = "Crt" };
            _crt.Reflect(tube.Reflection);
            return _crt;
        }

        // The tube's filter is let go as soon as nothing is shown on it, the picture setting it aside as it is asked.
        _crt?.QueueFree();
        _crt = null;
        string? preset = PlayerSettings.Filter.In(session.Settings);
        if (preset == _preset)
            return _filter;
        _preset = preset;
        _filter?.QueueFree();
        _filter = null;
        FilterFailure = null;
        if (preset is null)
            return null;
        try
        {
            _filter = RetroArchFilter.Load(FilterPresets.PathOf(preset));
        }
        catch (Exception exception) when (exception is GlslException or FormatException or IOException)
        {
            FilterFailure = exception.Message;
            GD.PushError($"The filter \"{preset}\" cannot be used: {exception}");
        }

        return _filter;
    }

    /// <summary>
    /// Shows the session's looks as the settings have them, the lighting and the effects in depth each on or off and the
    /// darkness at its share, reads the controller while the window is not in focus only as BACKGROUND INPUT has it
    /// (#4720), reads the controllers by the DEADZONE and the DIAGONAL (#4747) as the options say (Options.Stick):
    /// the sticks, and every axis read as a button, and lays the sprite chosen over the assets (#4757), Samus taking it
    /// up at once where she is in play.
    /// </summary>
    public static void Apply(GameSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        LayeredSettings settings = session.Settings;
        session.Light.Switch(Look.Lighting, PlayerSettings.Lights.In(settings));
        session.Light.Switch(Look.InDepth, PlayerSettings.InDepth(settings));
        session.Light.Darkness = PlayerSettings.DarknessShare(settings);
        Menus.Korean.InUse = PlayerSettings.Language.In(settings) == Menus.Korean.Language;
        session.Stereo = PlayerSettings.StereoLookOf(settings);
        Input.IgnoreJoypadOnUnfocusedApplication = !PlayerSettings.BackgroundInput.In(settings);
        session.Options.Stick = PlayerSettings.StickReading(settings);
        string? sprite = PlayerSettings.Sprite.In(settings);
        if (session.Content.ReplaceFrom(sprite is null ? null : Sprites.SamusSprites.FolderOf(sprite))
            && session.RoomInPlay is not null && session.Player is Samus samus)
            samus.TakeUpSprite();
    }

    /// <summary>The looks are shown as the game begun again has them set.</summary>
    public void BeginAgain()
    {
    }

    /// <summary>Shows the looks as they are set.</summary>
    public void Step(GameSession session) => Apply(session);

    /// <inheritdoc/>
    public bool WantsToTakeOver => false;

    /// <inheritdoc/>
    public GameMode? TakesOver(PlayingMode playing) => null;
}
