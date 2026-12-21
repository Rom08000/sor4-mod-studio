namespace Sor4.Core.Game;

/// <summary>Une copie de la sauvegarde du jeu (Save.bin).</summary>
public sealed record SaveCopy(string Path, DateTime Date, long Size, string Label);

/// <summary>
/// Copies de la sauvegarde du jeu (progression, déblocages) : en faire une, revenir à une copie.
/// Avant chaque retour, la sauvegarde actuelle est elle-même copiée : rien n'est jamais perdu.
/// </summary>
public sealed class SaveGames
{
    public const string SaveName = "Save.bin";
    private readonly string _saveDir, _copies;
    private readonly Func<bool> _isGameRunning;
    private readonly Func<DateTime> _now;

    public SaveGames(string copiesFolder, string? saveFolder = null, Func<bool>? isGameRunning = null, Func<DateTime>? now = null)
    {
        _copies = copiesFolder;
        _saveDir = saveFolder ?? DefaultSaveFolder;
        _isGameRunning = isGameRunning ?? GameProcess.IsRunning;
        _now = now ?? (() => DateTime.Now);
    }

    public static string DefaultSaveFolder =>
        System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Streets of Rage 4 Save and Config");

    public string SavePath => System.IO.Path.Combine(_saveDir, SaveName);
    public bool HasSave => File.Exists(SavePath);

    public IReadOnlyList<SaveCopy> List()
    {
        if (!Directory.Exists(_copies)) return Array.Empty<SaveCopy>();
        return Directory.GetFiles(_copies, "*.bin")
            .Select(f => new FileInfo(f))
            .Select(f => new SaveCopy(f.FullName, f.LastWriteTime, f.Length, LabelOf(f.Name)))
            .OrderByDescending(c => c.Date).ToList();
    }

    private static string LabelOf(string file)
    {
        // « 2026-12-21_10-30-00_avant-retour.bin » → « avant retour »
        var name = System.IO.Path.GetFileNameWithoutExtension(file);
        return name.Length > 20 ? name[20..].Replace('-', ' ') : "";
    }

    /// <summary>Copie la sauvegarde actuelle. <paramref name="label"/> : mot court optionnel (lettres, chiffres, tirets).</summary>
    public SaveCopy Backup(string label = "")
    {
        if (!HasSave) throw new FileNotFoundException("Aucune sauvegarde du jeu trouvée. Lancez le jeu une fois pour la créer.", SavePath);
        Directory.CreateDirectory(_copies);
        string safe = new string(label.Where(c => char.IsLetterOrDigit(c) || c == '-').ToArray());
        string name = _now().ToString("yyyy-MM-dd_HH-mm-ss") + (safe.Length > 0 ? "_" + safe : "") + ".bin";
        string dest = System.IO.Path.Combine(_copies, name);
        for (int i = 2; File.Exists(dest); i++) dest = System.IO.Path.Combine(_copies, System.IO.Path.GetFileNameWithoutExtension(name) + "-" + i + ".bin");
        File.Copy(SavePath, dest);
        File.SetLastWriteTime(dest, _now());
        var f = new FileInfo(dest);
        return new SaveCopy(dest, f.LastWriteTime, f.Length, LabelOf(f.Name));
    }

    /// <summary>Remet une copie à la place de la sauvegarde du jeu (jeu fermé). La sauvegarde remplacée est copiée d'abord.</summary>
    public SaveCopy? Restore(SaveCopy copy)
    {
        if (_isGameRunning()) throw new GameRunningException();
        if (!File.Exists(copy.Path)) throw new FileNotFoundException("Copie introuvable.", copy.Path);
        SaveCopy? before = HasSave ? Backup("avant-retour") : null;
        Directory.CreateDirectory(_saveDir);
        string tmp = SavePath + ".sor4ms";
        File.Copy(copy.Path, tmp, overwrite: true);
        File.Move(tmp, SavePath, overwrite: true);
        // Le jeu relit aussi Save.temp.bin s'il existe : on l'aligne pour éviter qu'il reprenne l'ancienne version.
        string temp = System.IO.Path.Combine(_saveDir, "Save.temp.bin");
        if (File.Exists(temp)) File.Copy(SavePath, temp, overwrite: true);
        return before;
    }

    public void Delete(SaveCopy copy)
    {
        if (System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(copy.Path)) != System.IO.Path.GetFullPath(_copies).TrimEnd(System.IO.Path.DirectorySeparatorChar))
            throw new InvalidOperationException("Cette copie n'est pas dans le dossier des copies.");
        File.Delete(copy.Path);
    }
}
