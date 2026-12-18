# Contexte du projet UT

Le dépôt de référence est [seb16120/vigie-windows](https://github.com/seb16120/vigie-windows), branche `main`. Vigie 2.1.0 affiche Vigie pour Windows et conserve le nom de fichier VeilleExplorateur.exe. La version distribuable fonctionne depuis un dossier personnel accessible en écriture sur Windows 11 x64.

Au début d’une reprise, consulter [la passation](PASSATION.md), [les rôles](AGENTS.md), les décisions et les missions. Les décisions validées les plus récentes déterminent le périmètre. Vérifier le comportement dans les sources et les tests avant d’actualiser le guide. En cas de divergence, la signaler au mainteneur.

## État de la version 2.1.0

Les [sources de la 2.1](../README.md) comprennent le suivi facultatif des logiciels et la recherche dans les diagnostics. L’export Markdown agrégé reprend le contenu de l’aperçu. Les rapports détaillés, les préférences et les historiques restent privés.

L’onglet **Conseils et diagnostics** propose un essai réversible, explique les indices et précise le niveau de confiance. Certaines commandes ont déjà des infobulles, notamment celles de la Game Bar. Conserver cette approche dans la même interface pour les différents niveaux d’expérience. Garder les consignes essentielles lisibles sans survol.

La [feuille de route 2.2 à 3.0](../FEUILLE-DE-ROUTE.md) est une proposition ajustable. La prochaine priorité proposée est de mesurer les fausses alertes, les doublons et les incidents manqués avec des scénarios reproductibles. Voir les [décisions et choix en attente](DECISIONS.md) et le [registre des missions](MISSIONS.md).

## Repères dans les sources

| Fichier | Responsabilité |
|---|---|
| VeilleExplorateur.cs | Zone de notification, observation des fenêtres et récupération |
| Interface.cs | Fenêtre à onglets et accès aux vues |
| Lecteurs.cs | Édition locale des règles de découverte et sauvegarde |
| Conseils.cs | Indices, essais réversibles, recherche et dates des incidents |
| Export.cs | Bilan agrégé, aperçu figé et création du fichier Markdown |
| Navigateurs.cs | Navigateurs reconnus, propriétaire des dialogues et menu des fenêtres |
| Jeux.cs | Suivi des jeux, collecte commune des événements Windows, règles par titre |
| Logiciels.cs | Sélection facultative, blocages des fenêtres, historique et interface des logiciels classiques |
| Superpositions.cs | Historique temporaire, saccades et estimation de cadence LoL |
| GameBar.cs | Vérification des trois composants Microsoft, arrêt manuel et fermeture facultative des nouvelles instances |
| FiltreWinG.cs | Filtrage facultatif de Win + G et contrôle temporaire après un appui |
| Bibliotheques.cs | Recherche des installations, fréquence, rapports locaux |
| Volumes.cs | Identification locale, exclusions et accès aux bibliothèques sans traverser les liens |
| Verification.cs | Essais d’intégration sur données fictives |
| Guide.txt et README.md | Utilisation, compilation et limites |
