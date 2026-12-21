# Security

English · [Français](#sécurité)

Please do not open a public issue for a vulnerability. Go to the **Security** tab of the repository, choose **Report a
vulnerability**, and give your Windows version, the steps and what you observed. Fixes go into the latest release only.

Design promises the following. If you see it do otherwise, report it the same way:

- it never asks for administrator rights or installs a service or a scheduled task, and starts at sign-in only if you tick the box;
- it never injects code into another program, writes to its memory or hooks the keyboard;
- it has no telemetry and contacts only Open-Meteo, for the weather, with coordinates rounded to a hundredth of a degree.

Settings, pins, reminders, screen time, how often you launch each app, the last position used for the weather and the log are in
the `donnees` folder. The log names apps, devices, tracks and files, and its paths usually contain your Windows user name. Read it before you share it.

---

# Sécurité

[English](#security) · Français

N'ouvrez pas de ticket public pour une faille. Dans l'onglet **Security** du dépôt, choisissez **Report a vulnerability**, et
donnez votre version de Windows, les étapes et ce que vous avez constaté. Seule la dernière version reçoit des correctifs.

Design s'engage sur les points suivants. S'il s'en écarte, signalez-le de la même façon :

- il ne demande jamais les droits d'administrateur, n'installe ni service ni tâche planifiée, et ne se lance à l'ouverture
  de session que si vous cochez la case ;
- il n'injecte pas de code dans un autre programme, n'écrit pas dans sa mémoire et n'intercepte pas le clavier ;
- il n'a pas de télémétrie et ne contacte qu'Open-Meteo, pour la météo, avec des coordonnées arrondies au centième de degré.

Les réglages, les épingles, les rappels, le temps d'écran, le nombre de lancements de chaque application, la dernière position utilisée pour la météo et le journal sont dans le
dossier `donnees`. Le journal nomme des applications, des appareils, des morceaux et des fichiers, et ses chemins contiennent en
général votre nom de session. Relisez-le avant de le partager.
