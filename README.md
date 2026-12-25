<p align="center">
  <img src="assets/branding/banner.svg" alt="SOR4 Mod Studio — Prêt à cogner ?" width="100%">
</p>

<p align="center">
  <img alt="Plateforme Windows" src="https://img.shields.io/badge/plateforme-Windows%2010%2F11-0078D6?style=for-the-badge&logo=windows&logoColor=white">
  <img alt=".NET 8" src="https://img.shields.io/badge/.NET-8-512BD4?style=for-the-badge&logo=dotnet&logoColor=white">
  <img alt="Version 0.2.3" src="https://img.shields.io/badge/version-0.2.3-FF8A1F?style=for-the-badge">
  <img alt="Statut : stable" src="https://img.shields.io/badge/statut-stable-2EA44F?style=for-the-badge">
  <img alt="Licence : à définir" src="https://img.shields.io/badge/licence-%C3%A0%20d%C3%A9finir-lightgrey?style=for-the-badge">
  <img alt="Solo uniquement" src="https://img.shields.io/badge/mode-solo%20uniquement-FF3D3D?style=for-the-badge">
</p>

<p align="center">
  <img src="assets/branding/logo.svg" alt="Logo SOR4 Mod Studio" width="96">
</p>

<p align="center">
  <a href="https://github.com/Romain08000/sor4-mod-studio/releases/latest/download/SOR4ModStudio.exe"><img alt="Télécharger SOR4ModStudio.exe (0.3.1)" src="https://img.shields.io/badge/%E2%AC%87%EF%B8%8F%20T%C3%A9l%C3%A9charger-SOR4ModStudio.exe%20(0.3.1)-2EA44F?style=for-the-badge"></a>
  <br><sub>Toutes les versions : <a href="https://github.com/Romain08000/sor4-mod-studio/releases">Releases</a> (fichier dans « Assets »). Windows peut afficher un avertissement SmartScreen : l'exe n'est pas signé.</sub>
</p>

**SOR4 Mod Studio** est un logiciel Windows en **un seul fichier `.exe`** pour installer des mods de **Streets of Rage 4** (version Steam), régler le jeu à votre goût et préparer des parties à plusieurs, bots compris. Tout se fait dans la même fenêtre : pas de navigateur, pas d'explorateur de fichiers, pas de ligne de commande. Une **configuration initiale guidée** et un **assistant de création** vous accompagnent pas à pas.

<p align="center">
  <img src="docs/images/capture-niveaux.png" alt="SOR4 Mod Studio : la page Niveaux" width="88%">
</p>

> [!WARNING]
> **Campagne solo uniquement.** Les mods servent à jouer chez soi, seul ou en local. Ne jouez pas en ligne avec un mod actif.

> [!NOTE]
> Projet de fans, non officiel, sans lien avec Dotemu, Lizardcube ou Guard Crush Games. **Aucun fichier du jeu n'est distribué** : le logiciel modifie votre propre copie, après une sauvegarde automatique.

---

## ✨ Ce que fait la version 0.2

