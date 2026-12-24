namespace Sor4.App;

/// <summary>
/// Réponses de l'assistant de création, transmises à la page qui s'ouvre ensuite (Niveaux, Histoires, Survie).
/// Chaque page les lit une seule fois pour pré-remplir son formulaire : rien n'est créé sans clic de l'utilisateur.
/// </summary>
public static class Assistant
{
    public const string MapDecor = "decor", MapImage = "image", MapAi = "ai", MapDrawn = "drawn";

    /// <summary>
    /// Niveau complet demandé à l'assistant : la carte (<paramref name="Map"/> = decor, image, ai ou drawn ;
    /// <paramref name="Value"/> = identifiant du décor ou fichier de l'image), le lieu, et tous les autres choix.
    /// <paramref name="Save"/> : enregistrer tout de suite.
    /// </summary>
    public sealed record LevelWish(string Name, string Map, string Value, string Scene, Sor4.Core.Story.LevelRecipe Recipe, bool Save);
    public sealed record StoryWish(string Name, int Levels, int Difficulty, int Volume, bool Retro, bool UseAi, bool UseAiImages);
    public sealed record SurvivalWish(string Name, string Kind);

    private static LevelWish? _level;
    private static StoryWish? _story;
    private static SurvivalWish? _survival;

    public static void Open(LevelWish w) { _level = w; MainWindow.Instance.Navigate("niveaux"); }
    public static void Open(StoryWish w) { _story = w; MainWindow.Instance.Navigate("histoires"); }
    public static void Open(SurvivalWish w) { _survival = w; MainWindow.Instance.Navigate("survie"); }

    public static LevelWish? TakeLevel() { var w = _level; _level = null; return w; }
    public static StoryWish? TakeStory() { var w = _story; _story = null; return w; }
    public static SurvivalWish? TakeSurvival() { var w = _survival; _survival = null; return w; }
}
