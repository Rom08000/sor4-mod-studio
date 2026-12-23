# Étude : créer un niveau et le rendre jouable depuis le menu

État : **étude faite sur les données du jeu** (build 10813006, `bigfile` d'origine). Rien n'est encore essayé en jeu.

## 1. Ce qui compose un niveau

Un niveau du mode Histoire repose sur 4 types de données du `bigfile`, reliées entre elles par leur chemin :

| Donnée | Exemple | Rôle |
|---|---|---|
| `LevelData` | `levels/main_campaign/lvl_stage1_1` | Le **scénario** : sections, vagues d'ennemis, objets, caméra, musique, sortie vers le niveau suivant |
| `DecorData` | `decors/main_campaign/stage_1/lvl_1/dcr_stage1_1` | La **carte** : calques d'images (fond, sol, premier plan), animations de décor (pigeons, flammes), **zone où l'on peut marcher** |
| `SpriteData` | `decors/main_campaign/stage_1/lvl_3/png/quaie_1` | Une image de décor, qui pointe vers une texture |
| Textures | fichiers `textures*` et `texture_table*` | Les images elles-mêmes |

Le jeu en contient 89 (`LevelData`) : 39 pour l'Histoire, 4 niveaux bonus, Survie, Versus, Entraînement, Boss Rush, plus 2 niveaux de test des développeurs et une salle des armes.

### Le scénario (`LevelData`)
- Champ 1 : la carte utilisée (`DecorData`).
- Champ 101, répété : les **sections**, chacune avec son nom (`Init`, `Wave1` … `Wave6`, `NextLevel`). Le niveau 1-1 en a 11.
- Chaque section contient des **événements** placés sur la carte (position en x/y). Les types repérés :
  - apparition d'un ennemi (`characters/sor4_enemies/galsia/chrsor4_l0_galsia`…) : 61 apparitions dans le niveau 1-1 (Galsia ×21, Donovan ×15, Signal ×14, B.T. ×8, Koobo ×2, Antonio ×1) ;
  - objet cassable et son contenu (poubelle → pomme, argent) ;
  - déclencheurs (zone atteinte, vague terminée), musique (`Music_level01!…`), message « GO » ;
  - fin du niveau (`NextLevel`).
- C'est ici que se règle le **nombre d'ennemis** : il suffit d'ajouter, retirer ou remplacer des apparitions.

### La carte (`DecorData`)
- Des calques d'images nommés (`ul1_mur`, `ul4_quai`, `ul8_immeuble`…), chacun pointant vers une `SpriteData`.
- Une zone `walkable` qui délimite le sol praticable.
- Des éléments animés repris d'autres niveaux (fumée, poussière, torches).

## 2. Ce qui permet de jouer un niveau depuis le menu

- **La liste des niveaux de l'Histoire est dans les données** : `MetaGameConfigData`, champ 14. Le premier bloc contient les 12 chapitres, chacun avec la liste de ses niveaux (chapitre 1 = `lvl_stage1_1`, `1_2`, `1_3`) et deux seuils de score. Le second bloc contient le Boss Rush, les niveaux de test et la salle des armes.
- **Les entrées du menu principal ne sont pas modifiables** : Histoire, Arcade, Boss Rush, Combat, Entraînement, Survie sont créées par le programme du jeu. On peut changer leur apparence, pas en ajouter une. L'éditeur communautaire *Pandora's box* (2023-2025) arrive à la même conclusion. Ajouter une entrée « Mes niveaux » obligerait à modifier `SOR4.exe`, ce qui est exclu.
- **La voie possible** : passer par l'Histoire et sa sélection de chapitre. Deux façons :
  1. **Remplacer** un ou plusieurs chapitres par les nouveaux niveaux (par exemple « Chapitre 1 » joue la nouvelle carte). C'est sûr : le jeu affiche toujours 12 chapitres.
  2. **Ajouter** un 13e chapitre à la liste. À vérifier en jeu : l'écran de sélection et la carte des chapitres (`gui_stage_map`) pourraient ne prévoir que 12 cases.
- Dans les deux cas, le logiciel proposerait une page « Niveaux » : choisir une « campagne personnalisée », puis un bouton « Remettre l'Histoire d'origine ».

## 3. Les vraies nouvelles cartes

- **Nouvelles images** : le logiciel sait déjà ajouter des textures en fin des fichiers `textures` (mods PNG et tenues). Il faut en plus créer une `SpriteData` par image, puis une `DecorData` qui les place en calques. *Pandora's box* le fait aussi, ce qui confirme que le jeu accepte de nouvelles images dans ses fichiers de textures. En revanche, il n'accepte pas de paquet de textures séparé.
- **Sol praticable** : il faut tracer la zone `walkable`. Dans le logiciel, il suffirait de cliquer les coins du sol sur l'image.
- **Musique** : impossible d'en ajouter (format audio du jeu fermé). On choisit une musique existante.
- **Images** : un fond de niveau SOR4 fait plusieurs milliers de pixels de large, découpé en calques. L'utilisateur fournit ses images (dessinées, ou tirées d'un autre jeu pour un usage personnel). Le logiciel les découpe et les place.

