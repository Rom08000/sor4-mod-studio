# Journal des modifications

Toutes les évolutions notables de SOR4 Mod Studio sont notées ici, à chaque commit qui change une fonction.
Format : [Keep a Changelog](https://keepachangelog.com/fr/1.1.0/). Numérotation : [versionnage sémantique](https://semver.org/lang/fr/).

## [Non publié]

## [0.3.1] - 2026-12-26

### Ajouté
- ✨ **Case « Qualité haute »** à côté de chaque création d'image (Histoires ➜ Créer automatiquement, éditeur de niveau, arènes de Survie et « Une arène par lieu »). Cochée, la carte est repassée à 1 400 px de haut (la taille des cartes du jeu) par morceaux de 1 024 px, avec une consigne de peinture détaillée et douce dans l'esprit des décors de SOR4, au lieu d'un simple agrandissement.
- ⏱️ **Temps estimé** sous la case, recalculé selon ce qui est choisi : nombre de niveaux, volume (nombre d'étapes, donc longueur des cartes), modèle d'images, avec et sans qualité haute. Le message de confirmation avant de générer une histoire donne aussi ce total.

### Changé
- La qualité haute marche aussi avec 🌟 FLUX.3 klein : le ✨ 9B (ou le ⚡ 4B) est chargé pour ce passage. Sur une image de FLUX.3, il repasse à la force 0,6 (à 0,35, il la recopiait presque à l'identique).
- Réglages : « Finition haute définition » renommée en « Qualité haute » (même réglage que la case).

### Mesuré (RTX 3060 12 Go)
- Qualité haute : environ 18 à 20 s par morceau avec le 9B ; un tronçon de 3 258 px = 8 morceaux ≈ 2 min 30, chargement compris.
- Exemple affiché par le studio : 6 niveaux en volume Normal avec le 4B ≈ 23 min, ou ≈ 1 h 09 en qualité haute. Avec FLUX.3, environ 10 min par niveau, ou 25 à 30 min en qualité haute (estimation).
- Limite : le gain est réel mais modeste. Les contours s'adoucissent et les matières sont mieux peintes, mais le dessin d'ensemble reste celui du modèle.

## [0.3.0] - 2026-12-26

### Changé
- 🧱 **Niveaux peints par tronçons** (IA locale). Avant, chaque image prolongeait la précédente en la recopiant : sur un long niveau (21 300 px = une dizaine de copies), le décor dérivait, les mêmes poubelles et portes revenaient, les couleurs se délavaient, et la perspective changeait entre la 1re image et les suivantes. Désormais :
  - chaque tronçon (environ 3 260 px) est une **image entière du lieu**, sans recopier le précédent, et met en avant autre chose (grande entrée, vitrines, renfoncement avec caisses, partie technique, ouverture vers le fond, mur chargé de détails) ;
  - les couleurs du mur et du sol sont **accordées** entre tronçons ;
  - chaque **jonction est repeinte** sur une bande étroite (≈ 350 px) : la bande est d'abord fondue, l'IA y peint un raccord (mur, gouttière, porte) et le sol continue sans coupure.
- 🌟 **FLUX.3 klein dessine aussi les niveaux** : il peint les tronçons, et le ✨ 9B (ou le ⚡ 4B) fait les raccords, chargé automatiquement puis remplacé par FLUX.3 au dessin suivant. Sans 9B ni 4B sur le PC, rien n'est téléchargé en plein travail : les jonctions gardent un simple fondu.
- Consignes à l'IA : enseignes et néons **sans lettres ni mots** (FLUX.3 écrivait des mots lisibles).
- Réglages : « Nombre de tronçons par carte » (au lieu d'« images »).

### Mesuré
- Niveau de 4 tronçons (13 000 px) : tronçons FLUX.3 ≈ 1 min chacun, passage au 9B ≈ 25 s, raccords ≈ 30 s chacun, retour à FLUX.3 ≈ 20 s ; soit environ 6 min. Un niveau de 21 300 px (7 tronçons) : environ 11 min (estimation d'après ces mesures).

## [0.2.10] - 2026-12-25

### Ajouté
- 🖼️ **Liste des modèles d'images** dans Configuration initiale ➜ étape 4 (après « 🔌 Tester la connexion ») :
  - votre carte graphique et la place libre sur le disque des modèles ;
  - pour chaque modèle : chargé, sur le PC ou à télécharger (taille exacte), ce qu'il sait faire, sa durée, et 🎯 celui que vous avez choisi ;
  - ⭐ le modèle **conseillé pour votre PC** (12 Go ou plus : 🌟 FLUX.3 klein ; 8 à 12 Go : ⚡ 4B ; moins : avertissement) ;
  - « 📥 Télécharger et utiliser » ou « ✅ Utiliser ce modèle » en un clic, refusé s'il n'y a pas assez de place ;
  - les autres modèles de votre IA restent proposés (« Choisir »), à charger vous-même ;
  - si aucun modèle adapté n'est sur le PC, le studio le dit et propose le téléchargement du conseillé.
- 🌟 **FLUX.3 klein** (Q8_0) pris en charge : le plus beau, environ 1 minute par image. Il ne sait pas repeindre une zone : il dessine les arènes sans finition HD (inutile, il peint déjà net), et pour les niveaux le studio charge de lui-même le 9B (ou le 4B s'il n'est pas sur le PC).
- « 📥 Charger le modèle conseillé » charge désormais le modèle adapté à votre carte graphique, et plus toujours le 4B.

### Corrigé
- Finition HD : un modèle qui refuse de repeindre une zone n'est plus sollicité pour chaque morceau (arrêt au premier refus).

## [0.2.9] - 2026-12-25

### Ajouté
- 🎨 **Choix du modèle d'images** de l'IA locale (Réglages ➜ 🤖, « Modèle d'images local ») :
  - ⚡ **FLUX.2 klein 4B** : rapide (environ 1 min 30 pour une arène) ;
  - ✨ **FLUX.2 klein 9B** : décors plus riches et plus propres, vraie vue de côté, environ 2 fois plus lent, 12 Go de carte graphique.
  - Le studio charge lui-même le modèle choisi dans Unsloth Studio avant de dessiner (et le télécharge la première fois).

### Mesuré
- ⏱️ Niveau de 16 000 px (7 images + finition de 36 morceaux) : **4B** environ 7 min 30 (2 min 20 + 5 min 15), **9B** environ 18 min (5 min 40 + 12 min 40). L'estimation de la 0.2.8 (« 2 à 4 minutes » de finition pour un niveau) était trop basse ; textes corrigés.

### Corrigé
- Chargement d'un modèle : les messages ne se répètent plus, l'attente entre deux relevés est respectée, et l'étape de chargement s'affiche en français.
- Choisir dans le studio un modèle d'images non chargé ne servait à rien : Unsloth Studio dessinait sans le dire avec le modèle déjà chargé. Les modèles 4B et 9B sont maintenant chargés automatiquement ; pour un autre modèle non chargé, le studio prévient au lieu de dessiner avec le mauvais.

## [0.2.8] - 2026-12-25

### Amélioré
- 🖼️ **Images des cartes plus nettes** (IA locale). Elles manquaient de détails : l'IA les peint en 768 px de haut (656 px pour les morceaux qui prolongent une rue), puis le logiciel les étirait jusqu'aux 1 400 px d'une carte, en les adoucissant.
  - ✨ **Finition haute définition** : la carte finie est repassée par l'IA, morceau par morceau, à sa vraie taille et à faible force. Le dessin ne change pas, les traits et les textures deviennent nets. Environ 1 minute de plus pour une arène, 2 à 4 minutes pour un niveau. Réglable dans Réglages ➜ 🤖 (arènes et niveaux, arènes seulement, ou jamais).
  - 📐 Taille conseillée **2048x880**, le plus grand format que l'IA locale peint d'un coup : l'ancienne taille par défaut (1792x768) passe d'elle-même à 2048x880 ; une taille choisie par vous est gardée.
  - 🔍 Agrandissement plus fin (Lanczos au lieu de bilinéaire) avec une légère accentuation : vaut aussi pour vos propres images et les images d'OpenAI.

## [0.2.7] - 2026-12-25

### Corrigé
- 🎲 **Autre scène** dans l'éditeur d'arène : la description changeait, mais le nom et l'image restaient ceux de l'ancienne scène. Le nom suit maintenant la scène (un nom choisi par vous est gardé), et si l'image vient de l'IA, le logiciel propose d'en peindre une nouvelle ; sans nouvelle image (« Non », ou échec de l'IA), l'arène reste telle quelle.

## [0.2.6] - 2026-12-25

### Ajouté
- 🎲 **Arène au hasard** : lieu (parmi ceux qui ont encore de la place), scène, ambiance et objets au sol tirés au hasard ; l'IA peint l'image et l'éditeur s'ouvre tout rempli, prêt à enregistrer.
- 🎲 **Une arène par lieu** : une arène au hasard dans chaque lieu, peinte et enregistrée d'un coup, puis une survie « 🎲 Une arène par lieu » qui les joue toutes. Une panne de l'IA sur un lieu ne fait pas perdre les autres.
- 🎲 **Autre scène** dans l'éditeur d'arène : tire une autre scène du lieu pour la description donnée à l'IA.

## [0.2.5] - 2026-12-25

### Ajouté
- 🎪 **Pièges du lieu dans les arènes créées** : l'arène garde les pièges que le jeu tire au hasard pendant les vagues dans son lieu (lasers/presses/tapis roulants à l'usine, jets de feu et météores au volcan, boules à pointes et lance-flammes chez les gladiateurs, éclairs sur le porte-avions, boules/rochers sur lianes/flèches au temple), recalés sur le nouveau sol. Case **« Pièges du lieu, comme dans le jeu »**, cochée par défaut. L'arène du jeu prise comme modèle est la plus variée du lieu.
- 🔢 **Nombre d'arènes contrôlé** : 8 arènes au plus par lieu, celles du jeu comprises (la plus longue liste du jeu). Les cases d'un lieu plein sont grisées, le logiciel refuse d'en écrire plus. L'écran rappelle le rythme du jeu (le dojo, puis 4 niveaux de suite par lieu).

### Modifié
- ✨ **Images IA plus belles et dans le thème du lieu** : la description du lieu passe en tête de la demande (avant, le style l'écrasait et l'IA peignait souvent la même rue de vitrines), avec une consigne de rendu fini de jeu commercial (couleurs vives, lumière contrastée) qui interdit l'aspect croquis, hachures ou dessin à main levée, et une vue de côté de jeu de baston. Vaut pour toutes les cartes créées par l'IA.
- 🏟️ **Arène : l'IA d'abord** : la description est déjà remplie d'après le lieu choisi (dojo, rue rétro, usine, volcan, arène des gladiateurs, porte-avions, temple de la jungle) ; le dessin du logiciel devient « 🎨 Dessin rapide (pour essayer) ».
- Les arènes créées n'ont qu'un état de décor (celles de l'usine du jeu en ont 4).
- 🎨 **Plus de variété** : 3 scènes par lieu pour l'image IA (ex. dojo : salle de quartier, salle moderne avec vue sur la ville, cour de temple), tirées à chaque nouvelle arène ; décors plus riches, sans grandes surfaces vides.
- 🧭 **Image IA adaptée aux pièges** : la demande laisse la place aux pièges repris (bords dégagés pour les buses de lance-flammes, ciel visible pour les éclairs et les météores, lianes pour les rochers du temple, plafond à rails pour les presses).
- 🕹️ **Lieu rétro sans pièges repris** : la boule de l'alien de SOR2, en pixels d'époque, jurait sur un décor peint.
- 🇫🇷 Toutes les demandes envoyées à l'IA sont en français (les décors proposés des niveaux étaient encore en anglais).
- 📦 Le dépôt a déménagé vers l'organisation **Romain08000** (les liens et la recherche de mises à jour suivent ; l'ancienne adresse redirige).

### Corrigé
- 🔥 **Lance-flammes** : le feu sortait de nulle part (la buse fait partie du décor du jeu, absent des cartes créées). Les vraies buses animées du jeu sont maintenant posées dans le décor : 6 dans l'arène des gladiateurs (3 couloirs, des deux côtés), 2 par étape « lance-flammes » des niveaux, assez loin du bord pour rester à l'écran. Vérifié en jeu : le jet part bien de la buse.
- 🏟️ Arène du lieu rétro : le sol de l'arène modèle n'était pas reconnu (zones rangées sous « Zones »).

## [0.2.4] - 2026-12-25

### Ajouté
- 🗺️ **Créer des arènes de Survie** (page 🏟️ Survie ➜ 🗺️ Mes arènes) : une carte neuve, de la taille d'un écran, ajoutée à un lieu de la Survie (dojo du départ, usine, volcan, temple…). Même création que pour les niveaux : carte dessinée par le logiciel, image créée par l'IA, votre image ou un décor du jeu redessiné. On y ajoute une ambiance, des jets de lave et des objets posés au sol.
  - Le jeu garde ses vagues, sa musique, ses armes, ses objets cassables, ses bonus de fin de niveau et son portail : seul le décor change. Les points d'apparition des ennemis et les bonus sont recalés sur le sol de la nouvelle carte.
  - Dans une survie (📚 Mes survies), cochez les arènes à jouer ; elles s'ajoutent à celles du jeu, ou les remplacent dans leur lieu (« ne jouer que mes arènes »).
  - **▶️ Enregistrer et essayer** prépare une survie d'essai qui ne joue que l'arène, dans son lieu, et propose de lancer le jeu.
  - ✅ Vérifié en jeu, sur la copie d'essai : arène créée par les boutons de l'écran, au dojo du départ, carte dessinée (toit d'immeuble la nuit), vagues de la Survie qui arrivent et se battent normalement, objets posés au sol, trois bouches de lave, bonus de fin de niveau qui apparaissent une fois les vagues finies.
  - Limite : seuls les jets de lave sont proposés dans les arènes. Les jets de vapeur du niveau 5 ne s'affichent pas en Survie (vu en jeu).

## [0.2.3] - 2026-12-25

### Ajouté
- 🧱 **Assembler des décors du jeu** : dans la carte d'un niveau, le logiciel montre des morceaux de rue des niveaux de l'Histoire (là où le sol est plat) ; on les choisit dans l'ordre, il les redessine et les met bout à bout en une nouvelle carte. Les images viennent du jeu installé, lues sans le modifier.
- 🗡️ **Objets posés au sol** : 0 à 3 armes ou bonus par terre au début d'une étape, sans caisse à casser.
- 💨 **Pièges du jeu** : jets de vapeur (niveau 5) ou jets de lave (Survie), 1 à 3 par étape, qui jaillissent à tour de rôle. Les tirages au hasard (🎲, histoires, IA, analyse) en posent d'après le lieu ; les niveaux déjà installés sont réécrits automatiquement au démarrage.
- ✅ Vérifié en jeu : armes posées au sol, jets de vapeur et jets de lave posés sur le sol, carte assemblée (rues du niveau 1) parcourue normalement, lance-flammes qui partent du bord de l'écran au ras du sol.
- 🖼️ **Nombre d'images par carte** (Réglages ➜ 🤖 Intelligence artificielle) : automatique, ou de 2 à 12 images. Plus d'images allongent la carte et la rendent plus variée ; moins d'images vont plus vite.

## [0.2.2] - 2026-12-25

### Corrigé
- 🚪 **Grille de cellule au milieu de nulle part** : comme la porte défoncée, la grille qui s'ouvre était posée seule devant le décor. Le logiciel dessine maintenant une cellule derrière elle (mur en parpaings aux couleurs du décor, encadrement d'acier, intérieur sombre avec un néon) ; les ennemis attendent derrière les barreaux. Vérifié en jeu sur le chantier, et contrôlé sur les cartes actuelles qui ont une grille (station balnéaire, prison en révolte, casino). Vaut pour les niveaux créés, importés ou d'histoire ; les niveaux déjà installés sont réécrits automatiquement au démarrage.

### Modifié
- ✨ **Bulle « Mise à jour disponible »** : quand une nouvelle version existe, le bouton « Vérifier les mises à jour » devient une bulle colorée ; son **ⓘ** montre les nouveautés à venir, tirées du journal des modifications (toutes les versions sautées comprises). Un clic sur la bulle installe la mise à jour.

## [0.2.1] - 2026-12-25

### Corrigé
- 🚪 **Porte défoncée au milieu de nulle part** : la porte que Donovan enfonce était posée seule devant le décor (clôture, ciel). Le logiciel dessine maintenant une entrée en briques juste derrière elle dans la carte, la porte s'ouvre depuis son encadrement (vérifié en jeu sur le chantier) ; les niveaux déjà installés sont réécrits automatiquement au démarrage.

## [0.2.0] - 2026-12-25

Première version stable : menu perso, niveaux créés, flammes, poussière et glisser-déposer essayés dans le vrai jeu.

### Modifié
- 🔥 Au premier démarrage, les niveaux déjà mis dans le jeu sont réécrits automatiquement pour que leurs flammes apparaissent (correction de la 0.1.57), sans rien avoir à refaire.
- Versions plus espacées : les corrections seront regroupées.

## [0.1.57] - 2026-12-25

### Corrigé
- 🔥 **Flammes invisibles en jeu** dans les niveaux créés : elles étaient cachées derrière l'image de la carte. Elles brûlent maintenant sur leurs supports dessinés (vérifié en jeu sur le chantier).
- 🛑 Un niveau dont l'image de carte a disparu (dossier déplacé ou supprimé) faisait planter le jeu au chargement. Le logiciel s'arrête maintenant avant de toucher au jeu et nomme le niveau à vérifier.
- Script de captures : les niveaux suivent dans la copie de données (ils n'apparaissent plus « introuvables »).

## [0.1.56] - 2026-12-25

### Ajouté
- 📋 **Copier le diagnostic** (❓ Aide) : versions, état du menu perso et fin du journal, à coller dans un message au lieu d'une photo d'écran. Ni clé, ni mot de passe, dossier personnel masqué.
- 🔍 L'analyse des décors par l'IA place la grille, la porte ou le lance-flammes **sur l'étape la plus proche de l'endroit vu sur l'image**.
- Contrôle automatique des textes coupés pendant les captures, et script de captures avant publication (`tools/recette-captures.ps1`).

### Modifié
- 🎮 **Jeu mis à jour par Steam** : le logiciel le détecte avant le lancement, lance le jeu normalement et explique quoi faire, au lieu d'un message technique après coup.
- 📦 Exe deux fois plus léger (71 Mo au lieu de 152), compressé.
- Page Niveaux réorganisée en plusieurs fichiers (aucun changement visible).

## [0.1.55] - 2026-12-25

### Ajouté
- 🎮 **Plusieurs niveaux glissés d'un coup** dans « Histoire perso » : cochez-les, glissez une des lignes cochées sur un chapitre, tous suivent dans l'ordre. Bouton **🎮 Cochés ➜ histoire perso** pour les ajouter aux places libres.
- 🔍 **Analyse des décors** à l'import des cartes (proposée) et pour les niveaux cochés (**🔍 Analyser les cochés**) : ambiance, flammes avec supports dessinés et événements, seulement si le décor s'y prête. L'IA de conception regarde l'image quand elle le peut (Claude, OpenAI, Gemini, IA locale qui voit les images) ; sinon le nom du lieu sert, sans rien tirer au hasard. Récapitulatif par niveau.

### Corrigé
- Boutons sous « Mes niveaux » au texte coupé : un bouton par ligne, textes raccourcis.
- Choix d'après le lieu insensible aux accents (« egouts » d'un nom de fichier trouve « égout »).

## [0.1.54] - 2026-12-25

### Corrigé
- 🎮 **Entrées « HISTOIRE PERSO » et « NIVEAUX PERSO » absentes avec le jeu Steam** : lancé directement, SOR4.exe se relançait aussitôt par Steam, qui demandait de confirmer « -noonline ». Les entrées étaient ajoutées au premier lancement, qui se fermait, et non au jeu réellement ouvert. ▶ JOUER lance maintenant le jeu par Steam (« -applaunch »), et le logiciel suit un éventuel redémarrage du jeu (jusqu'à 3 minutes, le temps de cliquer « Continuer ») pour ajouter les entrées au jeu réellement ouvert.

## [0.1.53] - 2026-12-24

### Modifié
- 🧙 **Assistant de niveau : ce qui ne s'applique pas est grisé**, avec une phrase qui dit pourquoi :
  - 🔥 décor aux flammes déjà dessinées (Temple de l'île, Usine) : le choix des flammes est grisé, le jeu allume celles du décor ;
  - 🚩 décor choisi : le nombre d'étapes ne peut plus dépasser ce que le décor tient ;
  - 🧪 événements : grisés avec 2 étapes (aucune étape du milieu libre), limités à 1 avec 3 étapes.
- 🛠️ Éditeur de niveau : « Flammes automatiques » grisé sur un décor aux flammes dessinées.

## [0.1.52] - 2026-12-24

### Modifié
- 🧙 **L'assistant crée un niveau complet** : tous les choix de l'éditeur en une page — nom et longueur, **carte** (les 38 décors prêts à l'emploi en vignettes avec leur nom, 🔥 pour ceux qui ont des flammes dessinées ; ou carte dessinée par l'IA, votre image, carte dessinée par le logiciel), **ennemis** (difficulté, ennemis rétro, adversaire de fin précis ou aucun, contenu des objets cassables), **animations et événements** (d'après le lieu, aucun ou au choix). « ✅ Créer le niveau » télécharge le décor ou fait dessiner l'IA, remplit les étapes, enregistre le niveau, l'ajoute à « 🎮 Histoire perso » s'il reste une place et l'ouvre dans 🛠️ Niveaux. « ✏️ Préparer sans enregistrer » laisse vérifier avant.

## [0.1.51] - 2026-12-24

### Ajouté
- 🪄 **Animations choisies automatiquement** : une histoire générée (avec ou sans 🧠 IA), 🎲 Aléatoire et ✨ Image créée par l'IA choisissent l'ambiance, les flammes et 0 à 2 événements d'étape d'après le décor (pluie pour une ruelle pluvieuse, torches pour des égouts, grille pour un commissariat, lance-flammes pour une usine…). L'IA de conception les propose elle-même ; le logiciel écarte ce qui n'existe pas dans le jeu.
- 🖌️ **Supports de flammes dessinés par le logiciel** : appliques murales, chandeliers en laiton à trois bougies et braseros en tonneau, peints dans l'image de la carte au pixel où le jeu allume sa flamme (contour à l'encre, éclairage par la gauche, ombre, lueur chaude). Nouveau choix « Flammes automatiques » le long de la carte, et case « Dessiner aussi le support » pour une flamme posée à la main.
- 🏝️ **Flammes des décors prêts à l'emploi** : les 15 torches du temple de l'île et les 12 foyers de l'usine, repérés dans l'image, s'allument tout seuls.

### Corrigé
- 🎞️ Les animations ajoutées en 0.1.50 remplaçaient leur échelle d'origine (deux nombres à virgule) par des entiers : la pluie, les feuilles ou une flamme auraient pu s'afficher à une taille fausse. L'échelle du jeu est maintenant conservée, et seulement ajustée pour les flammes.

## [0.1.50] - 2026-12-24

### Ajouté
- 🎞️ **Animations du jeu sur les cartes neuves** (🛠️ Niveaux, sous l'aperçu de la carte) : une **ambiance** sur toute la carte (🌧️ pluie du niveau 3, 🍂 feuilles ou 🌸 pétales au vent du niveau 6, ✨ poussière) et des **flammes** posées d'un clic sur l'aperçu, là où l'image dessine un support (🔥 torche du bar de Diva avec sa lueur, 🕯️ bougies, 🛢️ feu de tonneau). Ce sont les animations du jeu, référencées par leur nom : aucun fichier du jeu n'est copié.
- 🧪 **Événement d'étape** (à l'essai) : 🚪 une grille de cellule (niveau 2) s'ouvre, des ennemis de l'étape en sortent puis elle se referme ; 💥 un Donovan défonce une porte (début du niveau 1) ; 🔥 deux lance-flammes du mode Survie aux bords de la zone de combat.
- 🎁 Page 🏟️ Survie et manuel : les améliorations de fin de niveau restent proposées comme dans la Survie d'origine, y compris avec une survie personnalisée.

## [0.1.49] - 2026-12-24

### Ajouté
- 🎮 **Deux entrées dans le menu principal du jeu**, sous « CHOIX DU NIVEAU » : **HISTOIRE PERSO** (votre histoire depuis le chapitre 1) et **NIVEAUX PERSO** (choix d'un de ses chapitres, affichés sous leurs vrais noms). « HISTOIRE » et « CHOIX DU NIVEAU » restent ceux du jeu d'origine. Les entrées sont ajoutées en mémoire au lancement par ▶ JOUER (SOR4.exe n'est pas modifié) ; le jeu démarre alors hors ligne, à la place de « Rejoindre en ligne ». Version du jeu inconnue : rien n'est modifié.
- 🧩 **Colonne « 🎮 Histoire perso »** dans la page Niveaux : glissez jusqu'à 12 niveaux, un par chapitre ; échange par glisser-déposer, retrait par ✖ ou en relâchant sur la liste. Les places libres gardent le chapitre d'origine du jeu de même rang. Bouton « 🎮 Mettre dans le jeu ».

### Modifié
- 📕 **« Histoire d'origine » retirée** des listes d'histoires (Accueil et page Histoires) : l'histoire d'origine du jeu n'est plus jamais remplacée, elle reste dans « HISTOIRE ».
- 📖 Une histoire de moins de 12 chapitres est **complétée par les chapitres d'origine** du jeu (elle était répétée jusqu'au 12e).
- ➕ « Seconde histoire (origine + chapitres en plus) » remplacée par « ➕ Nouvelle histoire ».

## [0.1.48] - 2026-12-24

### Ajouté
- 🏙️ **38 décors prêts à l'emploi** dans l'éditeur de niveau (rues, ruelle, commissariat, métro, casino, plage, usine, toits…), créés par l'IA en 21 000 px de large. Les vignettes sont dans le logiciel ; l'image complète (~5 Mo) est téléchargée au premier clic depuis la publication `fonds-v1`, vérifiée (taille et empreinte SHA-256), puis gardée sur le PC.
- 🗂️ **Histoire à partir de cartes existantes** : option « Reprendre des cartes déjà créées » (vos niveaux avec image et les décors prêts à l'emploi). Aucune image à créer : chaque niveau prend la carte la plus proche du décor imaginé.
- 📁 **Import en masse** : dans le dossier des niveaux, chaque sous-dossier qui ne contient que des images devient un nouveau niveau à « 🔄 Actualiser ».
- ↕️ **Glisser-déposer** pour changer l'ordre des niveaux dans la liste.
- 🔢 **N° de chapitre réel** devant chaque niveau : « Chapitre 3 » = le chapitre 3 affiché par le jeu dans « 🛠️ Mes niveaux » ; « Hors histoire » au-delà de 24 niveaux ; « 🎮 dans le jeu : chapitre N » pour l'histoire jouée. Si « Mes niveaux » est l'histoire jouée, le jeu suit aussitôt le nouvel ordre.
- ☑️ **Suppression en masse** : une case par niveau, « Tout cocher », « 🗑️ Supprimer les niveaux cochés » (avec confirmation ; dossiers mis dans `_corbeille`).
- 🧳 **Export et restauration de la configuration** (Réglages, onglet 📁) : un fichier `.sor4config.zip` avec réglages, joueurs, histoires, survies et niveaux (images en option). Les clés de l'IA n'y sont jamais. Copie de secours avant chaque restauration, sans doublon.

### Corrigé
- 🧱 **Cartes IA vues de face** : plus de rue ou de couloir qui s'enfonce au loin, ni de cases de bande dessinée dans la carte. Le décor est demandé comme un mur de fond parallèle à l'image, et l'image de départ ne garde plus la tache claire qui devenait un point de fuite.
- 🛣️ **Sol continu d'une image à l'autre** : chaque image d'une carte prolonge le vrai sol de la précédente (même matière, même couleur, joints alignés) au lieu d'inventer le sien.
- 🏢 **Façades plus variées** le long d'une carte IA (autres bâtiments, portes et détails à chaque image).
- 🧭 Audit de l'interface : libellés, infobulles et noms lus par les lecteurs d'écran ; confirmation avant de quitter un niveau modifié.

## [0.1.47] - 2026-12-24

### Corrigé
- 🎨 **Cartes IA locales plus belles et fidèles au lieu** : depuis la 0.1.39, la 1re image partait toujours de la même esquisse (rue de façades roses), et toute la carte en héritait, quel que soit le lieu. Elle est maintenant dessinée librement d'après la description (couleurs, ambiance, décor du thème), puis redessinée avec la ligne du sol imposée ; les images suivantes la prolongent comme avant.
- 🪵 **Sol adapté au lieu** (parquet, marbre, bitume…) au lieu d'un trottoir partout, y compris dans les intérieurs.

## [0.1.46] - 2026-12-24

### Modifié
- ⚡ **« Enregistrer et jouer » rapide** : seul le niveau enregistré est mis dans le jeu, toujours en **chapitre 1 (« Les rues »)** — quelques secondes au lieu de réécrire jusqu'à 24 cartes (plusieurs minutes, ~7 Go de mémoire). « 💾 Enregistrer » seul ne réécrit plus « Mes niveaux » dans le jeu.
- 🔢 **N° devant chaque niveau** dans la liste (ordre de création, = chapitre dans « 🛠️ Mes niveaux »), et « 🎮 dans le jeu : chapitre 1 » sur le niveau à l'essai.

## [0.1.45] - 2026-12-24

### Corrigé
- 🛠️ **« Au plus 24 chapitres »** en jouant un niveau quand on en a créé plus de 24 : le jeu n'accepte que 24 chapitres, et « Mes niveaux » en mettait un par niveau. Elle garde maintenant les 24 plus récents, toujours avec le niveau que vous voulez jouer (le numéro du chapitre affiché en tient compte).

## [0.1.44] - 2026-12-24

### Corrigé
- 🌀 **Aperçu de la carte** : mettre (ou retirer) un boss dans la dernière étape ne mettait pas l'aperçu à jour : il montrait encore « SORTIE » et la légende du portail alors que le niveau se termine à la mort du boss. L'aperçu est redessiné aussitôt.
- 👑 **Plus de bout de carte inutile après le boss** : quand un boss termine le niveau, la dernière étape va jusqu'au bout de la carte (la place du portail n'est gardée que sans boss).

## [0.1.43] - 2026-12-24

### Ajouté
- 🎲 **Étapes au hasard** (page Niveaux, « Étapes et ennemis ») : bouton **🎲 Aléatoire** sur chaque étape (ennemis, nombre, arrivée, côté, objets cassables et contenu, selon la place de l'étape) et **🎲 Tout le niveau au hasard** (de plus en plus dur, adversaire de fin dans la dernière étape).

## [0.1.42] - 2026-12-23

### Corrigé
- 🧵 **Raccords des cartes IA locales** : l'esquisse de chaque image suivante avait une cassure au raccord (l'IA la recopiait, surtout au sol). Elle est maintenant continue au raccord, sans reflet du décor précédent (plus d'effet miroir).
- 🛣️ **Sol plus détaillé** : trottoir en dalles inégales et fissurées, bordure, caniveau, chaussée tachée avec plaques d'égout et marquage effacé, dans l'esquisse comme dans la demande d'image ; fini le sol uni.
- 🏷️ Les boss portent leur nom (« Shiva », « Mr. Y ») dans la liste des ennemis d'une étape.

### Modifié
- 🔀 **Ennemis variés au fil du niveau** : chaque étape privilégie les ennemis absents des étapes précédentes, et les variantes les plus fortes n'arrivent qu'en fin de niveau.

## [0.1.41] - 2026-12-23

### Ajouté
- 👑 **Adversaires de fin variés** : chaque niveau d'une histoire se termine par un adversaire différent, choisi selon sa place dans l'histoire et la difficulté — d'abord des ennemis coriaces (Tetsu, Goro, Heart, Rookie, Queen, Baabo…), puis les boss (Diva, Commissaire, Nora, Estel, Barbon, Shiva, Kalaas, Mariah, Max, les doubles d'Axel, Blaze, Adam, Floyd et Cherry, DJ K-Washi, Mr. Y, Ms. Y). Il arrive en dernier, jamais deux fois dans la même histoire.
- 🧟 **Tous les ennemis SOR4** : Electra, Stiletto, Queen, Tania, Wayne, Vulture, l'adjoint et le lieutenant (rangés dans les dossiers des boss du jeu, ils étaient ignorés) rejoignent les histoires et la page Niveaux ; Kalaas et Mariah (les « Diva » du feu et du poison) et les doubles des héros rejoignent les boss.
- 🗒️ La demande d'histoire envoyée à l'IA liste chaque famille avec ses personnages et leur vie ; l'IA peut en nommer certains. Le logiciel remplace ce qui est trop fort pour le niveau (crescendo garanti).

### Modifié
- 🏁 **Fin du niveau à la mort du boss** (« Stage clear », comme dans le jeu) : plus de dernière étape avec le portail 🌀 quand la dernière étape contient un boss.
- ❤️ **Barre de vie du boss en bas de l'écran**, comme dans le jeu (pour un ennemi ordinaire choisi comme adversaire de fin, le logiciel utilise une copie marquée « boss »).

## [0.1.40] - 2026-12-23

### Modifié
- 🇫🇷 **Demandes envoyées à l'IA en français** : la demande de conception d'une histoire (Gemini, Groq, Claude, OpenAI ou locale) et le style des images sont rédigés en français, ainsi que la description du décor de chaque niveau. Essayé avec Groq et avec FLUX.2 klein : réponses et images correctes. Une demande déjà personnalisée par vos soins reste telle quelle (↩️ Reprendre la demande automatique pour passer à la version française).

## [0.1.39] - 2026-12-23

### Corrigé
- 🖼️ **Cartes dessinées par l'IA locale** (Unsloth Studio) : les images d'une carte ne sont plus dessinées chacune de son côté. Chaque image **prolonge la précédente** (l'IA reprend la fin de l'image d'avant et dessine la suite) : plus de cassure ni de changement de teinte à la jointure.
- 📏 **Ligne du sol identique dans tous les niveaux** : la 1re image part d'une esquisse vue de face (façades, bordure du trottoir, sol) qui place le pied des façades juste au-dessus de la bande où l'on se bat. Fini les ruelles en perspective où les personnages semblaient marcher sur les murs.
- 🎨 Demande d'image revue : décor strictement de côté, sans point de fuite, sol plat sur le tiers bas.

## [0.1.38] - 2026-12-23

### Ajouté
- 🚀 **Configuration initiale** : une page qui guide, dans l'ordre, les réglages à faire une fois, chacun avec son état (✅ / ➖) et un tutoriel : dossier du jeu, mod Rage Bots, clé gratuite **Groq** ou **Gemini** (liens vers les sites, marche à suivre, **💾 Enregistrer et tester** en un clic), **Unsloth Studio** (téléchargement, guide, adresse, clé, **🔌 Tester la connexion**, **📥 Charger le modèle d'images conseillé** FLUX.2 klein 4B Q4_K_M avec barre de téléchargement), modèles conseillés, dossier des niveaux.
- 🧙 **Assistant de création** : niveau, histoire ou survie en quelques questions ; la page de création s'ouvre déjà remplie, rien n'est créé sans clic.
- 📝 **Demande envoyée à l'IA**, visible et modifiable : demande de conception d'une histoire et style des images (Histoires, Niveaux). Grisée et tenue à jour tant qu'elle est automatique ; **✏️ Écrire ma propre demande** / **↩️ Reprendre la demande automatique**.
- ❓ **Aide** : le manuel est mis en forme (titres, listes, gras), avec ses captures d'écran et un sommaire cliquable.

### Modifié
- 🧭 **Nouvelle mise en page** : menu rangé en 4 groupes (Démarrer, Jouer, Créer, Régler) ; pages longues découpées en onglets (Réglages : Jeu, Survie, Intelligence artificielle, Dossiers et sauvegardes ; Histoires : Histoire jouée, Mes histoires, Créer automatiquement ; Niveaux : Mes niveaux, Dossier des niveaux).
- 🛠️ **Niveaux** : la liste est à gauche, le niveau choisi à droite ; changer de niveau ne change que la partie droite, la page ne saute plus.
- 🔠 Textes plus petits et plus réguliers (titres, sous-titres, champs) ; les listes déroulantes et champs ne dépassent plus du cadre, ils rétrécissent avec la fenêtre ; le texte des cases à cocher passe à la ligne.
- 📖 **Manuel**, **README** et captures d'écran refaits pour cette version.

## [0.1.37] - 2026-12-23

### Ajouté
- 🆓 **IA gratuites pour imaginer les niveaux** : Gemini (Google) et Groq, avec une clé gratuite (Réglages ➜ 🤖). Modèle au choix, par défaut `gemini-2.5-flash` et `openai/gpt-oss-120b`. Un service surchargé (503) est réessayé tout seul deux fois.
- Page Histoires : une case IA grisée dit pourquoi, et comment l'activer.

### Corrigé
- Message d'erreur illisible quand Gemini refuse une demande.

## [0.1.36] - 2026-12-23

### Ajouté
- **📁 Dossier des niveaux** : chaque niveau créé a son sous-dossier (au nom du niveau) avec son image `fond.png` et ses réglages `niveau.json`, par défaut dans `Documents\SOR4 Mod Studio\Niveaux`. Les nouveaux niveaux et les histoires générées y vont. Page Niveaux : **📂 Ouvrir le dossier**, **➕ Nouveau sous-dossier** (à remplir d'images de décor, mises bout à bout dans l'ordre de leur nom) et **🔄 Actualiser** (un sous-dossier d'images devient un nouveau niveau ; un dossier copié, un niveau à part ; un dossier disparu est signalé). Réglages : **📁 Changer…** le dossier (les niveaux y sont copiés, l'ancien reste intact). Un niveau supprimé va dans `_corbeille`. Les niveaux d'avant sont rangés automatiquement.
- **🔌 État de l'IA locale** (Réglages) : joignable ou non, clé acceptée ou non, liste des modèles d'images et de texte avec ceux qui sont chargés, à choisir directement. L'état s'affiche aussi dans la carte 🪄 des Histoires, et une création est refusée avec un message clair si aucun modèle d'images n'est chargé.

### Corrigé
- Page Niveaux : cocher « ✨ Image créée par l'IA » lançait la création tout de suite ; elle ne part plus qu'avec le bouton **✨ Créer l'image**.

## [0.1.35] - 2026-12-23

### Ajouté
- **🪄 Générer automatiquement une nouvelle histoire** (page Histoires) : de 2 à 12 niveaux, créés de zéro sur des cartes neuves, en crescendo. Vous choisissez la difficulté (facile à mania) et le volume (4 à 8 étapes par niveau). Comme dans le jeu d'origine : d'abord des Galsia et des Donovan, puis la police, Diamond, Raven, Gold, les karatékas, Big Ben et l'Élite ; des variantes plus fortes au fil de l'histoire ; des groupes plus gros qui arrivent des deux côtés ; un mini-boss au milieu des niveaux avancés ; un boss du jeu différent à la fin de chaque niveau ; des objets cassables à chaque étape. En option : ennemis rétro dans la 2e moitié.
- **🤖 Intelligence artificielle** (Réglages, facultatif) : une IA d'images (IA locale compatible OpenAI, par exemple FLUX.2 klein dans Unsloth Studio, ou OpenAI) crée le décor des cartes à partir d'une description ; une IA de texte (Claude d'Anthropic, OpenAI ou IA locale) imagine les niveaux d'une histoire (noms, décors, familles d'ennemis, boss), toujours vérifiés contre les listes du jeu. Les clés sont chiffrées pour votre compte Windows (DPAPI), jamais écrites en clair ; l'adresse de l'IA locale se règle dans le logiciel.
- **✨ Image créée par l'IA** dans la carte d'un niveau (page Niveaux) : une description, puis « Créer l'image ». Plusieurs images sont assemblées en une longue rue avec un fondu.
- **🏟️ Survie** (nouvelle page) : des survies personnalisées qui remplacent le contenu du mode Survie du jeu (même menu, mêmes arènes, mêmes ennemis et bonus). Réglages : force des vagues au départ, montée en puissance, plafond, pause entre vagues, étoiles à chaque niveau, armes de l'arène, niveaux de boss en plus (🧪), soin entre les niveaux. Modèles Détente, Marathon, Boss, Brutale. « 🏟️ Survie d'origine » remet le jeu normal.

### Modifié
- **Moins de marche sans ennemis** : sur une carte longue, le logiciel ajoute des **étapes de relais** entre vos étapes (mêmes ennemis, un peu moins nombreux), pour ne jamais marcher plus d'environ un écran sans combattre. Un nouveau niveau propose 5 étapes au lieu de 3. Les niveaux déjà créés sont réécrits automatiquement.
- **Butin varié** : les objets « vie et argent » ou « de tout » sont tirés au sort avec des proportions proches du jeu (surtout pommes et argent, poulets plus rares), jamais deux fois le même objet de suite dans une étape. Le tirage est fixe pour un niveau donné.

## [0.1.34] - 2026-12-23

### Ajouté
- **Histoires** : rappel qu'il faut un emplacement de sauvegarde vide pour jouer une histoire depuis le chapitre 1 (un emplacement déjà avancé reprend à son chapitre, par exemple le 12e).

## [0.1.33] - 2026-12-23

### Modifié
- **Sortie des cartes neuves = portail du mode Survie** 🌀 (même image animée que dans le jeu), posé sur la sortie. Il remplace le cercle, les flèches et le mot SORTIE dessinés sur la carte en 0.1.32, retirés. Le portail est une copie, sans sa condition « mode Survie seulement » ; le portail d'origine n'est pas modifié. À confirmer en jeu (🧪).

## [0.1.32] - 2026-12-23

### Ajouté
- **Sortie visible sur les cartes neuves** : un cercle lumineux au sol (façon portail du mode Survie) avec une colonne de lumière, trois flèches jaunes et le mot SORTIE, dessinés sur l'image de la carte. Rien n'est ajouté aux données du jeu.

### Modifié
- **Sortie plus proche du dernier combat** : environ 8 unités de marche après la dernière zone de combat au lieu d'environ 16 (fin de niveau sans ennemis raccourcie de moitié). Les cartes installées sont réécrites automatiquement.

## [0.1.31] - 2026-12-23

### Corrigé
- **Plantage après « Stage clear » dans une histoire de moins de 12 chapitres** (même erreur « IndexOutOfRangeException … on_next ») : le jeu compte toujours 12 chapitres. Une histoire plus courte est maintenant répétée jusqu'au 12e chapitre (chapitre 1 = 1er chapitre de l'histoire, puis on reboucle). Réécrite automatiquement au lancement. À confirmer en jeu (🧪).

## [0.1.30] - 2026-12-23

### Corrigé
- **Plantage du jeu à la sortie d'une carte neuve** (« IndexOutOfRangeException … ChallengeOrCampaign.on_next ») : la sortie demandait seulement « niveau suivant », et le jeu cherchait alors un 2e niveau dans le chapitre. Elle fait maintenant comme toutes les fins de chapitre du jeu (1-3, 2-3… Boss Rush) : « Stage clear », fin de chapitre, puis suite. Les cartes installées sont réécrites automatiquement. À confirmer en jeu (🧪).

### Ajouté
- **Histoires** : les niveaux qui terminent un chapitre sont marqués 🏁. Un chapitre doit finir par l'un d'eux (sinon le jeu planterait à la sortie) et une carte neuve se place en dernier : le logiciel l'explique et refuse d'enregistrer sinon. Une nouvelle histoire commence par un niveau 🏁.

## [0.1.29] - 2026-12-23

### Ajouté
- **Contenu des objets cassables** (cartes neuves) : en plus de la vie et de l'argent, on peut y mettre des ⭐ étoiles, des 🍗✨ poulets dorés, des 🔪 armes variées, 🎁 un peu de tout (vie, armes, étoile), ou 🎯 un objet précis choisi parmi une trentaine d'armes et bonus du jeu (couteau, katana, épée de feu, hache, grenade, shurikens, sabre laser…). L'aperçu de la carte montre le contenu de chaque objet.

## [0.1.28] - 2026-12-23

### Corrigé
- **Histoires** : les niveaux sur carte neuve n'apparaissaient pas dans la liste des niveaux à ajouter à un chapitre (seuls les niveaux du jeu et les anciens niveaux 0.1.22 y figuraient). Ils sont maintenant proposés dans le groupe « Mes niveaux », sous la forme « 🛠️ Nom (carte neuve, N étape(s)) ».

## [0.1.27] - 2026-12-23

### Ajouté
- **Niveaux sur carte neuve : objets cassables et ravitaillement.** Chaque étape peut recevoir de 0 à 8 objets du jeu (tonneau, grosse caisse, caisse militaire, poubelle, sac poubelle, vase, tonneau explosif) contenant au choix un peu de tout, des pommes, des poulets, de l'argent ou rien. Ils apparaissent dans l'aperçu ; les réglages rapides en posent 2 à 4. Les niveaux existants en reçoivent 2 par étape (tonneaux, contenu varié).

### Corrigé
- **Sortie des cartes neuves qui ne se déclenchait pas** : elle était collée au bord droit de la dernière zone, à moitié hors de portée, et ne couvrait que la moitié haute du sol. Elle est maintenant placée comme dans le niveau 1-2 du jeu (bien à l'intérieur de la zone, sur toute la profondeur du sol) et se déclenche dès qu'on y entre. À confirmer en jeu (🧪).
- Les cartes déjà installées sont réécrites automatiquement au lancement.

## [0.1.26] - 2026-12-23

### Modifié
- **Niveaux sur carte neuve** : les ennemis arrivent désormais comme dans les niveaux du jeu, l'un après l'autre (un tiers de seconde d'écart) au lieu de tous au même instant, et chaque vague reste ouverte 10 s après sa dernière action. Les niveaux du jeu n'utilisent jamais plus de 2 apparitions au même instant ; 0.1.25 en faisait jusqu'à 6, et un essai en jeu a montré des ennemis qui arrivaient sans fin. Correction probable, à confirmer en jeu (🧪).
- Les cartes déjà installées sont réécrites automatiquement au lancement du logiciel.

## [0.1.25] - 2026-12-23

### Corrigé
- La correction de la 0.1.24 ne s'appliquait qu'en enregistrant à nouveau un niveau : un jeu déjà modifié par la 0.1.23 continuait de planter au démarrage. Au lancement du logiciel, les fichiers du jeu sont désormais réécrits automatiquement avec la correction.

## [0.1.24] - 2026-12-23

### Corrigé
- **Niveaux sur carte neuve** : le jeu plantait au démarrage (« No parameterless constructor found for DecorObject ») dès qu'une carte neuve était installée. Dans les objets du décor et du niveau, le champ qui indique le type précis de l'objet était écrit après les champs communs ; le jeu exige qu'il vienne en premier. L'ordre est maintenant celui des fichiers du jeu, et un test le vérifie.

## [0.1.23] - 2026-12-23

### Modifié
- **Niveaux** 🛠️ refaits : un niveau se joue désormais sur une **carte entièrement neuve**, sans rien reprendre d'un niveau du jeu (ni décor, ni ennemis).
  - **La carte** : image dessinée par le logiciel (ville au coucher du soleil) ou votre propre image (PNG/JPG), mise à 1 400 px de haut. Aperçu avec le sol (réglable par deux curseurs), les zones de combat et la sortie.
  - **Étapes** (1 à 12) : la caméra s'arrête, les ennemis arrivent, « GO » quand tous sont battus.
  - **Ennemis par étape** : une ligne par type (nombre + ennemi, boss compris), arrivée par groupes de N / un par un toutes les N secondes / tous d'un coup, côté d'arrivée.
  - Boutons **🙂 Calme / 😠 Normal / 🔥 Intense** pour remplir une étape d'un coup.
  - L'image est découpée en carreaux de 1 024 px et ajoutée aux textures du jeu (table 08) à l'enregistrement, puis retirée quand le niveau est supprimé.

### Notes
- Les niveaux de la 0.1.22 restent jouables et supprimables, mais ne se modifient plus.
- Aucune image du jeu n'est utilisée ni distribuée : la carte dessinée est produite par le logiciel. Rien n'a encore été essayé en jeu (🧪).

## [0.1.22] - 2026-12-23

### Ajouté
- **Niveaux** 🛠️ : nouvelle page pour créer ses niveaux.
  - **Étapes et fonds de carte** : un niveau enchaîne de 1 à 8 étapes ; chaque étape reprend la carte d'un niveau du jeu (décor, sol praticable, caméra, vagues). Chaque fond indique son nombre d'ennemis et s'il a un boss.
  - **Ennemis** : ceux d'origine, ou ceux que vous cochez parmi 76 ennemis (SOR4 et rétro). Chaque type d'ennemi de la carte devient l'un des ennemis cochés.
  - **Nombre d'ennemis** : de × 0,5 à × 3. Les vagues gardent leur rythme ; l'estimation du total s'affiche.
  - **Boss de fin** : 12 boss au choix (versions « Survie »). Il remplace le boss de la dernière étape, ou arrive avec la dernière vague.
  - **▶ Jouer** prépare l'histoire « 🛠️ Mes niveaux » (chapitre 1 = 1er niveau…) et propose de lancer le jeu.
- Page Histoires : les étapes de vos niveaux peuvent aussi être placées dans n'importe quelle histoire (groupe « Mes niveaux »).

### Notes
- Le jeu d'origine n'est pas modifié par un niveau : ses étapes sont ajoutées à côté des niveaux du jeu. Rien n'a encore été essayé en jeu (🧪).

## [0.1.21] - 2026-12-23

### Ajouté
- **Histoires** 📖 : nouvelle page pour créer ses propres histoires en enchaînant des niveaux du jeu (niveaux de l'histoire, niveaux bonus rétro, Boss Rush et arènes de Survie à l'essai), chapitre par chapitre.
  - **➕ Seconde histoire** : part de l'histoire d'origine, à laquelle on ajoute des chapitres après le 12e (à l'essai : le jeu ne les affiche peut-être pas) ou dont on change les chapitres.
  - **➕ Histoire entièrement nouvelle** : chapitres et niveaux au choix, jusqu'à 24 chapitres de 8 niveaux.
  - Plusieurs histoires peuvent être enregistrées. Les seuils de score d'un chapitre ajouté reprennent ceux du 12e.
- **Accueil : « Histoire jouée »** : on choisit l'histoire d'origine ou l'une de ses histoires avant de cliquer sur JOUER. Le menu du jeu ne change pas : dans le jeu, mode Histoire, puis le chapitre.
- Revenir au jeu d'origine garde les histoires créées.

## [0.1.20] - 2026-12-23

### Modifié
- **Personnages : raccourcis propres à chaque personnage.** Les 5 raccourcis génériques de la 0.1.19 (Cheveux, Peau, Haut, Bas, Chaussures) étaient imprécis : Roo n'a pas de chaussures mais en proposait, Blaze n'offrait ni jupe ni bottes. Chaque personnage jouable (22, de SOR1 à SOR4) a désormais ses vraies pièces, relevées une à une sur son dessin : par exemple Blaze « Cheveux, Peau, Brassière, Veste, Jupe, Ceinture, Bottes, Bijoux », Roo « Pelage, Short, Gants, Bandages, Collier », Adam « Débardeur, Gants, Bretelles, Lunettes, Pantalon, Genouillères, Bottes, Motifs des bottes ».
- **Zones respectées** : chaque image du personnage est découpée selon ces pièces, en tenant compte de leur couleur et de leur place sur le corps. Deux pièces de la même couleur (jupe et bottes rouges de Blaze, cheveux et pantalon noirs) restent séparées, et seule la pièce choisie change de couleur. Les tenues 2 à 4 reprennent le découpage de la tenue d'origine.
- La création d'une tenue utilise tous les cœurs du processeur.

## [0.1.19] - 2026-12-23

### Ajouté
- **Personnages : raccourcis de parties** 💇 Cheveux, ✋ Peau, 👕 Haut, 👖 Bas, 👟 Chaussures, repérés automatiquement sur l'aperçu, avec la couleur actuelle de chaque partie. Le clic direct sur le personnage reste disponible pour les détails (gants, ceinture…). Quand plusieurs parties partagent les mêmes couleurs dans le jeu, le raccourci l'indique (« Bas + Chaussures »).

### Modifié
- Dans l'image « Avant », le reste du personnage devient aussi transparent : une partie noire ou grise choisie se distingue mieux.

## [0.1.18] - 2026-12-22

### Ajouté
- **🎨 Personnages : couleurs partie par partie.** Un clic sur une partie du personnage dans l'image « Avant » (cheveux, veste, pantalon, peau…) la sélectionne : elle reste en couleur, le reste pâlit. La palette lui donne sa nouvelle couleur ; un clic sur une autre partie garde la précédente. Liste des parties modifiées (reprendre, ✖ annuler). Les parties noires, grises et blanches se recolorent aussi.

### Modifié
- **Ombres cohérentes** : le recoloriage suit une courbe de tons. La couleur moyenne de la partie devient la couleur choisie, le noir reste noir, le blanc reste blanc, et chaque ombre ou reflet garde sa place (plus d'aplat ni de reflets écrasés). Bords de zone fondus.
- La partie est repérée par ses aplats et ses ombres voisines (rampe de couleurs, y compris en pixel art) ; une pièce voisine d'une autre couleur n'est pas prise.

## [0.1.17] - 2026-12-22

### Modifié
- **🧪 Essai Shiva (SOR4), 11e étape** : en 0.1.16, la frappe touche, s'enchaîne et l'arme est dans la main (constaté en partie, avec une hallebarde). Pendant la préparation (genou levé), l'arme passait en diagonale : elle reste désormais à l'horizontale, à la hanche comme debout, pendant tout le coup. **Non vérifié en partie.**

## [0.1.16] - 2026-12-22

### Corrigé
- **🧪 Essai Shiva (SOR4), 10e étape** : en 0.1.15, l'arme passait encore un peu au-dessus de la paume et n'était tenue que par son extrémité (constaté en partie). Elle est descendue et reculée pour être dans la main. **Non vérifié en partie.**

## [0.1.15] - 2026-12-22

### Corrigé
- **🧪 Essai Shiva (SOR4), 9e étape** : en 0.1.14, la frappe horizontale fonctionne, mais l'arme était dessinée un peu au-dessus et en avant de la main (constaté en partie). Elle est recalée sur la main tendue. **Non vérifié en partie.**

## [0.1.14] - 2026-12-22

### Ajouté
- **🎨 Palette de couleurs** dans la page Personnages, à la place des curseurs « teinte » et « luminosité » : grand carré (intensité et clarté), barre des teintes, code Hex à taper ou copier, grand aperçu, **couleurs assorties** (analogues, complémentaire, complémentaires divisées, triadiques) et **couleur au hasard**. En cliquant sur une pastille, la palette part de la couleur d'origine de cette zone ; la tenue prend ensuite exactement la couleur choisie, ombres et reflets gardés.

### Modifié
- **🧪 Essai Shiva (SOR4), 8e étape** : la frappe avec arme fonctionne (constaté en partie en 0.1.13). L'arme est désormais tenue **à l'horizontale**, pointe vers l'avant, pendant la poussée, comme le coup de couteau d'Axel, au lieu d'être verticale. **Non vérifié en partie.**

## [0.1.13] - 2026-12-22

### Modifié
- **🧪 Essai Shiva (SOR4), 7e étape** : en 0.1.12, le lancer fonctionne (geste d'origine, constaté en partie) et le premier coup est bien la frappe avec arme, mais les coups suivants de la série redevenaient des coups de main, arme figée à la hanche. Désormais, chaque appui sur la frappe rejoue la frappe avec arme, comme Axel avec un tuyau. Les coups sautés et spéciaux ne changent pas. **Non vérifié en partie.**

## [0.1.12] - 2026-12-22

### Modifié
- **🧪 Essai Shiva (SOR4), 6e étape** : en 0.1.11, Shiva tenait bien l'arme, mais (1) il frappait avec la main (« Claw ») sans que l'arme bouge, et (2) en lançant l'arme, il ne faisait plus aucun geste : son animation de lancer n'a que 2 images immobiles. Son vrai geste de lancer d'origine est celui du ramassage (genou levé puis poussée de paume), avec des points d'arme dessinés par les auteurs du jeu. (1) La frappe avec arme reprend ce geste sans lâcher l'arme : elle suit sa main jusqu'à la poussée. (2) Le lancer reprend le geste d'origine complet. **Non vérifié en partie.**

## [0.1.11] - 2026-12-22

### Modifié
- **🧪 Essai Shiva (SOR4), 5e étape** : en 0.1.10, Shiva garde enfin l'arme, bien placée dans sa main debout et en marchant (constaté en partie le 22/12). En revanche, pendant ses coups l'arme se dessinait à ses pieds, et pendant les coups sautés elle restait en l'air. Cause : ses images de coups n'ont pas de « point d'arme » (l'endroit où le jeu dessine l'arme tenue). La case leur donne maintenant celui de l'image précédente, à défaut celui de sa position debout : l'arme reste dans sa main, sans suivre le geste. **Non vérifié en partie.**

## [0.1.10] - 2026-12-22

### Ajouté
- **🔄 Bouton « Vérifier les mises à jour »** sous le numéro de version, à gauche : cherche tout de suite une nouvelle version sans fermer l'appli. Si une version existe, l'appli propose aussitôt de l'installer ; sinon elle indique « Vous avez la dernière version » ou l'absence de connexion. (Jusqu'ici, la vérification ne se faisait qu'au démarrage.)

## [0.1.9] - 2026-12-22

### Modifié
- **🧪 Essai Shiva (SOR4), 4e tentative** : en 0.1.8, Shiva ramassait bien l'arme en s'accroupissant, mais elle retombait devant lui dès qu'il se relevait (vidéo du 22/12). Cause trouvée : ses animations debout, marche, saut, atterrissage, rattrapage et coups reçus commencent par un ordre « lâcher l'arme » ; chez Axel, cet ordre n'existe que dans les lancers et les coups spéciaux. La case le retire de ces animations-là. Les lancers, les coups spéciaux et les saisies le gardent, comme chez Axel. Réglages réécrits automatiquement au démarrage. **Non vérifié en partie.**

## [0.1.8] - 2026-12-22

### Modifié
- **🧪 Essai Shiva (SOR4), 3e tentative** : en 0.1.7, Shiva faisait toujours son geste de lancer et l'arme tombait à ses pieds (constaté en partie le 22/12). Ce geste, « PickupWeapon », n'est cité nulle part dans les données : le jeu le cherche par son nom. La case le renomme, pour que le jeu utilise le ramassage ordinaire de Shiva (« Pickup », le même type de geste qu'Axel ou Roo). Réglages réécrits automatiquement au démarrage. **Non vérifié en partie.**

## [0.1.7] - 2026-12-22

### Modifié
- **🧪 Essai Shiva (SOR4), 2e tentative** : en 0.1.6, Shiva lançait toujours l'arme aussitôt malgré la case (constaté en partie le 22/12, modification bien présente dans le jeu). En comparant avec Roo (SOR3) : les autres personnages ramassent avec un geste « Pickup » sans événement, alors que Shiva a un geste à lui, « PickupWeapon », dont une image contient l'ordre de lâcher l'arme. La case retire maintenant cet ordre seulement ; ses lancers à la touche restent. Les réglages déjà appliqués sont réécrits automatiquement au démarrage. **Non vérifié en partie.**

## [0.1.6] - 2026-12-22

### Corrigé
- **Mise à jour en boucle** : la 0.1.5 publiée se présentait encore comme « 0.1.4 ». Après la mise à jour, l'appli proposait donc de nouveau la 0.1.5, sans fin. Le numéro affiché vient maintenant d'un seul endroit.
- **Reprise en Survie** : après une première partie, l'appli pouvait croire qu'une nouvelle partie commençait plusieurs fois par seconde, et ne plus faire revenir le personnage dans cette partie. Corrigé, avec un test reproduisant le relevé du 22/12.

## [0.1.5] - 2026-12-21

### Ajouté
- **🧪 Essai : Shiva (SOR4) garde les armes** (Réglages, carte des armes). D'origine, Shiva lance l'arme dès qu'il la ramasse. Avec cette case, il la garde en main et frappe avec son geste d'attaque habituel (le jeu n'a aucune image de lui tenant une arme : l'arme peut flotter près de lui). Deux réglages propres à Shiva sont remis à 0 et un coup « frappe avec arme » lui est ajouté. Désactivé par défaut. **Non vérifié en partie.**

### Corrigé
- La carte des armes ne disait rien de Shiva (SOR4) : elle indique maintenant qu'il lance les armes d'origine.

## [0.1.4] - 2026-12-21

### Ajouté
- **🔁 Reprise en Survie** (page Réglages) : en mode Survie, à chaque mort, le personnage revient sur place, avec un nombre de reprises par partie (curseur) et un minimum d'étoiles (jusqu'à 25). L'appli agit dans la mémoire du jeu pendant la partie, sans modifier aucun fichier ; elle n'agit qu'en Survie. Pris en compte tout de suite, sans « Appliquer ». Les reprises s'affichent dans la barre du bas. Vérifié en partie le 21/12 (3 réapparitions) ; le retour des étoiles après une mort a été corrigé ensuite et reste à confirmer en partie.
- **👊 Ennemis** : dégâts de leurs coups (25 % à 200 %) et vie (25 % à 300 %), boss compris. Les projectiles (couteaux lancés, tirs) gardent leurs dégâts.
- **🍗 Nourriture et 🔨 armes** : soin de la nourriture jusqu'à 300 %, solidité des armes jusqu'à 500 %. Les objets à usage unique ne changent pas.
- **🎚️ Profils en un clic** : Détente, Famille, Difficile, Jeu d'origine. Ils remplissent les curseurs ; « Appliquer » les écrit dans le jeu.
- **🗂️ Vos parties** : copie de la sauvegarde du jeu (`Save.bin`) en un clic, et retour à une copie. La sauvegarde actuelle est toujours copiée avant un retour. Jeu fermé obligatoire.
- **🎨 Page Personnages** : nouvelle apparence pour une tenue d'un personnage jouable, soit en changeant ses couleurs (aperçu avant/après, plusieurs couleurs), soit avec vos propres images retouchées (export, contrôle du nom et de la taille de chaque image). La tenue s'installe comme un mod d'images, limité à cette tenue ; on la retire depuis la page Mods.

### Corrigé
- Curseurs centrés loin de leur libellé (pages Réglages et Joueurs).
- Version affichée en haut à gauche restée à « 0.1.0 ».

### Testé
- Tests automatiques : réglages sur les vrais fichiers du jeu, reprise en Survie sur une fausse mémoire, copies de sauvegarde, tenues.
- Sur le PC, copie de test du jeu : page Réglages (captures), création d'une tenue d'Axel recoloriée de bout en bout (290 images). **Pas encore vu en partie** : ennemis, nourriture, armes, tenues.

## [0.1.3] - 2026-12-21

### Ajouté
- **Vérification des mises à jour** : au démarrage, l'appli consulte les versions publiées sur GitHub (dépôt désormais public, sans clé). Si une version plus récente existe, un bouton **⬆️ Mettre à jour** apparaît en bas à droite : téléchargement, vérification de la taille et de l'empreinte SHA-256 publiées, remplacement de l'exe, redémarrage. En cas d'échec, l'ancienne version reste en place. Sans Internet, rien ne s'affiche.

## [0.1.2] - 2026-12-21

### Corrigé
- **Réglages pas mis à jour après une nouvelle version** : en 0.1.1, les coups d'arme de Roo n'étaient ajoutés qu'après un nouveau clic sur « Appliquer ». Le jeu gardait donc le fichier écrit par la 0.1.0 (Roo ramasse l'arme sans pouvoir s'en servir). Désormais, au démarrage, si les réglages du jeu ont été écrits par une version précédente, l'appli les réécrit toute seule (le jeu doit être fermé). Coups d'arme de Roo vérifiés en partie après réécriture des réglages.

### Ajouté
- Numéro de version dans le titre de la fenêtre et dans le journal.

## [0.1.1] - 2026-12-20

### Corrigé
- **Armes pour tous, Roo** : Roo ramassait l'arme mais ne pouvait ni frapper ni la lancer. Ramasser ne suffit pas : le jeu a aussi besoin des « coups avec arme » du personnage, et Roo n'en avait aucun. Ses animations d'arme existent pourtant dans le jeu (dessinées avec ses propres sprites) : l'appli lui ajoute maintenant les 5 coups d'arme correspondants (frapper au tuyau, au couteau, lancer au sol et en l'air), recopiés à l'identique depuis Axel (SOR3). Un coup n'est ajouté que si l'animation du même nom existe chez le personnage.

### Connu
- **Shiva (SOR3)** : le jeu ne contient aucune animation d'arme pour elle. Elle peut ramasser une arme mais pas s'en servir ; l'appli le signale au lieu d'inventer une animation.
- Correctif de Roo vérifié en partie le 21/12/2026 : Roo frappe et lance les armes.

## [0.1.0] - 2026-12-20 (compléments de la préversion)

### Ajouté
- **Mods de textures (images PNG)** : les archives GameBanana qui ne contiennent que des dossiers de PNG (prévues pour les explorateurs de textures) s'installent désormais. Avant, l'import échouait avec « Cette archive ne contient aucun fichier du jeu à installer ».
  - Chaque image est associée à une texture du jeu (`data/texture_table*`) par son chemin dans l'archive, en retirant un à un les dossiers de tête (`SOR3roo/animatedsprites/…`), puis par nom de fichier unique, dossier apparenté (`portrait` ↔ `portraits`, `icon` ↔ `retro_icons`) ou dossier commun aux autres images.
  - Rapport d'import : textures reconnues, ambiguës (non installées), inconnues et fichiers ignorés (lisez-moi…).
  - Bouton **« 🎯 Remplace quel personnage ? »** : choix manuel du dossier du jeu (liste des dossiers `animatedsprites/…/spr…`, suggestions en tête) quand les noms ne suffisent pas, par exemple « Shiva v5 » (`shiva001.png` existe pour SOR2, SOR3 et SOR3 japonais).
  - Les images sont converties au format du jeu (XNB `Texture2D`, RGBA à alpha prémultiplié, compressé en DEFLATE brut). Les dimensions du PNG sont gardées telles quelles.
  - Installation **par ajout** à la fin de `data/textures*` et mise à jour de la seule table : les 2,9 Go ne sont jamais réécrits. À la première activation, la table est sauvegardée et la longueur + le SHA-256 du gros fichier sont notés.
  - Plusieurs mods de textures se combinent : tout est reconstruit depuis l'origine, dans l'ordre de la bibliothèque ; si deux mods remplacent la même texture, le plus récent l'emporte et le conflit est signalé.
  - Désactivation et « Revenir au jeu d'origine » : table restaurée, `textures*` tronqué à la longueur d'origine, puis SHA-256 vérifié (en tâche de fond, avec progression).
  - Si `textures*` avait déjà été modifié par un autre outil, cet état est pris comme « origine » et l'appli le signale.
  - Bibliothèque : type « Textures (n images) » et bouton « 📋 Rapport ».
- Décodage/encodage PNG par **StbImageSharp 2.30.16** (licence « Unlicense OR MIT »).
- Petite boîte de dialogue au thème de l'appli (OK, Oui/Non, choix dans une liste), à la place des fenêtres Windows blanches.

### Corrigé
- Listes déroulantes (tri du catalogue, choix des joueurs…) : thème sombre, y compris la liste ouverte, texte lisible.
- Onglets « Ma bibliothèque » / « Catalogue GameBanana » : thème sombre au lieu du style Windows blanc.
- Petits boutons ronds (à côté de « Installer ») : l'emoji s'affichait comme un cercle blanc vide. Ils utilisent maintenant un glyphe de Segoe Fluent Icons / Segoe MDL2 Assets, avec une infobulle.
- Messages d'avertissement et de confirmation : fenêtre sombre de l'appli, centrée sur la fenêtre principale.
- Contenu des onglets de la page Mods invisible pour l'accessibilité (lecteurs d'écran, automatisation) : le modèle d'onglets nomme maintenant sa zone de contenu.
- Page Joueurs : texte des listes déroulantes invisible (blanc sur blanc).

### Modifié
- README : vraies captures Windows à la place des maquettes.

### Connu
- Seules les images **PNG** sont prises en charge. Les images ambiguës ne sont pas installées tant que le personnage n'est pas choisi.
- Un mod de textures ne peut pas être actif en même temps qu'un mod qui remplace `texture_table*` ou `textures*` en entier : le second désactive le premier.
- Chaque (dés)activation réencode toutes les images des mods de textures actifs (≈ 12 ms par image mesurés sous Linux) ; la première activation lit en entier `data/textures` (2,9 Go) pour le SHA-256.
- Si Steam met à jour ou répare le jeu pendant qu'un mod de textures est actif, la troncature est refusée (fichier plus court qu'attendu) : vérifiez l'intégrité dans Steam puis réactivez le mod.
- Vérifié sous Windows sur une copie du jeu : thème, dialogues, catalogue, installation du mod « Axel SoR1 HD » (46/46 textures), activation, puis retour au jeu d'origine (empreintes identiques à l'origine). **Pas encore vérifié en jeu.**
- Page Joueurs : le curseur « Ils mangent quand leur vie descend sous… » est mal aligné (à droite de son libellé).

## [0.1.0] - 2026-12-20 (base)

Première version utilisable : mods, réglages maison, joueurs et bots, tout depuis une seule fenêtre.

### Ajouté

#### 🎮 Jeu, sauvegarde et restauration
- Détection automatique de Streets of Rage 4 dans Steam : registre et toutes les bibliothèques (`libraryfolders.vdf`). La version installée (`buildid`) est lue. Vous pouvez aussi choisir le dossier vous-même ; ce choix est mémorisé.
- L'Accueil affiche l'état du jeu : *jeu d'origine*, *modifié par SOR4 Mod Studio* ou *modifié par un autre outil*. Le jeu d'origine du build 10813006 est reconnu par son empreinte.
- Sauvegarde automatique de chaque fichier avant sa première modification, dans `%LOCALAPPDATA%\SOR4ModStudio\sauvegardes\<build>\`. Un manifeste JSON indique pour chaque fichier son chemin, son empreinte SHA-256, sa taille et sa date.
- Repérage d'une copie du jeu d'origine laissée par un autre outil (`data\bigfile_*backup`). L'appli peut l'utiliser comme référence « jeu d'origine » : elle en fait une copie et ne la modifie jamais.
- Bouton « Revenir au jeu d'origine » : chaque fichier est recopié puis vérifié par SHA-256, et les fichiers ajoutés par l'appli sont supprimés.
- Écriture sûre : passage par un fichier temporaire, remplacement atomique, puis relecture de contrôle. L'appli refuse d'écrire tant que `SOR4.exe` tourne.

#### 🧩 Mods
- Bibliothèque de mods dans `%LOCALAPPDATA%\SOR4ModStudio\mods\`, avec activation, désactivation et désinstallation.
- Import des archives `.zip`, et aussi `.7z` et `.rar` grâce à SharpCompress (licence MIT). Par bouton ou par glisser-déposer.
- Classement automatique du contenu : `bigfile`, `texture_table*`, `textures*`, autres fichiers de `data\`, fichiers de `x64\` (par exemple le mod Rage Bots). Les fichiers inutiles (lisez-moi, images) sont ignorés et les chemins dangereux refusés.
- Un seul mod « bigfile » actif à la fois. Les mods qui ne touchent pas aux mêmes fichiers se combinent.
- Avertissement si le mod a été importé pour une autre version du jeu. Le bigfile d'un mod est aussi contrôlé (entrées manquantes).
- Si `SoR4Bots.ini` existe déjà chez vous, il est gardé tel quel quand on installe Rage Bots.

#### 🍌 Catalogue GameBanana
- Liste des mods de Streets of Rage 4 (jeu 8173), avec vignettes, auteur, catégorie, « j'aime » et nombre de vues.
- Tri : les plus téléchargés, les plus récents ou les plus aimés. Recherche par mot-clé et pagination.
- Téléchargement dans l'appli, avec barre de progression et suivi des redirections, puis installation dans la foulée.
- Choix du fichier quand un mod en propose plusieurs.
- Nexus Mods : bouton « Ouvrir Nexus Mods », puis import de l'archive téléchargée.

#### 🎛️ Réglages maison
- « Ramasser les armes », personnage par personnage (cases pré-remplies depuis le jeu), et bouton « Armes pour tous ».
- Option « Dr Zan garde les vraies armes » : il ne les transforme plus en boule d'énergie.
- Vie maximale des personnages jouables, de 50 % à 300 %.
- Les réglages partent toujours du fichier de base (original ou mod actif). Ils ne se cumulent donc jamais.

#### 👥 Joueurs et bots
- Page Joueurs avec 4 cartes colorées (J1 bleu, J2 rouge, J3 vert, J4 jaune). Pour chacune : humain ou bot, personnage parmi les 21 jouables, vie en %, armes oui ou non.
- La vie et les armes sont des réglages du personnage, pas du joueur. Si deux joueurs choisissent le même personnage avec des réglages différents, un avertissement s'affiche et les réglages du joueur au plus petit numéro s'appliquent.
- Prise en charge du mod tiers « Rage Bots » par son fichier `x64\SoR4Bots.ini` uniquement ; les DLL ne sont jamais touchées. Réglages possibles :
  - bots J2 à J4 : personnage, tenue et agressivité (Low, Normal ou High) ;
  - niveau des bots (Facile ou Normal) ;
  - ramassage des objets, lancer d'armes et attaques spéciales ;
  - seuil de vie pour manger.
- Modification de l'INI au plus près : commentaires, ordre, fins de ligne CRLF et clés inconnues sont conservés. L'INI est sauvegardé avant la première modification.
- Bouton « Appliquer et jouer ».

#### 🖥️ Application
- Interface WPF en français : palette néon (orange, rouge, violet), gros boutons, petites animations.
- Pages Accueil, Mods, Joueurs, Réglages et Aide (avec le manuel intégré).
- Bandeau permanent « Campagne solo uniquement ».
- Bouton ▶ JOUER : lance `steam://rungameid/985890`, ou `x64\SOR4.exe` en secours.
- Un seul fichier `SOR4ModStudio.exe` autonome (win-x64), avec son icône.
- Journal des erreurs : `%LOCALAPPDATA%\SOR4ModStudio\journal.txt`.

#### 🔬 Cœur technique (`Sor4.Core`)
- Lecture et écriture du `bigfile` : le flux décompressé réécrit est identique à l'octet près.
- Arbre protobuf générique sans schéma, qui conserve les octets des champs non modifiés.
- Lecteur des tables de textures (`texture_table`, `02`, `08`).
- Tests unitaires xUnit. Ceux qui ont besoin des fichiers du jeu sont ignorés quand ces fichiers sont absents.

### Modifié
- Le script de recherche `docs/bf.py` est déplacé dans `tools/research/bigfile_probe.py`.

### Connu
- **Rien n'a encore été testé sous Windows ni en jeu** : l'interface et les fichiers produits restent à valider sur un vrai PC.
- Les captures du README sont des maquettes, pas de vraies captures.
- Les dégâts des ennemis et la reprise en mode Survie ne sont pas encore disponibles (phase 4).
- Un seul mod « bigfile » à la fois ; la fusion de plusieurs mods viendra dans une version suivante.
- La vie et les armes sont communes à tous les joueurs qui prennent le même personnage. Le clonage de personnage viendra avec l'assistant personnage (phase 5).
- Les liens `nxm://` de Nexus Mods ne sont pas encore gérés (phase 3).
- Les archives `.7z` et `.rar` protégées par mot de passe sont refusées.
