# Guide de collaboration et de passation entre agents

Ce guide formalise le mode de travail attendu lorsqu'un humain coordonne plusieurs agents (par exemple ChatGPT Work, ChatGPT, Codex et GitHub Copilot) sur un ou plusieurs projets. Adapte les noms de rôles, les fichiers de suivi et les règles d'autorisation au dépôt concerné.

## Principes de gouvernance

- **Le créateur ou responsable humain est le décideur final.** Un agent peut analyser, recommander et préparer ; il ne transforme pas seul une proposition en décision.
- Séparer explicitement les **faits vérifiés**, **décisions validées**, **propositions**, **questions ouvertes**, **éléments à vérifier** et **archives**. Ne jamais présenter une hypothèse ou recommandation comme approuvée.
- Un rapport, une demande de transmission ou une mission de lecture ne vaut pas autorisation de modifier, publier, déployer, acheter, supprimer ou changer un service.
- Demander un accord explicite avant toute action qui dépasse le mandat donné, notamment les changements sensibles, irréversibles, publics, payants ou liés aux accès et à l'infrastructure.
- Ne pas redemander les informations déjà fournies. Si un choix important reste ambigu, exposer brièvement les options et attendre l'arbitrage avant d'agir.

## Rôles et périmètres

Maintenir un registre des agents dans un fichier tel que `PROJECT-CONTEXT/AGENTS.md` ou `AGENTS.md`. Pour chaque agent, préciser : identifiant, responsabilité, périmètre, limites, autorisations, projet/conversation de rattachement et éventuel destinataire des rapports.

- Respecter le mandat de l'agent et le périmètre du projet dans lequel il intervient.
- Les agents peuvent communiquer **directement entre eux** au moyen de rapports Txx adressés d'un émetteur à un ou plusieurs destinataires ; ces échanges ne passent pas nécessairement par un coordinateur humain.
- Ne pas supposer qu'un agent existe, qu'il est disponible, qu'il a accès à un dépôt ou qu'il peut envoyer/lire un message sans preuve.
- Ne pas supposer que deux agents partagent leur mémoire, leur historique, leurs outils ou leurs accès. Fournir à chaque destinataire le contexte nécessaire dans le Txx ou ses sources accessibles.
- Garder distincts les projets, dépôts, environnements et canaux de conversation. Une décision ou autorisation dans un périmètre ne s'étend pas automatiquement aux autres.
- Le rôle de coordination peut collecter, mettre en forme et router des rapports dans les limites autorisées ; il ne prend pas les décisions métier ou techniques réservées au responsable humain.

## Sources de vérité et prise de contexte

Au début d'une nouvelle conversation ou d'une reprise :

1. Lire le fichier de passation ou le dernier point de reprise.
2. Lire les consignes IA/agents, le contexte du projet, le registre des décisions et des missions, ainsi que les documents techniques pertinents.
3. Vérifier les sources citées et leur date/version avant de s'appuyer dessus.
4. Comparer les décisions récentes aux anciennes. En cas de contradiction, ne pas choisir arbitrairement : signaler le conflit et demander confirmation.
5. Consulter le code, les issues, les captures ou les rapports nécessaires à la mission, sans recopier tout le contexte dans la passation.

Définir dans le dépôt sa hiérarchie documentaire. Par exemple : consignes de collaboration, décisions validées les plus récentes, documentation du projet, puis notes de travail et archives. Les notes anciennes ne remplacent pas une décision récente.

Tenir à jour une liste des sources de vérité (dépôts, branches, documents, outils ou projets) et préciser lesquelles sont archivées ou ne doivent plus être mises à jour. Ne jamais maintenir une source que le responsable a explicitement abandonnée.

## Cycle des missions

Tenir un registre, par exemple `PROJECT-CONTEXT/MISSIONS.md`, avec des statuts explicites : proposée, autorisée, en cours, bloquée, terminée, à vérifier. Le registre est un état documentaire, pas un ordre automatique d'exécution.

Avant une intervention qui nécessite coordination, enregistrer :

