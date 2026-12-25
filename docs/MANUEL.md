# Manuel d'utilisation — SOR4 Mod Studio

*Mode d'emploi simple, pas à pas. Aucune ligne de commande n'est nécessaire.*

> 🎮 **Campagne solo uniquement.** Les mods servent à jouer chez soi, seul ou à plusieurs sur le même PC. **Ne jouez pas en ligne avec un mod actif.**

## 0. La fenêtre en un coup d'œil 🧭
Le menu de gauche est rangé en quatre groupes :
- **DÉMARRER** : 🏠 Accueil (état du jeu, ▶ JOUER), 🚀 Configuration initiale (à faire une fois), 🧙 Assistant (créer en quelques questions) ;
- **JOUER** : 🧩 Mods, 👥 Joueurs (et bots), 🎨 Personnages ;
- **CRÉER** : 🛠️ Niveaux, 📖 Histoires, 🏟️ Survie ;
- **RÉGLER** : 🎛️ Réglages, ❓ Aide (ce manuel).

Les pages longues sont découpées en **onglets** (en haut de la page) : on ne voit qu'une partie à la fois.

## 1. Installation
1. Téléchargez `SOR4ModStudio.exe`.
2. Double-cliquez dessus. Rien d'autre à installer : tout est dans le fichier.
3. Si Windows affiche « Windows a protégé votre ordinateur », cliquez sur **Informations complémentaires**, puis **Exécuter quand même**. Le logiciel n'est pas encore signé.

SOR4 Mod Studio range ses fichiers (sauvegardes, mods, journal) dans `%LOCALAPPDATA%\SOR4ModStudio`. Le menu **❓ Aide** a un bouton pour ouvrir ce dossier.

