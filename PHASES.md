# Phases

| Phase | Contenu | État |
|---|---|---|
| 0 | Dépôt, documents de suivi, accès de test au PC Windows | ✅ fait |
| 1 | Lecture/écriture du `bigfile` (décompression, protobuf), sauvegarde et restauration, détection du jeu | ✅ fait (v0.1), à valider sous Windows |
| 2 | Application `.exe` : accueil, gestion des mods installés, activation/désactivation | ✅ fait (v0.1), à valider sous Windows |
| 2 bis | Mods de textures en PNG (archives GameBanana) : correspondance image → texture, choix manuel du personnage, installation par ajout en fin de `textures*` et retour exact par troncature | ✅ fait (non publié) : testé sous Linux sur faux jeu et sur les 4 archives réelles ; **à valider sous Windows et en jeu** |
| 3 | Catalogue GameBanana (API publique) et Nexus Mods | 🟡 partiel : GameBanana complet (recherche, tri, téléchargement et installation dans l'appli). Nexus : ouverture de la page et import d'archive. Reste à faire : liens `nxm://` |
| 4 | Réglages maison : armes ramassables, vie, dégâts, reprise en Survie | 🟡 partiel : **armes et vie faites**, **dégâts et Survie à faire** |
| 4 bis | Multijoueur local (1 à 4 joueurs) et bots « Rage Bots » | ✅ fait (v0.1) : réglages par personnage, conflits signalés |
| 5 | Assistant personnage, étape 1 : recoloriage et assemblage de sprites existants, **clonage de personnage** | à faire |
| 6 | Assistant personnage, étape 2 : IA locale | à faire |
| 7 | Manuel complet illustré, installeur, version 1.0 | à faire |

Le clonage de personnage (phase 5) permettra à deux joueurs qui prennent le même personnage d'avoir des réglages différents.

## Détail v0.1
- Fait : « armes pour tous » (champ 134), option Zan (champ 135.1) et vie de 50 à 300 % (champ 9.1), sur les 21 personnages jouables. Les sous-personnages `special` et `ultra` sont exclus.
- Fait : page Joueurs. La vie et les armes sont stockées **par personnage** dans le `bigfile`. Si deux joueurs prennent le même personnage avec des réglages différents, le plus petit numéro l'emporte et un avertissement s'affiche.
- Fait : édition de `x64\SoR4Bots.ini` (Rage Bots), sans jamais toucher aux DLL.
- Dégâts : l'interface (`ITweak`) est prête, mais l'emplacement des niveaux de difficulté dans `GameplayConfigData` n'est pas confirmé. Seuls les sous-messages 151 et 170 correspondent de façon sûre. → **Dégâts : phase 4.**

## Points ouverts
- Reprise du niveau perdu en Survie : il faudra peut-être modifier `SOR4.exe` (le code du jeu) plutôt que le `bigfile`. Faisabilité à vérifier en phase 4.
- **Combinaison de plusieurs mods « bigfile »** : en v0.1, un seul est actif à la fois. Prochaine étape : calculer les différences de chaque mod par rapport au jeu d'origine (entrée par entrée, puis champ par champ grâce à l'arbre protobuf), puis les fusionner en signalant les conflits.
- Clonage de personnage (phase 5) : dupliquer une entrée `CharacterData` pour qu'un deuxième joueur ait ses propres réglages.
- Validation sous Windows et en jeu de toutes les fonctions v0.1.
- Mods de textures : vérifier en jeu qu'une texture ajoutée en fin de `textures` (dimensions différentes de l'original) s'affiche correctement ; vérifier le thème sombre des listes, onglets et dialogues.