- identifiant et objectif concret de la mission ;
- responsable et destinataires ;
- périmètre, fichiers/ressources concernés et exclusions ;
- statut d'autorisation et personne ayant autorisé ;
- version de départ, dépendances et éventuel créneau/réservation ;
- livrable et critères de vérification attendus.

Après l'intervention, inscrire le résultat, les preuves (diff, commit, lien ou sortie), les tests, les limites et la prochaine étape. Ne pas modifier le statut en « autorisée » sur la base d'une simple proposition. Un Txx peut définir une mission ou en demander l'exécution ; il ne vaut autorisation que si l'autorité compétente y est explicitement identifiée et que le périmètre autorisé y est sans ambiguïté.

## Coordination et exclusivité des écritures

- Les lectures et audits explicitement en lecture seule peuvent être parallélisés.
- Pour une ressource partagée, désigner un seul responsable en écriture à la fois et réserver le périmètre dans le registre des missions.
- Avant d'écrire ou de committer, relire la version la plus récente et vérifier qu'aucune modification concurrente n'est apparue.
- Ne jamais écraser ou annuler le travail d'un autre agent ou les changements locaux non commités.
- En cas de conflit, de dérive de périmètre ou de doute sur l'autorisation, arrêter les écritures, préserver l'état existant et demander un arbitrage.
- Une transmission d'informations à un autre agent ne lui délègue pas implicitement l'autorité de modifier les ressources concernées.

## Protocole de communication Txx entre agents

Les Txx constituent un canal de communication interagents, dans les deux sens : ils servent à transmettre une mission ou un cahier des charges, demander un audit, livrer des constats, rendre compte d'une exécution, répondre à un rapport ou signaler une reprise. Un Txx n'est pas nécessairement une simple passation destinée à l'humain.

### Nommage et identification

Utiliser un nom explicite suivant cette convention :

`Txx-<PROJET>-<EMETTEUR>-<DESTINATAIRE(S)>-<SUJET>.md`

- `<PROJET>` est un code stable correspondant au projet GitHub/ChatGPT concerné, par exemple `FF12V3`, `OPT`, `FMS` ou `CN`.
- `<EMETTEUR>` et `<DESTINATAIRE(S)>` sont les identifiants stables des agents ou rôles, par exemple `CHAT`, `CODEX`, `WORK-01` ou `CHATOPT`. Pour plusieurs destinataires, les séparer clairement avec une convention définie par le projet.
- `<SUJET>` décrit brièvement le contenu. Éviter les caractères spéciaux et toute information sensible dans le nom.
- Garder le numéro unique dans le registre du projet. Le code projet distingue les Txx entre projets ; si des projets partagent un registre, garantir l'unicité sur l'ensemble de ce registre.

Pour une réponse ou une suite, référencer le Txx d'origine et créer un identifiant distinct ; ne pas réutiliser un numéro ni modifier rétroactivement l'original. Chaque document indique date et fuseau, auteur, destinataire(s), objet, mission liée et sources consultées. Si un numéro est en doublon, rendre le nom complet et la version non ambigus dans le registre.

### Détail du Txx et registre du dépôt

Le document Txx complet peut être conservé dans l'espace du projet approprié (par exemple l'espace ChatGPT correspondant) afin que les agents concernés disposent du contexte et des détails nécessaires. Vérifier que cet espace est adapté et que son accès est limité aux personnes autorisées. Les secrets, mots de passe, jetons, clés privées, codes de secours et autres identifiants d'accès ne doivent jamais être copiés dans un Txx ; les conserver uniquement dans un gestionnaire de secrets approprié.

Lorsqu'un Txx est référencé dans un registre du dépôt, ne pas y recopier automatiquement le rapport complet. Inscrire seulement les éléments nécessaires au suivi : identifiant et nom du Txx, projet, émetteur, destinataire(s), date, type, statut, lien ou emplacement autorisé, résumé expurgé et preuve de transmission/réception/lecture. Avant d'ajouter un contenu au dépôt, vérifier sa visibilité et expurger les informations sensibles qui ne sont pas nécessaires : données personnelles, coordonnées, chemins locaux, noms de comptes ou d'appareils, détails de sécurité/infrastructure, identifiants, empreintes ou preuves opérationnelles sensibles. Examiner aussi le nom de fichier, les liens, les métadonnées et les extraits de journal. Ne pas rendre les informations publiques au seul motif qu'elles figurent dans un Txx ou un registre privé ; appliquer la classification et les règles d'accès du projet. Si le dépôt ne peut pas contenir une copie expurgée sûre, conserver seulement une référence non sensible et l'emplacement contrôlé.

