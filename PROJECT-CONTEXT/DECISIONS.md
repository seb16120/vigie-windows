# Décisions du projet UT

## Publication et essais du 18 décembre 2026

- Publier sur `main` la version 2.1.0 avec la feuille de route et le contexte actualisé. Le calendrier et les fonctionnalités des versions suivantes restent à confirmer.
- Différer la mise en place de GitHub Actions. Envisager une machine virtuelle locale uniquement si un essai important reste impossible sur GitHub.
- Prendre appui sur la page de conseils et les infobulles existantes pour accompagner les utilisateurs de différents niveaux.

## Validé le 17 décembre 2026

- Corréler localement les superpositions aux incidents et aux saccades des jeux suivis.
- Fournir un bouton d’arrêt manuel des trois composants de la Game Bar.
- En 1.6.5, ajouter séparément une case pour bloquer uniquement Win + G. Elle est décochée par défaut. La fermeture de Vigie retire le filtre.
- En 1.6.6, préciser la limite du filtre et proposer une seconde case indépendante, désactivée par défaut. Après confirmation à l’activation, autoriser l’arrêt automatique des seules nouvelles instances vérifiées de la Game Bar après Win + G. Les autres fermetures restent soumises à confirmation.

## Validé le 16 décembre 2026

- Conserver un fonctionnement local, sans télémétrie ni tableau de bord matériel.
- Distinguer le suivi d’un jeu et le silence des notifications. Permettre des exceptions par titre.
- Rendre la recherche d’installations configurable indépendamment de l’ajout automatique.
- Maintenir la récupération prudente de l’Explorateur et la confirmation avant toute fermeture ciblée.
- Séparer les exclusions de volumes du suivi des incidents. Conserver les titres déjà connus et appliquer les mêmes règles à tous les modes de découverte.
- Prévoir la prise en charge des autres navigateurs et de leurs fenêtres « Enregistrer sous » pour la 1.7.xx. Cette évolution est différée.

## Décisions en attente

Le format de distribution de la 3.0 reste ouvert. Comparer un ZIP portable avec un installateur par utilisateur. La version 2.1 écrit ses données près de l’exécutable. Tester la conservation des données lors des mises à jour et préciser leur sort lors du retrait avant de retenir un format.

Le mainteneur choisira la licence et le lien de don. La [page de soutien](../SOUTENIR.md) est prête. Le modèle de financement reste inactif jusqu’à la validation du bénéficiaire et du lien public.