### Mises à jour ⬆️
À chaque démarrage, l'appli regarde sur GitHub s'il existe une version plus récente. Si oui, le bouton « Vérifier les mises à jour » (en haut du menu, sous le nom de l'appli) devient une bulle colorée **Mise à jour disponible**. Le petit **ⓘ** au bout de la bulle affiche les nouveautés de la prochaine version (extrait du journal des modifications, toutes les versions sautées comprises). Un clic sur la bulle télécharge la nouvelle version, vérifie qu'elle est identique à celle publiée (taille et empreinte), remplace l'ancienne et redémarre l'appli. Vos mods et réglages sont conservés ; si la nouvelle version traite les réglages autrement, ils sont réécrits automatiquement (gardez le jeu fermé). Sans connexion Internet, rien ne s'affiche et l'appli fonctionne normalement.

Pour vérifier sans fermer l'appli, cliquez sur **🔄 Vérifier les mises à jour**, sous le numéro de version, en haut à gauche. Si une nouvelle version existe, l'appli propose aussitôt de l'installer ; sinon, la barre du bas indique « Vous avez la dernière version » (ou qu'il n'y a pas de connexion).

## 2. Configuration initiale 🚀
Page **🚀 Configuration initiale** : les réglages à faire une seule fois, dans l'ordre. Chaque étape affiche son état (✅ fait, ⚠️ à faire, ➖ facultatif) et un petit tutoriel.

![La configuration initiale](images/capture-configuration.png)

1. **🎮 Le jeu** : le dossier de Streets of Rage 4. S'il n'est pas trouvé tout seul, le bouton vous mène à l'Accueil pour le choisir.
2. **🤖 Bots joueurs** (facultatif) : si le mod Rage Bots manque, la marche à suivre pour l'installer depuis 🧩 Mods.
3. **🧠 IA qui imagine les niveaux** (facultatif, gratuite) : choisissez **Groq** (conseillé, très rapide) ou **Gemini** (Google). Le tutoriel explique comment créer la clé gratuite :
   - Groq : **🌐 Créer ma clé Groq** ouvre console.groq.com ➜ connectez-vous (Google, GitHub ou e-mail, sans carte bancaire) ➜ **API Keys** ➜ **Create API Key** ➜ copiez la clé (elle commence par `gsk_`) ;
   - Gemini : **🌐 Créer ma clé Gemini** ouvre aistudio.google.com ➜ connectez-vous avec un compte Google ➜ **Get API key** ➜ **Create API key** ➜ copiez la clé (elle commence par `AIza`).

   Collez la clé, puis **💾 Enregistrer et tester** : le logiciel fait un tout petit essai et affiche ✅ ou le message d'erreur. Un abonnement Claude Pro ou ChatGPT Plus ne donne pas de clé : prenez Groq ou Gemini.
4. **🖼️ IA qui dessine les cartes** (facultatif, locale et gratuite, pour un PC avec une carte graphique NVIDIA de 8 Go ou plus) :
   1. **🌐 Télécharger Unsloth pour Windows**, installez-le et lancez-le (la première installation prend plusieurs minutes) ; **📘 Guide d'installation** ouvre la notice officielle ;
   2. laissez l'adresse `http://localhost:8888` si Unsloth est sur ce PC, sinon mettez l'adresse du PC qui l'héberge ; collez la clé d'accès d'Unsloth Studio si vous en avez créé une ;
   3. **🔌 Tester la connexion** ;
   4. **📥 Charger le modèle d'images conseillé** : FLUX.2 klein 4B en Q4_K_M, mode mémoire « balanced » (environ 8 Go à télécharger la première fois, environ 10 Go de mémoire vidéo). Une barre montre le téléchargement, puis le chargement ;
   5. **✅ Utiliser l'IA locale pour les images**.

   **⭐ Modèles conseillés** : images, FLUX.2 klein 4B Q4_K_M ; texte, Groq ou Gemini (meilleurs et plus rapides qu'un modèle local). Si vous tenez au local, un petit modèle de 4 milliards de paramètres en Q4 (environ 3 Go) tient à côté de FLUX.
5. **📁 Dossier des niveaux** : où sont rangés vos niveaux (📂 Ouvrir, ou 🎛️ Changer dans Réglages).

**🧙 Lancer l'assistant** termine la configuration.

## 3. L'assistant de création 🧙
Page **🧙 Assistant** : répondez à quelques questions, la page de création s'ouvre ensuite **déjà remplie**. Rien n'est créé ni écrit dans le jeu avant votre clic sur « Créer » ou « Enregistrer » dans cette page.

![L'assistant de création](images/capture-assistant.png)

1. **Que voulez-vous créer ?** 🛠️ Un niveau, 📖 Une histoire ou 🏟️ Une survie.
2. Les questions :
   - **niveau** : **tous les choix**, en cinq blocs, puis le niveau est créé d'un clic (voir ci-dessous) ;
   - **histoire** : nom, nombre de niveaux (2 à 12), difficulté, longueur des niveaux, ennemis rétro, IA qui imagine les niveaux, IA qui dessine les cartes ;
   - **survie** : le style (🙂 Détente, 🏃 Marathon, 👑 Boss, 💀 Brutale, ou comme l'origine) et un nom.

   Sous chaque case IA, l'assistant dit si l'IA est prête ou comment la régler.
3. **➡️ Continuer** (histoire, survie) : la page 📖 Histoires (onglet ✨ Créer automatiquement) ou 🏟️ Survie s'ouvre avec vos réponses. Vérifiez, ajustez, puis créez.

### Un niveau complet avec l'assistant
1. **② Le nom et la longueur** : nom du niveau et nombre d'étapes (2 à 10).
2. **③ La carte**, au choix :
   - 🏙️ **Un décor prêt à l'emploi** : les 38 décors s'affichent en vignettes, avec leur nom (Rue du centre au crépuscule, Égouts, **Temple de l'île**, **Usine**…). Cliquez sur celui qui vous plaît. 🔥 devant le nom = flammes déjà dessinées dans l'image, que le jeu allume. Si le décor est trop court pour le nombre d'étapes, l'assistant le signale ;
   - ✨ **Dessinée par l'IA**, d'après un lieu de la liste ou votre propre description (IA des images réglée) ;
   - 📁 **Mon image** : une image en largeur sur votre PC, plus le lieu qu'elle montre (pour les animations) ;
   - 🎨 **Dessinée par le logiciel** : la ville au coucher du soleil, sans IA.
3. **④ Les ennemis** : difficulté (🙂 Facile, 😠 Normal, 🔥 Difficile, 💀 Mania), ennemis rétro dans la 2e moitié, **adversaire de fin** (au hasard, aucun — on sort alors par un portail — ou un boss ou ennemi fort précis) et contenu des **objets cassables**.
4. **⑤ Les animations et les événements** : ambiance et flammes « 🪄 d'après le lieu », aucune ou un choix précis ; événements d'étape au hasard, aucun, ou jusqu'à deux choisis.
5. **⑥ Créer le niveau** :
   - **✅ Créer le niveau** télécharge le décor (ou fait dessiner l'IA), remplit chaque étape d'ennemis de plus en plus durs, ajoute les animations, **enregistre** le niveau et l'ajoute à « 🎮 Histoire perso » s'il reste une place. Il s'ouvre ensuite dans 🛠️ Niveaux, où tout reste modifiable ;
   - **✏️ Préparer sans enregistrer** fait la même chose sans enregistrer : vérifiez, puis « 💾 Enregistrer ».

   Ce qui ne s'applique pas à la carte choisie est **grisé**, avec la raison : flammes d'un décor 🔥 (il a déjà les siennes), étapes au-delà de ce que tient le décor, événements quand il n'y a pas d'étape du milieu libre (jamais à la première ni à la dernière étape).

   Si la carte n'a pas pu être préparée (téléchargement ou IA en échec), le niveau s'ouvre avec la carte dessinée par le logiciel, sans être enregistré, et un message le dit.

## 4. L'Accueil 🏠
![L'Accueil](images/capture-accueil.png)

- Le logiciel cherche **Streets of Rage 4** dans Steam, y compris sur vos autres disques.
- S'il ne le trouve pas, cliquez sur **📁 Choisir le dossier du jeu**, puis sélectionnez le dossier `Streets of Rage 4` (celui qui contient `data` et `x64`).
- L'Accueil affiche :
  - le dossier du jeu et sa **version Steam** (build) ;
  - l'**état** du jeu :
    - ✨ **Jeu d'origine** : rien n'est modifié ;
    - 🛠️ **Modifié par SOR4 Mod Studio** : vos mods et réglages sont actifs ;
    - ⚠️ **Modifié par un autre outil** : un autre logiciel de mods a changé le jeu ;
  - les mods actifs, et si le mod **Rage Bots** est présent.
- **💡 Copie du jeu d'origine trouvée** : si un autre outil a laissé une copie du jeu d'origine (par exemple `bigfile_rep8_18163_backup`), cliquez sur **🛡️ Utiliser comme « jeu d'origine »**. SOR4 Mod Studio en garde une copie comme référence, sans jamais modifier ce fichier. Vos réglages partiront alors du vrai jeu d'origine.

## 5. Jouer ▶
- Cliquez sur le gros bouton **▶ JOUER**. Le jeu se lance par Steam ; si Steam ne répond pas, `SOR4.exe` est lancé directement.
- **Important :** fermez le jeu avant de changer des mods ou des réglages. SOR4 Mod Studio refuse de modifier les fichiers pendant que le jeu tourne.

## 6. Revenir au jeu d'origine ↩️
- Sur l'Accueil, cliquez sur **↩️ Revenir au jeu d'origine**, puis confirmez.
- Tout ce que SOR4 Mod Studio a modifié est remis en place, et chaque fichier est vérifié.
- Les fichiers ajoutés par un mod sont supprimés.
- Les fichiers des autres outils (par exemple le proxy `SDL2.dll` de Rage Bots) ne sont pas touchés.
- Vos mods restent dans la bibliothèque : vous pourrez les réactiver plus tard.

Avant de modifier un fichier du jeu pour la première fois, SOR4 Mod Studio en fait **toujours** une copie de sauvegarde.

## 7. Les mods 🧩
### 7.1 Le catalogue GameBanana 🍌
![Le catalogue GameBanana](images/capture-catalogue.png)

1. Ouvrez **Mods**, puis l'onglet **🍌 Catalogue GameBanana**.
2. Choisissez un tri : **les plus téléchargés**, **les plus récents** ou **les plus aimés**.
3. Pour chercher, tapez un mot dans la case 🔎 (souvent en anglais : *axel*, *skin*, *music*…), puis appuyez sur **Entrée** ou cliquez sur **Rechercher**.
4. Utilisez **◀ Précédent** et **Suivant ▶** pour changer de page.
5. Cliquez sur **⬇️ Installer** :
   - le logiciel lit la fiche du mod. Si le mod propose plusieurs fichiers, il vous demande lequel installer (lisez la description de chaque fichier) ;
   - le téléchargement se fait **dans l'appli**, avec une barre de progression ;
   - le mod est ajouté à votre bibliothèque, puis le logiciel vous propose de **l'activer tout de suite**.
6. Le bouton à icône de globe (à côté de « Installer ») ouvre la page du mod sur GameBanana si vous voulez lire les détails.

Formats acceptés : **.zip**, **.7z** et **.rar**. Les archives protégées par mot de passe ne sont pas acceptées.

### 7.2 Nexus Mods et archives déjà téléchargées 📦
1. Dans **Mods → 📚 Ma bibliothèque**, cliquez sur **🌐 Ouvrir Nexus Mods** pour parcourir le site.
2. Téléchargez l'archive du mod (bouton « Manual download »).
3. Importez-la de l'une de ces façons :
   - **glissez-déposez** le fichier dans la fenêtre de SOR4 Mod Studio, n'importe où ;
   - ou cliquez sur **📦 Importer une archive…** et choisissez le fichier.

### 7.3 Ma bibliothèque 📚
![Ma bibliothèque de mods](images/capture-bibliotheque.png)

Chaque mod affiche son nom, ce qu'il contient (bigfile, textures, fichiers à côté de `SOR4.exe`…) et sa source.
- **▶️ Activer** : installe le mod dans le jeu, après une sauvegarde automatique.
- **⏸️ Désactiver** : retire le mod du jeu et remet les fichiers d'avant.
- **🗑️ Désinstaller** : désactive le mod puis le supprime de la bibliothèque.
- 🟢 indique un mod actif, ⚪ un mod inactif.

Règles à connaître :
- **Un seul mod « bigfile » à la fois.** La plupart des gros mods (nouveaux personnages, rééquilibrages…) remplacent le fichier `bigfile`. Si vous en activez un deuxième, le premier est désactivé automatiquement.
- Les mods qui ne touchent pas aux mêmes fichiers (textures, musiques, Rage Bots…) peuvent être actifs ensemble.
- ⚠️ Si un mod a été importé pour une autre version du jeu, un avertissement s'affiche. Le mod peut alors mal fonctionner après une mise à jour du jeu.
- Si le bigfile d'un mod semble incompatible avec votre jeu, le logiciel vous prévient avant de l'activer.

### 7.4 Les mods de textures (images PNG) 🖼️
Beaucoup de mods GameBanana sont simplement des **dossiers d'images PNG** qui remplacent des sprites, des portraits, des icônes ou le HUD (par exemple « Axel SoR1 HD », « Nora », « Roo SOR3 »). SOR4 Mod Studio les installe directement.

1. Installez le mod depuis le catalogue, ou importez son archive (bouton ou glisser-déposer).
2. Un **rapport** s'affiche :
   - ✅ **reconnues** : images associées à une texture du jeu, elles seront installées ;
   - ❓ **ambiguës** : le même nom de fichier existe pour plusieurs personnages, elles ne sont pas installées tant que vous n'avez pas choisi ;
   - ❌ **inconnues** : aucune texture du jeu ne porte ce nom, elles sont ignorées ;
   - 📄 **ignorés** : lisez-moi et autres fichiers.
3. Cliquez sur **Oui** pour activer le mod. La barre de progression indique l'avancement. La toute première fois, l'appli lit le gros fichier `data\textures` (2,9 Go) pour en noter l'empreinte : cela peut prendre une ou plusieurs minutes selon le disque.

Dans la bibliothèque, ces mods apparaissent comme **« Textures (n images) »**. Le bouton **📋 Rapport** réaffiche le rapport.

**Choisir le personnage à la main — « 🎯 Remplace quel personnage ? »**
Certains mods ne précisent pas le personnage : par exemple « Shiva v5 » contient `shiva001.png`… alors que le jeu a une Shiva de SOR2, une de SOR3 et une de SOR3 japonais. Dans ce cas :
1. cliquez sur **🎯 Remplace quel personnage ?** sous le mod ;
2. choisissez le dossier du personnage dans la liste (les suggestions ⭐ sont en tête ; `sprsor2shiva` = Shiva de SOR2, `sprsor3shiva` = Shiva de SOR3…) ;
3. le rapport est recalculé, puis l'appli propose d'activer le mod. Choisissez « Automatique » pour revenir au choix d'après les noms.

Bon à savoir :
- Plusieurs mods de textures peuvent être actifs ensemble. Si deux mods remplacent la même image, **le plus récent de la bibliothèque l'emporte** et l'appli vous le signale.
- Ils fonctionnent avec un mod « bigfile » et avec les réglages maison.
- Le gros fichier `data\textures` n'est jamais réécrit : les nouvelles images sont ajoutées à la fin. Désactiver le mod, ou **↩️ Revenir au jeu d'origine**, remet le fichier à sa taille d'origine et vérifie son empreinte.
- Les images peuvent avoir une taille différente de l'original : elles sont utilisées telles quelles.

## 8. Les joueurs 👥
Ouvrez **👥 Joueurs** pour préparer une partie de 1 à 4 joueurs.

![Les joueurs et les bots](images/capture-joueurs.png)

### 8.1 Les cartes joueurs
Chaque joueur a sa carte et sa couleur : **J1 bleu**, **J2 rouge**, **J3 vert**, **J4 jaune**. Sur chaque carte :
- cochez **Joueur N** pour l'activer (le joueur 1 est toujours actif) ;
- choisissez **🧑 Humain** ou **🤖 Bot** (les bots demandent le mod Rage Bots) ;
- choisissez son **personnage** ;
- réglez sa **❤️ vie** (de 50 % à 300 %) ;
- cochez ou non **🗡️ Peut ramasser les armes**.

> **À savoir :** dans Streets of Rage 4, la vie et les armes sont des réglages **du personnage**, pas du joueur. Si deux joueurs prennent **le même personnage** avec des réglages différents, un message ⚠️ l'indique, et **les réglages du joueur au plus petit numéro s'appliquent** pour ce personnage. Exemple : J1 et J3 prennent Axel, J1 à 150 % et J3 à 300 % : Axel aura 150 % pour les deux. (Le clonage de personnage, prévu plus tard, permettra des réglages différents.)

### 8.2 Appliquer et jouer
- **▶ Appliquer et jouer** : écrit les réglages des joueurs (et ceux des bots), puis lance le jeu.
- **💾 Appliquer seulement** : écrit les réglages sans lancer le jeu.

Les réglages des joueurs s'ajoutent à ceux de la page Réglages. Pour les personnages choisis par un joueur, ce sont les réglages du joueur qui comptent.

## 9. Les bots 🤖 (mod « Rage Bots »)
Les bots ne font pas partie du jeu : ils viennent du mod tiers **Rage Bots**.

### 9.1 Installer Rage Bots
1. **Mods → 🍌 Catalogue GameBanana**, recherchez **Rage Bots**, puis **⬇️ Installer** et **Activer**.
2. Si vous aviez déjà Rage Bots, rien à faire : SOR4 Mod Studio le détecte (fichier `x64\SoR4Bots.ini`). Sa configuration actuelle est conservée.

Sans Rage Bots, la partie « Bots » de la page Joueurs est grisée et explique comment l'installer.

### 9.2 Régler les bots
Sur les cartes J2, J3 et J4, choisissez **🤖 Bot**, puis :
- le **personnage** ;
- la **tenue** (« Par défaut » ou une couleur numérotée) ;
- l'**agressivité** : *Low* (prudent), *Normal* ou *High* (fonce dans le tas).

Dans le cadre **🤖 Bots**, en bas de la page :
- **Niveau des bots** : *Facile* ou *Normal* ;
- **🍗 Ramassent les objets** (nourriture, armes) ;
- **🎯 Lancent leurs armes** ;
- **✨ Utilisent leurs attaques spéciales** ;
- **le seuil de vie** sous lequel ils mangent.

À savoir :
- **Le bot J3 a besoin du bot J2, et le bot J4 du bot J3.** Un message vous prévient sinon.
- En jeu, appuyez sur **F7** pour faire venir les bots (voir le mode d'emploi de Rage Bots).
- SOR4 Mod Studio modifie seulement le fichier de réglages `SoR4Bots.ini`, après en avoir fait une sauvegarde. Il ne touche jamais aux fichiers `.dll` de Rage Bots.

## 10. Les personnages 🎨
![Les personnages](images/capture-personnages.png)

Ouvrez **🎨 Personnages** pour donner une nouvelle apparence à un personnage. Les coups et les animations restent les siens : seules les images changent, et elles remplacent **une** de ses tenues. Dans le jeu, choisissez cette tenue à la sélection du personnage.

1. Choisissez le **personnage** et la **tenue à modifier** (de préférence une tenue que vous n'utilisez pas).
2. **Nouvelles couleurs**, partie par partie :
   - choisissez la partie avec un **raccourci** : chaque personnage a ses propres pièces (par exemple Blaze : Cheveux, Peau, Brassière, Veste, Jupe, Ceinture, Bottes, Bijoux ; Roo : Pelage, Short, Gants, Bandages, Collier). La pastille montre leur couleur actuelle. Seule la pièce choisie change, même si une autre pièce a la même couleur (jupe et bottes rouges de Blaze) ;
   - ou **cliquez directement sur une partie du personnage** dans l'image « Avant » (gants, ceinture, bandeau, détail…). La partie choisie reste en couleur, le reste pâlit : c'est exactement ce qui va changer ;
   - choisissez sa **nouvelle couleur** dans la palette : grand carré (intensité et clarté), barre des teintes, code Hex (ex. `#9656D6`), **couleurs assorties** ou **🎲 Couleur au hasard**. L'aperçu « Après » se met à jour ;
   - **cliquez sur une autre partie** : la précédente est gardée. Les parties modifiées sont listées (couleur d'origine → nouvelle couleur) : un clic sur l'une la reprend, **✖** l'annule ;
   - les **ombres et les reflets sont gardés** : la couleur moyenne de la partie devient la couleur choisie, les zones d'ombre restent plus foncées et les reflets plus clairs, dans les mêmes proportions ;
   - l'**étendue** règle les nuances voisines prises avec la partie (à gauche, seulement ses couleurs exactes ; à droite, plus large si quelques pixels restent d'origine dans d'autres poses) ;
   - les parties qui ont la même couleur changent ensemble (par exemple deux bandeaux identiques), car le jeu réutilise ses couleurs sur toutes les images du personnage. Les parties noires, grises ou blanches se recolorent aussi ;
   - vous pouvez aussi partir d'une **pastille** (couleur de la tenue). Cliquez enfin sur **🎨 Créer et installer cette tenue**.
3. **Ou vos propres images** : **📤 Exporter les images à retoucher** ouvre un dossier de PNG. Retouchez-les en gardant **leur nom et leur taille**, puis **📥 Installer mes images retouchées…**. Si une image ne convient pas, rien n'est installé et l'appli indique laquelle.
4. Pour retirer la tenue : page **Mods**, désactivez « Tenue perso… ».

Pour les personnages de SOR1, SOR2 et SOR3, les tenues 2 à 4 ne sont qu'une palette de couleurs : l'aperçu part des couleurs d'origine et le résultat en jeu peut différer un peu.

## 11. Créer un niveau 🛠️
Un niveau se joue sur une **carte entièrement neuve** : rien n'est repris des niveaux du jeu (ni décor, ni ennemis). Ouvrez **🛠️ Niveaux** : la liste de vos niveaux est à gauche, le niveau choisi s'affiche à droite. Cliquer sur un autre niveau ne change que la partie droite. **➕ Créer un niveau** en ajoute un (l'🧙 Assistant peut aussi le préparer).

![La page Niveaux : liste à gauche, niveau choisi à droite](images/capture-niveaux.png)
 Un niveau de 5 étapes (de calme à intense) est proposé tout de suite : il se joue tel quel ou se retouche.

1. **Nom** du niveau.
2. **🖼️ La carte** : une seule grande image qui défile de gauche à droite.
   - **🎨 Carte dessinée par le logiciel** : une ville au coucher du soleil, qui s'allonge toute seule quand on ajoute des étapes.
   - **📁 Mon image** : un PNG ou un JPG en largeur (un long décor). Le logiciel la met à 1 400 pixels de haut ; une image trop courte est répétée.
   - **✨ Image créée par l'IA** : décrivez le lieu en quelques mots (en français, sans personnage), puis **✨ Créer l'image**. Le style des décors de SOR4 et le sol en bas sont ajoutés tout seuls ; plusieurs images sont mises bout à bout. Il faut avoir réglé une IA d'images (🚀 Configuration initiale, étape 4). Ajustez ensuite la bande verte du sol si besoin. La section repliable **📝 Style demandé à l'IA des images** montre le style ajouté à votre description (voir 12.3). Les images sont demandées vues de face, avec un **sol continu** d'une image à l'autre (même matière, même couleur, joints alignés).
   - **🏙️ Décor prêt à l'emploi** : 38 décors déjà créés par l'IA (rues, métro, casino, plage, usine…), en vignettes. Cliquez sur l'un d'eux : l'image complète (environ 5 Mo) est téléchargée la première fois depuis la page GitHub du logiciel, vérifiée, puis gardée sur le PC.
   - **🧱 Assembler des décors du jeu** : **🔎 Voir les morceaux du jeu** montre, en vignettes, des morceaux de rue des niveaux de l'Histoire du jeu (rues de la ville, commissariat, souterrains, quartier chinois, métro, galerie, tour Y, île Y…). Le logiciel ne garde que les endroits où le sol est plat et que les morceaux qu'il sait redessiner sans trou (une vingtaine). Cliquez-les **dans l'ordre où vous voulez les traverser** (2 à 8 ; un nouveau clic retire un morceau), puis **🧱 Assembler** : ils sont redessinés à plat, arrière-plans compris, et mis bout à bout avec un fondu, la bande du sol à la même hauteur que les cartes IA. Les images viennent de **votre** jeu, lues sans le modifier : rien n'est téléchargé. Les morceaux sont lus une fois par séance (une demi-minute).
   - L'aperçu montre le **sol** en vert (là où l'on marche), les **zones de combat ⚔️** de chaque étape et la **SORTIE**. Deux curseurs règlent le bas et le haut du sol.
   - **🎞️ Animations** (sous les curseurs) : ce sont les animations du jeu lui-même, posées sur votre carte.
     - **Ambiance** sur toute la carte : 🌧️ pluie (celle du niveau 3), 🍂 feuilles au vent, 🌸 pétales au vent (niveau 6), ✨ poussière dans l'air.
     - **Flammes automatiques** : choisissez 🔥 torches, 🕯️ bougies ou 🛢️ feux de tonneau « le long de la carte ». Le logiciel **dessine lui-même les supports** dans l'image (appliques au mur du fond à hauteur de tête, chandeliers en laiton ou braseros en tonneau au fond du sol), à intervalles réguliers, et le jeu y allume ses flammes animées : elles tombent toujours pile sur leur support. L'aperçu les montre par un repère un peu transparent ; les supports apparaissent dans le jeu.
     - **Flammes à la main** : choisissez une flamme puis **cliquez sur l'aperçu**, à l'endroit d'un support déjà dessiné dans l'image (applique, chandelier, tonneau). Si l'image n'en a pas à cet endroit, cochez **🖌️ Dessiner aussi le support**. Un clic sur une flamme la retire ; **🧹 Retirer** enlève toutes les flammes (40 posées à la main au plus).
     - Deux **décors prêts à l'emploi** ont des flammes dessinées, repérées une fois pour toutes : le **temple de l'île** (15 torches) et l'**usine** (12 foyers). Choisis, ils les allument tout seuls, sans supports en plus.
     - Il n'y a pas de neige dans le jeu, donc pas de neige ici.
   - Dans le jeu, la sortie est marquée par le **portail du mode Survie** 🌀, juste après la zone de combat de la dernière étape : il suffit de marcher dessus pour finir le niveau. **Si la dernière étape contient un boss**, il n'y a ni sortie ni portail : comme dans le jeu, sa barre de vie s'affiche en bas et **sa mort termine le niveau** (« Stage clear »).
3. **⚔️ Étapes et ennemis** : à chaque étape, la caméra s'arrête et les ennemis arrivent ; quand tous sont battus, « GO » s'affiche et on avance.
   - **Une ligne par type d'ennemi** : le nombre (− / +) et l'ennemi (SOR4, 👑 boss, rétro). **➕ Ajouter un type d'ennemi** pour en mélanger plusieurs. Les types sont mélangés à l'arrivée.
   - **Arrivée** : 👥 **Par groupes** de N (le groupe suivant arrive quand il ne reste qu'un ennemi, après une pause), ⏱️ **Un par un** toutes les N secondes, ou 💥 **Tous d'un coup**.
   - **Côté** : des deux côtés, par la gauche ou par la droite.
   - **Objets** : de 0 à 8 objets cassables par étape (tonneau, caisse, poubelle, vase, tonneau explosif…), qui contiennent au choix : 🎲 vie et argent, 🎁 de tout (vie, armes, étoile), 🔪 armes variées, 🍎 pommes, 🍗 poulets, 🍗✨ poulets dorés, ⭐ étoiles, 💰 argent, 🎯 un objet précis (une trentaine d'armes et de bonus du jeu : katana, épée de feu, grenade, sabre laser…) ou rien. L'aperçu les montre à leur place.
   - **Événement 🧪** (à l'essai), au début de l'étape, avec les objets du jeu (ils apportent leur propre image) :
     - 🚪 **une grille s'ouvre et des ennemis en sortent** : la grille de cellule du niveau 2, au fond de la zone de combat ; la moitié des ennemis de l'étape (4 au plus) attendent derrière, sortent, puis elle se referme. Le logiciel dessine dans la carte une cellule (mur en parpaings teinté aux couleurs du décor, encadrement d'acier, intérieur sombre éclairé par un néon) juste derrière la grille, pour qu'elle ne flotte pas au milieu du décor ;
     - 💥 **un Donovan défonce une porte** (comme au début du niveau 1), en plus des ennemis de l'étape. Le logiciel dessine dans la carte une petite entrée en briques (encadrement, couloir sombre, applique) juste derrière la porte, pour qu'elle ne flotte pas au milieu du décor ;
     - 🔥 **lance-flammes aux bords** : deux lance-flammes du mode Survie, à gauche et à droite de la zone de combat, avec leur buse du jeu posée au sol (le feu en sort).
     Un rocher qui tombe n'existe pas dans le jeu.
   - **Au sol** : 0 à 3 objets posés par terre dès le début de l'étape, sans caisse à casser (mêmes choix que le contenu des objets cassables : armes variées, vie et argent, un objet précis…). L'aperçu les montre à leur place.
   - **Piège** : 💨 **jets de vapeur** (les vannes au sol du niveau 5) ou 🌋 **jets de lave** (les bouches du volcan du mode Survie), 1 à 3 dans la zone de combat. Ils jaillissent à tour de rôle et blessent tout le monde, ennemis compris. Ils apportent leur propre base dessinée (vanne, bouche) : rien n'est peint sur la carte. L'aperçu les montre par 💨 ou 🌋.
   - **Au hasard** (🎲, histoires, IA, analyse des décors) : environ une étape sur trois reçoit une arme ou de la vie posée au sol ; un piège assorti au lieu (vapeur pour une usine, un port, un égout ; lave pour un volcan, une forge) est posé sur une ou deux étapes sans événement, jamais à la première ni à celle de l'adversaire de fin.
   - **✨ Image créée par l'IA** : après la création, l'ambiance, les flammes automatiques et un événement sont choisis d'après la description (pluie pour une ruelle sous la pluie, torches pour des égouts, grille pour un commissariat…), si vous n'aviez encore rien choisi. Tout reste modifiable. **🎲 Aléatoire** en fait autant.
   - **🙂 Calme / 😠 Normal / 🔥 Intense** remplissent l'étape d'un coup (nombre, rythme, côté, objets), à retoucher ensuite.
   - **🎲 Aléatoire** remplit l'étape au hasard (ennemis et nombre, arrivée, côté, objets cassables et leur contenu), selon sa place dans le niveau : peu d'ennemis faibles au début, davantage et plus forts à la fin. **🎲 Tout le niveau au hasard** (au-dessus des étapes) tire toutes les étapes d'un coup, de plus en plus dures, avec un adversaire de fin (boss ou ennemi coriace) dans la dernière : sa mort termine le niveau. Recliquez pour un autre tirage.
   - Pour un boss de fin : sur la dernière étape, choisissez un 👑 boss (nombre 1), et ajoutez d'autres lignes pour son escorte.
   - **🔗 Étapes de relais** : si la carte est longue, le logiciel ajoute tout seul des étapes entre les vôtres (mêmes ennemis, un peu moins nombreux), pour ne jamais marcher plus d'environ un écran sans combattre. Un message violet l'annonce au-dessus des étapes.
   - **Butin** : « vie et argent » et « de tout » sont tirés au sort comme dans le jeu (surtout pommes et argent, poulets plus rares), jamais deux fois le même objet de suite.
   - Icônes de l'étape : dupliquer, retirer. **➕ Ajouter une étape** (12 au plus). Le total d'ennemis s'affiche en violet ; la difficulté choisie dans le jeu ajoute encore des ennemis, comme dans les niveaux d'origine.
4. **💾 Enregistrer** garde le niveau dans le logiciel. Un nouveau niveau prend aussi la première place libre de la colonne **🎮 Histoire perso** (s'il en reste). **▶ Enregistrer et jouer** met **ce seul niveau** dans le jeu, en quelques secondes, puis propose de lancer le jeu. Dans le jeu : **HISTOIRE PERSO** (ou **NIVEAUX PERSO**, chapitre 1). Pour **supprimer plusieurs niveaux d'un coup**, cochez la case à gauche de chacun (ou **☑️ Tout cocher**), puis **🗑️ Supprimer les niveaux cochés** : ils sont retirés des histoires et leurs dossiers vont dans `_corbeille`.

### 11.0 🎮 La colonne « Histoire perso » (12 chapitres)
À côté de la liste **🗺️ Mes niveaux**, la colonne **🎮 Histoire perso** compte **12 places**, une par chapitre :
- **glissez un niveau** de la liste sur une place : il devient ce chapitre (l'ancien occupant revient dans la liste) ; lâché sur une place libre, il se met à la suite ;
- **plusieurs niveaux d'un coup** : cochez-les dans la liste, puis glissez **une des lignes cochées** sur une place : tous les cochés suivent, dans l'ordre de la liste, à partir de ce chapitre (ils prennent la place des chapitres suivants ; au-delà du 12e, ils restent dans la liste). **🎮 Cochés ➜ histoire perso** les ajoute plutôt aux places libres ;
- **glissez un chapitre** sur un autre pour les **échanger** ; lâchez-le sur la liste, ou cliquez sur **✖**, pour le **retirer** ;
- on ne peut pas choisir plus de 12 niveaux ;
- **avec moins de 12 niveaux, la fin est complétée par les chapitres d'origine du jeu** : avec 3 niveaux, les chapitres 4 à 12 sont ceux du jeu (chaque place libre indique lequel) ;
- **🎮 Mettre dans le jeu** prépare cette histoire (« 🛠️ Mes niveaux ») et propose de lancer le jeu. Si elle est déjà dans le jeu, chaque changement de la colonne y est reporté aussitôt.

### 11.0 bis 🔍 Analyser les décors (import et niveaux cochés)
**📥 Importer des cartes** propose d'**analyser** les images, et **🔍 Analyser les cochés** fait de même pour des niveaux déjà créés. Pour chaque décor, le logiciel ajoute **seulement si le décor s'y prête** :
- une **ambiance** : pluie, feuilles, pétales ou poussière ;
- des **flammes** avec leurs supports dessinés par le logiciel : torches (égout, cave, temple…), bougies (église, manoir…), braseros (port, ruelle, chantier…). Rien pour un lieu moderne éclairé à l'électricité ;
- 0 à 2 **événements** : grille (prison), porte défoncée (façades, rues), lance-flammes (usine, forge), jamais à la première ni à la dernière étape.

Deux façons d'analyser :
- 🧠 **l'IA regarde l'image**, si l'IA de conception réglée sait voir les images (Claude, OpenAI, Gemini, ou une IA locale qui voit les images). Elle explique son choix en une phrase ;
- 🏷️ sinon, **d'après le nom du lieu** (nom du fichier ou du niveau : « 11_egouts » ➜ torches, « prison » ➜ grille). Rien n'est alors ajouté au hasard.

Quand l'IA voit une porte, des barreaux ou une machine à un endroit précis de l'image, l'événement est mis sur l'étape la plus proche de cet endroit.

Un récapitulatif montre ce qui a été ajouté à chaque niveau. Les ennemis ne changent pas, et tout reste modifiable dans l'éditeur (partie « Animations »).

Dans la liste, un niveau placé dans la colonne porte **🎮 Chapitre N** ; les autres gardent leur N° de rangement (glissez-les plus haut ou plus bas pour ranger la liste, sans effet sur les chapitres).

### 11.1 📁 Le dossier des niveaux
Chaque niveau créé a son **sous-dossier**, au nom du niveau, dans le dossier des niveaux (par défaut `Documents\SOR4 Mod Studio\Niveaux`) :
- `fond.png` : l'image de la carte (1 400 px de haut) ;
- `niveau.json` : ses étapes, ennemis et objets.

Dans la page Niveaux, onglet **📁 Dossier des niveaux** :
- **📂 Ouvrir le dossier** l'ouvre dans l'Explorateur.
- **➕ Nouveau sous-dossier** : tapez un nom (ce sera le nom du niveau), le sous-dossier est créé et ouvert. Déposez-y une ou plusieurs images de décor (PNG ou JPEG) : elles seront remises à 1 400 px de haut et mises bout à bout, dans l'ordre de leur nom (`1.png`, `2.png`…).
- **🔄 Actualiser** relit le dossier : un sous-dossier qui ne contient que des images devient un **nouveau niveau** (5 étapes de base, à régler en cliquant sur le niveau dans la liste) ; un sous-dossier copié devient un niveau à part ; un sous-dossier encore vide est signalé « ⏳ ». La page se relit aussi toute seule à chaque ouverture.
- Un niveau supprimé n'est pas effacé : son sous-dossier part dans `_corbeille` (les dossiers qui commencent par « _ » sont ignorés).
- Si le `fond.png` d'un niveau utilisé a disparu (sous-dossier déplacé, renommé ou supprimé), le logiciel refuse de le mettre dans le jeu et nomme ce niveau : remettez le sous-dossier en place, ou retirez le niveau de l'histoire perso. Sans cette précaution, le jeu planterait au chargement.

Les nouveaux niveaux, y compris ceux d'une histoire générée 🪄, vont dans ce dossier. **Réglages ➜ onglet 📁 Dossiers et sauvegardes ➜ Changer…** en choisit un autre : vos niveaux y sont copiés (l'ancien dossier reste intact), et les sous-dossiers déjà présents deviennent des niveaux. Les niveaux créés avant la version 0.1.36 sont rangés automatiquement dans le dossier à la première ouverture de la page Niveaux.

Les niveaux créés avec la version 0.1.22 (copies de cartes du jeu) restent jouables et peuvent être supprimés, mais plus modifiés : choisissez-les dans la liste, puis **▶ Jouer** ou **🗑️ Supprimer**.

Essais en jeu (0.1.57, chantier) : la carte neuve se charge et se joue, la caméra suit, les flammes brûlent sur leurs supports dessinés. La poussière dans l'air reste très discrète (comme dans le jeu d'origine) et n'a pas été repérée sur les captures.

## 12. Les histoires 📖
Lancé par **▶ JOUER**, le jeu gagne **deux entrées dans son menu principal**, sous **CHOIX DU NIVEAU** :
- **HISTOIRE PERSO** joue votre histoire depuis le chapitre 1 ;
- **NIVEAUX PERSO** affiche ses chapitres, sous leurs vrais noms (nom de vos niveaux), et lance celui de votre choix.

**HISTOIRE** et **CHOIX DU NIVEAU** restent ceux du jeu d'origine, sans aucun changement. Les deux entrées sont ajoutées en mémoire au démarrage (SOR4.exe n'est pas modifié) ; pour cela le jeu démarre **hors ligne** : l'entrée « Rejoindre en ligne » laisse sa place, et les parties en ligne ne sont pas possibles pendant cette session (lancer le jeu depuis Steam les retrouve). Si la version du jeu n'est pas celle prévue, rien n'est modifié et un message l'indique. ▶ JOUER passe par Steam (« -applaunch ») pour démarrer hors ligne. Si Steam affiche malgré tout « Lancer le jeu avec des arguments personnalisés (-noonline) », cliquez **Continuer** : le logiciel attend le jeu jusqu'à 3 minutes et ajoute les entrées perso une fois le jeu redémarré.

⚠️ Lancé depuis Steam (et non par ▶ JOUER), le jeu n'a pas les deux entrées perso : l'entrée qui porte le nom « HISTOIRE PERSO » est alors le « Rejoindre en ligne » d'origine. Pour retrouver exactement le menu d'origine, utilisez **↩️ Revenir au jeu d'origine**.

La page **📖 Histoires** a trois onglets : **🎬 Histoire perso** (celle que « HISTOIRE PERSO » jouera), **📚 Mes histoires** (créer et modifier) et **✨ Créer automatiquement**.

![Mes histoires](images/capture-histoires.png)

### 12.1 Composer une histoire à la main
1. Ouvrez **📚 Mes histoires**, puis **➕ Nouvelle histoire** (un seul chapitre pour commencer).
2. Pour chaque chapitre, choisissez ses niveaux dans l'ordre où ils seront joués : vos niveaux, niveaux de l'histoire (« 2-1 Le commissariat »), niveaux bonus rétro, Boss Rush et arènes de Survie (🧪 essai). **➕ Ajouter un niveau**, **↑** pour monter un niveau, **🗑️** pour le retirer.
   - **Chaque chapitre doit se terminer par un niveau marqué 🏁** : une fin de chapitre du jeu (1-3, 2-3, 3-2…), le Boss Rush ou une carte neuve. Le jeu ne sait clore un chapitre que sur ce genre de niveau ; sans cela il plante à la sortie. Le logiciel refuse d'enregistrer une histoire qui ne respecte pas cette règle. Une carte neuve termine toujours son chapitre : placez-la en dernier.
   - Le jeu compte toujours 12 chapitres : **une histoire plus courte est complétée par les chapitres d'origine du jeu** (avec 2 chapitres, les chapitres 3 à 12 sont ceux du jeu). La fin du jeu (générique) vient après le chapitre 12.
3. Donnez un nom, puis **💾 Enregistrer et utiliser**.
4. **▶ JOUER**, puis dans le jeu : **HISTOIRE PERSO**, ou **NIVEAUX PERSO** pour choisir le chapitre.

### 12.2 Choisir l'histoire perso
Accueil (liste **📖 Histoire perso**) ou onglet **🎬 Histoire perso** : choisissez l'histoire, puis **▶ JOUER**. Pour retrouver le jeu sans rien de changé : **↩️ Revenir au jeu d'origine** (Accueil), ou lancez le jeu depuis Steam.

Limites : les chapitres après le 12e sont un essai (l'écran des chapitres du jeu n'en prévoit peut-être que 12). Les arènes de Survie et le Boss Rush dans une histoire sont aussi à l'essai. Les cartes neuves se créent dans 🛠️ Niveaux (voir plus bas).

Page **📖 Histoires**, onglet **✨ Créer automatiquement** (l'🧙 Assistant peut le remplir pour vous) :

![Créer une histoire automatiquement](images/capture-histoire-auto.png)


### 12.3 Les réglages
1. Un **nom**, le **nombre de niveaux** (2 à 12 ; un niveau = un chapitre, avec son boss), la **difficulté** (🙂 facile à 💀 mania) et le **volume** (⚡ court : 4 à 6 étapes par niveau, ⚔️ normal : 5 à 7, 🏋️ long : 6 à 8).
2. Options : **🕹️ ennemis rétro** (SOR1 à 3) dans la 2e moitié ; **🧠 laisser l'IA imaginer les niveaux** ; **✨ faire créer les images des cartes par l'IA** ; **🗂️ reprendre des cartes déjà créées** (vos niveaux avec image et les décors prêts à l'emploi) : rapide, aucune image à créer, chaque niveau prend la carte la plus proche du décor imaginé. Sans IA, le logiciel fait tout seul, avec des cartes dessinées.
3. **🪄 Générer l'histoire**. Les niveaux sont créés de zéro et vont crescendo, comme dans le jeu : Galsia et Donovan d'abord, puis police, Diamond, Raven, Gold, karatékas, Big Ben, Élite ; des variantes plus fortes au fil des niveaux ; des groupes plus gros et des deux côtés ; un mini-boss au milieu des niveaux avancés ; à la fin de chaque niveau un **adversaire de fin** différent, de plus en plus redoutable (d'abord des ennemis coriaces comme Goro, Heart ou Queen, puis les boss : Diva, Nora, Kalaas, Mariah, les doubles des héros… jusqu'à Mr. Y et Ms. Y) — il arrive en dernier, sa barre de vie s'affiche en bas et **sa mort termine le niveau**, sans portail ; tonneaux, poubelles et caisses à chaque étape. Chaque niveau reçoit aussi des **🎞️ animations** qui vont avec son décor : une ambiance (pluie, feuilles, pétales, poussière), des flammes avec leurs supports dessinés quand le lieu s'y prête (torches dans des égouts ou un temple, bougies dans une église, feux de tonneau sur les docks), et 0 à 2 **événements d'étape** 🧪, plus fréquents en fin d'histoire, jamais à la première étape ni à celle de l'adversaire de fin. Avec **🧠 l'IA**, c'est elle qui les choisit d'après le lieu qu'elle imagine (le logiciel écarte ce qui n'existe pas dans le jeu, comme la neige).
4. Choisissez l'histoire dans **🎬 Histoire perso**, **▶ JOUER**, puis **HISTOIRE PERSO** dans le menu du jeu. Chaque niveau reste modifiable dans **Niveaux**.

Avec l'IA locale (Unsloth Studio), un niveau est peint **par tronçons** (0.3.0) : chaque tronçon (environ 3 260 px de large, 7 pour une carte de 21 000 px) est une image entière du lieu, chacun mettant en avant autre chose (une grande entrée, des vitrines, un renfoncement avec des caisses, une partie technique, une ouverture vers le fond, un mur couvert de détails). Les couleurs des tronçons sont accordées entre elles, puis chaque jonction est **repeinte** sur une bande étroite pour qu'on ne voie plus la coupure. Avec 🌟 FLUX.3 klein, les tronçons sont peints par FLUX.3 et les raccords par le ✨ 9B (ou le ⚡ 4B), chargé automatiquement ; il faut donc l'un des deux sur le PC, sinon les jonctions gardent un simple fondu. Le sol et le bas des murs tombent à la même hauteur dans tous les tronçons. Avec OpenAI, les images sont dessinées séparément puis fondues entre elles.

**✨ Qualité haute** : une case placée à côté de chaque bouton qui fait peindre une carte (histoire automatique, éditeur de niveau, arènes). Cochée, l'image est repassée à 1 400 px de haut, la taille des cartes du jeu, par morceaux, pour ajouter de vrais détails au lieu d'un simple agrandissement. C'est nettement plus long : le temps estimé est affiché juste en dessous, avec et sans la qualité haute, et il se met à jour quand vous changez le nombre de niveaux ou le volume. Avec 🌟 FLUX.3 klein, ce passage est fait par le ✨ 9B (ou le ⚡ 4B), chargé automatiquement. Les temps sont mesurés sur une RTX 3060 12 Go : ce n'est qu'un ordre de grandeur.

### 12.4 📝 Voir et modifier la demande envoyée à l'IA
Sous les cases IA, la section repliable **📝 Demande envoyée à l'IA** montre exactement ce qui part vers l'IA (locale, Gemini, Groq, OpenAI ou Claude) :
- **la demande de conception** (ce que l'IA doit imaginer : noms, décors, ennemis, boss) ;
- **le style des images** (ajouté à chaque décor).

Ces deux textes sont rédigés en français ; vous pouvez les modifier en français. La demande d'histoire liste **tous les ennemis SOR4** du jeu (71, dont Electra, Stiletto, Queen, Tania, Wayne, Vulture, l'adjoint et le lieutenant), famille par famille avec leur vie, et tous les adversaires de fin possibles. L'IA peut nommer des personnages précis ; un personnage ou un adversaire trop fort pour la place du niveau dans l'histoire est remplacé, pour garder le crescendo.

Par défaut elle est **grisée** : le logiciel l'écrit tout seul et la met à jour quand vous changez le nombre de niveaux, la difficulté, etc. **✏️ Écrire ma propre demande** la rend modifiable (elle est enregistrée aussitôt) ; **↩️ Reprendre la demande automatique** annule vos changements. Gardez la fin « Format: {…} » : le logiciel en a besoin pour lire la réponse. Quoi que demande le texte, les ennemis et les boss restent vérifiés contre les listes du jeu.

La page 🛠️ Niveaux a la même section pour le style de l'image créée par l'IA.

## 13. La Survie personnalisée 🏟️
Le menu du jeu ne peut pas recevoir de nouveau mode : une survie personnalisée **remplace le contenu du mode Survie** du jeu. Le menu, les arènes, les ennemis et les bonus restent ceux du jeu ; c'est le dosage qui change.

![La Survie personnalisée](images/capture-survie.png)

1. Page **🏟️ Survie**, **📚 Mes survies** (ou 🧙 Assistant ➜ Une survie) : partez d'un modèle (🙂 Détente, 🏃 Marathon, 👑 Boss, 💀 Brutale ou ➕ Vide).
2. Réglez : force des vagues au 1er niveau, renforcement d'un niveau à l'autre, force maximale, pause entre deux vagues, étoiles posées à chaque niveau, chances d'armes de l'arène, niveaux de boss en plus (🧪 à l'essai), soin donné entre les niveaux.
3. **▶️ Enregistrer et utiliser**, puis dans le jeu : **Survie**, comme d'habitude.

🎁 **Les améliorations** (dégâts, régénération, armes dorées, coups spéciaux de feu ou toxiques, réanimation…) restent proposées à la fin de chaque niveau, exactement comme dans la Survie d'origine : une survie personnalisée n'y touche pas.

Pour revenir à la Survie normale : **🎬 Survie jouée** = « 🏟️ Survie d'origine », puis **✅ Utiliser cette survie**. La reprise en Survie (Réglages) marche aussi avec une survie personnalisée.

### 13.1 Créer une arène 🗺️
Une arène est une **carte neuve** de la taille d'un écran, ajoutée à un lieu de la Survie. Le jeu y garde tout le reste : ses vagues d'ennemis, sa musique, ses armes, ses objets cassables, les bonus de fin de niveau et le portail vers le niveau suivant.

1. Page **🏟️ Survie**, carte **🗺️ Mes arènes** : **➕ Créer une arène**.
2. **📝 Nom**, puis **📍 Lieu de la Survie** : le dojo du départ (la 1re arène, toujours jouée), l'usine, le volcan, le temple… L'arène prend la musique, les armes et le moment de la partie de ce lieu.
3. **🖼️ Image de l'arène** :
   - **✨ Image par l'IA (conseillé)** : la case contient déjà la description du lieu choisi (usine, volcan, temple…), pour que le décor peint garde le thème et la lumière de ce lieu dans le jeu ; vous pouvez la changer, ou cliquer **🎲 Autre scène** pour tirer une autre des 3 scènes du lieu : le nom de l'arène suit (sauf si vous l'avez choisi vous-même) ; si l'image a déjà été peinte par l'IA, le logiciel propose d'en peindre une nouvelle, et « Non » laisse l'arène telle quelle ;
   - **🖼️ Mon image…** : une image à vous ; elle est mise à la taille d'une arène (le milieu est gardé, le sol en bas reste) ;
   - **🧱 Un décor du jeu…** : un morceau de rue, de toit ou de bateau de l'Histoire, redessiné depuis le jeu installé (lu sans le modifier) ;
   - **🎨 Dessin rapide (pour essayer)** : une carte simple dessinée par le logiciel, sans IA.
4. **🎪 Pièges du lieu, comme dans le jeu** (coché par défaut) : les pièges que le jeu tire au hasard pendant les vagues dans ce lieu — lasers, presses et tapis roulants à l'usine ; jets de feu et météores au volcan ; boules à pointes et lance-flammes chez les gladiateurs ; éclairs sur le porte-avions ; boules, rochers sur lianes et flèches au temple. Le dojo n'en a pas ; le lieu rétro non plus (la boule de l'alien de SOR2, en pixels d'époque, jurerait sur un décor peint). Les lance-flammes ont leurs buses du jeu, posées au sol. La description pour l'IA est tirée parmi 3 scènes du lieu et laisse la place aux pièges.
5. **🌧️ Ambiance** (pluie, neige…), **🌋 Jets de lave en plus** (1 à 3 ; 🎲 « Selon le lieu » choisit pour vous) et **🗡️ Objets posés au sol au début** (0 à 3).
6. **▶️ Enregistrer et essayer** : le logiciel prépare la survie « 🧪 Essai d'arène », qui ne joue que votre arène dans son lieu, et propose de lancer le jeu. Dans le jeu : **Survie**. Pour une arène du dojo, elle arrive tout de suite ; pour un autre lieu, il faut jouer jusqu'à ce lieu.

**Au hasard** (carte 🗺️ Mes arènes, il faut une IA d'images réglée) :
- **🎲 Arène au hasard** : le logiciel tire un lieu qui a encore de la place, une de ses scènes, l'ambiance qui va avec et des objets au sol ; l'IA peint l'image, puis l'éditeur s'ouvre avec tout rempli. Vous pouvez encore changer ce que vous voulez, puis **💾 Enregistrer**. Sans IA d'images, l'éditeur s'ouvre quand même, il reste à choisir l'image.
- **🎲 Une arène par lieu** : une arène au hasard dans chaque lieu qui a encore de la place (7 au plus), peintes et enregistrées d'un coup (environ une demi-minute par arène avec une IA rapide). Chaque arène est enregistrée dès qu'elle est prête : si l'IA échoue pour un lieu, les autres sont gardées et le lieu en échec est signalé. Le logiciel crée ensuite la survie **« 🎲 Une arène par lieu »**, qui les joue toutes en plus des arènes du jeu, et propose de l'utiliser.

Pour jouer vos arènes dans une vraie survie : **📚 Mes survies ➜ ✏️ Modifier**, partie **🗺️ Mes arènes jouées dans cette survie**. Cochez les arènes ; elles s'ajoutent à celles du jeu (tirées au hasard), ou les remplacent dans leur lieu si vous cochez **« ne jouer que mes arènes »**.

Nombre d'arènes : le jeu joue d'abord le dojo, puis 4 niveaux de suite dans chaque lieu ; une arène seule dans son lieu y est donc rejouée. **8 arènes au plus par lieu**, celles du jeu comprises (8, c'est la plus longue liste du jeu, au lieu rétro ; au-delà rien n'a été vérifié). Quand un lieu est plein, ses autres cases sont grisées (🔒 « Lieu complet ») ; en décochant « ne jouer que mes arènes », les arènes en trop sont décochées.

Les arènes sont rangées dans le dossier des niveaux, comme les niveaux (image `fond.png` et fichier `niveau.json`). Elles n'apparaissent pas dans 🛠️ Niveaux ni dans la colonne Histoire perso.

Limite : seuls les jets de lave sont proposés. Les jets de vapeur du niveau 5 ne s'affichent pas en Survie.

## 14. Les réglages 🎛️
Ouvrez **🎛️ Réglages**. La page a quatre onglets : **🎮 Jeu** (armes, vie, ennemis, nourriture, profils), **🏟️ Survie** (reprise en Survie), **🤖 Intelligence artificielle** et **📁 Dossiers et sauvegardes** (dossier des niveaux, export de la configuration, vos parties).

![Réglages, onglet Jeu](images/capture-reglages.png)

### 14.1 Ramasser les armes 🗡️
- Une case par personnage jouable (21 personnages). Les cases sont pré-remplies selon le jeu : dans le jeu d'origine, **Roo** et **Shiva (SOR3)** ne peuvent pas ramasser d'armes.
- Pour **Roo**, cocher la case ajoute aussi ses coups avec arme (frapper et lancer), qui manquent dans le jeu d'origine alors que ses animations existent.
- **Shiva (SOR3)** peut ramasser une arme mais **pas s'en servir** : le jeu n'a aucune animation d'arme pour elle.
- Après une mise à jour de SOR4 Mod Studio, vos réglages sont réécrits automatiquement au démarrage si la nouvelle version les traite différemment (gardez le jeu fermé).
- **✅ Armes pour tous** coche toutes les cases ; **↩️ Comme à l'origine** remet les valeurs du jeu.
- **🔵 Dr Zan garde les vraies armes** : normalement, Dr Zan transforme les armes ramassées en boule d'énergie. Cochez cette case pour qu'il utilise les vraies armes.
- **🧪 Essai : Shiva (SOR4) garde l'arme en main** : d'origine, Shiva lance l'arme dès qu'il la ramasse. Avec cette case, il la garde et frappe avec son geste habituel. Le jeu n'a aucune image de Shiva tenant une arme : elle peut flotter près de lui. Depuis la 0.1.13, la case lui fait ramasser l'arme avec le geste ordinaire (comme Axel) et la garder en main ; chaque appui sur la frappe donne une poussée de paume, arme à l'horizontale pendant tout le coup, comme le couteau d'Axel et la lance avec son geste d'origine ; les coups spéciaux la lui font lâcher, comme aux autres personnages ; il peut toujours lancer l'arme avec la touche. Option expérimentale : si le jeu se comporte mal, décochez-la et cliquez sur « Appliquer ».

### 14.2 Vie ❤️
- Le curseur va de **50 %** à **300 %**. À 150 %, par exemple, chaque personnage jouable a 150 de vie au lieu de 100.
- Les ennemis ne sont pas modifiés par ce curseur.

### 14.3 Ennemis 👊
- **Dégâts des ennemis** (25 % à 200 %) : force de leurs coups, boss compris. Les couteaux lancés et les tirs gardent leurs dégâts d'origine.
- **Vie des ennemis** (25 % à 300 %).

### 14.4 Nourriture et armes 🍗🔨
- **Soin de la nourriture** (100 % à 300 %) : à 200 %, la pomme rend 60 au lieu de 30, le poulet 200 au lieu de 100.
- **Solidité des armes** (100 % à 500 %) : nombre de coups avant que l'arme casse. Les objets à usage unique (shurikens…) ne changent pas.

### 14.5 Profils en un clic 🎚️
**Détente**, **Famille**, **Difficile** ou **Jeu d'origine** remplissent tous les curseurs d'un coup. Rien n'est écrit dans le jeu avant **💾 Appliquer**.

### 14.6 Appliquer 💾
Cliquez sur **💾 Appliquer**. Le logiciel :
1. part du jeu d'origine, ou du mod « bigfile » actif ;
2. applique vos réglages ;
3. écrit le fichier, puis le relit pour vérifier.

Les réglages **ne se cumulent pas** : appliquer deux fois « 150 % » donne toujours 150, jamais 225.

### 14.7 Reprise en Survie 🔁 (onglet 🏟️ Survie)
- Cochez **Activer la reprise en Survie**, puis choisissez le **nombre de reprises par partie** et le **minimum d'étoiles** (jusqu'à 25). C'est pris en compte tout de suite, sans « Appliquer ».
- Laissez SOR4 Mod Studio ouvert pendant que vous jouez : il agit dans la partie en cours, sans modifier aucun fichier du jeu.
- Au début d'une partie de Survie, chaque joueur reçoit les reprises et les étoiles choisies. À chaque mort, le personnage revient sur place et ses étoiles remontent au minimum choisi.
- Le jeu n'affiche pas ce compteur : les reprises s'affichent dans la barre en bas de l'appli.
- Le mode Histoire n'est pas touché.

### 14.8 Vos parties 🗂️ (onglet 📁 Dossiers et sauvegardes)
- **Copier ma sauvegarde** garde une copie datée de votre progression (`Save.bin`), avec un nom de votre choix.
- **Revenir à cette copie** remet la progression de cette copie. Votre sauvegarde actuelle est d'abord copiée elle aussi : rien n'est perdu.
- Le jeu doit être fermé.

### 14.8 bis Exporter ou restaurer la configuration 🧳 (onglet 📁 Dossiers et sauvegardes)
- **📤 Exporter la configuration…** crée un seul fichier `.sor4config.zip` avec vos réglages du jeu, vos joueurs, la reprise en Survie, vos histoires, vos survies, vos niveaux et les réglages de l'IA. Laissez **🖼️ Inclure les images des niveaux** coché pour emporter aussi les cartes (quelques Mo par niveau).
- **📥 Restaurer une configuration…** remet ce fichier, sur ce PC ou sur un autre. Les réglages sont remplacés ; les niveaux, histoires et survies du fichier sont ajoutés (ceux qui existent déjà sont mis à jour, les vôtres sont gardés).
- Avant de restaurer, le logiciel copie votre configuration actuelle dans le dossier `configurations` : vous pouvez la restaurer pour revenir en arrière.
- Ne sont **pas** dans le fichier : les clés de l'IA (à saisir à nouveau sur un autre PC), les mods installés et le dossier du jeu.
- Après une restauration, cliquez sur **💾 Appliquer** (onglet 🎮 Jeu) pour écrire les réglages dans le jeu.

### 14.9 L'intelligence artificielle 🤖
Facultatif. Le plus simple est de passer par **🚀 Configuration initiale** (étapes 3 et 4). Tous les détails sont dans **🎛️ Réglages**, onglet **🤖 Intelligence artificielle** :

![Réglages, onglet Intelligence artificielle](images/capture-reglages-ia.png)


- **🖼️ Qui crée l'image des cartes ?** Aucune (carte dessinée), **IA locale** (un serveur compatible OpenAI sur votre PC ou votre réseau, par exemple Unsloth Studio avec FLUX.2 klein chargé) ou **OpenAI** (payant).
- **🧠 Qui imagine les niveaux ?** Le logiciel seul (gratuit), **🆓 Gemini** ou **🆓 Groq** (gratuits avec une clé gratuite : aistudio.google.com ➜ « Get API key », console.groq.com ➜ « API Keys »), **Claude d'Anthropic** ou **OpenAI** (payants à l'usage ; un abonnement Claude Pro ne donne pas de clé API) ou l'**IA locale** (indiquez alors le nom du modèle de texte). Si Gemini est surchargé, le logiciel réessaie tout seul ; sinon changez de modèle dans la liste.
- **Adresse de l'IA locale** (par exemple `http://mon-pc:8888`) et **taille d'une image** (multiples de 16). **2048x880** est conseillé : c'est le plus grand format que l'IA locale (FLUX.2 klein) peint d'un coup ; l'ancienne taille par défaut (1792x768) passe d'elle-même à 2048x880.
- **🖼️ Liste des modèles (Configuration initiale ➜ étape 4)** : après « 🔌 Tester la connexion », le studio affiche votre carte graphique, la place libre, et chaque modèle d'images avec son état (✅ chargé, 💾 sur le PC, 📥 à télécharger avec sa taille). ⭐ marque celui qui convient à votre PC : 🌟 FLUX.3 klein dès 12 Go, ⚡ 4B de 8 à 12 Go ; en dessous, le studio prévient que ce sera très lent. Un clic sur « 📥 Télécharger et utiliser » ou « ✅ Utiliser ce modèle » le charge et le choisit. 🌟 FLUX.3 klein dessine les arènes (sans finition HD, il peint déjà net) ; pour les niveaux, le studio charge de lui-même le 9B (ou le 4B).
- **🖼️ Modèle d'images local** : ⚡ **FLUX.2 klein 4B** (rapide, environ 1 min 30 pour une arène, dès 8 Go de carte graphique) ou ✨ **FLUX.2 klein 9B** (décors plus beaux et plus propres, environ 2 fois plus lent, 12 Go). Le studio charge lui-même celui que vous choisissez dans Unsloth Studio avant de dessiner (1 à 2 minutes ; la première fois, il le télécharge : environ 8 Go pour le 4B, 24 Go pour le 9B). Pour un autre modèle, chargez-le vous-même dans Unsloth Studio : le studio prévient s'il ne l'est pas.
- **✨ Finition haute définition (IA locale)** : l'IA peint en 880 px de haut au plus (656 px pour les morceaux qui prolongent une rue), alors qu'une carte en fait 1 400 ; sans finition, l'image est agrandie et paraît floue. La finition repasse la carte finie par morceaux de 1 024 px, à sa vraie taille et à faible force : le dessin reste le même, les traits et les textures deviennent nets.
  - ✨ **Arènes et niveaux** (conseillé) : environ 1 minute de plus pour une arène (8 morceaux) ; pour un long niveau de 16 000 px (36 morceaux), environ 5 minutes avec le 4B et 13 minutes avec le 9B ;
  - 🏟️ **Arènes seulement** ; ⚡ **Jamais** (le plus rapide).
  - Si un morceau échoue, il garde simplement l'image agrandie (noté dans le journal).
- **🖼️ Nombre d'images par carte** : 🤖 automatique (selon la longueur de la carte, environ 5), ou de 2 à 12. Plus d'images : une carte plus longue et plus variée, mais plus de temps (ou de crédits) ; moins d'images : plus rapide, la fin de la carte reprend le début. Vaut pour les niveaux et les histoires.
- **🔌 Tester et lister les modèles** : dit si l'IA locale répond, si la clé est acceptée, et liste ses modèles d'images et de texte (✅ chargé, ⏸️ non chargé). Choisissez-les directement dans les listes. Le test se refait tout seul à l'ouverture des Réglages ; l'état s'affiche aussi dans l'onglet ✨ Créer automatiquement des Histoires. Avant une création, le logiciel vérifie qu'un modèle d'images est bien chargé et le dit clairement sinon.
- **Clés** OpenAI, Anthropic, Gemini, Groq, et de l'IA locale si elle en demande une. Elles sont chiffrées pour votre compte Windows et ne partent que vers le service choisi. Laissez une case vide pour garder la clé enregistrée ; **🗑️ Effacer les clés** les supprime.

L'IA ne touche jamais aux règles du jeu : les ennemis, étapes, objets et boss sont toujours choisis dans les listes du jeu et vérifiés par le logiciel.

## 15. En cas de problème 🧯
- **« Streets of Rage 4 est en cours d'exécution »** : fermez le jeu, puis recommencez.
- **Le jeu plante ou s'affiche bizarrement après un mod** : désactivez le mod, ou cliquez sur **↩️ Revenir au jeu d'origine**.
- **Après une mise à jour du jeu par Steam** : revenez au jeu d'origine, puis réactivez vos mods. Les mods faits pour l'ancienne version peuvent ne plus marcher.
- **Si Steam a réparé le jeu (« Vérifier l'intégrité des fichiers »)**, vos modifications ont été effacées par Steam. Réappliquez vos réglages.
- **Le catalogue ne s'affiche pas** : vérifiez votre connexion internet. GameBanana est peut-être momentanément indisponible.
- **« Chargez d'abord un modèle dans votre IA locale »** : 🚀 Configuration initiale, étape 4, **📥 Charger le modèle d'images conseillé** ; ou chargez-le dans Unsloth Studio, puis réessayez.
- **« L'IA a répondu, mais pas ce qui était demandé »** ou erreur 503 / 429 : le service gratuit est surchargé ou la limite du jour est atteinte. Réessayez plus tard, ou passez à l'autre IA gratuite (Groq ⇄ Gemini).
- **Unsloth Studio refuse la demande (401 / 403)** : collez la clé d'accès d'Unsloth Studio dans 🚀 Configuration initiale, étape 4.
- **Une erreur s'affiche** : le détail est noté dans `%LOCALAPPDATA%\SOR4ModStudio\journal.txt`.
- **Pour signaler un problème** : ❓ Aide ➜ **📋 Copier le diagnostic**, puis collez le texte (Ctrl+V) dans votre message. Il contient les versions du logiciel et du jeu, l'état du menu perso et la fin du journal ; ni clé, ni mot de passe, et votre dossier personnel est remplacé par `%USERPROFILE%`.
- **« Votre jeu n'est pas la version prise en charge par le menu perso »** : Steam a mis le jeu à jour. ▶ JOUER le lance alors normalement, sans « HISTOIRE PERSO » ni « NIVEAUX PERSO » ; rien n'est abîmé et vos niveaux restent intacts. Cherchez une version plus récente de SOR4 Mod Studio, sinon envoyez le diagnostic.
- **Un mod d'images n'installe rien** : ouvrez son **📋 Rapport**. Si les images sont « ambiguës », utilisez **🎯 Remplace quel personnage ?** ; si elles sont « inconnues », le mod vise des textures qui n'existent pas dans votre version du jeu.

## 16. Ce que le logiciel ne fait pas encore
- Demander « Reprendre ? » dans le jeu en Survie (la reprise est automatique pour l'instant).
- Ajouter un vrai nouveau mode au menu du jeu (la Survie personnalisée remplace la Survie d'origine tant qu'elle est choisie).
- Combiner deux mods qui remplacent tous les deux le `bigfile`.
- Ouvrir directement les liens « Mod Manager Download » de Nexus Mods.
- Créer un personnage entièrement nouveau, avec son nom et ses coups (pour l'instant : nouvelle apparence d'une tenue).