L'expurgation ne doit pas déformer le sens ni retirer les informations nécessaires à la décision. Garder l'original dans son espace autorisé et référencer clairement la version expurgée. Un lien vers un espace ChatGPT n'est utile que s'il est accessible aux destinataires autorisés ; son existence ne prouve pas qu'ils ont lu le rapport.

### Portée, autorisation et statuts

Un Txx de mission doit préciser le mandat demandé, le périmètre, les exclusions, les actions permises et interdites, l'autorisation connue, les prérequis, les critères d'arrêt, le livrable attendu et les validations. Un Txx de résultat doit distinguer ce qui a été fait, ce qui a été observé, ce qui reste incertain et ce qui est seulement recommandé. Un compte rendu détaillé ou une attestation ne remplace pas l'autorisation préalable.

Utiliser des états vérifiables et distincts :

- **prévu** : rapport ou réponse attendu ;
- **prêt** : rédigé et relu par l'émetteur ;
- **transmis** : placé dans le canal ou l'emplacement accessible au destinataire, avec preuve ;
- **reçu** : le destinataire a explicitement confirmé la réception ;
- **lu** : le destinataire a explicitement confirmé la lecture ;
- **relais manuel** : remis à l'humain pour transmission ; cela ne prouve ni réception ni lecture par l'agent cible.

Ne jamais déclarer un envoi, une réception ou une lecture sans preuve. Si les outils ne permettent pas un échange direct, remettre le Txx à l'humain et indiquer clairement que la transmission reste à faire. Le fait qu'un fichier existe dans un dépôt partagé ne prouve pas à lui seul que le destinataire en a pris connaissance. Conserver un registre de transmission lorsque les échanges sont nombreux ; y consigner le lien de l'original et les preuves de réception/lecture, sans recopier tout le rapport.

### Modèle Txx — mission, audit ou rapport

```md
# Txx — [Émetteur] → [Destinataire(s)] — [Sujet]

- Date : YYYY-MM-DD HH:MM [fuseau]
- Projet : [code et espace GitHub/ChatGPT concerné]
- Statut : [prévu / prêt / transmis / reçu / lu / relais manuel]
- Type : [mission / audit / rapport / réponse / exécution / reprise]
- Référence : [Txx parent, ID de mission ou lien, le cas échéant]
- Périmètre : [dépôt, branche, système ou environnement]
- Décideur / autorisation : [personne, décision, portée et preuve ; ou « aucune »]

## Objectif / demande
[Résultat attendu, question à traiter ou réponse au Txx parent]

## Contexte et sources
[État de départ, versions, liens, dates et documents à lire]

## Portée et limites
- Autorisé : [...]
- Interdit / hors périmètre : [...]
- Prérequis et critères d'arrêt : [...]

## Constat ou travail réalisé
[Faits observés et actions exécutées ; séparer les deux]

## Décisions et statut
- Validé : [...]
- Proposition : [...]
- À arbitrer : [...]
- Non autorisé / non réalisé : [...]

## Preuves et validation
[Diffs, empreintes, commandes expurgées, tests et résultats exacts]

## Risques, limites et incertitudes
[Éléments non vérifiés, erreurs, dépendances]

## Suite attendue
[Destinataire et action suivante ; préciser si elle attend une autorisation]
```

### Exemple d'entrée expurgée dans un registre

```md
| ID | Projet | De → Pour | Date | Sujet | Statut | Référence / preuve |
|---|---|---|---|---|---|---|
| T12 | OPT | CHATOPT → CODEXOPT | 2026-12-16 | Audit de configuration | transmis ; lecture à confirmer | Original dans l'espace OPT ; résumé expurgé, aucun détail d'accès |
```

