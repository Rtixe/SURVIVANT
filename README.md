# SURVIVANT

Projet du jeu **SURVIVANT — Les Terres oubliées**.

## Installation Windows

Le dépôt prépare un installateur Windows Inno Setup. Le workflow GitHub Actions compile le lanceur `SURVIVANT.exe`, construit `SURVIVANT_Setup.exe` et publie le programme d'installation comme artefact téléchargeable.

## Architecture cible

- Programme : `C:\\Program Files\\SURVIVANT\\`
- Données propres à chaque compte Windows : `%LOCALAPPDATA%\\SURVIVANT\\`

L'installateur initial prépare les dossiers et installe le lanceur de base. Il ne distribue pas encore le contenu du jeu ni les assets Arcanum.
