# Architecture

## Choix techniques
- **C# / .NET 8, WPF**, publié en un seul `.exe` autonome (`win-x64`, `PublishSingleFile`, `SelfContained`). Compilé sur Linux (`EnableWindowsTargeting`).
- **Cœur** (`Sor4.Core`) sans interface : lecture/écriture du `bigfile`, catalogue, réglages. Testé par tests unitaires sur Linux.
- **Tests réels** sur le PC Windows par SSH (clé dédiée, pare-feu limité au Dell) : copie du jeu dans un dossier de test, jamais de modification du jeu sans sauvegarde.

## Le `bigfile`
Fichier unique `data/bigfile` : flux DEFLATE contenant des ressources sérialisées en protobuf (personnages, armes, niveaux, menus). Les textures sont dans `data/textures`. Les sons (`*.bnk`) ne sont pas concernés.

## Combinaison de mods
Chaque mod est converti en **liste de modifications** (différence avec le `bigfile` d'origine de la même version du jeu), ce qui permet d'en empiler plusieurs et de signaler les conflits.
