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
| Joystick | Z Q S D ou flèches | Stick gauche | Marcher ; en trottinette, avant = accélérer, arrière = freiner, côtés = tourner |
| FREIN | S ou B | Gâchette gauche | Freins avant et arrière |
| — | Espace | Gâchette droite | Accélérateur |
| WHEELING | A | X | Lever la roue avant |
| MONTER / DESCENDRE | E | A | Près d'une trottinette |
| Glisser à droite | Clic droit + souris | Stick droit | Regarder autour de soi |
| SPORT / DRIVE / ECO | — | Y | Mode de conduite |
| Boutons en haut à droite | G (garage), Tab (téléphone) | — | Paramètres, profil, téléphone, garage |

## Contenu actuel

- **14 trottinettes détaillées** en 5 catégories (de 25 à 150 km/h), modélisées dans Blender. Chacune a ses pneus sculptés, ses freins à disque avec étriers, ses suspensions, sa potence et ses feux. Deux niveaux de détail : proche et lointain.
- **Physique** : suspensions, adhérence, virages sans dérapage avec une inclinaison réaliste, wheeling progressif.
- **Accidents** : un choc violent ou une chute éjecte le pilote. Il chute puis se relève, avec de vraies captures de mouvement.
- **Écran du guidon** en direct : vitesse, batterie, autonomie, mode, heure et mini-carte. Une **mini-carte** s'affiche aussi dans le HUD.
- **Garage** : choix de la trottinette, peinture du cadre, des accents et du plateau. Équipements : LED sous le plateau, phare blanc chaud.
- **Ville** :
  - parc et étang, bois, rue résidentielle, place des boutiques avec enseignes, quartier moderne, stade ;
  - feux tricolores animés, passages piétons, panneaux ;
  - pas de voitures ni de piétons : le jeu sera multijoueur.
- **Interface** : profil (niveau, XP, argent, statistiques), paramètres (graphismes adaptés à l'appareil, FPS, volumes, caméra), téléphone « Volt Connect » avec les réglages de la trottinette.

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
    UI/            HUD, mini-carte, menus (profil, paramètres, téléphone, garage), écran de chargement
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
