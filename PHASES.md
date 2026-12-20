# Phases

| Phase | Contenu | État |
|---|---|---|
| 0 | Dépôt, documents de suivi, accès de test au PC Windows | en cours |
| 1 | Lecture/écriture du `bigfile` (décompression, protobuf), sauvegarde et restauration, détection du jeu | à faire |
| 2 | Application `.exe` : accueil, gestion des mods installés, activation/désactivation | à faire |
| 3 | Catalogue GameBanana (API publique) et Nexus Mods (liens `nxm://`, clé API personnelle) | à faire |
| 4 | Réglages maison : armes ramassables, vie, dégâts, reprise en Survie (étude de faisabilité d'abord) | à faire |
| 5 | Assistant personnage, étape 1 : recoloriage et assemblage de sprites existants | à faire |
| 6 | Assistant personnage, étape 2 : IA locale (PC RTX 3060) | à faire |
| 7 | Manuel complet, installeur, version 1.0 | à faire |

## Points ouverts
- Reprise du niveau perdu en Survie : peut nécessiter une modification de `SOR4.exe` (code du jeu) plutôt que du `bigfile` ; faisabilité à vérifier en phase 4.
- Combinaison de plusieurs mods : la plupart des mods remplacent le `bigfile` entier ; il faudra calculer leurs différences pour les fusionner.
