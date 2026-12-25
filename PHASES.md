# Phases

| Phase | Contenu | État |
|---|---|---|
| 0 | Dépôt, documents de suivi, accès de test au PC Windows | ✅ fait |
| 1 | Lecture/écriture du `bigfile` (décompression, protobuf), sauvegarde et restauration, détection du jeu | ✅ fait (v0.1), à valider sous Windows |
| 2 | Application `.exe` : accueil, gestion des mods installés, activation/désactivation | ✅ fait (v0.1), à valider sous Windows |
| 2 bis | Mods de textures en PNG (archives GameBanana) : correspondance image → texture, choix manuel du personnage, installation par ajout en fin de `textures*` et retour exact par troncature | ✅ fait (non publié) : testé sous Linux sur faux jeu et sur les 4 archives réelles ; **à valider sous Windows et en jeu** |
| 3 | Catalogue GameBanana (API publique) et Nexus Mods | 🟡 partiel : GameBanana complet (recherche, tri, téléchargement et installation dans l'appli). Nexus : ouverture de la page et import d'archive. Reste à faire : liens `nxm://` |
| 4 | Réglages maison : armes ramassables, vie, dégâts, reprise en Survie | ✅ fait (0.1.4) : armes, vie, ennemis (dégâts, vie), nourriture, solidité des armes, profils, reprise en Survie v1 automatique, copies de sauvegarde. **À valider en partie.** Reste : « Reprendre ? » dans le jeu (v2) |
| 4 bis | Multijoueur local (1 à 4 joueurs) et bots « Rage Bots » | ✅ fait (v0.1) : réglages par personnage, conflits signalés |
| 5 | Assistant personnage, étape 1 : nouvelle apparence d'une tenue (recoloriage, images retouchées) | ✅ fait (0.1.4), à valider en jeu |
| 5 bis | Assistant personnage, étape 2 : personnage entièrement nouveau (nom, place dans le menu, coups, animations). Il devra avoir sa propre carte des pièces, comme en 0.1.20 (voir `docs/ETUDE-NIVEAUX.md` §5) | à faire, faisabilité à vérifier |
| 5 ter | Mode Histoire personnalisé : nouveaux niveaux, vagues et nombre d'ennemis | étape B faite en 0.1.21 : page Histoires (seconde histoire, chapitres de niveaux existants) et choix de l'histoire jouée sur l'Accueil ; écriture vérifiée sur la copie de test, pas encore essayée en jeu. 0.1.22 : page Niveaux (étapes sur les cartes du jeu, ennemis au choix, nombre × 0,5 à × 3, boss de fin), écriture vérifiée sur la copie de test, pas encore jouée. 0.1.23 : cartes entièrement neuves (image dessinée par le logiciel ou image de l'utilisateur), ennemis par étape (une ligne par type, arrivée par groupes / un par un / d'un coup, côté), fichiers et textures vérifiés sur la copie de test, pas encore joués. Suite : décors du jeu assemblés, image générée localement, objets cassables. Étude : `docs/ETUDE-NIVEAUX.md` |
| 6 | Assistant personnage, étape 2 : IA locale | à faire |
| 7 | Manuel complet illustré, installeur, version 1.0 | à faire |
| 8 | Arènes de Survie, étape suivante, comme pour les niveaux : importer une arène (carte `niveau.json` + image, ou une image seule), puis y placer librement les objets (tonneaux, caisses, armes…), les éléments de décor du jeu (boules à pointes, rochers sur lianes…) et, si besoin, des événements (volcans, jets de feu, lance-flammes…). Aujourd'hui l'éditeur d'arène propose seulement son image, 0 à 3 objets au sol, les jets de lave et les pièges du lieu tirés par le jeu. | à faire (plus tard) |
| 9 | Éditeur de carte, pour les niveaux et les arènes : un onglet dédié pour personnaliser précisément une carte, directement sur son image. On y place, déplace et supprime à la souris les objets (tonneaux, caisses, armes, nourriture…), les éléments de décor du jeu (boules à pointes, rochers, buses de lance-flammes…) et les événements (volcans, jets de feu, lance-flammes, porte défoncée, grille…), avec leur position exacte et leurs réglages. Le logiciel refuse ce que le jeu ne sait pas afficher à cet endroit. Aujourd'hui, ces éléments sont placés automatiquement à partir de choix simples (nombre d'objets, type d'événement par arrêt). | à faire (plus tard) |

Le clonage de personnage (phase 5) permettra à deux joueurs qui prennent le même personnage d'avoir des réglages différents.

## Détail v0.1
- Fait : « armes pour tous » (champ 134), option Zan (champ 135.1) et vie de 50 à 300 % (champ 9.1), sur les 21 personnages jouables. Les sous-personnages `special` et `ultra` sont exclus.
- Fait : page Joueurs. La vie et les armes sont stockées **par personnage** dans le `bigfile`. Si deux joueurs prennent le même personnage avec des réglages différents, le plus petit numéro l'emporte et un avertissement s'affiche.
- Fait : édition de `x64\SoR4Bots.ini` (Rage Bots), sans jamais toucher aux DLL.
- Dégâts : l'interface (`ITweak`) est prête, mais l'emplacement des niveaux de difficulté dans `GameplayConfigData` n'est pas confirmé. Seuls les sous-messages 151 et 170 correspondent de façon sûre. → **Dégâts : phase 4.**

## Points ouverts
- Reprise du niveau perdu en Survie, sans modifier `SOR4.exe` ni les fichiers de Rage Bots :
  - **v1 (automatique)** : pendant la partie, l'appli surveille le jeu ; quand le dernier joueur perd sa dernière vie, elle lui rend des vies et des étoiles (curseurs « Vies rendues », par défaut 3, « Étoiles rendues », par défaut 1, nombre de reprises par partie, illimité par défaut). Même niveau, bonus conservés. Notification Windows.
  - **v2 (question dans le jeu)** : afficher « Reprendre ? » dans le jeu au lieu de reprendre automatiquement (demandé par l'utilisateur, après validation de la v1).
- **Combinaison de plusieurs mods « bigfile »** : en v0.1, un seul est actif à la fois. Prochaine étape : calculer les différences de chaque mod par rapport au jeu d'origine (entrée par entrée, puis champ par champ grâce à l'arbre protobuf), puis les fusionner en signalant les conflits.
- Clonage de personnage (phase 5) : dupliquer une entrée `CharacterData` pour qu'un deuxième joueur ait ses propres réglages.
- Validation sous Windows et en jeu de toutes les fonctions v0.1.
- Mods de textures : vérifier en jeu qu'une texture ajoutée en fin de `textures` (dimensions différentes de l'original) s'affiche correctement ; vérifier le thème sombre des listes, onglets et dialogues.
- Événements de niveau : la porte défoncée est vérifiée en jeu (0.2.1, entrée peinte derrière elle). La grille qui s'ouvre est vérifiée en jeu (0.2.2, cellule peinte derrière elle). Les lance-flammes aux bords sont vus en jeu (0.2.3) ; en 0.2.5, leur buse du jeu est posée dans le décor et le jet en part (vu en jeu, niveau perso). Objets au sol, pièges (vapeur, lave) et décors assemblés à partir du jeu : 0.2.3.
- Arènes de Survie (0.2.5) : pièges du lieu repris (vu en jeu au lieu rétro : la boule de l'alien), nombre d'arènes borné à 8 par lieu, images IA dans le thème du lieu.
- Arènes au hasard (0.2.6) : « 🎲 Arène au hasard », « 🎲 Une arène par lieu » (avec sa survie) et « 🎲 Autre scène », essayés dans le studio : une arène au temple peinte par l'IA en 26 s, éditeur prérempli ; 5 arènes (une par lieu ouvert) peintes et enregistrées en 127 s, survie créée avec les 5. Pas encore jouées en jeu. 0.2.7 : « Autre scène » garde nom, description et image ensemble (essayé dans le studio : « Non » ne change rien, « Oui » repeint).
- Netteté des images (0.2.8) : taille 2048x880, agrandissement Lanczos, finition haute définition par morceaux avec l'IA locale (arène : 8 morceaux).
- Choix du modèle d'images (0.2.9) : 4B rapide ou 9B plus beau, chargé automatiquement dans Unsloth Studio.
- Liste des modèles d'images avec conseil selon la carte graphique, téléchargement en un clic, FLUX.3 klein pour les arènes (0.2.10).
- Niveaux peints par tronçons variés, couleurs accordées, jonctions repeintes ; FLUX.3 pour les tronçons, 9B/4B pour les raccords (0.3.0).
- Case « Qualité haute » avec temps estimé selon les choix (nombre de niveaux, volume, modèle), qualité haute aussi avec FLUX.3 (0.3.1).
- Arènes de Survie créées (0.2.4) : vues en jeu au dojo (carte, vagues, objets au sol, lave, bonus de fin). Pas encore vu : le passage par le portail vers le lieu suivant après une arène créée (l'essai automatique n'a pas réussi à ramasser le bonus), ni une arène dans un lieu plus loin que le dojo.
