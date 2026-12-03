# Sea Wolf Reborn : guide d'installation pour jouer

Ce guide explique comment installer et lancer Sea Wolf Reborn, puis comment jouer. Deux façons de jouer existent :

- **Avec un casque Meta Quest 3** : on installe le fichier `SeaWolf-Quest3.apk` sur le casque. C'est l'expérience complète (réalité mixte ou virtuelle, périscope, Sea Wolf Hunt à 360 degrés).
- **Sans casque, sur un PC Windows** : on lance l'exécutable `Sea Wolf Classic.exe`. Le jeu s'affiche à l'écran et se joue au clavier, à la souris ou à la manette.

L'hôte vocal (l'assistant à qui on parle dans le jeu) est **optionnel**. Tous les jeux fonctionnent sans lui. Pour l'installer sur un PC, voir le guide `GUIDE_INSTALLATION_PIXELPILOT.md`.

---

## 1. Ce qu'il faut

| Pour jouer avec le casque | Pour jouer sans casque |
| --- | --- |
| Un Meta Quest 3 chargé, associé à un compte Meta | Un PC Windows 10 ou 11 (64 bits) avec une carte graphique récente |
| Le fichier `SeaWolf-Quest3.apk` | Le dossier du jeu qui contient `Sea Wolf Classic.exe` |
| Un ordinateur (Windows, macOS ou Linux) et un câble USB-C pour transférer l'APK | Un clavier et une souris, ou une manette (Xbox ou compatible) |
| Un téléphone avec l'application Meta Horizon (pour activer le mode développeur) | |
| Optionnel : un PC avec l'hôte vocal sur le même réseau Wi-Fi | Optionnel : l'hôte vocal installé sur le même PC |

---

## 2. Installer sur le Meta Quest 3

L'APK n'est pas distribué par la boutique Meta. On l'installe donc « à côté » de la boutique (sideloading), ce qui demande le mode développeur du casque.

### 2.1 Activer le mode développeur (une seule fois)

