using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
using Sor4.Core;
using Sor4.Core.Catalog;
using Sor4.Core.Game;

namespace Sor4.App;

public partial class App : Application
{
    public App() => Fit.Register();

    private void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Services.Log("Erreur inattendue : " + e.Exception);
        string text = "Oups, une erreur inattendue est survenue :\n\n" + e.Exception.Message +
                      "\n\nVos fichiers de jeu n'ont pas été modifiés par cette erreur. Le détail est dans le journal :\n" + Services.Paths.LogFile;
        try { ThemedDialog.Show(text, DialogKind.Warning); }
        catch { MessageBox.Show(text, "SOR4 Mod Studio", MessageBoxButton.OK, MessageBoxImage.Warning); } // repli si l'interface est inutilisable
        e.Handled = true;
    }
}

/// <summary>Services partagés par toutes les pages.</summary>
public static class Services
{
    // Mode test : SOR4MS_DATA et SOR4MS_GAME redirigent les données de l'appli et le dossier du jeu (copie de test).
    public static readonly AppPaths Paths = new(Environment.GetEnvironmentVariable("SOR4MS_DATA") is { Length: > 0 } d ? d : null);
    public static readonly GameLocator Locator = new();
    public static readonly HttpClient Http = CreateHttp();
    public static readonly GameBananaClient GameBanana = new(Http);

    public static GameInstall? Game { get; private set; }
    public static ModStudio? Studio { get; private set; }

    public static event Action? GameChanged;

    private static HttpClient CreateHttp()
    {
        var handler = new HttpClientHandler { AllowAutoRedirect = true, MaxAutomaticRedirections = 10 };
        var http = new HttpClient(handler) { Timeout = TimeSpan.FromMinutes(30) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("SOR4ModStudio/" + (Sor4.Core.Update.UpdateChecker.ParseVersion(Version)?.ToString() ?? "0"));
        return http;
    }

    private sealed class Preferences
    {
        public string? GameFolder { get; set; }
    }

    private static string PrefsPath => Path.Combine(Paths.Root, "preferences.json");

    /// <summary>Trouve le jeu : dossier mémorisé, sinon recherche automatique dans Steam.</summary>
    public static void DetectGame()
    {
        GameInstall? g = null;
        var forced = Environment.GetEnvironmentVariable("SOR4MS_GAME");
        if (!string.IsNullOrWhiteSpace(forced))
        {
            g = Locator.FromFolder(forced);
            if (g != null) { SetGame(g, remember: false); return; }
        }
        try
        {
            if (File.Exists(PrefsPath))
            {
                var p = JsonSerializer.Deserialize<Preferences>(File.ReadAllText(PrefsPath));
                if (p?.GameFolder != null) g = Locator.FromFolder(p.GameFolder);
            }
        }
        catch (Exception ex) { Log("Préférences illisibles : " + ex.Message); }
        g ??= Locator.Locate();
        if (g != null) SetGame(g, remember: false);
    }

    public static void SetGame(GameInstall game, bool remember)
    {
        Game = game;
        Studio = new ModStudio(game, Paths);
        if (remember)
        {
            Directory.CreateDirectory(Paths.Root);
            File.WriteAllText(PrefsPath, JsonSerializer.Serialize(new Preferences { GameFolder = game.RootPath }));
        }
        Log($"Jeu : {game.RootPath} (build {game.BuildKey})");
        GameChanged?.Invoke();
    }

    public static string Version =>
        (typeof(Services).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
            .FirstOrDefault() as System.Reflection.AssemblyInformationalVersionAttribute)?.InformationalVersion.Split('+')[0] ?? "?";

    public static void Log(string message)
    {
        try
        {
            Directory.CreateDirectory(Paths.Root);
            File.AppendAllText(Paths.LogFile, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {message}{Environment.NewLine}");
        }
        catch { /* journal facultatif */ }
    }
}
