# Electric Ride Simulator

Jeu 3D de trottinettes électriques en monde ouvert, développé avec **Unity 6.7 (URP, C#)** pour **Android** et **Windows**.

## Installer la dernière version

Ouvre l'onglet **Releases** du dépôt et prends la version la plus récente.

- **Android** : télécharge `ElectricRide-0.2.x.apk`, ouvre-le et autorise l'installation depuis cette source.
- **Windows** : télécharge `ElectricRide-Windows-0.2.x.zip` (ajouté quelques minutes après l'APK), décompresse-le, puis lance `ElectricRide.exe`.

Chaque envoi sur `main` déclenche une compilation dans le cloud (GitHub Actions). Elle fabrique l'APK et la version Windows, et lance les tests automatiques. Elle prend aussi des captures d'écran sur le serveur, publiées sur la branche `ci-results`.

## Commandes

| Téléphone | Clavier (AZERTY) | Manette | Action |
| --- | --- | --- | --- |
| Joystick | Z Q S D ou flèches | Stick gauche | Marcher ; en trottinette, pousser le joystick vers où l'on veut aller (vu de la caméra) : la trottinette tourne, accélère, freine puis recule toute seule |
| FREIN | S ou B | Gâchette gauche | Freins avant et arrière |
| — | Espace | Gâchette droite | Accélérateur |
| WHEELING | A | X | Lever la roue avant |
| MONTER / DESCENDRE, ou action du lieu | E | A | Près d'une trottinette ; dans un magasin, parler au comptoir (ACHETER, RÉPARER, PERSONNALISER, ESSAYER, MISSIONS) |
| Glisser à droite | Clic droit + souris | Stick droit | Regarder autour de soi |
| SPORT / DRIVE / ECO | — | Y | Mode de conduite |
| Boutons en haut à droite | Tab (téléphone) | — | Paramètres, profil, téléphone |

## Contenu actuel

- **14 trottinettes détaillées** en 5 catégories (de 25 à 150 km/h), modélisées dans Blender. Chacune a ses pneus sculptés, ses freins à disque avec étriers, ses suspensions, sa potence et ses feux. Deux niveaux de détail : proche et lointain.
- **Physique** : suspensions, adhérence, virages sans dérapage avec une inclinaison réaliste, wheeling progressif. Les trottoirs (8 cm) se montent sans chute : la trottinette pivote sur l'autre roue et perd un peu de vitesse, comme une vraie.
- **Dégâts** : une chute abîme la trottinette (vitesse maximale et freinage réduits, état affiché sur l'écran du guidon). On la répare à l'Atelier.
- **Accidents** : un choc violent ou une chute éjecte le pilote. Il chute puis se relève, avec de vraies captures de mouvement.
- **Écran du guidon** en direct : vitesse, batterie, autonomie, mode, heure et mini-carte. Une **mini-carte** s'affiche aussi dans le HUD.
- **Magasins où l'on entre à pied**, avec une porte automatique, une personne à l'accueil qui salue et regarde le client, et un intérieur meublé selon le métier :
  - **Volt Showroom** : plateau tournant, six trottinettes sur podiums, mur de casques, salon. Achat des trottinettes et choix de celle en service.
  - **L'Atelier** : deux trottinettes en réparation sur pied (roue démontée), établi et outils, pneus, pièces, un mécanicien au travail. Réparation après les chutes.
  - **Custom Lab** : ta trottinette sur un pont élévateur, cabine de peinture, mur de jantes. Cadre, accents, plateau, jantes, poignées, étriers, ressorts, néons et phare, visibles en direct.
  - **Urban Wear** : portants, tables de t-shirts pliés, mur de chaussures, casques, mannequins, cabines et miroir. Les vêtements s'essaient sur le personnage avant l'achat.
  - **Dépôt Livraisons** : rayonnages de colis, tapis roulant, tableau des courses. Les missions s'y prennent au comptoir.
  - **Pattes & Co** (animalerie) : enclos avec un chien, un chat et un lapin à adopter, aquariums, arbre à chat, rayons de nourriture. On choisit le pelage, le collier et le nom.
- **Compagnon** : l'animal adopté suit le joueur à pied, s'assoit quand il s'arrête, et voyage dans un panier fixé à l'avant de la trottinette. Modèles originaux (tools/make_pets.py), animés par le jeu (trot, galop, bonds du lapin, queue, tête qui suit le joueur).
- **Missions de livraison** générées à partir des adresses de la ville : colis, repas du café, express chronométré, tournées de plusieurs adresses. GPS avec faisceau lumineux, flèche et distance.
- **Ville** :
  - parc et étang, bois, rue résidentielle, place des boutiques avec enseignes, quartier moderne, stade ;
  - feux tricolores animés, passages piétons, panneaux ;
  - pas de voitures ni de piétons : le jeu sera multijoueur.
- **Interface** : profil (niveau, XP, argent, statistiques), paramètres (graphismes adaptés à l'appareil, FPS, volumes, caméra, secousses), téléphone avec écran d'accueil et six applications : Trottinette (Volt Connect), Missions, Carte (GPS), Boutiques, Profil, Réglages.

## Organisation du projet

```
Assets/
  Scripts/
    Core/          démarrage, profil, paramètres, matériaux, maillages et textures procéduraux, qualité graphique
    Scooter/       fiches techniques, catalogue, modèles détaillés et procéduraux, tableau de bord, personnalisation, sons
    Physics/       moteur, suspensions, pneus, équilibre, wheeling, accidents
    Player/        personnage (capture de mouvement + IK), contrôleur (marche, conduite, chute)
    CameraSystem/  caméra à la troisième personne
    City/          construction de la ville, mobilier, feux, carte
    Missions/      courses de livraison générées et suivi des étapes
    Pets/          animaux de compagnie : catalogue, modèles, animation, suivi du joueur
    UI/            HUD, GPS, mini-carte, menus (profil, paramètres, téléphone, comptoirs des magasins), écran de chargement
    Audio/         sons synthétisés
    Editor/        préparation du projet, compilations Android et Windows, captures d'écran
  Resources/ElectricRide/   modèles des trottinettes, personnage, polices, images
  Tests/           tests EditMode (données, moteur, modèles) et PlayMode (physique, joueur, accidents, ville)
tools/             générateurs : trottinettes (Blender), personnage (Blender), images
ci/                scripts de compilation cloud
```

## Compilation dans le cloud

Secrets requis dans **Settings → Secrets and variables → Actions** :

| Secret | Contenu |
| --- | --- |
| `UNITY_USERNAME` | E-mail du compte Unity (licence Personal gratuite) |
| `UNITY_PASSWORD` | Mot de passe du compte Unity |

Étapes de la compilation :

1. Installation d'Unity.
2. Activation de la licence.
3. Préparation du projet.
4. Tests EditMode et PlayMode.
5. Captures d'écran.
6. Fabrication de l'APK et publication de la release.
7. Fabrication de la version Windows, ajoutée à la même release.

## Regénérer les modèles

```
python tools/make_scooters.py                         # les 14 trottinettes (bpy 5.x)
python tools/make_scooters.py storm_gt --preview      # une seule, avec un rendu de contrôle
```

Le catalogue (`Assets/Scripts/Scooter/ScooterCatalog.cs`) est la seule source des dimensions. Les modèles correspondent donc toujours à la physique.

## Licences

Voir `CREDITS.md`.
