namespace Engine.Core;

/// <summary>How the two eyes' pictures are laid out in the window when the game is shown in stereo 3D.</summary>
public enum StereoLayout
{
    /// <summary>One picture, as the game has always been shown.</summary>
    Off,

    /// <summary>The left eye's picture in the window's left half and the right eye's in its right, each squeezed to half its width.</summary>
    SideBySide,

    /// <summary>The left eye's picture in the window's top half and the right eye's in its bottom, each squeezed to half its height.</summary>
    TopAndBottom,

    /// <summary>Both eyes in one picture, the left eye's in red and the right eye's in cyan, for red-cyan glasses.</summary>
    Anaglyph,
}

/// <summary>
/// How the game is shown in stereo 3D. The room is drawn in three bands of depth, by how deep the room places each
/// thing (<see cref="World.RoomDepth"/>): what lies far behind the room (its backdrop) is shown deepest, what lies just
/// behind the room's tiles (its mid-ground) half as deep, and the room's tiles, everything that stands in it and every
/// screen laid over it at the screen itself.
/// </summary>
/// <param name="Layout">How the eyes' pictures are laid out; <see cref="StereoLayout.Off"/> shows one picture.</param>
/// <param name="Separation">How far apart the two eyes see the backdrop, in the game's pixels.</param>
/// <param name="SwapEyes">Whether each eye is given the other's picture, for a display that takes them the other way round.</param>
public readonly record struct StereoLook(StereoLayout Layout, float Separation, bool SwapEyes)
{
    /// <summary>Whether the game is shown in stereo.</summary>
    public bool IsOn => Layout != StereoLayout.Off;
}
