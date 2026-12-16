# Crédits et licences des ressources

Le dépôt est public. On n'y ajoute que des ressources créées pour le projet ou sous une licence qui permet de les redistribuer (CC0, OFL ou équivalent). Chaque ressource importée est listée ici avec sa source et sa licence.

| Ressource | Origine | Licence | Utilisation |
| --- | --- | --- | --- |
| 14 modèles de trottinettes détaillés (`Scooters/Meshes/*.bytes`) | Modélisés par `tools/make_scooters.py` (Blender) | Propriété du projet | Toutes les trottinettes du jeu |
| Chien, chat et lapin (`Pets/*.bytes`) | Modélisés par `tools/make_pets.py` (Blender, modificateur Skin) | Propriété du projet | Animalerie et compagnon |
| Intérieurs des magasins, présentoirs, panier | Construits par le code du jeu (`PropFactoryShops.cs`, `PetCompanion.cs`) | Propriété du projet | Magasins où l'on entre |
| Ville, mobilier, feux tricolores, végétation | Générés par le code du projet | Propriété du projet | Ville |
| Panneaux routiers, enseignes, icônes, image de chargement | `tools/make_art.py` et captures du jeu | Propriété du projet | Ville et interface |
| Logo du jeu « Electric Ride » (badge rond), icône de l'appli | Fourni par le créateur du jeu (`tools/art_src/logo_source.png`), détouré par `tools/make_logo.py` | Propriété du projet | Écran de chargement, écran de démarrage, icône Android et Windows |
| Textures procédurales (asphalte, pavés, façades, plateau…) | Générées par le code du projet | Propriété du projet | Partout |
| Sons (moteur, roulement, frein, ambiance, oiseaux) | Synthétisés par le code du projet | Propriété du projet | Audio |
| Corps du personnage (maillage de base, squelette, poids) | MakeHuman, via les données de MPFB2 | CC0 1.0 | Personnage |
| Visage (cibles de forme : yeux, bouche, sourcils, nez, menton) et yeux détaillés avec leur texture | Dépôt MakeHuman (makehuman/data : targets, eyes/high-poly, brown_eye.png) | CC0 1.0 | Personnage |
| Musiques de la radio (8 morceaux) | Composées et générées par tools/make_music.py | Original | Radio |
| Animations (repos, marche, course, saut, chute, relevé) | Base de données de capture de mouvement CMU (mocap.cs.cmu.edu) : sujets 7, 9, 13, 35, 90, 111 | Utilisation libre, citation demandée | Personnages homme et femme |
| Polices Montserrat et Anton | Google Fonts | SIL Open Font License 1.1 (`Fonts/OFL-*.txt`) | Interface, textes 3D |

Citation demandée par la CMU : *The data used in this project was obtained from mocap.cs.cmu.edu. The database was created with funding from NSF EIA-0196217.*

Les vraies marques de trottinettes servent seulement de références de proportions. Noms, logos et designs du jeu sont originaux. Le fichier `e-scooter.glb` fourni par l'auteur a servi d'inspiration et n'est pas dans le dépôt.

## Écartées pour le dépôt public

- Packs de l'Unity Asset Store, gratuits ou payants (« Human Basic Motions FREE », « 3D Realistic Terrain Free »…). La licence de l'Asset Store interdit de redistribuer les fichiers dans un dépôt public.
- Quaternius (licence QAL : redistribution des fichiers interdite) et Mixamo (fichiers non redistribuables).

## Utilisables plus tard (CC0)

Poly Haven, ambientCG et Kenney. Ils ne sont pas accessibles depuis l'environnement de compilation actuel.