| | Fonction | Détail |
|---|---|---|
| 🚀 | **Configuration initiale** | Les réglages à faire une fois, dans l'ordre, avec leur état (✅) et un tutoriel : dossier du jeu, Rage Bots, clé gratuite Groq ou Gemini (essai en un clic), Unsloth Studio et chargement du modèle d'images conseillé avec barre de progression, dossier des niveaux. |
| 🧙 | **Assistant de création** | Un niveau complet en une page (décor parmi 38, ennemis, boss, animations, événements) créé d'un clic ; histoire ou survie en quelques questions. |
| 🔍 | **Détection du jeu** | Trouve Streets of Rage 4 dans toutes vos bibliothèques Steam et lit la version installée (build). Vous pouvez aussi choisir le dossier vous-même. |
| 🛡️ | **Sauvegarde automatique** | Chaque fichier du jeu est copié avant sa première modification, avec une empreinte SHA-256 vérifiée. |
| ↩️ | **Revenir au jeu d'origine** | En un clic, tout ce que l'appli a changé est remis en place puis vérifié. Les fichiers des autres outils ne sont jamais touchés. |
| 🍌 | **Catalogue GameBanana** | Parcourez, recherchez et triez les mods (les plus téléchargés, récents ou aimés), avec vignettes. **Téléchargement et installation dans l'appli**, avec barre de progression. |
| 📦 | **Archives .zip, .7z, .rar** | Import par bouton ou par **glisser-déposer** (pratique pour les mods de Nexus Mods). |
| 🧩 | **Bibliothèque de mods** | Activez, désactivez ou désinstallez vos mods. Un seul mod « bigfile » est actif à la fois ; les mods de textures ou d'outils se combinent. |
| 🖼️ | **Mods de textures (PNG)** | Les mods GameBanana faits de dossiers d'images PNG (sprites, portraits, HUD) s'installent : chaque image est associée à sa texture, avec un rapport (reconnues, ambiguës, ignorées) et un choix « Remplace quel personnage ? » si besoin. Le gros fichier `textures` n'est jamais réécrit : ajout à la fin, puis retour exact à l'origine. |
| 🗡️ | **Armes pour tous** | Roo, Shiva (SOR3) et les autres peuvent ramasser les armes ; Roo peut aussi frapper et les lancer. En option, Dr Zan garde les vraies armes. |
| ❤️ | **Vie** | Vie maximale des personnages jouables, de 50 % à 300 %. |
| 👊 | **Ennemis** | Dégâts de leurs coups (25 % à 200 %) et leur vie (25 % à 300 %), boss compris. |
| 🍗 | **Nourriture et armes** | Nourriture qui soigne jusqu'à 3 fois plus, armes jusqu'à 5 fois plus solides. |
| 🎚️ | **Profils en un clic** | Détente, Famille, Difficile ou Jeu d'origine. |
| 🔁 | **Reprise en Survie** | À chaque mort en Survie, le personnage revient sur place avec les étoiles choisies (jusqu'à 25), autant de fois que vous l'avez réglé. Aucun fichier modifié. |
| 🗂️ | **Vos parties** | Copie de la sauvegarde du jeu en un clic, et retour à une copie. |
| 🎨 | **Personnages** | Raccourcis propres à chaque personnage (Jupe, Bottes, Pelage, Gants…), ou clic sur une partie, puis une couleur, ombres gardées ; ou vos propres images. Aperçu avant/après. |
| 🛠️ | **Niveaux** | Créez vos niveaux sur une carte neuve (dessinée par l'IA, votre image, ou assemblée à partir de morceaux de rue des niveaux du jeu) : à chaque étape, les ennemis ligne par ligne (type et nombre), leur arrivée (par groupes, un par un, d'un coup) et leur côté ; animations du jeu (pluie, feuilles, torches, bougies, avec supports dessinés par le logiciel) événements d'étape (grille qui s'ouvre, porte défoncée, lance-flammes), pièges du jeu (jets de vapeur, jets de lave) et armes posées au sol, choisis automatiquement d'après le décor ; glissez-les dans une colonne de 12 chapitres (complétée par les chapitres d'origine). 38 décors prêts à l'emploi, import en masse d'un dossier d'images, suppression de plusieurs niveaux d'un coup. |
| 🪄 | **Histoire automatique** | Générez une histoire complète de 2 à 12 niveaux neufs, en crescendo (familles d'ennemis du jeu, mini-boss, boss de fin, tonneaux et butin), avec difficulté et volume au choix ; décors et idées par IA en option, ou reprise de cartes déjà créées. |
| 🧳 | **Configuration** | Export de vos réglages, joueurs, histoires et niveaux dans un seul fichier, et restauration sur ce PC ou un autre (sans les clés de l'IA). |
| 🏟️ | **Survie** | Des survies personnalisées qui remplacent le contenu du mode Survie : force des vagues, montée en puissance, étoiles, soin, armes. |
| 🗺️ | **Arènes de Survie** | Des cartes neuves ajoutées aux lieux de la Survie (peintes par l'IA dans le thème du lieu, votre image ou un décor du jeu), avec les pièges du lieu (boules, rochers, lasers, lance-flammes…), lave et objets au sol. Les vagues, bonus et portail restent ceux du jeu ; 8 arènes au plus par lieu. Ou tout au hasard : 🎲 une arène, ou 🎲 une par lieu d'un coup. |
| 🤖 | **IA (facultatif)** | IA locale (FLUX.3 klein, FLUX.2 klein 9B ou 4B, conseillé selon votre carte graphique et chargé automatiquement dans Unsloth Studio ; niveaux peints par tronçons variés, raccords repeints, case « Qualité haute » avec temps estimé) ou OpenAI pour dessiner les décors ; 🆓 Groq ou Gemini (gratuits), Claude, OpenAI ou IA locale pour imaginer les niveaux. Clés chiffrées sur le PC. |
| 📝 | **Demande envoyée à l'IA** | Visible (grisée) et modifiable : demande de conception d'une histoire, style des images. Un clic pour revenir à la demande automatique. |
| 📖 | **Histoire perso** | Le menu principal du jeu gagne **HISTOIRE PERSO** et **NIVEAUX PERSO** (vrais noms des chapitres), sous HISTOIRE et CHOIX DU NIVEAU qui restent d'origine. Ajout en mémoire au lancement, sans modifier SOR4.exe. |
| 👥 | **Joueurs (1 à 4)** | Une carte par joueur (J1 bleu, J2 rouge, J3 vert, J4 jaune) : humain ou bot, personnage, vie, armes. |
| 🤖 | **Bots « Rage Bots »** | Si le mod tiers Rage Bots est installé : choix des bots, de leur personnage, tenue, agressivité, niveau et comportement. |
| ⬆️ | **Mises à jour** | Vérification au démarrage ; un clic télécharge, vérifie l'empreinte et remplace l'exe, puis redémarre. |
| ▶️ | **Jouer** | Un gros bouton lance le jeu via Steam, ou directement `SOR4.exe` en secours. |

## 🖼️ Captures d'écran

> Vraies captures de la version 0.1.38, prises sous Windows sur une copie de test du jeu.

| 🚀 Configuration initiale | 🧙 Assistant de création |
|---|---|
| ![Configuration initiale](docs/images/capture-configuration.png) | ![Assistant](docs/images/capture-assistant.png) |
| **🏠 Accueil** | **🍌 Catalogue GameBanana** |
| ![Accueil](docs/images/capture-accueil.png) | ![Catalogue GameBanana](docs/images/capture-catalogue.png) |
| **📚 Bibliothèque de mods** | **👥 Joueurs et bots** |
| ![Bibliothèque](docs/images/capture-bibliotheque.png) | ![Joueurs](docs/images/capture-joueurs.png) |
| **🎨 Personnages** | **🛠️ Niveaux : liste et niveau choisi** |
| ![Personnages](docs/images/capture-personnages.png) | ![Niveaux](docs/images/capture-niveaux.png) |
| **📖 Mes histoires** | **🪄 Histoire créée automatiquement** |
| ![Histoires](docs/images/capture-histoires.png) | ![Histoire automatique](docs/images/capture-histoire-auto.png) |
| **🏟️ Survie personnalisée** | **🎛️ Réglages du jeu** |
| ![Survie](docs/images/capture-survie.png) | ![Réglages](docs/images/capture-reglages.png) |
| **🤖 Réglages de l'IA** | **❓ Aide : le manuel illustré** |
| ![Réglages de l'IA](docs/images/capture-reglages-ia.png) | ![Aide](docs/images/capture-aide.png) |

## 🚀 Démarrage rapide

1. **Téléchargez** `SOR4ModStudio.exe` et lancez-le. Rien à installer : .NET est inclus. Les versions suivantes s'installent ensuite depuis l'appli (bouton 🔄 / ⬆️).
2. Ouvrez **🚀 Configuration initiale** et suivez les étapes (le jeu est en général trouvé tout seul ; les IA sont facultatives et gratuites).
3. Installez un mod (**🧩 Mods ➜ Catalogue GameBanana ➜ Installer**) ou créez un niveau, une histoire ou une survie avec **🧙 Assistant**.
4. **▶ JOUER.** Pour tout annuler : **↩️ Revenir au jeu d'origine** (Accueil).

📖 Le mode d'emploi complet, pas à pas : [**docs/MANUEL.md**](docs/MANUEL.md). Il est aussi intégré à l'appli, mis en forme avec ses captures et un sommaire : menu **❓ Aide**.

## 🧭 Feuille de route

Voir [PHASES.md](PHASES.md) et le [journal des modifications](CHANGELOG.md). Prochaines étapes :
- reprise en Survie avec une question dans le jeu (« Reprendre ? ») ;
- personnage entièrement nouveau (nom, place dans le menu, coups) ;
- fusion de plusieurs mods « bigfile » ;
- liens `nxm://` de Nexus Mods ;
- arènes de Survie : importer une arène (carte ou image), comme pour les niveaux, et y placer objets (tonneaux, armes…), décors (boules, rochers…) et événements (volcans, flammes…) ;
- éditeur de carte (niveaux et arènes) : un onglet dédié pour placer précisément, à la souris, objets, décors et événements sur la carte.

## 🛠️ Pour les développeurs

```bash
dotnet test                       # tests du cœur (Linux ou Windows)
dotnet publish src/Sor4.App -c Release -r win-x64 --self-contained true \
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
  -p:EnableCompressionInSingleFile=true -o artifacts/publish
```

Les tests sur les vrais fichiers du jeu lisent le dossier indiqué par la variable `SOR4_SAMPLES` (ou `game-samples/`). Sans ces fichiers, ils sont ignorés. Ces fichiers ne sont jamais versionnés. Architecture et formats : [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).

## 🙏 Crédits

- La communauté de modding de Streets of Rage 4 : **Pandora's box**, **SOR4 Swapper**, **SOR4Explorer**, **bigfile_tools**, **Sor4 Mod Launcher** et **Rage Bots**. Leurs travaux publics ont servi à recouper les formats. **Aucun code n'en est copié.** Détails dans [docs/RECHERCHE.md](docs/RECHERCHE.md).
- [GameBanana](https://gamebanana.com/games/8173) pour son API publique, et les auteurs de mods.
- [SharpCompress](https://github.com/adamhathcock/sharpcompress) (licence MIT) pour les archives .7z et .rar.
- [StbImageSharp](https://github.com/StbSharp/StbImageSharp) (licence Unlicense OR MIT) pour la lecture des images PNG.
- Streets of Rage 4 © Dotemu / Lizardcube / Guard Crush Games. Streets of Rage © SEGA.
