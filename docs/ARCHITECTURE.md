# Architecture

## Choix techniques
- **C# / .NET 8, WPF**. L'appli est publiée en un seul `.exe` autonome (`win-x64`, `PublishSingleFile`, `SelfContained`) et compilée sur Linux grâce à `EnableWindowsTargeting`.
- **Cœur** (`Sor4.Core`, `net8.0`, sans interface). Il regroupe les formats, les réglages, la sauvegarde, les mods, le catalogue et les joueurs, et il est testé par des tests unitaires sous Linux.
- **Interface** (`Sor4.App`, `net8.0-windows`, WPF). Elle ne contient aucune logique de fichiers : tout passe par `ModStudio`.
- **Tests réels** : à faire sur un PC Windows, dans une copie du jeu, jamais sans sauvegarde.

## Structure du code

```
SOR4ModStudio.sln
├── src/Sor4.Core/
│   ├── Formats/      BinaryStrings (entier 7 bits + UTF-16LE), Bigfile, ProtoTree, ScaledInt, TextureTable
│   ├── Tweaks/       CharacterCatalog (jouables, champs connus), Tweaks (ITweak, WeaponPickupTweak,
│   │                 ZanWeaponTweak, HealthTweak, TweakSettings, TweakEngine)
│   ├── Game/         GameLocator (Steam, registre, bibliothèques ; abstractions testables), BackupManager,
│   │                 FileUtil (SHA-256, écriture atomique, builds connus, processus SOR4, AppPaths), GameLauncher
│   ├── Mods/         ModLibrary (import .zip/.7z/.rar, classement des fichiers, images PNG, compatibilité)
│   ├── Textures/     TextureCodec (PNG ↔ XNB ↔ DEFLATE), TextureMatcher + TextureIndex (image → texture du jeu)
│   ├── Catalog/      GameBananaClient (API v11, téléchargement avec progression), NexusMods
│   ├── Players/      IniDocument (INI préservant les lignes), Roster, PlayerPlanner, RageBotsConfig
│   └── ModStudio.cs  Orchestration : état, base, application des réglages, mods, joueurs, restauration
├── src/Sor4.App/     App, MainWindow (navigation, voile « occupé », glisser-déposer), Ui (fabriques),
│                     ThemedDialog (boîtes de dialogue au thème), Pages/ (Accueil, Mods, Joueurs, Réglages + Aide)
├── tests/Sor4.Core.Tests/   xUnit ; Fixtures/ (JSON GameBanana réels réduits, SoR4Bots.ini, mod_test.7z,
│                            mods_textures_chemins.txt = chemins seuls de 4 vrais mods de textures)
├── tools/research/bigfile_probe.py   sonde Python de recherche
└── assets/branding/  logo.svg, banner.svg
```

## Formats constatés (vérifiés sur les vrais fichiers, build Steam 10813006)

### `data/bigfile`
- Le fichier est un **flux DEFLATE brut**, sans en-tête zlib (`DeflateStream`). Une fois décompressé (74 463 279 octets), il contient :
  - `int32 LE` nombre d'entrées (24 326) ;
  - puis, pour chaque entrée : chaîne `typeName`, chaîne `name`, `int32 LE` taille, et `taille` octets de payload protobuf.
- **Chaîne** : longueur en octets codée en entier 7 bits (style `Write7BitEncodedInt`), suivie du texte en UTF-16LE.
- 29 types sont présents, dont SpriteData (22 513), CharacterData (237), AnimatedSpriteData, PickupData, LevelData, GameplayConfigData (`gameplayconfig`), SurvivalConfigData, LocalizationData…
- Certains noms apparaissent en double (même type et même nom) : l'ordre des entrées est donc conservé tel quel.
- **Garanties testées** :
  - relire puis réécrire le flux décompressé donne un résultat identique à l'octet ;
  - après recompression, la relecture est identique (les octets DEFLATE eux-mêmes peuvent différer).

### Payloads protobuf (sans schéma)
- `ProtoMessage` / `ProtoField` forment un arbre générique (numéro de champ, type de codage, valeur). Les sous-messages sont décodés à la demande, l'ordre des champs est conservé, et un champ non modifié garde ses octets d'origine.
- Seuls les champs modifiés sont ré-encodés, et la longueur des messages parents est recalculée.
- Le jeu encode explicitement les valeurs par défaut (par exemple un booléen à 0). L'arbre les conserve.
- **ScaledInt** : message dont le champ 1 (varint) vaut `valeur × 65536`. Une valeur négative est un int32 en complément à deux étendu sur 64 bits. Exemple : vie 100 → `{1: 6553600}`.

