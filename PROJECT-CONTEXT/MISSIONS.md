# Suivi technique

| Mission | Responsable | Périmètre | État |
|---|---|---|---|
| UT-01 | CodexUT | Fréquence de détection, guide et tests, de 1.6.0 à 1.6.1 | Validé en local sur données fictives. Redémarrage réel à observer |
| UT-03 | CodexUT | Intervalles par unité, de 1.6.1 à 1.6.2 | Bornes, ancien format des préférences et interface vérifiés |
| UT-04 | CodexUT | Intégration des sources 1.6.2 à la demande du mainteneur, avec conservation du guide Copilot | Périmètre limité aux sources, tests et documents publics |
| UT-05 | CodexUT | Autres navigateurs et fenêtres « Enregistrer sous » en 1.7.xx | 1.7.0 développée et testée localement. Voir les [essais et limites](PASSATION.md#navigateurs-en-170) |
| UT-06 | CodexUT | Exclusions de découverte par volume en 1.6.3, sans changer le suivi des incidents | Tests et installation locale validés, prochain démarrage Windows à observer |
| UT-07 | CodexUT | 1.6.4, corrélation locale des superpositions et saccades, arrêt manuel de la Game Bar, compilation, tests et guide | Installée en local. Tests WinForms, cadence, exclusions et identité des trois composants validés. Arrêt réel et prochaine partie à observer. Aucune publication |
| UT-08 | CodexUT | 1.6.5, case Win + G, filtre facultatif, préférences, tests, guide, mise à jour locale | Installée, option décochée. Pose et retrait du filtre Windows, 16 combinaisons logiques et préférences vérifiés. Frappe physique en jeu à confirmer. Aucune publication |
| UT-09 | CodexUT | 1.6.6, filtre Win + G et option séparée de fermeture après appui, préférences, guide et tests | Installée en local. Tests simulés et interface validés. Essai physique hors jeu avec les deux cases cochées, deux arrêts confirmés et aucun des trois composants restant. Aucune publication |
| UT-10 | CodexUT | 1.6.7, lisibilité des paramètres Win + G, infobulles et guide | Affichage sur deux lignes et tests WinForms vérifiés. Installation locale, préférences conservées |
| UT-11 | CodexUT | Publication de la 1.6.7 sur la branche principale à la demande du mainteneur | Sources, tests et documentation publique. Guide Copilot conservé. Données locales exclues |
| UT-12 | CodexUT | 1.8.0, fenêtre à onglets, menu, jeux, préférences, compilation, tests et guide | Installée localement après sauvegarde de la 1.7.0. Tests WinForms des accès directs, de la pause, des compteurs et de la fermeture réussis. Préférences conservées. Aucune publication |
| UT-13 | CodexUT | 1.9.0, conseils locaux, sélection des lecteurs, nom affiché, réouverture, interface, tests et guide | Installée après sauvegarde. Tests réussis, règles et préférences conservées, réouverture vérifiée avec une seule instance. Aucune publication |
| UT-14 | CodexUT | Publication de la 1.9.0 et préparation de la page de soutien à la demande du mainteneur | Sources, guide et tests. Paiements inactifs en attente du choix du bénéficiaire et du lien officiel |
| UT-15 | CodexUT | 2.0.0, suivi facultatif des logiciels classiques, interface, rapports, diagnostics, compilation, tests et guide | Tests réussis, suivi désactivé par défaut. Installée en local après sauvegarde de la 1.9.0, préférences et exclusions conservées. Aucune publication |
| UT-16 | CodexUT | Publication de la 2.0.0 à la demande du mainteneur | Publication vérifiée sur main, commit 0ac1f1e |
| UT-17 | CodexUT | 2.1.0, recherche, dates, export des diagnostics, tests et guide | Tests réussis, aperçu et fichier identiques. Installation locale après sauvegarde de la 2.0.0, réglages et sélection conservés. Aucune publication |
| UT-18 | CodexUT | Proposition de feuille de route 2.2 à 3.0, README et passation | Neuf jalons et liens vérifiés. GitHub Actions différé, VM locale conditionnelle. |
| UT-19 | CodexUT | Publication de la 2.1.0 sur main à la demande du mainteneur, depuis 0ac1f1e | Compilation et tests Windows réussis sur une copie propre des sources. Guide, contexte et feuille de route inclus, 22 liens locaux et 9 jalons vérifiés. Aucun binaire ni donnée privée. |

Avant de réserver un nouveau périmètre, vérifier les travaux locaux et préciser le mandat, les fichiers, le responsable unique en écriture, les exclusions et les critères de validation.
