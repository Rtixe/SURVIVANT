# SURVIVANT — Les Terres oubliées

Jeu RPG Python avec interface graphique Tkinter/isométrique.

## Installation Windows

L'installateur place le lanceur dans :

C:\\Users\\Public\\Documents\\SURVIVANT\\

Le lanceur installe les versions dans Versions\\vgN\\ et les ressources partagées dans :

C:\\Users\\Public\\Documents\\SURVIVANT\\SURVIVANT_Assets\\arcanum\\

Les archives de versions SURVIVANTvgN.zip peuvent rester dans le dossier Téléchargements de l'utilisateur.

## Structure attendue d'une version

SURVIVANTvgN/
- survivant.py
- Data/ (dont QuestMotor/quetes/1-100/)
- Code/interface.py
- Code/combat_system.py
- Code/quest_adapter.py
- Code/admin_panel.py
- Code/quest_motor/

Le point d'entrée graphique est Code/interface.py. Le moteur survivant.py est chargé par l'interface et ne doit pas être lancé à sa place.

## Pack de ressources

Pour installer automatiquement les ressources manquantes, une Release stable doit également contenir une archive nommée exactement SURVIVANT_Assets_arcanum.zip.

Cette archive doit contenir SURVIVANT_Assets/arcanum/ à sa racine, avec notamment Monstres, Compétences, objets, Images_nettoyees, 01_Batiments_Facades_sprites_individuels et les fichiers du HUD/inventaire.

Le lanceur vérifie la présence des ressources avant de démarrer le jeu. Il ne supprime pas les versions déjà installées.

La configuration actuelle utilise volontairement vg84 comme base et ne sélectionne pas automatiquement vg85. Tant que l'archive vg84 n'est pas publiée dans une Release, place SURVIVANTvg84.zip et SURVIVANT_Assets_arcanum.zip dans le dossier Téléchargements : le lanceur les installera dans les emplacements partagés ci-dessus.