### CharacterData des personnages jouables
- Noms : `characters/sorN_playables/chrsorN…` (21 personnages). Les entrées contenant `special` ou `ultra` sont exclues : ce sont des sous-personnages.
- `9.1` = vie max (ScaledInt), 100 pour tous.
- `134` = peut ramasser les armes (booléen). Il vaut 0 pour Roo et Shiva (SOR3) ; un champ absent compte comme « faux ».
- `135.1` = arme remplacée au ramassage (référence vers un PickupData) : `objects/pickup_zan_ball` pour Dr Zan, vide pour les autres.

### GameplayConfigData `gameplayconfig`
- Contient des sous-messages de type « niveau de difficulté » :
  - 1 = vies en mode histoire ;
  - 4.1 = multiplicateur de vie de l'IA ;
  - 6 = étoiles de départ ;
  - 13 = vies en arcade ;
  - 18.1 = multiplicateur de dégâts de l'IA.
- Seuls les sous-messages 151 et 170 correspondent de façon sûre. Les dégâts ne font **pas** partie de la v0.1 (phase 4).

### `texture_table*`
- C'est une suite d'entrées `{ chaîne nom, int64 LE position, int32 LE taille }`, qui pointent dans `textures*` (même suffixe). Chaîne = longueur en octets (entier 7 bits) + UTF-16LE. Noms sans extension, par exemple `animatedsprites/sor1/playables/sprsor1blaze/sor1_blaze001`. Aucun nom n'est commun à deux tables.
- La première entrée est `blank`, en position 0, de taille 76.
- `TextureTable.ToBytes()` réécrit une table à l'identique (aller-retour testé).

  | Table | Nombre d'entrées | Fin de la zone utilisée (`max(position + taille)`) |
  |---|---|---|
  | `texture_table` | 13 721 | 2 881 407 807 (= taille de `data/textures`) |
  | `texture_table02` | 10 772 | 1 149 470 307 |
  | `texture_table08` | 1 309 | 11 250 355 |

### Textures dans `textures*`
- Chaque texture est un flux **DEFLATE brut** (sans en-tête zlib) contenant un fichier **XNB** :
  `"XNB" 'w'`, version 5, drapeaux 0, uint32 taille totale du XNB, entier 7 bits nombre de lecteurs = 1,
  chaîne 7 bits UTF-8 `Microsoft.Xna.Framework.Content.Texture2DReader`, int32 version 0, 7 bits ressources partagées 0,
  7 bits index de type 1, int32 format 0 (`Color`), int32 largeur, int32 hauteur, int32 niveaux de mip 1,
  uint32 taille des données = largeur × hauteur × 4, puis les pixels **RGBA 8 bits à alpha prémultiplié**. En-tête : 85 octets.
- Exemple vérifié : `sor1_blaze001`, 276 × 366, 61 317 octets compressés, XNB de 404 149 octets ; aucun pixel avec r, g ou b > a.
- `TextureCodec` : PNG (StbImageSharp) → RGBA → prémultiplication → XNB → DEFLATE, et l'inverse pour l'aperçu et les tests. Relire puis reconstruire le XNB d'une vraie texture redonne exactement les mêmes octets.

### `x64/SoR4Bots.ini` (mod tiers Rage Bots)
- Section `[Bots]` : `PnBot` (0/1), `PnCharacter` (nom Rage Bots, par exemple `Shiva`, `Roo_SOR3`, `DrZan_SOR3`), `PnColor` (`Default` ou un numéro) et `PnAggression` (`Low`, `Normal` ou `High`), pour n = 2 à 4. Le bot J3 a besoin du bot J2, et le bot J4 du bot J3.
- Section `[Brain]` : `BotSkill` (0 = Facile, 1 = Normal), `UsePickups`, `WeaponThrows`, `UseSpecials`, `FoodLifePercent`…
- `IniDocument` garde chaque ligne avec sa propre fin de ligne. Sans modification, l'aller-retour est identique à l'octet ; modifier une clé ne change que sa ligne.

