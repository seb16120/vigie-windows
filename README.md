# Vigie pour Windows

Vigie détecte les blocages de l’Explorateur et des navigateurs, aide à rétablir le Bureau et consigne les incidents des jeux sélectionnés. Les rapports restent sur le PC.

## 📥 Télécharger Vigie pour Windows

**[Télécharger Vigie 2.1.0 portable pour Windows 11 x64 (ZIP, 106 Kio)](https://github.com/seb16120/vigie-windows/releases/download/v2.1.0-test.1/Vigie-2.1.0-Portable-Windows-x64.zip)**

Cette préversion de test est **non signée**. Elle fonctionne sans Git, sans installation et sans compilation.

1. Faites un clic droit sur le ZIP et choisissez **Extraire tout…** dans un dossier personnel.
2. Ouvrez le dossier extrait et lancez `VeilleExplorateur.exe`.
3. Double-cliquez ou faites un clic droit puis choisissez **Ouvrir Vigie** sur le **dossier jaune** près de l’horloge. Si l’icône est masquée, ouvrez le chevron.

[Empreinte SHA-256](https://github.com/seb16120/vigie-windows/releases/download/v2.1.0-test.1/Vigie-2.1.0-Portable-Windows-x64.zip.sha256) · [Toutes les versions](https://github.com/seb16120/vigie-windows/releases) · [Signaler un problème](https://github.com/seb16120/vigie-windows/issues)

[Mode d’emploi](Guide.txt) · [Feuille de route 2.2 à 3.0](FEUILLE-DE-ROUTE.md) · [Soutenir Vigie](SOUTENIR.md)

## Nouveautés de la 2.1.0

Dans **Conseils et diagnostics**, rechercher une application, un incident, une source, un module ou un code. Cocher **Du** ou **Au** pour limiter les résultats à partir d’une date ou jusqu’à celle-ci. Les bornes incluent toute la journée locale. **Réinitialiser** efface les filtres.

**Aperçu anonymisé…** présente le nombre d’incidents filtrés par catégorie, type et source générique. **Enregistrer sous…** crée un nouveau fichier Markdown avec le contenu affiché. Les noms, chemins, dates et champs libres sont exclus. Vigie ne transmet rien. Les rapports détaillés existants restent privés et distincts de cet export.

## Nouveautés de la 2.0.0

L’onglet **Logiciels** permet de surveiller des programmes classiques. Le suivi est désactivé par défaut. Sélectionner un logiciel ouvert ou saisir son nom d’exécutable, cliquer sur **Ajouter** puis cocher **Activer le suivi des logiciels sélectionnés**.

Vigie relève les fenêtres sans réponse pendant au moins 30 secondes, les reprises et les plantages signalés par Windows. Sélectionner un incident puis **Conseils et diagnostics** pour examiner les indices et les essais proposés. L’historique local des logiciels reste séparé des jeux et conserve au plus 500 entrées.

La détection repose sur le nom du fichier, sans distinguer deux installations homonymes. Le [guide](Guide.txt) précise les exclusions et les limites d’attribution. Aucun programme suivi dans cet onglet n’est fermé par Vigie.

## Nouveautés de la 1.9.0

Dans **Paramètres du logiciel → Gérer les lecteurs**, chaque PC a ses propres choix. **Autoriser** inclut un volume dans la découverte, **Ignorer** laisse ce volume de côté et **Exclure le disque** bloque le support entier et la lettre choisie. Le volume de Vigie est nécessaire pour activer la recherche. Vérifier le résumé avant de confirmer. Une copie du fichier précédent est conservée localement.

Dans **Conseils et diagnostics**, sélectionner une observation pour voir les indices, le niveau de confiance, un essai proposé et comment revenir en arrière. Vigie ne lance aucune intervention depuis un conseil. Les événements des navigateurs et de l’Explorateur ainsi que les mesures de cadence et de superposition de cet onglet sont limités à la session en cours.

## Nouveautés de la 1.8.0

Double-cliquer sur le dossier jaune pour ouvrir **Accueil**, **Navigateurs**, **Jeux et incidents** et **Paramètres du logiciel** dans une seule fenêtre. En cas d’alerte, le double-clic donne la priorité à son examen. **Ouvrir Vigie** reste disponible par clic droit.

L’accueil indique l’état de la surveillance et donne accès au journal et aux rapports. L’onglet Navigateurs distingue les fenêtres, les boîtes **Enregistrer sous** et les autres dialogues. Les propriétaires incertains sont comptés séparément parmi les dialogues.

Fermer la fenêtre conserve la surveillance dans son état actuel. Pour arrêter Vigie, choisir **Quitter pour cette session** dans le menu du dossier jaune.

## Détection des navigateurs depuis la 1.7.0

Un clic droit sur le dossier jaune, puis **Navigateurs**, affiche les fenêtres reconnues au moment de l’ouverture du menu. Vigie distingue Microsoft Edge, Google Chrome, Mozilla Firefox, Brave, Opera, Opera GX, Vivaldi et Avast Secure Browser dans leurs emplacements habituels.

Pour vérifier l’attribution, ouvrir **Enregistrer sous** dans un navigateur et consulter le sous-menu avant d’annuler la boîte. Vigie vérifie la fenêtre propriétaire et indique toute incertitude sur les dialogues hébergés par un navigateur reconnu. Les légendes françaises et anglaises courantes sont reconnues. Les autres boîtes natives restent libellées **Dialogue**.

Les nouveaux navigateurs sont uniquement observés. Les rapports de blocage précisent le navigateur et le type de fenêtre identifié. Les titres des pages et les noms de fichiers choisis ne sont pas enregistrés.

## Compiler Vigie à partir des sources

Cette section concerne les sources accessibles via **Code → Download ZIP**. Si vous avez téléchargé la version portable ci-dessus, passez directement à la section [Utilisation](#utilisation).

1. Cloner le dépôt ou extraire le ZIP des sources dans un dossier personnel accessible en écriture.
2. Ouvrir PowerShell dans ce dossier et lancer `./Construire.ps1`. Le script utilise le compilateur .NET Framework 4.x x64 de Windows et lance les tests internes.
3. Exécuter `./build/VeilleExplorateur.exe`. Le dossier jaune apparaît dans la zone de notification, parfois sous le chevron près de l’horloge.
4. Faire un clic droit sur l’icône pour accéder aux paramètres, au journal et à **Examiner un blocage**.

Pour une utilisation portable, copier `VeilleExplorateur.exe` et `Guide.txt` depuis `build` dans un dossier personnel dédié avant le premier lancement. Vigie y conserve ses réglages et ses historiques. Éviter de partager le dossier après utilisation.

## Utilisation

Un second lancement de `VeilleExplorateur.exe` rouvre la fenêtre de l’instance active.

Dans **Paramètres du logiciel**, **Filtrer Win + G** tente d’intercepter le raccourci. [Windows peut parfois quand même ouvrir la Game Bar](https://learn.microsoft.com/fr-fr/windows/powertoys/keyboard-manager).

La case indépendante **Fermer automatiquement les nouveaux composants de la Game Bar après Win + G** est désactivée par défaut. Après accord, Vigie force l’arrêt des instances vérifiées des trois composants ci-dessous qui démarrent dans les quatre secondes suivant un appui détecté, même si leur lancement a une autre cause. Un flux ou un enregistrement peut être interrompu. Les instances antérieures sont conservées. Le résultat apparaît sous les deux cases. Les options sont mémorisées. Décocher les deux cases ou quitter Vigie arrête la détection.

Dans le menu du dossier jaune ou dans **Paramètres du logiciel**, choisir **Arrêter la Game Bar** pour vérifier et arrêter sur confirmation les instances de GameBar.exe, GameBarFTServer.exe et EdgeGameAssist.exe de la session. Terminer tout enregistrement avant de confirmer. La commande est indépendante du filtre Win + G.

**Signaler des saccades** consigne un ralentissement pour un jeu suivi, même sans gel. Les rapports rapprochent les incidents des lancements et apparitions de fenêtres de composants connus dans les trois minutes précédentes. Pour League of Legends, le journal local de la partie permet aussi d’estimer une baisse de FPS sur les volumes autorisés. Le [guide](Guide.txt) détaille les seuils et limites.

**Gérer les lecteurs** crée ou met à jour `Volumes.txt`. Le [guide](Guide.txt) décrit aussi la méthode manuelle avec `--volumes`. Les règles s’appliquent aux recherches automatiques, manuelles et à `--inventaire`. Une configuration absente ou invalide suspend la découverte. Les incidents des titres déjà enregistrés restent suivis.

Ouvrir **Jeux et incidents** dans le menu du dossier jaune de la zone de notification. La sixième colonne et le filtre distinguent les jeux complets, démos, playtests, émulateurs et logiciels Steam. Un clic droit dans **Jeux suivis** permet de rectifier la catégorie d’un titre et de personnaliser ses réglages.

Dans **Paramètres du logiciel**, choisir la fréquence de recherche des nouvelles installations. Par défaut, Vigie vérifie toutes les 30 minutes hors jeu détecté. L’intervalle peut aller de 1 à 59 minutes, de 1 à 23 heures ou de 1 à 365 jours. On peut aussi lancer la recherche une fois par redémarrage de Windows, à chaque lancement de Vigie ou uniquement sur demande. Le bouton **Rechercher maintenant** reste disponible.

L’ajout automatique des titres et la création de rapports Markdown se règlent indépendamment de cette fréquence. Lire le [guide](Guide.txt) pour les limites de détection et la récupération.

## Comportement et données

- Aucun compte, aucune télémétrie, aucune publicité. Le logiciel fonctionne localement.
- Après disparition prolongée du Bureau et de la barre des tâches en session active, Vigie demande une relance d’Explorer. Aucun navigateur principal ni processus de l’Explorateur n’est arrêté automatiquement.
- La fermeture forcée d’une fenêtre de dossiers isolée ou d’un auxiliaire Edge nécessite une confirmation et peut interrompre des opérations en cours.
- Les rapports s’appuient sur les événements Windows, les fenêtres sans réponse, les signalements et les mesures de cadence disponibles. Une corrélation ne prouve pas une cause. Les jeux qui gèrent eux-mêmes leurs erreurs peuvent rester invisibles.
- Les fichiers de configuration et les inventaires peuvent contenir des chemins privés. Ne pas les publier. Relire tout rapport avant de le partager.

## Feuille de route

Consulter la [proposition pour les versions 2.2 à 3.0](FEUILLE-DE-ROUTE.md). Les priorités restent ajustables en fonction des essais.

| Version | Objectif |
| --- | --- |
| 1.7.xx | Poursuivre les essais de dialogues sur les navigateurs et les configurations d’installation disponibles |
| 1.8.0 | Fenêtre principale à quatre onglets et accès rapides depuis la zone de notification réalisés |
| 1.9.0 | Conseils contextualisés et sélection des lecteurs réalisés |
| 2.0.0 | Suivi facultatif des logiciels classiques, historique séparé et conseils par incident réalisés |
| 2.1.0 | Recherche, filtres de dates et export anonymisé avec aperçu |

La faible consommation et l’absence de collecte de mesures matérielles restent des objectifs communs.

## Tests et collaboration

Exécuter `./Construire.ps1 -Verification` dans une session graphique Windows pour ajouter les essais WinForms sur données fictives.

Pour une reprise à plusieurs, lire le [guide de collaboration](COPILOT_COLLABORATION.md), [la passation](PROJECT-CONTEXT/PASSATION.md) et [les rôles du projet](PROJECT-CONTEXT/AGENTS.md).