## 4. Étapes proposées, de la moins chère à la plus chère

| Étape | Contenu | Coût estimé | Incertitude |
|---|---|---|---|
| A | Décoder les sections, événements et apparitions (types, positions, déclencheurs) et les afficher dans une page « Niveaux » en lecture seule | 2-3 jours | faible |
| B | **Campagne personnalisée** : choisir l'ordre des niveaux existants par chapitre (y compris Survie, Boss Rush, niveaux bonus), avec retour à l'Histoire d'origine | 2 jours | moyenne : enchaîner un niveau d'un autre mode peut planter |
| C | **Éditeur de vagues** : nombre et type d'ennemis par vague, objets cassables et leur contenu, boss | 1 semaine | moyenne |
| D | **Nouvelle carte** à partir d'images de l'utilisateur : calques, zone praticable, caméra, puis un scénario créé avec l'étape C | 2-4 semaines | **forte** : caméra, limites de défilement, collisions et profondeur des calques non décodées |
| E | 13e chapitre dans le menu au lieu d'un remplacement | 1-2 jours à essayer | forte : peut-être limité par le programme du jeu |

Premier essai conseillé : l'étape B, avec un test simple en jeu. Le chapitre 1 de la copie de test jouerait le niveau 2-1 puis un niveau de Survie. On verrait ainsi tout de suite si le jeu accepte un enchaînement modifié.

**État (0.1.21)** : B et E sont programmées sous forme d'« histoires » (page Histoires, choix de l'histoire jouée sur l'Accueil). Une histoire remplace la liste des chapitres de `MetaGameConfigData` (champ 14, 1re occurrence) ; les chapitres ajoutés reprennent les seuils de score du 12e. L'écriture est vérifiée sur la copie de test (13 chapitres relus, retour à l'origine identique), mais rien n'est encore essayé en jeu.

## 5. Ajout de personnage : reprendre la méthode des pièces

Un personnage ajouté (étape 2 de l'assistant) doit avoir **sa propre carte des pièces**, comme les 22 personnages actuels (`parts.json`) :
- ses vraies pièces nommées (pas de catégories génériques) ;
- pour chaque pièce, ses couleurs repères et sa place sur le corps ;
- les tenues 2 à 4 dérivées de la tenue d'origine (`PartModel.Derive`).

Pour des images fournies par l'utilisateur, le logiciel proposera un étiquetage guidé. Il regroupe les couleurs, l'utilisateur clique et nomme chaque pièce, et le résultat est enregistré dans le même format. Sans cette étape, les raccourcis ne seront pas proposés.


**État (0.1.22)** : page Niveaux. Une étape = copie d'un LevelData du jeu ajoutée sous `levels/mes_niveaux/<id>/etapeN` (l'original reste intact). Ennemis : chaque chemin `characters/…_enemies/…` de la copie est remplacé (correspondance type par type). Nombre : les actions d'apparition (événement 9 → action 1 → 2.44.1.1 = personnage) sont dupliquées ou retirées, au moins une par liste ; les ennemis placés (événement 4) ne changent pas. Boss : les chemins des boss SOR4 sont remplacés par la version « Survie » choisie ; sans boss, une apparition est ajoutée à la dernière vague. Jeu : histoire « 🛠️ Mes niveaux ». Rien d'essayé en jeu.