## Dossier du jeu et sécurité
- **Détection** : `HKCU\Software\Valve\Steam\SteamPath`, puis les chemins par défaut, puis `steamapps\libraryfolders.vdf` (clé `path`), puis `steamapps\common\Streets of Rage 4`. Le build est lu dans `appmanifest_985890.acf`.
- **Fichiers gérés** : seulement ceux que l'appli écrit (`data\bigfile`, fichiers des mods actifs, `data\texture_table*` et la fin ajoutée de `data\textures*`, `x64\SoR4Bots.ini`). Les autres fichiers ne sont jamais modifiés : `x64\SDL2.dll` (proxy Rage Bots), `SDL2_real.dll`, `data\bigfile_rep8_18163_backup`, etc.
- **Sauvegarde** : avant la première modification d'un fichier, il est copié dans `%LOCALAPPDATA%\SOR4ModStudio\sauvegardes\<build>\`, avec `manifeste.json` (chemin, sha256, taille, date). Les fichiers ajoutés par l'appli sont aussi notés, pour pouvoir les supprimer à la restauration.
- **Référence « jeu d'origine »** : une copie `data\bigfile_*backup` laissée par un autre outil est proposée si elle est lisible. Elle est marquée « vérifiée » si son SHA-256 correspond au jeu d'origine connu pour ce build. Elle est copiée, jamais modifiée.
- **Écriture** : passage par un fichier temporaire `.sor4ms.tmp`, remplacement atomique, puis contrôle SHA-256. L'appli refuse d'écrire si le processus `SOR4` tourne.
- **Application des réglages** : elle part **toujours** du bigfile de base choisi (sauvegarde d'origine, référence vanilla, ou bigfile du mod actif), applique les réglages, écrit, puis relit le fichier pour vérifier.

## Mods
- Bibliothèque dans `%LOCALAPPDATA%\SOR4ModStudio\mods\<id>\`, avec un `mod.json` par mod.
- Import : `.zip` avec `System.IO.Compression`, `.7z` et `.rar` avec **SharpCompress 1.0.0 (licence MIT)**.
- Classement des fichiers :
  - `bigfile` ;
  - `texture_table*` et `textures*` ;
  - tout ce qui est sous `data/` ;
  - tout ce qui est sous `x64/`, ainsi que `SDL2.dll`, `SDL2_real.dll` et `SoR4Bots.ini` ;
  - le reste est ignoré, et les chemins en `..` sont refusés.
- Un seul mod « bigfile » actif à la fois ; les autres mods se combinent s'ils ne remplacent pas les mêmes fichiers. La fusion par différences est prévue pour une phase suivante.
- Désactiver un mod restaure ses fichiers depuis les sauvegardes, puis réécrit le bigfile si nécessaire.

## Mods de textures (archives de PNG)
- **Import** : les `.png` qui ne sont pas des fichiers du jeu sont copiés dans `mods/<id>/images/NNNN.png` (nom neutre), avec leur chemin d'origine et leur SHA-256 dans `mod.json`.
- **Correspondance** (`TextureMatcher`, `TextureIndex` = noms de toutes les tables) : chemin normalisé (minuscules, `/`, sans extension), puis
  1. une entrée correspond si son nom se termine par le chemin relatif de l'image, en retirant un à un les dossiers de tête de l'archive ;
  2. sinon nom de fichier unique dans le jeu ;
  3. sinon dossier du jeu « apparenté » à un dossier de l'archive (inclusion du nom ou d'un mot significatif, numéros de version ignorés) ;
  4. sinon même dossier du jeu que les autres images du même dossier de l'archive.
  Une image encore ambiguë n'est pas installée. Choix manuel : `ModInfo.TextureTarget` = dossier du jeu ; on cherche alors `cible/<chemin relatif>` en retirant les dossiers de tête.
- **Mesures sur 4 vrais mods GameBanana** (tables du build 10813006) : Nora (`sor4nora.zip`) 53/53 images reconnues (+ 1 lisez-moi ignoré), Axel SoR1 HD (`spsor1axel_-_v8.rar`) 46/46, Roo SOR3 (`sor3roo.rar`) 125/125, Shiva v5 (`shiva_v5.zip`) 0/60 automatiquement (60 ambiguës : `shiva001` existe dans `sprsor2shiva`, `sprsor3shiva` et `sprsor3shiva_jp`) puis 60/60 après choix manuel du dossier.
- **Installation : ajout + troncature** (`ModStudio.RebuildTextures`).
  1. Première fois pour une table : `BackupManager.EnsureTextureOrigin` sauvegarde `texture_table*` (quelques Mo) et note dans `manifeste.json` (`TextureOrigins`) la longueur et le SHA-256 de `textures*` (lecture complète avec progression). Si le fichier est plus long que `max(position + taille)` de la table, il a été modifié par un autre outil : cet état devient « l'origine » (`ModifiedBeforeUs`) et c'est signalé.
  2. Reconstruction : `textures*` est tronqué à la longueur d'origine, puis les textures de **tous** les mods de textures actifs (ordre de la bibliothèque, le plus récent gagne, conflits listés) sont **ajoutées à la fin** ; les positions/tailles sont changées dans la table d'origine, écrite ensuite par fichier temporaire + remplacement atomique. Les données sont écrites avant la table : une interruption laisse une table valide.
  3. Plus aucun mod sur un fichier : troncature à la longueur d'origine, contrôle du SHA-256, puis restauration de la table.
  4. « Revenir au jeu d'origine » (`RestoreAll`) tronque tous les `textures*` notés, vérifie leur SHA-256, puis restaure les tables comme les autres fichiers.
- Les mods de textures n'utilisent pas le bigfile : ils cohabitent avec un mod « bigfile » et les réglages maison. Ils sont exclusifs avec un mod qui remplace `texture_table*`/`textures*` en entier.

## Joueurs
- La vie et les armes sont stockées par **personnage** dans le bigfile. `PlayerPlanner` transforme les choix des joueurs en réglages par personnage. En cas de conflit, le plus petit numéro de joueur l'emporte, avec un avertissement.
- `TweakSettings.HealthByCharacter` remplace le multiplicateur global pour les personnages concernés.

## Catalogue
- **GameBanana API v11**, sans clé ; User-Agent `SOR4ModStudio/0.1.0`.
  - Liste : `Mod/Index?_nPerpage=20&_nPage=N&_aFilters[Generic_Game]=8173&_sSort=Generic_MostDownloaded|Generic_Newest|Generic_MostLiked`.
  - Recherche : `Util/Search/Results?_sModelName=Mod&_sOrder=best_match&_idGameRow=8173&_sSearchString=…&_nPage=N` (15 résultats par page). `Mod/Index` ignore `_sSearchString`.
  - Fiche : `Mod/{id}/ProfilePage` → `_aFiles[]` (`_sFile`, `_nFilesize`, `_sDownloadUrl`).
  - Téléchargement : `HttpClient` en flux, avec suivi des redirections, progression et fichier `.part`.
- **Nexus Mods** (sans Premium) : ouverture de la page, puis import manuel de l'archive (glisser-déposer accepté). Les liens `nxm://` viendront en phase 3.

## Combinaison de mods (phase suivante)
Chaque mod sera converti en **liste de modifications** par rapport au jeu d'origine : entrée par entrée, puis champ par champ grâce à `ProtoTree`. Ces listes seront ensuite fusionnées en signalant les conflits.

## Menu principal : « HISTOIRE PERSO » et « NIVEAUX PERSO » (0.1.49)
- **Données** (`StoryCampaign.Write`, `StoryMenu.Apply`) : l'histoire perso est écrite dans la **campagne n° 2** de `MetaGameConfigData` (champ 14, 3e occurrence) ; les campagnes 0 (histoire d'origine) et 1 (boss) restent identiques à l'octet. Moins de 12 chapitres : complétée par les chapitres d'origine de même rang (`PadWithOrigin`). Les libellés `JOIN` / `QUIT_ONLINE_SESSION` deviennent « HISTOIRE PERSO » / « NIVEAUX PERSO », les titres des chapitres vont dans `DBG_STAGE{n}` et `CHALLENGE_NAME_2_{i}`, et le bloc `gui_main_menu_screen` est resserré (5 valeurs, seulement si le fichier est celui attendu).
- **Lancement** (`MenuPatch.LaunchPatched`) : SOR4.exe est lancé avec `-noonline` (les entrées en ligne sont alors inutilisées), puis le code ajouté (`Game/menu-patch.json`, 744 octets, intégré à l'exe) est écrit en mémoire près du module, et 8 endroits du code du jeu y renvoient (construction du menu, actions des deux entrées, flux de la campagne, titres `STAGE_` → `DBG_STAGE` pour la campagne 2). Chaque endroit est vérifié octet par octet avant écriture : sur une autre version du jeu, rien n'est écrit. Aucun fichier du jeu n'est modifié par ce patch.

## Animations et événements des cartes neuves (0.1.50)
`Levels/MapEffects.cs` ajoute aux cartes neuves des objets **du jeu**, référencés par leur chemin (aucun fichier copié) :
- **Ambiances** et **flammes** (`NewMapSpec.Ambience`, `NewMapSpec.Lights`) : `FindInDecors` reprend les objets d'un décor du jeu qui utilisent l'animation (sprite animé = champ 11, chemin en 11.12.2.1, position en pixels en 11.2 ; émetteur de particules = champ 16, position en unités flottantes en 16.1, sprite en 16.5.101.1). `BuildDecor` les ajoute comme enfants (champ 5) de l'objet `DCR`, nommés `effet_N`. La pluie (rideau de 55 sprites du niveau 3-1) est répétée sur la largeur ; les émetteurs sont posés à intervalle régulier. Une flamme garde sa lueur (enfant à champ 13) et le défilement du fond (11.3 = 1,1). Le cache des dépendances du décor reçoit l'`AnimatedSpriteData` et sa première image.
- **Événements d'étape** (`MapStop.Event`) : `LoadTemplates` relit les nœuds de 2-1 (grille `hazard_door_prison`, prisonniers placés id 0, fonctions 58 « Opening »/« Closing », fonction 2 de libération), de 1-1 (Donovan au comportement 18 « DoorBreak », fonction 4 d'activation d'un personnage placé), de 2-2 (`object_door_police_station`) et de l'arène 3 de la Survie (`hazard_flame_thrower`, sans le lien 16.7 vers la buse dessinée). `StopSection` ajoute les nœuds au groupe de l'étape et les images clés à sa vague ; les ennemis de la grille sont retirés de la vague.

## Animations choisies automatiquement et supports dessinés (0.1.51)
- `MapEffects.SuggestAmbience/SuggestLights/SuggestEvent` choisissent d'après la description du lieu (mots entiers, français et anglais) ; `AssignEvents` place 0 à 2 événements, jamais sur la première étape ni sur celle de l'adversaire de fin. `StoryGenerator.FillEffects` les remplit pour chaque idée de niveau (plus d'événements en fin d'histoire) ; `ParseDesign` lit `ambience`, `flames` et `events` de l'IA de conception et complète ce qui manque.
- `NewMapSpec.AutoLights` : flammes automatiques. `MapSupports.Effective` calcule les flammes réelles (à la main + automatiques, chandelier = 3 bougies) ; `MapSupports.Paint` peint les supports (petit moteur anticrénelé : formes à contour d'encre, dégradé, grain, hachures, ombre, lueur) dans l'image au moment de `BuildTextures`. L'image rangée dans le dossier du niveau reste celle d'origine. Depuis la 0.2.1, `Paint` peint aussi l'entrée de chaque porte défoncée (`MapEffects.DoorwaysPx`, même calcul que la position de la porte via `MapEffects.DoorX`), avant les supports. Depuis la 0.2.2, il peint de même la cellule derrière chaque grille (`MapEffects.GatesPx` / `GateX`, mur teinté par la moyenne du décor). La bulle de mise à jour lit les notes de toutes les versions sautées (`UpdateChecker.Pick`) et les met en forme avec `UpdateChecker.ReadableNotes`.
- Objets au sol et pièges (0.2.3) : `MapStop.GroundItems/GroundLoot/GroundItem` et `MapStop.Trap/Traps`. `MapEffects.PlacedNodes` copie un nœud du jeu comme modèle (objet ramassable du niveau 1-2 : champ 10 = PickupData ; piège : champ 16 = HazardData, `hazard_steam_jet_up` du niveau 5-1 ou `survival/hazard_fire_jet_up` de l'arène du volcan), le pose à `GroundPlaces`/`TrapPlaces` et décale la phase des pièges (16.4) pour qu'ils jaillissent à tour de rôle. `PlacedDeps` déclare les objets dans les dépendances et `NewMapBuilder.Validate` vérifie qu'ils existent. `AssignExtras` les tire au hasard d'après le lieu (`TrapFor`).
- Décors assemblés (0.2.3) : `Levels/GameDecors.cs`. `Pieces` lit chaque DecorData de l'Histoire, trace la zone de marche (calque « walkable », polygone en virgule fixe 16.16, 1 unité = 100 px) et découpe les portions où le haut du sol ne bouge pas (±20 px) en morceaux de 3 600 px au plus. `Render` redessine un morceau : sprites fixes de tous les calques visibles (sans lumières ajoutées 11.5 ni premier plan z > 1), triés par profondeur, arrière-plans (z < 0) réduits en hauteur et rapprochés du centre de la caméra (distance 6 000 px), échelle choisie pour que la profondeur du sol tienne entre les pixels 30 et 420. `GameTextures` lit les tables `texture_table*` et les fichiers `textures*` du jeu (lecture partagée) et recolle les tuiles d'un sprite (SpriteData 1 = cadre, 2 = tuiles). Un morceau couvert à moins de 80 % (`MinCoverage`, éléments animés non redessinés) n'est pas proposé. `Assemble` met les morceaux bout à bout avec un fondu de 220 px.
- Échelle des flammes : le champ 11.3 (deux flottants) du modèle du jeu est conservé et multiplié par `MapSupports.FlameFactor` (torche × 1,2, feu ramené à 1, bougie inchangée). Les ambiances gardent l'échelle d'origine.
- Décors prêts à l'emploi : `catalogue.json` peut porter `lights` (flammes déjà dessinées, repérées une fois pour toutes) ; `StandardBackground.Lights` → `MapChoice.Lights` → `ExistingMaps.FitTo`, qui remplace alors les flammes automatiques.

## Fiabilité et suivi (0.1.56)
- `LevelsPage` est découpée en classes partielles : `LevelsPage.cs` (construction, captures), `.List` (liste, histoire perso, cochés), `.Analyse` (`DecorAnalyzer`), `.Import` (dossier, nouveau niveau, import), `.Images` (fonds), `.Editeur` (carte et étapes), `.Enregistrement`.
- `MenuPatch.CheckFile` contrôle SOR4.exe sur disque (sections PE, octets attendus ; le fichier Steam protégé les garde en clair) avant le lancement : version non prise en charge ➜ lancement normal et `MenuPatch.UnsupportedVersion`, sans `-noonline`.
- `Diagnostics.Build` (Sor4.Core) : texte du bouton « 📋 Copier le diagnostic » (❓ Aide), dossier utilisateur et clés masqués.
- `MapAnalyzer` : l'IA peut donner l'endroit d'un événement (`{"kind","x"}`), placé sur l'étape du milieu la plus proche (`MapAnalysis.Spots`).
- Mode capture : `controle.txt` liste les textes sur une ligne plus larges que leur place ; `tools/recette-captures.ps1` lance la série de captures standard sur une copie des données avant chaque publication.
- Exe unique compressé (`EnableCompressionInSingleFile`) : 71 Mo au lieu de 152.

## Assistant de création d'un niveau complet (0.1.52)
- `LevelRecipe` (Sor4.Core/Story) porte tous les choix ; `ApplyEnemies` (étapes, difficulté via `Strength`, rétro en 2e moitié, adversaire de fin, objets cassables) puis, la carte connue, `ApplyEffects` (ambiance, flammes automatiques sauf décor aux flammes dessinées, événements via `FillEffects`/`AssignEvents`).
- `Assistant.LevelWish(Name, Map, Value, Scene, Recipe, Save)` ; `LevelsPage` crée le niveau à l'arrivée puis `FinishWishAsync` prépare la carte (`UseStandardAsync`, image, `DrawAiAsync`), retire des étapes du milieu si le décor est trop court, applique les effets et enregistre (`SaveAsync`), puis rouvre le niveau. Échec de la carte : carte dessinée par le logiciel, non enregistré.
- Capture : `SOR4MS_SHOTSTEPS=niveaux@assistant-<id du décor>` crée et enregistre un niveau d'essai complet (dossier de données de test uniquement).

## Arènes de Survie créées (0.2.4)
- Modèle : un `CustomLevel` dont `NewMapSpec.Arena` = clé du lieu (`SurvivalBiome.Key`, champ 4 du lieu dans `survivalconfig`) ; `CustomLevel.IsArena`. Une seule « étape » (`Stops[0]`) porte pièges, objets au sol et ambiance ; pas d'ennemis : les vagues sont celles de la Survie. Stockage : même `LevelLibrary` et même `State.Levels` que les niveaux ; filtrées hors de 🛠️ Niveaux, de `MyStorySlots` et du `MapPool`.
- Écriture (`NewMapBuilder.WriteArena`, `Levels/NewMapArena.cs`) : image et décor comme une carte neuve (`BuildSprite`, `BuildDecor`), largeur 2 900 à 3 600 px (`FitArena`). Le LevelData copie l'arène d'origine du lieu (`ArenaTemplate` = 1re arène listée) : champs racine et **seulement le groupe « Init »** (départ, minuteur des vagues, points d'apparition champ 18, `activable_portal`, `activable_bonus`). Les autres groupes (pièges tirés au hasard, champ 20 = poids, ex. « Jets6 » : 10, « Empty » : 40) sont dessinés sur l'ancienne carte et ne sont pas repris. Les positions sont recalées linéairement du rectangle de sol de l'ancien décor (`WalkBounds` : zones « walkable », type 0) vers celui de la nouvelle carte (`ArenaWalk`). `MapEffects.PlacedNodes` ajoute objets au sol et pièges au groupe Init. Dépendances : celles de l'arène d'origine sans son décor, plus le nouveau décor et les objets posés.
- 0.2.5 : `ArenaTemplate` prend l'arène du lieu qui a le plus de nœuds hors groupe Init ; avec `NewMapSpec.GameHazards` (défaut vrai), tous ses groupes d'événements sont recopiés, positions recalées comme Init (sauf le minuteur, champ 9, laissé en place). Lance-flammes : leur buse fait partie du décor du jeu, absent des cartes créées (le feu sortait de nulle part). `MapEffects.DecorObjects` pose des copies des bases animées `flamethrower_base` du décor `NewMapBuilder.FlameThrowerDecor` (arène des gladiateurs : 6 buses, `FlameNozzles` ; étapes « lance-flammes » des niveaux : 2 par étape, `StopFlames`, à `NozzleInset` du bord pour rester à l'écran), comme simple décor : le lien 11.20 de la base et le lien 16.7 du piège sont retirés, car un piège relié à une buse ne tire plus (vu en jeu). `KeepsPlaceHazards` exclut le lieu rétro (alien SOR2 en pixels d'époque sur un décor peint). `ArenaScenes` donne 3 scènes par lieu, `ArenaHazardHint` ajoute à la demande d'image la place à laisser aux pièges (buses aux bords, ciel pour les éclairs et météores, lianes…). Toutes les demandes à l'IA sont en français.
- 0.2.6 : `NewMapBuilder.RandomArena(biome, rnd)` (scène parmi `ArenaScenes`, ambiance `AmbienceFor`, 0 à 3 objets au sol d'un genre tiré, pièges du lieu) et `ArenaName(scene)` (début de la scène, 40 caractères, coupé avant un complément). Page Survie : `RandomArenaAsync` (lieu tiré parmi `OpenBiomes`, image IA, éditeur prérempli) et `ArenaSetAsync` (une arène par lieu ouvert, chacune enregistrée dès qu'elle est prête, puis une `CustomSurvival` qui les coche toutes). `FitArenaImage` et `ArenaAiPrompt` sont partagés avec le bouton ✨ de l'éditeur. 0.2.7 : `RenameForScene` (le nom suit la scène s'il en venait, « Dojo 2 » compris) ; « 🎲 Autre scène » passe par `SetScene` et, sur une image IA, demande à repeindre (`PaintAsync`) et revient à l'ancienne scène sans nouvelle image.
- Pièges : seuls ceux d'une arène de Survie (`TrapWorksInArena` : modèle pris dans `levels/survival/…`, soit la lave). Vu en jeu : `hazard_steam_jet_up` (niveau 5-1) ne s'affiche pas en Survie.
- `survivalconfig` (`SurvivalConfig.AddArenas`) : pour chaque lieu, une entrée champ 3.1 est ajoutée par arène, copiée de la 1re entrée du lieu avec le chemin du niveau remplacé ; `ArenasOnly` retire les entrées du jeu de ce lieu. `ModStudio.WithArenas` ajoute aux réglages appliqués les arènes cochées dans la survie choisie, pour que `LevelsTweak` les écrive.
- Révision du moteur de réglages : 29.

## Netteté des images de carte (0.2.8)

- Constat mesuré sur Unsloth Studio + FLUX.2 klein 4B : 2 048 px au plus par côté en création ; l'inpainting (ajouts d'une rue, masque) rend au plus ~1 Mpx (1 552 x 656 pour 1 792 x 768 demandé) ; `init_image` sans masque passe en flux « reference » (nouvelle image, `strength` ignoré) ; pas de `hires` sur ce modèle.
- `Textures/ImageScale` : `Lanczos` (2 passes, parallèle), `Sharpen` (masque flou 3 x 3), `Tiles` (carrés de 1 024 px, recouvrement ≥ 128) et `Blend` (fondu sur 96 px, bords d'image en poids plein). `MapImage.FitHeight` et `ChainedMap.Resize` passent par Lanczos ; accentuation 0,45 si l'agrandissement dépasse 1,15.
- `AiMaps.FinishAsync` : après la chaîne locale, chaque morceau est repeint par inpainting à masque plein (`DrawFromAsync(..., width, height)`), force `HdStrength` = 0,35, puis fondu. Morceau en échec : image agrandie gardée, journal. Réglage `AiSettings.HdFinish` (`tout` / `arenes` / `jamais`).
- `AiSettings.Upgrade()` (appelé au chargement) : 1 792 x 768 ➜ 2 048 x 880 une seule fois (`SizeRevision` = 1).

## Choix du modèle d'images (0.2.9)

- Constat : `/v1/images/generations` d'Unsloth Studio ignore le champ `model` et dessine avec le modèle chargé (aucune erreur).
- `ImageModelPreset` (`Fast` = 4B Q4_K_M, `Pretty` = 9B Q5_K_M, base laissée à Unsloth) ; `AiClient.EnsureImageModelAsync` lit `/api/inference/images/status` et appelle `LoadImageModelAsync` si le dépôt ou le fichier diffère. Appelé au début de `AiMaps.DrawAsync`.
- `AiStatus.CheckLocalAsync` : pour un modèle hors préréglages non chargé, avertit au lieu de laisser dessiner avec un autre.
- Essai comparatif (arène porte-avions, 2048x880 + finition) : 4B 20 s + 73 s ; 9B 38 s + 158 s, nettement plus propre ; Z-Image Turbo écarté (personnages, vue plongeante, style plat).
- Niveau 16 000 px (7 images + 36 morceaux de finition) : 4B 141 s + 316 s ; 9B 342 s + 759 s.

## Liste et conseil des modèles d'images (0.2.10)

- `ImageModelPreset` : `Best` (FLUX.3 klein Q8_0, `Inpaint=false`), `Pretty` (9B), `Fast` (4B) ; `Recommend(vram)` : ≥ 11,5 Go ➜ Best, ≥ 7,5 ➜ Fast, sinon null, inconnu ➜ Fast ; `Fits(vram)`.
- `AiClient.HardwareAsync` (`/api/system/hardware`, `/api/system/disk`), `DownloadBytesAsync` (`/api/inference/images/download-plan`, `total_bytes` = reste à télécharger, 0 = déjà là), `LoadedCanInpaintAsync`.
- FLUX.3 klein : 2 048 px par côté au plus ; `mask_image` refusé (« inpaint is not supported ») ; image de départ sans masque : copie quasi identique, force ignorée. D'où : arènes avec FLUX.3 sans finition ; niveaux (`EnsureImageModelAsync(needInpaint: true)`) avec le 9B s'il est téléchargé, sinon le 4B.
- `SetupPage.ImageAiStep.ShowModels` : une seule liste à la fois (compteur `listRun`).
- Mesures : FLUX.3 2 048 x 880 en 57 s ; arène complète dans le studio en 165 s ; bascule FLUX.3 ➜ 9B ➜ FLUX.3 vérifiée.

## Niveaux par tronçons (0.3.0)

- `Story/SectionMap.cs` : `Plan` (un tronçon = `SectionWidth` ≈ 3 258 px à 1 400 de haut), `SectionPrompt` (lieu + `Focus` variable selon le tronçon et la graine + `NoLetters`), `Harmonize` (moyenne/écart par canal recalés sur la moyenne des tronçons, mur et sol séparés, 80 %), `Stitch` (bout à bout), `Joins`/`WindowX`/`SeamMask`/`SeamInit`/`PasteSeam`/`CrossFade`.
- Raccord : fenêtre de 1 024 x 880 centrée sur la jonction ; bande de ±176 px (+ fondu 64) remplacée dans l'esquisse par un dégradé horizontal entre ses bords puis floutée (sans cela l'IA recopiait la coupure), repeinte à force 1,0 avec masque, recollée avec fondu. Échec ➜ `CrossFade`.
- `AiMaps.DrawAsync` (IA locale) : tronçons sans esquisse (`DrawFromAsync` avec `init` vide ➜ pas d'`init_image`), puis `SeamsAsync` avec `AiClient.SeamModelAsync` (modèle choisi s'il repeint, sinon 9B s'il est sur le PC, sinon 4B s'il est sur le PC, sinon aucun) et `EnsureLoadedAsync`. Finition HD seulement si les tronçons viennent d'un modèle qui repeint (4B / 9B).
- L'ancienne chaîne (`ChainedMap.FirstGuide`/`NextGuide`/`Mask`/`MatchColors`/`Stitch`) n'est plus appelée pour les cartes ; `ChainedMap.Resize`, `ToMap` et `FloorLine` restent utilisés.

## Qualité haute et temps estimé (0.3.1)

- `Ai/MapTime.cs` : `Seconds(preset, width, arena, high, wanted)` d'après les mesures sur RTX 3060 (tronçon FLUX.3 58 s, 9B 38 s, 4B 20 s ; raccord 30 s (15 s pour le 4B) ; morceau HD 20 s (9 s pour le 4B) ; chargement 25 s aller et retour pour FLUX.3) ; `Text` (« environ 6 min », « environ 1 h 05 »). Null hors modèle local connu.
- `StoryGenerator.LevelWidth(stops)` / `StoryWidths(levels, volume)` : même calcul que la génération (4, 5 ou 6 étapes, jusqu'à 2 de plus vers la fin).
- `App/QualityBox.cs` : case + ligne de temps ; cochée = `AiSettings.HdAll`, décochée = `HdNever` (même réglage que Réglages ➜ 🤖). Utilisée dans `StoriesPage` (avec `count` et `vol`), `LevelsPage.Editeur` (`AiMapWidth`) et `SurvivalPage.Arenes` (arène seule, et une par lieu ouvert).
- `AiMaps.FinishAsync` : si le modèle chargé ne repeint pas une zone (FLUX.3), charge `SeamModelAsync()` et passe à `HdStrengthOverFlux` = 0,6 ; ajoute `HdDetail` à la consigne. La finition n'est plus sautée après des tronçons FLUX.3.

