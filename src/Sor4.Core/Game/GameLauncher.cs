using System.Diagnostics;

namespace Sor4.Core.Game;

/// <summary>Lancement du jeu : via Steam (steam://rungameid/985890), sinon directement x64\SOR4.exe.</summary>
public static class GameLauncher
{
    public const string SteamUri = "steam://rungameid/" + GameInstall.AppId;

    /// <summary>
    /// Renvoie une description de la méthode utilisée, ou lève une exception si rien n'a marché.
    /// Avec <paramref name="customMenu"/> (une histoire perso est en place), SOR4.exe est lancé directement, avec
    /// « HISTOIRE PERSO » et « NIVEAUX PERSO » ajoutés au menu principal (en mémoire, voir <see cref="MenuPatch"/>).
    /// </summary>
    public static string Play(GameInstall? game, bool customMenu = false, Action<bool, string>? menuDone = null)
    {
        if (customMenu && game != null && File.Exists(game.ExePath) && OperatingSystem.IsWindows() && MenuPatch.CheckFile(game.ExePath) == false)
        {
            // Jeu mis à jour : inutile de passer par « -noonline », on le lance normalement et on explique.
            menuDone?.Invoke(false, MenuPatch.UnsupportedVersion);
            customMenu = false;
        }
        if (customMenu && game != null && File.Exists(game.ExePath) && OperatingSystem.IsWindows())
        {
            MenuPatch.LaunchPatched(game, menuDone ?? ((_, _) => { }));
            return "SOR4.exe (menu perso)";
        }
        try
        {
            using var p = Process.Start(new ProcessStartInfo(SteamUri) { UseShellExecute = true });
            return "Steam";
        }
        catch (Exception steamError)
        {
            if (game != null && File.Exists(game.ExePath))
            {
                using var p = Process.Start(new ProcessStartInfo(game.ExePath)
                {
                    UseShellExecute = true,
                    WorkingDirectory = Path.GetDirectoryName(game.ExePath)!,
                });
                return "SOR4.exe";
            }
            throw new InvalidOperationException("Impossible de lancer le jeu (Steam introuvable et SOR4.exe absent).", steamError);
        }
    }

    /// <summary>Ouvre une adresse web dans le navigateur par défaut.</summary>
    public static void OpenUrl(string url)
    {
        using var p = Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }
}
