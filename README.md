# SURVIVANT — Les Terres oubliées

Jeu RPG Python avec interface graphique Tkinter/isométrique.

## Installation Windows

Le seul fichier à télécharger et à lancer est **Setup.exe**, publié dans la Release GitHub **SURVIVANT — Installateur Windows**.

L'installateur demande les droits administrateur et installe le lanceur dans :

`C:\Program Files\SURVIVANT`

Le runtime Python est déjà publié avec Setup.exe et sera installé automatiquement si nécessaire.

**Important : l'installation complète n'est pas encore activée.** Le premier lancement attend la publication d'une Release stable contenant ensemble `SURVIVANTvg86.zip` et `SURVIVANT_Assets_arcanum.zip`. Ces deux archives ont été préparées et contrôlées localement, mais ne sont pas encore publiées sur GitHub.

Aucun fichier de jeu ou pack de ressources ne doit être placé manuellement dans Téléchargements. Ne lance pas Setup tant que la Release vg86 complète n'est pas publiée.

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
