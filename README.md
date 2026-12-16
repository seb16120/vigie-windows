# Vigie pour Windows

Vigie détecte les blocages de l’Explorateur et de Microsoft Edge, aide à rétablir le Bureau et consigne les incidents des jeux sélectionnés. Les rapports restent sur le PC.

**Version 1.6.2 · Windows 11 x64**

Cette version apparaît sous le nom **Veille Explorateur** dans Windows. Microsoft Edge est le seul navigateur pris en charge pour le moment.

## Premier lancement

1. Télécharger ou cloner les sources dans un dossier personnel accessible en écriture.
2. Ouvrir PowerShell dans ce dossier et lancer `./Construire.ps1`. Le script utilise le compilateur .NET Framework 4.x x64 de Windows et lance les tests internes.
3. Exécuter `./build/VeilleExplorateur.exe`. Le dossier jaune apparaît dans la zone de notification, parfois sous le chevron près de l’horloge.
4. Faire un clic droit sur l’icône pour accéder aux paramètres, au journal et à **Examiner un blocage**.

L’exécutable autonome ne modifie pas le registre et n’installe pas de raccourci de démarrage. Il est possible de le copier avec `Guide.txt` dans un autre dossier avant le premier lancement.

## Utilisation

Ouvrir **Jeux et incidents** dans le menu du dossier jaune de la zone de notification. La sixième colonne et le filtre distinguent les jeux complets, démos, playtests, émulateurs et logiciels Steam. Un clic droit dans **Jeux suivis** permet de rectifier la catégorie d’un titre et de personnaliser ses réglages.

Dans **Paramètres du logiciel**, choisir la fréquence de recherche des nouvelles installations. Par défaut, Veille vérifie toutes les 30 minutes hors jeu détecté. L’intervalle peut aller de 1 à 59 minutes, de 1 à 23 heures ou de 1 à 365 jours. On peut aussi lancer la recherche une fois par redémarrage de Windows, à chaque lancement de Veille ou uniquement sur demande. Le bouton **Rechercher maintenant** reste disponible.

L’ajout automatique des titres et la création de rapports Markdown se règlent indépendamment de cette fréquence. Lire le [guide](Guide.txt) pour les limites de détection et la récupération.

## Comportement et données

- Aucun compte, aucune télémétrie, aucune publicité. Le logiciel fonctionne localement.
- Après disparition prolongée du Bureau et de la barre des tâches en session active, Veille demande une relance d’Explorer. Aucun processus n’est tué automatiquement.
- La fermeture forcée d’une fenêtre de dossiers isolée ou d’un auxiliaire Edge nécessite une confirmation et peut interrompre des opérations en cours.
- Les rapports reposent sur les événements du journal Application et les fenêtres sans réponse. Une corrélation ne prouve pas une cause. Les jeux qui gèrent eux-mêmes leurs erreurs peuvent rester invisibles.
- Les fichiers de configuration et les inventaires peuvent contenir des chemins privés. Ne pas les publier. Relire tout rapport avant de le partager.

## Versions prévues

| Version | Objectif |
| --- | --- |
| 1.7.xx | Étendre la surveillance aux autres navigateurs et à leurs fenêtres « Enregistrer sous », avec identification du navigateur concerné |
| 1.8.xx | Interface principale à onglets et maintien de l’accès rapide depuis la zone de notification |
| 1.9.xx | Suggestions contextualisées avec indices, niveau de confiance et action réversible proposée |
| 2.xx | Suivi facultatif des logiciels classiques au-delà des jeux, de l’Explorateur et d’Edge |

La faible consommation et l’absence de collecte de mesures matérielles restent des objectifs communs.

## Tests et collaboration

Exécuter `./Construire.ps1 -Verification` dans une session graphique Windows pour ajouter les essais WinForms sur données fictives.

Pour une reprise à plusieurs, lire le [guide de collaboration](COPILOT_COLLABORATION.md), [la passation](PROJECT-CONTEXT/PASSATION.md) et [les rôles du projet](PROJECT-CONTEXT/AGENTS.md).