1. Sur [developers.meta.com](https://developers.meta.com/horizon/), connectez-vous avec le compte Meta du casque et créez une organisation de développeur (c'est gratuit). Meta l'exige pour activer le mode développeur.
2. Ouvrez l'application **Meta Horizon** sur le téléphone associé au casque.
3. Allez dans **Appareils**, choisissez votre Quest 3, puis **Paramètres du casque** > **Mode développeur**, et activez-le.
4. Redémarrez le casque.

### 2.2 Copier l'APK sur le casque

Choisissez **une** des méthodes suivantes.

**Méthode A : Meta Quest Developer Hub (la plus simple)**

1. Installez [Meta Quest Developer Hub](https://developers.meta.com/horizon/downloads/package/oculus-developer-hub-win/) sur l'ordinateur.
2. Branchez le casque avec le câble USB-C. Dans le casque, acceptez **Autoriser le débogage USB** (cochez « Toujours autoriser depuis cet ordinateur »).
3. Dans Developer Hub, glissez le fichier `SeaWolf-Quest3.apk` sur la fenêtre de l'appareil. L'installation prend environ une minute.

**Méthode B : SideQuest**

1. Installez [SideQuest](https://sidequestvr.com/setup-howto) (version « Advanced Installer »).
2. Branchez le casque et acceptez le débogage USB dans le casque. Le voyant en haut à gauche de SideQuest doit devenir vert.
3. Cliquez sur l'icône **Install APK file from folder** et choisissez `SeaWolf-Quest3.apk`.

**Méthode C : ligne de commande (adb)**

Si les outils Android (`adb`) sont installés :

```powershell
adb devices                         # le casque doit apparaître avec l'état « device »
adb install -r SeaWolf-Quest3.apk   # -r remplace une version déjà installée
```

### 2.3 Lancer le jeu

1. Débranchez le câble.
2. Dans le casque, ouvrez la **Bibliothèque d'applications**, puis le filtre **Sources inconnues** (en haut à droite de la liste).
3. Lancez **Sea Wolf Classic** (c'est le nom de l'application installée).
4. Au premier lancement, acceptez les autorisations :
   - **Microphone** : nécessaire pour parler à l'hôte vocal. Si vous refusez, le jeu fonctionne mais l'hôte ne vous entendra pas.
   - **Données spatiales** (si elle est demandée) : nécessaire pour poser la borne dans votre pièce en réalité mixte.

### 2.4 Mettre à jour ou désinstaller

- **Mise à jour** : réinstallez simplement le nouvel APK avec la même méthode (avec adb, gardez l'option `-r`). Les réglages et les classements sont conservés.
- **Désinstallation** : dans la Bibliothèque, filtre **Sources inconnues**, ouvrez le menu « ... » de Sea Wolf Classic, puis **Désinstaller**. Les classements et les réglages sont alors effacés.

---

## 3. Installer sur un PC sans casque

1. Copiez le dossier du jeu à l'endroit de votre choix (par exemple `C:\Jeux\SeaWolf`). S'il est livré en `.zip`, faites clic droit > **Extraire tout**. Ne lancez pas le jeu depuis l'intérieur du `.zip`.
2. Double-cliquez sur `Sea Wolf Classic.exe`. Gardez le fichier `.exe` dans son dossier : il a besoin des dossiers et fichiers qui l'accompagnent.
3. Si Windows affiche « Windows a protégé votre ordinateur », cliquez sur **Informations complémentaires**, puis **Exécuter quand même**. L'exécutable n'est pas signé numériquement, c'est normal.
4. Si le pare-feu Windows demande l'accès au réseau, autorisez-le pour les **réseaux privés**. C'est utile seulement pour l'hôte vocal.

Sans casque, le jeu détecte automatiquement l'absence de casque :

- dans la salle d'arcade et le périscope, la tête est simulée au clavier et à la souris ;
- Classic, Reborn et Escape s'affichent en plein écran ;
- **Sea Wolf Hunt est conçu pour les manettes du Quest** (visée avec les deux mains). Sur PC, son expérience est limitée.

Pour quitter, utilisez **Échap** pour revenir en arrière jusqu'au choix de l'expérience, puis fermez la fenêtre (Alt+F4).

---

## 4. Premiers pas dans le jeu

### 4.1 Choisir l'expérience

Au lancement, le jeu demande de choisir :

- **Réalité mixte** : vous voyez votre pièce à travers le casque. La borne apparaît devant vous. Posez-la sur un espace libre avec **A**, et faites-la tourner avec le **joystick droit**.
- **Réalité virtuelle** : vous êtes dans une salle d'arcade virtuelle. Déplacez-vous avec le **joystick gauche** jusqu'à la borne.

Joystick gauche ou droite pour choisir, **A** pour valider.

### 4.2 Entrer dans la borne

Approchez-vous de la borne et **regardez dans l'oculaire du périscope**, ou appuyez simplement sur **A** une fois la borne en place. La vue se cale sur l'oculaire, l'écran passe au noir, puis le menu des jeux s'ouvre dans le périscope.

Si vous recentrez la vue du casque en réalité mixte, la borne est à reposer. **Y** ramène au choix de l'expérience.

### 4.3 Le menu des jeux

- **Joystick gauche ou droite** : passer d'un jeu à l'autre. Chaque carte affiche une description, les contrôles et le record.
- **Gâchette** ou **A** : lancer le jeu sélectionné.
- La carte **Paramètres** permet de régler :
  - le volume général ;
  - le volume de la musique ;
  - la langue (français ou anglais) ;
  - l'**agent vocal** (adresse du PC qui fait tourner l'hôte vocal, voir la section 6).
- **B**, **Y** ou **Menu** : revenir en arrière.

### 4.4 Quitter une partie

Appuyez sur **B** (manette droite), **Y** ou **Menu** (manette gauche). Si une partie est en cours, le jeu se met en pause et demande une confirmation, car le score de la partie ne sera pas enregistré. **Oui** ramène au menu des jeux, **Non** reprend la partie.

Depuis le menu des jeux, **B** ou **Y** ramène à la borne, puis au choix de l'expérience.

---

## 5. Les contrôles

### 5.1 Commandes générales

| Action | Manettes Quest 3 | Clavier et souris (PC) | Manette (PC) |
| --- | --- | --- | --- |
| Choisir dans un menu | Joystick gauche ou droit | Flèches, ou A / D (Q / D en AZERTY) | Stick gauche ou croix |
| Valider | Gâchette, A ou X | Entrée ou Espace | Bouton A (Sud) |
| Retour / quitter | B, Y ou Menu | Échap (Retour arrière dans le choix de l'expérience) | B (Est) ou Start |
| Se déplacer dans la salle (RV) | Joystick gauche | Z Q S D / W A S D | Stick gauche |
| Regarder autour | Tourner la tête | Clic droit maintenu + souris | |
| Poser la borne (RM) | A | Entrée ou Espace | Bouton A |
| Tourner la borne (RM) | Joystick droit | Touches `,` et `;` | Stick droit |
| **Parler à l'hôte vocal** | **Maintenir la poignée droite** (grip) | **Maintenir M** | |

La poignée droite est réservée au micro : aucun jeu ne l'utilise.

### 5.2 Contrôles de chaque jeu

| Jeu | But | Contrôles |
| --- | --- | --- |
| **Sea Wolf Classic** | Recréation du Sea Wolf de 1976 : couler un maximum de navires en 60 secondes. | Visez en **tournant la tête** (le viseur suit le regard). Tirez avec **l'une ou l'autre gâchette** (Espace sur PC). Le chargeur de 4 torpilles se recharge seul. Les mines arrêtent les torpilles. À 1000 points, on gagne 20 secondes. |
| **Sea Wolf Reborn** | Sea Wolf réimaginé en 3D, du jour à la nuit, avec 3 vies. | Visez avec la **tête**, tirez avec une **gâchette**. Détruisez les torpilles ennemies avant qu'elles vous touchent. Les tirs réussis à la suite multiplient les points. À 1800 points, on gagne 30 secondes. À l'écran de début ou de fin : **gâchette** pour le mode chronométré, **A** ou **X** pour le mode infini. |
| **Sea Wolf Escape** | Fuir un monstre marin en sous-marin en évitant les obstacles. | **Joystick** (gauche ou droit) pour aller à gauche ou à droite (flèches ou A / D sur PC). **Maintenir la gâchette gauche** pour plonger, la relâcher pour remonter (Flèche bas, S ou Ctrl gauche sur PC). **Gâchette droite** pour lancer une torpille qui détruit les planches et les mines (Espace sur PC). La première collision termine la partie. Le score, affiché à la fin, additionne la distance parcourue, les coquillages ramassés (25 points chacun) et les obstacles détruits à la torpille (100 points chacun). |
| **Sea Wolf Hunt** | Réalité virtuelle sous-marine à 360 degrés : pêcher des poissons et se défendre contre des sous-marins. | Visez avec les **manettes**. Main droite : le harpon (laser rouge), **gâchette droite** pour tirer. Main gauche : les torpilles (laser bleu), **gâchette gauche** pour tirer. Les torpilles détruisent les sous-marins et leurs torpilles. Le sonar en haut à droite montre les poissons en vert et les sous-marins en rouge. Baissez la tête pour voir le temps, le score et les vies. |

À la fin d'une partie, entrez vos **3 initiales** (joystick pour changer la lettre, gâchette pour valider) pour figurer au classement. Les classements et les records restent enregistrés dans l'appareil.

---

## 6. Utiliser l'hôte vocal (optionnel)

L'hôte vocal répond à vos questions sur les jeux et les contrôles. Il peut aussi lancer un jeu, revenir au menu, régler le volume ou la musique, et changer la langue. Il tourne sur un PC, de préférence équipé d'un GPU NVIDIA (voir `GUIDE_INSTALLATION_PIXELPILOT.md`).

### 6.1 Connecter le casque au PC de l'hôte vocal

1. Le casque et le PC doivent être sur le **même réseau Wi-Fi privé**. Évitez les réseaux « invités » ou publics, qui bloquent souvent les échanges entre appareils.
2. Demandez à la personne qui gère le PC son **adresse IPv4** (par exemple `192.168.1.50`).
3. Dans le jeu : menu des jeux > carte **Paramètres** > **Agent vocal**.
4. Choisissez **Quest vers laptop (LAN)**, entrez l'adresse IPv4 avec le pavé numérique, puis **Appliquer et connecter**.

L'adresse est enregistrée dans le casque : pas besoin de la retaper aux prochains lancements, tant que l'adresse du PC ne change pas.

**Sur un PC sans casque** où l'hôte vocal tourne aussi, choisissez plutôt **Même ordinateur** (aucune adresse à entrer).

### 6.2 Vérifier la connexion

En bas du menu des jeux :

- à droite, l'état de l'agent : **PRÉPARATION…** ou **RECONNEXION…** pendant la connexion, puis **CONNECTÉ** quand l'hôte est prêt ;
- à gauche, l'état du micro : **MICRO COUPÉ**, **MICRO ACTIF** pendant que vous parlez, ou **AUTORISER LE MICRO** si l'autorisation a été refusée.

Si l'hôte vocal n'est pas disponible, le jeu continue normalement et retente la connexion de lui-même.

### 6.3 Parler à l'hôte

**Maintenez la poignée droite** (ou **M** sur PC) pendant que vous parlez, puis relâchez. Une icône de micro apparaît en haut à droite de la vue pendant l'écoute. Quelques exemples :

- « Comment on joue à Sea Wolf Escape ? »
- « Quel jeu tu me conseilles ? »
- « Lance Sea Wolf Hunt. »
- « Baisse la musique. » / « Monte le son. »
- « Parle anglais. »

---

## 7. Dépannage

| Problème | Solution |
| --- | --- |
| Le jeu n'apparaît pas dans la bibliothèque du casque | Choisissez le filtre **Sources inconnues**. Si le jeu n'y est pas, l'installation a échoué : réinstallez l'APK et vérifiez que le mode développeur est actif. |
| Le casque n'est pas détecté par l'ordinateur | Utilisez un câble USB-C qui transmet les données, puis acceptez **Autoriser le débogage USB** dans le casque. |
| La borne ne se pose pas en réalité mixte | Acceptez l'autorisation **Données spatiales** et vérifiez que la pièce a été configurée dans les paramètres du casque (limites et espace). |
| L'agent reste sur **PRÉPARATION…** ou **RECONNEXION…** | Vérifiez que l'hôte vocal est démarré sur le PC, que l'adresse IPv4 entrée est la bonne, et que les deux appareils sont sur le même Wi-Fi privé. Le pare-feu du PC doit autoriser le casque (voir le guide PixelPilot). |
| **AUTORISER LE MICRO** est affiché | Autorisez le micro pour Sea Wolf Classic dans les paramètres du casque (Confidentialité > Autorisations des applications), puis relancez le jeu. |
| L'hôte n'entend rien | Maintenez bien la poignée **pendant toute** la phrase et relâchez-la à la fin. |
| Le son est trop fort ou trop faible | Réglez le volume général et celui de la musique dans la carte **Paramètres**, ou demandez-le à l'hôte vocal. |
| Sur PC, Windows bloque le lancement | **Informations complémentaires** > **Exécuter quand même**. Lancez le `.exe` depuis le dossier extrait, pas depuis le `.zip`. |
