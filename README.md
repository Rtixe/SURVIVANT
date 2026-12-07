# SURVIVANT — Les Terres oubliées

Jeu RPG Python avec interface graphique Tkinter/isométrique.

## Installation Windows

Le seul fichier à télécharger et à lancer est **Setup.exe**, publié dans la Release GitHub **SURVIVANT — Installateur Windows**.

L'installateur demande les droits administrateur et installe le lanceur dans :

`C:\Program Files\SURVIVANT`

Au premier lancement, le lanceur doit récupérer automatiquement depuis les Releases GitHub :
- l'archive de la dernière version stable `SURVIVANTvgN.zip` (vg86 ou supérieure) ;
- `SURVIVANT_Assets_arcanum.zip`, les ressources partagées ;
- `python-3.13.11-amd64.exe`, le runtime Python nécessaire au jeu.

Aucun fichier de jeu ou pack de ressources ne doit être placé manuellement dans Téléchargements.

## Architecture installée

```
C:\Program Files\SURVIVANT\
  SURVIVANT.exe
  Runtime\Python\
  Versions\
    vg86\
      survivant.py
      Code\
        interface.py
        combat_system.py
        quest_adapter.py
        admin_panel.py
        quest_motor\
      Data\
        QuestMotor\
          quetes\
            1-100\
  SURVIVANT_Assets\
    arcanum\
  _telechargements\
  _temp\
```

Le jeu utilise le moteur et les données de sa version, tandis que les ressources Arcanum et les sauvegardes sont partagées à la racine de l'installation. Les réglages HUD sont également stockés dans le dossier partagé pour survivre aux mises à jour.

## Publication des versions

Chaque Release stable destinée au lanceur doit contenir ensemble :
- `SURVIVANTvgN.zip`
- `SURVIVANT_Assets_arcanum.zip`

Le lanceur vérifie les archives, contrôle leur SHA-256 lorsque GitHub fournit le condensat, extrait les fichiers sans accepter les chemins dangereux et conserve les sauvegardes partagées.
