using System.IO;
using Sor4.App.Pages;
using Sor4.Core.Levels;
using Sor4.Core.Story;
using Sor4.Core.Textures;

namespace Sor4.App;

/// <summary>Cartes déjà créées qu'une histoire peut reprendre : vos niveaux avec image, et les décors prêts à l'emploi.</summary>
public static class MapPool
{
    public const string LevelKey = "niveau:", StandardKey = "decor:";

    public static List<MapChoice> Build(Sor4.Core.ModStudio studio)
    {
        var list = new List<MapChoice>();
        var lib = studio.LevelLibrary;
        foreach (var lv in studio.State.Levels)
        {
            var s = lv.Map;
            if (s == null || s.Source == NewMapSpec.SourceDrawn || s.Arena != null) continue;
            if (!File.Exists(Path.Combine(lib.FolderOf(lv), LevelLibrary.ImageFile))) continue;
            list.Add(new MapChoice(LevelKey + lv.Id, lv.Name, s.Prompt ?? lv.Name, s.WidthPx, s.FloorBottomPx, s.FloorTopPx));
        }
        foreach (var b in LevelsPage.Standard())
            list.Add(new MapChoice(StandardKey + b.Id, b.Label, b.Scene, b.Width) { Lights = b.Lights });
        return list;
    }

    /// <summary>Image de la carte choisie (décor prêt à l'emploi téléchargé la 1re fois).</summary>
    public static async Task<RgbaImage> LoadAsync(Sor4.Core.ModStudio studio, MapChoice map, IProgress<double>? progress = null)
    {
        string file;
        if (map.Key.StartsWith(LevelKey))
        {
            var lv = studio.State.Levels.First(l => l.Id == map.Key[LevelKey.Length..]);
            file = Path.Combine(studio.LevelLibrary.FolderOf(lv), LevelLibrary.ImageFile);
        }
        else
        {
            var b = LevelsPage.Standard().First(x => x.Id == map.Key[StandardKey.Length..]);
            file = await StandardBackgrounds.GetAsync(Services.Http, b, Path.Combine(Services.Paths.Downloads, "decors"), progress);
        }
        return MapImage.FitHeight(LevelsPage.ReadImage(file));
    }
}
