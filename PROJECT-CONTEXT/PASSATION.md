# Point de reprise du 18 décembre 2026

## Plan proposé pour les versions 2.2 à 3.0

La [feuille de route](../FEUILLE-DE-ROUTE.md) décrit les critères de validation de chaque jalon. Seule la planification a été demandée. GitHub Actions attend le feu vert du mainteneur. N’envisager une VM locale que si un essai nécessaire reste impossible sur GitHub. Aucun incident réel à provoquer sur le poste de travail.

## Diagnostics en 2.1.0

La version de référence sur `main` est la 2.1.0. Elle se compile avec `./Construire.ps1 -Verification` dans une session graphique Windows. Le dépôt fournit les sources, les tests et le guide. Le choix du format de distribution reste ouvert.

Les filtres de Conseils.cs s’appliquent aux diagnostics disponibles en mémoire sans modifier les historiques. Les dates locales sont inclusives. Les deux cases de date sont indépendantes pour actualiser immédiatement la sélection.

Export.cs utilise seulement des catégories et types connus, une source normalisée et des compteurs. Le texte de l’aperçu est figé avant ouverture de la boîte de dialogue. Le fichier est créé exclusivement sous un nouveau nom. Garder les rapports détaillés séparés de l’export. Verification.cs contrôle les bornes, la sélection, la confidentialité et la correspondance avec le fichier sur données fictives. Les aperçus sont dans V210.

## Logiciels classiques en 2.0.0

L’onglet Logiciels utilise la boucle de cinq secondes et le lecteur d’événements existants. La liste est vide et désactivée par défaut. Les incidents et les règles résident dans deux fichiers locaux distincts des jeux. Les règles des volumes, le silence en jeu et le mécanisme de récupération restent indépendants. Les noms identiques ne sont pas distingués. Le journal Application peut inclure des événements d’autres sessions.

La vérification graphique produit un aperçu Logiciels.png. Les essais utilisent des fenêtres fictives et le processus de vérification pour contrôler le suivi sans jeu actif. Aucun gel réel ni arrêt d’un logiciel tiers.

## Conseils et lecteurs en 1.9.0

Vigie pour Windows conserve le nom de fichier VeilleExplorateur.exe. Un second lancement utilise un événement local de session pour ouvrir la fenêtre existante. Les conseils prennent les événements disponibles en mémoire sans lire les anciens fichiers Markdown. Aucune action sur le système n’est déclenchée par le diagnostic.

L’éditeur valide les volumes à l’ouverture puis avant écriture. Les exclusions des supports absents sont conservées. Les essais WinForms dans V190 et Conseils portent sur des fichiers de test, sans modifier la configuration de l’installation. Ne jamais publier les données locales. Le suivi facultatif des logiciels classiques a été intégré en 2.0.0.

## Fenêtre principale en 1.8.0

Le contexte de surveillance reste propriétaire de l’icône, du cycle de cinq secondes et des actions sensibles. La fenêtre affiche les compteurs uniquement dans Accueil et Navigateurs quand elle est visible et la surveillance active. Jeux et Paramètres sont créés au premier accès. Fermer la fenêtre libère les vues et leurs minuteries, puis le dossier jaune permet de la rouvrir. Une alerte conserve la priorité au double-clic.

Les essais de Verification.cs utilisent des fenêtres fictives pour vérifier la navigation, la pause, la disparition des données après échec de lecture et les accès directs. Les aperçus des onglets sont regroupés dans V210 pour la version 2.1.

## Versions précédentes

La 1.6.7 précise la limite du filtre, affiche les consignes sur deux lignes et ajoute des infobulles aux commandes Game Bar et au message d’état. Le comportement des deux options reste inchangé.

La 1.6.6 corrige l’indication de blocage. Windows peut ouvrir la Game Bar malgré le filtre. Le choix indépendant `fermer-apres-win-g` exige une confirmation à l’activation. Les nouvelles instances vérifiées dans les quatre secondes après Win + G sont alors ciblées. Les tests simulent les arrêts. Vérifier séparément avec un appui physique, hors enregistrement, après avoir fermé les widgets préexistants.

La 1.6.5 ajoute un filtre Win + G à la demande du mainteneur. L’option bloquer-win-g est absente par défaut et indépendante de la fermeture des composants. Les commandes de diagnostic n’activent jamais le filtre. Après compilation avec -Verification, le test facultatif `build\Verification.exe --test-filtre` vérifie brièvement la pose et le retrait dans la session Windows avec des préférences de test. Il ne simule aucune frappe.

La 1.6.4 ajoute le signalement de saccades et la corrélation locale des superpositions. Pour LoL, les valeurs par intervalle restent des estimations. Les tests simulent des baisses et des fenêtres, vérifient le filtrage des cibles et consultent uniquement l’identité des composants présents. Aucun test automatisé ne doit interrompre un enregistrement ni fermer une application réelle. Valider séparément en situation de jeu et après un arrêt explicitement choisi.

La version locale 1.6.3 ajoute les règles privées de Volumes.txt. Chaque volume doit être autorisé avant découverte. La liste des supports reconnus dépend des données disponibles dans le cache de Windows. Les volumes ambigus ou non reconnus restent hors découverte. Préserver la séparation entre le suivi par nom de processus et la recherche d’installations lors des prochaines évolutions.

Les tests couvrent les changements d’unité, les anciennes préférences, le calcul des échéances, le report en jeu, les exclusions et la conservation du catalogue. Le test du redémarrage Windows utilise une durée de fonctionnement simulée. Pour tester une jonction locale, préparer dans le dossier de compilation un dossier TestIndirect contenant le fichier Cible\\Donnees\\test.txt avec pour seul contenu « temoin » et une jonction Lien vers Cible. Utiliser uniquement des données fictives sur un volume de test.

Compiler avec Construire.ps1 et utiliser l’option -Verification dans une session graphique. Consulter le [guide de collaboration](../COPILOT_COLLABORATION.md). Les échanges privés sur les postes individuels restent hors du dépôt. Aucune publication automatique.

## Navigateurs en 1.7.0

La 1.7.0 ajoute le menu Navigateurs. Les contrôles de chemin, de session, de classe et de fenêtre propriétaire sont dans `Navigateurs.cs`. La détection repose sur les emplacements habituels et les boîtes natives. Une légende non reconnue donne « Dialogue ». Un processus de navigateur connu sans propriétaire fiable est signalé comme tel.

Les tests couvrent les huit navigateurs, les collisions de classes, les fenêtres simultanées, les changements de propriétaire, une autre session, le menu et la séparation des rapports. Un essai manuel a reconnu « Enregistrer sous » dans Avast Secure Browser alors qu’Edge était également ouvert. Poursuivre les essais avec les autres navigateurs disponibles. Aucun gel réel ne fait partie de la procédure.

Maintenir les nouveaux navigateurs en observation seule. Pour Edge, un auxiliaire doit avoir un propriétaire vérifié et stable dont le processus correspond à son parent, en plus des contrôles de sous-type et de la confirmation. Aucune action sur le processus principal.
