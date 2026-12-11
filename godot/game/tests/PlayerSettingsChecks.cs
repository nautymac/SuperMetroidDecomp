using Engine.Core;
using Engine.Tests;
using Game.Settings;

namespace Game.Tests;

/// <summary>Checks of the game's own settings: their defaults, the bounds they are kept in, and how the darkness follows the lights.</summary>
public sealed class PlayerSettingsChecks
{
    [Check]
    public void WithNothingSetTheLightsAndEffectsAreOnAtTheDefaultDarknessAndTheEndingTakesTheTimePlayed()
    {
        var settings = new LayeredSettings(new Dictionary<string, string>());
        Expect.True(PlayerSettings.Lights.In(settings));
        Expect.True(PlayerSettings.Effects3D.In(settings));
        Expect.Equal(40, PlayerSettings.Darkness.In(settings));
        Expect.Equal(0.8f, PlayerSettings.DarknessShare(settings));
        Expect.True(PlayerSettings.EndingTime.In(settings) is null);
    }

    [Check]
    public void TheDarknessIsNoneWhileTheLightsAreOffAndItsShareOtherwise()
    {
        var layer = new Dictionary<string, string>();
        var settings = new LayeredSettings(layer);
        PlayerSettings.Darkness.Set(layer, 20);
        Expect.Equal(0.4f, PlayerSettings.DarknessShare(settings));
        PlayerSettings.Darkness.Set(layer, 100);
        Expect.Equal(2f, PlayerSettings.DarknessShare(settings));
        PlayerSettings.Lights.Set(layer, false);
        Expect.Equal(0f, PlayerSettings.DarknessShare(settings));
        Expect.Equal(100, PlayerSettings.Darkness.In(settings));
    }

    [Check]
    public void StereoIsOffByDefaultAndItsModeDepthAndSwapMakeTheLook()
    {
        var layer = new Dictionary<string, string>();
        var settings = new LayeredSettings(layer);
        Expect.Equal(new StereoLook(StereoLayout.Off, PlayerSettings.MostStereoSeparation / 2, false), PlayerSettings.StereoLookOf(settings));
        Expect.False(PlayerSettings.StereoLookOf(settings).IsOn, "stereo is on with nothing set");

        (string Mode, StereoLayout Layout)[] modes = [("SBS", StereoLayout.SideBySide), ("TAB", StereoLayout.TopAndBottom), ("ANAGLYPH", StereoLayout.Anaglyph)];
        foreach ((string mode, StereoLayout layout) in modes)
        {
            PlayerSettings.Stereo3D.Set(layer, mode);
            Expect.Equal(layout, PlayerSettings.StereoLookOf(settings).Layout);
        }

        PlayerSettings.StereoDepth.Set(layer, PlayerSettings.FullLevel);
        PlayerSettings.StereoSwap.Set(layer, true);
        Expect.Equal(new StereoLook(StereoLayout.Anaglyph, PlayerSettings.MostStereoSeparation, true), PlayerSettings.StereoLookOf(settings));
        PlayerSettings.StereoDepth.Set(layer, 0);
        Expect.Equal(0f, PlayerSettings.StereoLookOf(settings).Separation);
    }

    [Check]
    public void ALevelIsKeptBetweenNoneAndTheMost()
    {
        var layer = new Dictionary<string, string>();
        var settings = new LayeredSettings(layer);
        PlayerSettings.Darkness.Set(layer, PlayerSettings.FullLevel + PlayerSettings.LevelStep);
        Expect.Equal(PlayerSettings.FullLevel, PlayerSettings.Darkness.In(settings));
        PlayerSettings.Darkness.Set(layer, -PlayerSettings.LevelStep);
        Expect.Equal(0, PlayerSettings.Darkness.In(settings));

        // A level written beyond its bounds by hand is read within them.
        layer[PlayerSettings.Darkness.Name] = "250";
        Expect.Equal(PlayerSettings.FullLevel, PlayerSettings.Darkness.In(settings));
    }

    [Check]
    public void TheEndingTimeIsSetInMinutesOrOffAndTheGameLayerOverridesTheHomeLayer()
    {
        var home = new Dictionary<string, string>();
        var game = new Dictionary<string, string>();
        var settings = new LayeredSettings(home, game);
        PlayerSettings.EndingTime.Set(home, 90);
        Expect.Equal(90, PlayerSettings.EndingTime.In(settings));
        PlayerSettings.EndingTime.Set(game, null);
        Expect.True(PlayerSettings.EndingTime.In(settings) is null);
        game.Clear();
        Expect.Equal(90, PlayerSettings.EndingTime.In(settings));
    }
}
