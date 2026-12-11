using Engine.Core;
using Engine.Tests;

namespace Game.Tests;

/// <summary>The game is portable when a <c>userdata</c> folder lies beside it: the player's files are kept there.</summary>
public sealed class PortableChecks
{
    /// <summary>
    /// The folder RecompLauncher names comes first, then a <c>userdata</c> folder beside the game, then Godot's user
    /// folder: a game with no such folder beside it keeps its files where it always has.
    /// </summary>
    [Check]
    public void TheFolderBesideTheGameKeepsThePlayersFilesWhenThereIsOne()
    {
        string lies = Path.Combine(Path.GetTempPath(), "portable-check-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(lies);
        try
        {
            Expect.Equal("user", PlayerFiles.FolderOf(null, lies, "user"));
            string portable = Directory.CreateDirectory(Path.Combine(lies, PlayerFiles.PortableFolder)).FullName;
            Expect.Equal(portable, PlayerFiles.FolderOf(null, lies, "user"));
            Expect.Equal(portable, PlayerFiles.FolderOf("", lies, "user"));
            Expect.Equal("named", PlayerFiles.FolderOf("named", lies, "user"));
            Expect.Equal("user", PlayerFiles.FolderOf(null, null, "user"));
        }
        finally
        {
            Directory.Delete(lies, true);
        }
    }
}
