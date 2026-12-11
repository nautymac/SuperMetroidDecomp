using Engine.Core;
using Engine.Shared;
using Engine.Tests;
using Game.Settings;

namespace Game.Tests.Glitches;

/// <summary>STEREO 3D on the options' Graphics page: the picture is shown as the settings ask, from the next update.</summary>
public sealed class StereoChecks
{
    /// <summary>
    /// The picture is shown in stereo as soon as STEREO 3D's MODE is set, at its DEPTH and with its eyes as SWAP EYES
    /// has them, and as one picture again once it is set back to OFF.
    /// </summary>
    [Check]
    public void ThePictureFollowsStereo3DFromTheNextUpdate()
    {
        GlitchRoom room = GlitchRoom.Open("stereo", 16, 16, (_, row) => row == 12);
        using var play = new GlitchPlay(room, PixelPosition.FromWhole(128, 171), Facing.Right);
        Expect.False(play.Session.Stereo.IsOn, "the picture is in stereo with nothing set");

        Dictionary<string, string> home = play.Session.Options.Settings;
        PlayerSettings.Stereo3D.Set(home, "SBS");
        PlayerSettings.StereoDepth.Set(home, 30);
        PlayerSettings.StereoSwap.Set(home, true);
        play.Step();
        Expect.Equal(new StereoLook(StereoLayout.SideBySide, 0.3f * PlayerSettings.MostStereoSeparation, true), play.Session.Stereo);

        PlayerSettings.Stereo3D.Set(home, "OFF");
        play.Step();
        Expect.False(play.Session.Stereo.IsOn, "the picture is still in stereo with STEREO 3D off");
    }
}
