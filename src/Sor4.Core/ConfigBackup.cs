using System.IO.Compression;
using System.Text.Json;
using Sor4.Core.Levels;
using Sor4.Core.Tweaks;

namespace Sor4.Core;

/// <summary>Contenu d'un fichier de configuration exporté.</summary>
public sealed class ConfigExport
{
    public const int CurrentFormat = 1;
    public int Format { get; set; } = CurrentFormat;
    public string AppVersion { get; set; } = "";
    public DateTime Date { get; set; }
    public TweakSettings Settings { get; set; } = new();
    public List<Players.PlayerSetup> Players { get; set; } = new();
    public Survival.SurvivalResumeSettings SurvivalResume { get; set; } = new();
    public List<Story.CustomStory> Stories { get; set; } = new();
    public List<Survival.CustomSurvival> Survivals { get; set; } = new();
    public List<CustomLevel> Levels { get; set; } = new();
    /// <summary>Colonne « Histoire perso » de la page Niveaux (identifiants des niveaux, dans l'ordre).</summary>
    public List<string>? MyStoryIds { get; set; }
    /// <summary>Réglages de l'IA, sans les clés (elles restent chiffrées sur le PC d'origine).</summary>
    public Ai.AiSettings Ai { get; set; } = new();
}

/// <summary>Ce qu'une restauration a changé.</summary>
public sealed record ConfigRestoreReport(int Levels, int Images, int Stories, int Survivals, string SafetyCopy);

/// <summary>
/// Export / restauration de la configuration du logiciel dans un seul fichier (.zip) : réglages du jeu, joueurs,
/// histoires, survies, niveaux (et leurs images si demandé), réglages de l'IA sans les clés.
/// Ce qui dépend du PC (dossier du jeu, mods installés, état des fichiers du jeu) n'est pas exporté.
/// </summary>
public static class ConfigBackup
{
    public const string Extension = ".sor4config.zip";
    private const string Entry = "configuration.json", LevelsDir = "niveaux/";
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static ConfigExport Snapshot(StudioState s, string appVersion) => new()
    {
        AppVersion = appVersion, Date = DateTime.Now,
        Settings = s.Settings, Players = s.Players, SurvivalResume = s.SurvivalResume,
        Stories = s.Stories, Survivals = s.Survivals, Levels = s.Levels, MyStoryIds = s.MyStoryIds, Ai = s.Ai,
    };

    /// <summary>Écrit le fichier. Avec <paramref name="withImages"/>, l'image de chaque niveau est incluse (plusieurs Mo chacune).</summary>
    public static int Export(StudioState state, LevelLibrary lib, string file, bool withImages, string appVersion)
    {
        string tmp = file + ".tmp";
        int images = 0;
        using (var zip = ZipFile.Open(tmp, ZipArchiveMode.Create))
        {
            var e = zip.CreateEntry(Entry, CompressionLevel.Optimal);
            using (var w = e.Open()) JsonSerializer.Serialize(w, Snapshot(state, appVersion), Json);
            if (withImages)
                foreach (var lv in state.Levels.Where(l => l.Map != null))
                {
                    string img = Path.Combine(lib.FolderOf(lv), LevelLibrary.ImageFile);
                    if (!File.Exists(img)) continue;
                    zip.CreateEntryFromFile(img, LevelsDir + lv.Id + ".png", CompressionLevel.NoCompression);   // PNG déjà compressé
                    images++;
                }
        }
        File.Move(tmp, file, overwrite: true);
        return images;
    }

    public static ConfigExport Read(string file)
    {
        using var zip = ZipFile.OpenRead(file);
        var e = zip.GetEntry(Entry) ?? throw new InvalidDataException("Ce fichier n'est pas une configuration de SOR4 Mod Studio.");
        using var r = e.Open();
        var c = JsonSerializer.Deserialize<ConfigExport>(r, Json) ?? throw new InvalidDataException("Configuration vide.");
        if (c.Format > ConfigExport.CurrentFormat)
            throw new InvalidDataException($"Cette configuration vient d'une version plus récente ({c.AppVersion}). Mettez d'abord le logiciel à jour.");
        return c;
    }

    /// <summary>
    /// Restaure la configuration. Une copie de la configuration actuelle est d'abord écrite dans
    /// <paramref name="safetyDir"/>. Niveaux, histoires et survies sont fusionnés : ceux du fichier remplacent ceux
    /// de même identifiant (ou de même nom), les autres sont gardés. Les clés de l'IA ne sont pas touchées.
    /// </summary>
    public static ConfigRestoreReport Restore(StudioState state, LevelLibrary lib, string file, string safetyDir, string appVersion)
    {
        var c = Read(file);
        Directory.CreateDirectory(safetyDir);
        string safety = Path.Combine(safetyDir, $"avant-restauration-{DateTime.Now:yyyyMMdd-HHmmss}{Extension}");
        Export(state, lib, safety, withImages: false, appVersion);

        state.Settings = c.Settings ?? new();
        state.Players = c.Players ?? new();
        state.SurvivalResume = c.SurvivalResume ?? new();
        if (c.Ai != null) state.Ai = c.Ai;
        if (c.MyStoryIds != null) state.MyStoryIds = c.MyStoryIds.ToList();
        state.Stories = Merge(state.Stories, c.Stories, x => x.Name);
        state.Survivals = Merge(state.Survivals, c.Survivals, x => x.Name);

        int images = 0;
        using (var zip = ZipFile.OpenRead(file))
            foreach (var lv in c.Levels ?? new())
            {
                var old = state.Levels.FirstOrDefault(l => l.Id == lv.Id);
                if (lv.Map != null)
                {
                    lv.FolderName = old?.FolderName;
                    var img = zip.GetEntry(LevelsDir + lv.Id + ".png");
                    lib.Save(lv, null);                       // crée ou retrouve le dossier, écrit niveau.json
                    if (img != null)
                    {
                        string dst = Path.Combine(lib.FolderOf(lv), LevelLibrary.ImageFile);
                        img.ExtractToFile(dst + ".tmp", overwrite: true);
                        File.Move(dst + ".tmp", dst, overwrite: true);
                        images++;
                    }
                }
                int i = state.Levels.FindIndex(l => l.Id == lv.Id);
                if (i >= 0) state.Levels[i] = lv; else state.Levels.Add(lv);
            }
        return new ConfigRestoreReport(c.Levels?.Count ?? 0, images, c.Stories?.Count ?? 0, c.Survivals?.Count ?? 0, safety);
    }

    private static List<T> Merge<T>(List<T> current, List<T>? incoming, Func<T, string> key)
    {
        var result = current.ToList();
        foreach (var x in incoming ?? new())
        {
            int i = result.FindIndex(y => key(y) == key(x));
            if (i >= 0) result[i] = x; else result.Add(x);
        }
        return result;
    }
}
