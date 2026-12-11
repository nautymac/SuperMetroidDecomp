using Godot;

namespace Engine.Core;

/// <summary>
/// The folder the player's own files are kept in: saves, options and the like. It is Godot's user folder, unless the
/// game was started by RecompLauncher, which names a folder of the game's own for them in <c>RECOMPLAUNCHER_DATA</c>
/// and moves, backs up and uninstalls the game with what is in it (#4669), or a folder named <c>userdata</c> lies
/// beside the game: then the game is portable, and keeps them there, to be carried with it.
/// </summary>
public static class PlayerFiles
{
    /// <summary>The variable RecompLauncher names the game's data folder in.</summary>
    private const string LauncherFolder = "RECOMPLAUNCHER_DATA";

    /// <summary>The folder beside the game that makes it portable, keeping the player's files in it.</summary>
    public const string PortableFolder = "userdata";

    /// <summary>
    /// The folder, as an absolute path: the player's own, or, while a recording is played (<see cref="PlayFrom"/>), the
    /// folder its files were put in.
    /// </summary>
    public static string Folder { get; private set; } = FolderOf(
        System.Environment.GetEnvironmentVariable(LauncherFolder), Path.GetDirectoryName(OS.GetExecutablePath()), ProjectSettings.GlobalizePath("user://"));

    /// <summary>
    /// The folder the player's files are kept in, given the one RecompLauncher <paramref name="named"/>, if any, the
    /// folder the game <paramref name="lies"/> in and Godot's <paramref name="user"/> folder: the named one first, then
    /// the <see cref="PortableFolder"/> beside the game, if there is one, then the user folder.
    /// </summary>
    public static string FolderOf(string? named, string? lies, string user)
    {
        if (named is { Length: > 0 })
            return named;
        if (lies is { Length: > 0 } && Path.Combine(lies, PortableFolder) is var portable && Directory.Exists(portable))
            return portable;
        return user;
    }

    /// <summary>
    /// Has the game keep its files in <paramref name="folder"/> from now on: a recording's own, as the recording is played
    /// (<see cref="Input.InputPlayback"/>), so that it starts from the files the recorded session started from and writes
    /// nothing of the player's.
    /// </summary>
    public static void PlayFrom(string folder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        Folder = Path.GetFullPath(folder);
    }

    /// <summary>The path of <paramref name="name"/>, a file or folder within the folder.</summary>
    public static string PathOf(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return Path.Combine(Folder, name);
    }
}
