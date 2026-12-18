# Vigie pour Windows — de la 2.2 à la 3.0

**Proposition du 18 décembre 2026, à réviser après chaque version.** La version de départ est la 2.1.0 publiée sur GitHub. Les jalons suivants restent ajustables, sans calendrier imposé.

La 3.0 doit permettre de répondre à trois questions depuis une seule vue. Que s’est-il passé ? Est-ce récurrent ? Quel essai réversible peut aider à comprendre le problème ?

## Priorités et critères de validation

| Version | Ce que l’utilisateur y gagne | Comment vérifier le résultat |
| --- | --- | --- |
| **2.2** | Des alertes plus fiables. Rejouer les cas connus avec des données fictives et une horloge simulée. | Comparer les résultats attendus et observés dans la grille ci-dessous. Rejouer deux fois la série sans modifier les données de l’utilisateur. |
| **2.3** | Une chronologie par incident. Relier blocage, reprise, fin du processus et signalement Windows quand les indices concordent. | Deux notifications du même plantage ne comptent qu’une fois. Deux incidents distincts restent séparés. Une attribution incertaine reste visible. |
| **2.4** | Un bilan local sur 7 ou 30 jours et une comparaison avec la période précédente. | Sur un historique connu, les totaux correspondent aux incidents distincts. Signaler les périodes incomplètes et éviter les pourcentages trompeurs quand la base vaut zéro. |
| **2.5** | Un réglage facultatif du délai de blocage par logiciel, avec retour au seuil par défaut. | Un réglage appliqué à un programme laisse les autres inchangés. Tester les limites, le redémarrage et la restauration des 30 secondes. |
| **2.6** | Une distinction plus claire entre une application bloquée et un dialogue qui attend une réponse. | Tester des dialogues fictifs, des fenêtres réduites et des propriétaires inconnus. La présence d’un dialogue seule ne déclenche aucune alerte. Aucun titre de page ni nom de document conservé. |
| **2.7** | Des conseils qui expliquent les indices et les limites de chaque hypothèse, avec un essai et un retour en arrière. | Comparer des cas avec et sans superposition récente. Une simple proximité horaire ne suffit jamais à attribuer une cause. |
| **2.8** | Une gestion plus lisible des historiques et du partage. Prévisualiser les données retenues et les éléments concernés par un éventuel nettoyage. | L’annulation conserve tous les fichiers. L’export correspond à l’aperçu et exclut les données privées fictives. Toute suppression reste explicite. |
| **2.9** | Une version candidate adaptée aux petits écrans et aux mises à jour depuis la 2.1. | Tester navigation au clavier, mise à l’échelle, reprise après veille, réglages, volumes exclus et retour à la version précédente sur copies de test. Comparer la consommation à celle de la 2.1. |
| **3.0** | Un accueil qui relie le dernier incident, sa fréquence et l’action proposée. Un guide de prise en main et de retour arrière. | Sur une installation neuve puis une installation migrée, retrouver un incident, comprendre les preuves et exporter le bilan sans perdre les choix précédents. Documenter les limites avant décision de publication. |

## 2.2 — Comment savoir si Vigie se trompe ?

Le scénario est connu du test. Vigie ne reçoit que les observations habituelles. Le test compare ensuite le diagnostic aux attentes. Un délai volontaire peut produire une vraie absence de réponse de la fenêtre sans prouver un plantage.

| Scénario simulé | Résultat attendu avec le réglage par défaut |
| --- | --- |
| Une opération dure 45 secondes et la fenêtre continue de répondre | Aucune alerte |
| La fenêtre répond à nouveau avant 30 secondes | Aucun blocage enregistré |
| La même fenêtre reste sans réponse pendant au moins 30 secondes puis répond | Un seul blocage au premier contrôle qui atteint le seuil, suivi d’une reprise |
| La fenêtre disparaît pendant que le processus continue | Aucune reprise inventée |
| Une fermeture ordinaire sans erreur Windows | Aucun plantage déduit |
| Deux signalements Windows concordants puis un nouveau plantage distinct | Deux incidents au total |
| Le journal Windows devient indisponible | Indiquer que l’observation est incomplète |

Pour chaque scénario, consigner le résultat attendu, le résultat observé et la méthode utilisée. Séparer les fausses alertes, les incidents manqués, les doublons et les cas non vérifiables. Un test impossible à exécuter reste marqué « non testé ».

## Où réaliser les essais ?

1. **Dès la 2.2, sur données fictives.** Étendre les tests de `Verification.cs` dans un dossier temporaire. Réutiliser les scénarios déjà couverts. Aucun blocage réel sur le poste de travail.
2. **GitHub Actions, quand le mainteneur sera prêt.** Commencer par la compilation et les tests sans interface. Vérifier ensuite séparément les fenêtres, le journal Windows et le contexte de session. Si un programme témoin est utile, le réserver à un environnement isolé, avec une durée bornée et un arrêt de secours. Seul le banc de test connaît le scénario attendu.
3. **VM Windows locale, uniquement en cas de besoin démontré.** Identifier le test important qui manque sur GitHub et la raison précise. Évaluer alors une machine restaurable sans dossiers personnels partagés, après accord du mainteneur.

## Interface et distribution

L’onglet **Conseils et diagnostics** permet déjà de comprendre un incident et d’examiner les indices techniques. Pour les versions suivantes, garder cette lecture commune. Une infobulle peut détailler une commande ou afficher un libellé tronqué. Les avertissements importants doivent rester visibles au clavier comme à la souris.

Le choix du format pour la 3.0 reste ouvert. Deux parcours sont à comparer lors des essais de la 2.9.

| Format envisagé | Premier lancement | Mise à jour et retrait à tester |
| --- | --- | --- |
| ZIP portable | Extraire le programme et le guide dans un dossier personnel accessible en écriture, puis lancer l’exécutable. | Remplacer le programme et le guide en préservant les données. Indiquer quoi sauvegarder avant de retirer le dossier. |
| Installateur par utilisateur | Guider la mise en place du programme et proposer un raccourci. | Préserver les données existantes à la mise à jour et proposer leur conservation lors de la désinstallation. |

La 2.1 enregistre ses données dans le dossier du programme. Une distribution portable devrait contenir uniquement un programme neuf et son guide. Le ZIP des sources GitHub demande encore une compilation.

## Règles à conserver

- Surveillance facultative des logiciels, traitement local, aucune télémétrie. Les essais distants utilisent uniquement des données fictives.
- Respect des lecteurs exclus et des confirmations existantes. Aucune nouvelle fermeture automatique prévue.
- Les données de session et les historiques persistants ont des durées différentes. Le bilan doit indiquer cette limite.
- À chaque version, examiner les résultats et les retours avant de maintenir, déplacer ou retirer le jalon suivant. Une anomalie qui menace les données ou la stabilité passe avant une nouvelle fonctionnalité.
