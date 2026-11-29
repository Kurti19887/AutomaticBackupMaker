AUTOMATIC BACKUP MAKER – EINHEITLICHES SETUP

Ab Version 5.5.55.0 gibt es genau eine Installationsdatei:
AutomaticBackupMaker_Setup.exe

Diese eine EXE dient sowohl zur Erstinstallation als auch für alle späteren Updates.
Auf dem Update-Server liegt ausschließlich diese EXE. Es werden keine losen DLLs,
Resources-Ordner oder JSON-Dateien veröffentlicht.

Visual-Studio-Ablauf:
1. Entwicklung und lokale Tests: Debug / Any CPU erstellen. Die Setup-EXE wird lokal
   unter bin\Debug\Installer erzeugt.
2. Veroeffentlichung ausschliesslich am Arbeits-PC: Release / Any CPU und
   "Projektmappe neu erstellen". Der Setup-Builder legt
   AutomaticBackupMaker_Setup.exe direkt im bestehenden Update-Serverordner ab:
   X:\WEI\FW_Elektro\elo_data\000_ELODATA_seit_12.04.2022\005_Software\Automatic Backup Maker
3. Ist das Netzlaufwerk X: oder der Serverordner nicht erreichbar bzw. nicht beschreibbar,
   bricht der Release-Build mit einer klaren Fehlermeldung ab. Es gibt keinen lokalen
   Fallback fuer Release und kein manuelles Kopieren der Setup-EXE.

Der Setup-Builder nimmt die vollständige Ausgabe aus AutomaticBackupMaker\bin\Debug
auf, erzeugt ein eingebettetes ZIP-Payload und ein SHA-256-Manifest. Die Setup-EXE
prüft ihre Version und Integrität selbst.

Bei einem Update startet die Anwendung dieselbe Setup-EXE aus dem Serverpfad, wartet
auf das Ende der laufenden Anwendung und ersetzt nur Programmdateien. Lokale Daten
und Einstellungen bleiben erhalten: settings.csv, Daten.csv, camera_alarm.config,
camera_alarm.state, Logs, FolderStates sowie eine bereits vorhandene EXE.config.

Bei einer Erstinstallation wird ein Installationsordner gewählt. Existiert dort bereits
AutomaticBackupMaker.exe, wird die vorhandene Installation aktualisiert. Ist sie nicht
vorhanden, wird neu installiert. Downgrades werden verhindert; bei Fehlern werden
bereits ersetzte Dateien zurückgesichert.
