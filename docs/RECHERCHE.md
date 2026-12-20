# État de l'art et crédits

| Outil | Rôle | Lien |
|---|---|---|
| Pandora's box (FuzzYetDeadly) | Éditeur avancé du `bigfile`, documentation des structures | https://github.com/fuzzyetdeadly/sor4-pandoras-box |
| SOR4 Swapper (honganqi) | Échange de personnages, objets, niveaux | https://github.com/honganqi/SOR4CharacterSwapper |
| SOR4Explorer | Extraction des textures | https://gamebanana.com/tools/7297 |
| bigfile_tools (JadingTsunami, GPL-2) | Éditeur de champs et de niveaux (Python) | https://github.com/JadingTsunami/bigfile_tools |
| Sor4 Mod Launcher | Bascule entre `bigfile` par lien symbolique | https://gamebanana.com/tools/22074 |
| Rage Bots | Mod tiers qui ajoute des bots (proxy `SDL2.dll`, réglages dans `SoR4Bots.ini`). SOR4 Mod Studio n'édite que l'INI, d'après le README public du mod | https://gamebanana.com/mods/742433 |
| sor4-43aspect | Exemple de correctif du `bigfile` et de `SOR4.exe` | https://github.com/jevonlipsey/sor4-43aspect |

Sources de mods : GameBanana (jeu 8173, API publique) et Nexus Mods (`streetsofrage4` ; téléchargement automatique réservé au Premium, sinon lien `nxm://`).

Règle : aucun code GPL n'est copié dans ce dépôt ; les formats sont réimplémentés à partir de la documentation publique, avec crédit.

## Crédits des constats de format (v0.1)
- **Numéros de champs** : ceux de `CharacterData` (9 = vie max, 134 = peut ramasser les armes, 135 = arme de remplacement) et de `GameplayConfigData` ont été **recoupés avec les définitions publiques de Pandora's box**, puis vérifiés sur les fichiers du jeu avec notre propre sonde (`tools/research/bigfile_probe.py`).
- **Aucune donnée ni aucun code n'a été copié** depuis Pandora's box, bigfile_tools (GPL-2) ou SOR4 Swapper. Le lecteur DEFLATE et protobuf est une réimplémentation maison.
- **Rage Bots** : les clés de `SoR4Bots.ini` et leurs valeurs (`BotSkill` 0/1, `PnAggression` Low/Normal/High, `PnColor` Default ou numéro) viennent du README public du mod.
- **API GameBanana** : la forme des réponses a été vérifiée par de vraies requêtes publiques, dont des extraits réduits servent de fixtures de test. La recherche passe par `Util/Search/Results`, car `Mod/Index` ignore `_sSearchString`.
