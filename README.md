# Electric Ride Simulator

Jeu vidéo mobile 3D de trottinettes électriques en monde ouvert, développé avec **Unity 6.7 LTS (URP, C#)** pour Android, en mode paysage.

## Installer la dernière version

1. Ouvre l'onglet **Releases** du dépôt sur ton téléphone.
2. Télécharge le fichier `ElectricRide-0.1.x.apk` de la version la plus récente.
3. Ouvre-le et autorise l'installation depuis cette source si Android le demande.

Chaque envoi sur la branche `main` fabrique automatiquement une nouvelle APK (GitHub Actions, environ 30 minutes). Les résultats des tests et des captures d'écran du serveur sont joints à chaque compilation.

## Commandes (v0.1)

| Zone | Commande | Action |
| --- | --- | --- |
| Gauche | Joystick | Marcher ou courir ; sur la trottinette : tourner, pousser vers l'avant pour accélérer |
| Droite | ACCÉLÉRER | Gâchette d'accélérateur |
| Droite | FREIN | Freins avant et arrière |
| Droite | WHEELING | Lever la roue avant (meilleur sur les modèles puissants) |
| Droite | DÉRAPAGE | Faire glisser l'arrière en virage |
| Droite | MONTER / DESCENDRE | Apparaît près d'une trottinette |
| Droite (glisser) | Caméra | Regarder autour de soi |
| Bas | SPORT / DRIVE / ECO | Mode de conduite (limite de vitesse) |
| Haut | REPLACER | Revenir au point de départ |

Clavier (éditeur) : ZQSD/WASD ou flèches, Espace = accélérer, B = frein, Q = wheeling, Ctrl = dérapage, E = monter/descendre, M = mode.

## Organisation du projet

```
Assets/
  Scripts/
    Core/          démarrage du jeu, matériaux, textures et maillages procéduraux, environnement, qualité graphique
    Scooter/       fiches techniques (ScriptableObjects), catalogue, modèle 3D, visuels animés, sons
    Physics/       modèle moteur et simulation de conduite (suspensions, pneus, équilibre, wheeling)
    Player/        personnage, animations procédurales et IK, contrôleur (marche, monter, descendre)
    CameraSystem/  caméra à la troisième personne
    City/          construction de la ville, mobilier urbain, palette de matériaux
    UI/            interface tactile (joystick, boutons, compteur)
    Audio/         sons synthétisés
    Editor/        préparation automatique du projet, compilation Android, captures d'écran
  Tests/           tests EditMode (données, moteur, maillages) et PlayMode (physique, joueur, ville)
ci/                scripts de compilation cloud
.github/workflows/ compilation Android automatique
```

Les dossiers prévus pour les phases suivantes (Missions, Economy, Inventory, Shops, Multiplayer, VoiceChat, SaveSystem) seront créés avec leurs fonctionnalités.

## Compilation dans le cloud

Secrets requis dans **Settings → Secrets and variables → Actions** :

| Secret | Contenu |
| --- | --- |
| `UNITY_USERNAME` | E-mail du compte Unity (licence Personal gratuite) |
| `UNITY_PASSWORD` | Mot de passe du compte Unity |
| `ANDROID_KEYSTORE_BASE64` (phase 13) | Keystore de signature Play Store, encodé en base64 |

Étapes du workflow : installation d'Unity 6.7 et du module Android → activation de la licence → préparation du projet (URP, scène, matériaux, réglages Android) → tests EditMode → tests PlayMode → captures d'écran → APK → Release.

Une AAB pour le Play Store peut être générée en lançant le workflow à la main avec l'option « AAB ».

## Licences

Code et modèles 3D : créés pour le projet. Aucun asset tiers n'est encore utilisé ; voir `CREDITS.md`. Les marques de trottinettes réelles servent uniquement de références de proportions : noms, logos et designs du jeu sont originaux.
