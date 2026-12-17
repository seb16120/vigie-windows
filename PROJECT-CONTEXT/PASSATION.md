# Point de reprise du 17 décembre 2026

La 1.6.7 précise la limite du filtre, affiche les consignes sur deux lignes et ajoute des infobulles aux commandes Game Bar et au message d’état. Le comportement des deux options reste inchangé.

La 1.6.6 corrige l’indication de blocage. Windows peut ouvrir la Game Bar malgré le filtre. Le choix indépendant `fermer-apres-win-g` exige une confirmation à l’activation. Les nouvelles instances vérifiées dans les quatre secondes après Win + G sont alors ciblées. Les tests simulent les arrêts. Vérifier séparément avec un appui physique, hors enregistrement, après avoir fermé les widgets préexistants.

La 1.6.5 ajoute un filtre Win + G à la demande du mainteneur. L’option bloquer-win-g est absente par défaut et indépendante de la fermeture des composants. Les commandes de diagnostic n’activent jamais le filtre. Après compilation avec -Verification, le test facultatif `build\Verification.exe --test-filtre` vérifie brièvement la pose et le retrait dans la session Windows avec des préférences de test. Il ne simule aucune frappe.

La 1.6.4 ajoute le signalement de saccades et la corrélation locale des superpositions. Pour LoL, les valeurs par intervalle restent des estimations. Les tests simulent des baisses et des fenêtres, vérifient le filtrage des cibles et consultent uniquement l’identité des composants présents. Aucun test automatisé ne doit interrompre un enregistrement ni fermer une application réelle. Valider séparément en situation de jeu et après un arrêt explicitement choisi.

La version locale 1.6.3 ajoute les règles privées de Volumes.txt. Chaque volume doit être autorisé avant découverte. La liste des supports reconnus dépend des données disponibles dans le cache de Windows. Les volumes ambigus ou non reconnus restent hors découverte. Préserver la séparation entre le suivi par nom de processus et la recherche d’installations lors des prochaines évolutions.

Les tests couvrent les changements d’unité, les anciennes préférences, le calcul des échéances, le report en jeu, les exclusions et la conservation du catalogue. Le test du redémarrage Windows utilise une durée de fonctionnement simulée. Pour tester une jonction locale, préparer dans le dossier de compilation un dossier TestIndirect contenant le fichier Cible\\Donnees\\test.txt avec pour seul contenu « temoin » et une jonction Lien vers Cible. Utiliser uniquement des données fictives sur un volume de test.

Compiler avec Construire.ps1 et utiliser l’option -Verification dans une session graphique. Consulter le [guide de collaboration](../COPILOT_COLLABORATION.md). Les échanges privés sur les postes individuels restent hors du dépôt. Aucune publication automatique.

## Prochaine étape 1.7.xx

La 1.6.7 suit uniquement Edge. La prochaine étape de la [feuille de route](../README.md#versions-prévues) concerne l’attribution des fenêtres « Enregistrer sous » quand plusieurs navigateurs sont ouverts.

1. Centraliser l’identification du navigateur dans les contrôles de session, de chemin de l’exécutable et de propriétaire de la fenêtre. Le nom de classe partagé par plusieurs navigateurs ne suffit pas.
2. Transmettre cette identité de `Watch.Scan` au journal des incidents dans `Jeux.cs`. Distinguer une fenêtre principale, un dialogue auxiliaire et un propriétaire inconnu sans enregistrer le nom du fichier choisi ni l’adresse de la page.
3. Commencer par l’observation des nouveaux navigateurs. Garder la récupération existante d’Edge séparée. Une attribution incertaine ne doit jamais autoriser une fermeture.
4. Tester sur données fictives deux navigateurs simultanés, un dialogue sans propriétaire, un processus disparu ou réutilisé et une autre session. Vérifier également que les protections d’Edge et de l’Explorateur restent actives.