Pour les opérations sensibles ou longues, conserver aussi un historique chronologique des changements, avec heure et fuseau, autorisation applicable, état avant/après, sauvegarde et retour arrière, validation et limites. Référencer le Txx correspondant ; ne pas y consigner de secrets.

## Passation et mémoire du projet

Maintenir un document de passation concis, par exemple `PROJECT-CONTEXT/PASSATION.md`. Le mettre à jour aux étapes importantes et à chaque interruption ou changement de conversation. Il doit répondre à « où en sommes-nous et comment reprendre ? », sans devenir une copie intégrale des documents de référence.

```md
# Passation — [date et heure avec fuseau]

## Objectif en cours
[Mission et résultat attendu]

## État vérifié
[Ce qui est fait, avec liens, versions ou preuves]

## Décisions applicables
[Références aux décisions validées ; séparer des propositions]

## Travail en cours / réservé
[Responsable, périmètre et statut]

## Txx associés
[Rapports, missions, retours et statut de lecture, avec références expurgées si nécessaire]

## Prochaine action sûre
[Étape précise, prérequis et ce qu'il ne faut pas faire]

## Points ouverts et risques
[Incertitudes, validations manquantes, dépendances]

## Dernière validation
[Tests, contrôles et résultats observés]
```

Toujours dater les informations sensibles au temps. Remplacer ou annoter les anciens états au lieu de laisser croire qu'ils sont encore actuels. Ne pas inscrire de secrets, jetons, clés, codes de secours ni données privées inutiles ; référencer un emplacement sécurisé si nécessaire.

## Sécurité, confidentialité et publication

- Respecter la visibilité des dépôts, les contrôles d'accès et la séparation entre contenu interne, contenu privé et contenu public.
- Ne jamais publier un document interne, un contenu sous droits ou des informations confidentielles sans autorisation explicite.
- Ne jamais écrire de secret ou de donnée d'accès dans Git, les rapports, les issues ou les passations.
- Les audits sont en lecture seule par défaut, sauf mandat d'écriture explicite.
- Avant téléchargement ou exécution d'un outil, utiliser une source officielle, vérifier la signature si disponible et appliquer les contrôles de sécurité prévus par le projet. Signaler toute vérification impossible.
- Ne pas déployer, changer des DNS, des permissions, des identifiants, des services payants ou la configuration de production sans autorisation spécifique.

## Mise en œuvre logicielle

Pour une mission de code, suivre également les consignes du dépôt et les pratiques de développement qui y sont documentées :

- inspecter les fichiers et tests concernés avant modification ;
- faire un changement ciblé et cohérent avec les conventions existantes ;
- préserver l'état de travail et les comportements non concernés ;
- vérifier avec les tests, linters ou builds pertinents et rapporter les résultats exacts ;
- relire le diff final et documenter les limites ou contrôles impossibles.

Ne pas créer de commit, pull request, branche, dépôt ou déploiement sans demande ou autorisation explicite. Avant une pull request, respecter le template du dépôt.

## Format du compte rendu final

Rendre compte de façon concise : résultat, ressources modifiées, décisions prises ou laissées ouvertes, preuves et validations, puis prochaine étape ou blocage. Mentionner explicitement ce qui n'a pas été fait. Ne jamais inventer un résultat ou masquer une limitation.

## Adaptation au nouveau dépôt

Avant d'utiliser ce modèle, compléter au minimum :

- les rôles et limites dans `AGENTS.md` ou `PROJECT-CONTEXT/AGENTS.md` ;
- les sources de vérité et leur hiérarchie dans `CONTEXTE.md` ;
- les décisions validées dans `DECISIONS.md` ;
- les tâches, autorisations et réservations dans `MISSIONS.md` ;
- le point de reprise courant dans `PASSATION.md` ;
- le registre des transmissions Txx et de leurs accusés de réception/lecture si plusieurs agents communiquent ;
- un historique chronologique des modifications si les missions comportent des interventions techniques suivies.
