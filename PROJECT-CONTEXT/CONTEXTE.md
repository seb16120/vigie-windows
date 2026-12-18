# Contexte du projet UT

Le dépôt de référence est [seb16120/vigie-windows](https://github.com/seb16120/vigie-windows), branche `main`. Vigie 2.0.0 affiche Vigie pour Windows et conserve le nom de fichier VeilleExplorateur.exe. La version distribuable fonctionne depuis un dossier personnel accessible en écriture sur Windows 11 x64.

Au début d’une reprise, consulter [la passation](PASSATION.md), [les rôles](AGENTS.md), les décisions et les missions. Les décisions validées les plus récentes déterminent le périmètre. Vérifier le comportement dans les sources et les tests avant d’actualiser le guide. En cas de divergence, la signaler au mainteneur.

| Fichier | Responsabilité |
|---|---|
| VeilleExplorateur.cs | Zone de notification, observation des fenêtres et récupération |
| Interface.cs | Fenêtre à onglets et accès aux vues |
| Lecteurs.cs | Édition locale des règles de découverte et sauvegarde |
| Conseils.cs | Indices, confiance, essais réversibles et affichage des conseils |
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
