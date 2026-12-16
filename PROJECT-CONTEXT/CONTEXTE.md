# Contexte du projet UT

Le dépôt de référence est [seb16120/vigie-windows](https://github.com/seb16120/vigie-windows), branche `main`. Vigie conserve le nom Veille Explorateur dans l’interface et dans le nom du programme en 1.6.2. La version distribuable fonctionne depuis un dossier personnel accessible en écriture sur Windows 11 x64.

Au début d’une reprise, consulter [la passation](PASSATION.md), [les rôles](AGENTS.md), les décisions et les missions. Les décisions validées les plus récentes déterminent le périmètre. Vérifier le comportement dans les sources et les tests avant d’actualiser le guide. En cas de divergence, la signaler au mainteneur.

| Fichier | Responsabilité |
|---|---|
| VeilleExplorateur.cs | Zone de notification, observation des fenêtres et récupération |
| Jeux.cs | Suivi des jeux, événements Windows, règles par titre |
| Bibliotheques.cs | Recherche des installations, fréquence, rapports locaux |
| Verification.cs | Essais d’intégration sur données fictives |
| Guide.txt et README.md | Utilisation, compilation et limites |
