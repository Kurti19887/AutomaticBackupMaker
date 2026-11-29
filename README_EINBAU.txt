AUTOMATIC BACKUP MAKER – EINHEITLICHES SETUP

Ab Version 5.5.55.0 gibt es genau eine Installationsdatei:
AutomaticBackupMaker_Setup.exe

Diese eine EXE dient sowohl zur Erstinstallation als auch für alle späteren Updates.
Auf dem Update-Server liegt ausschließlich diese EXE. Es werden keine losen DLLs,
Resources-Ordner oder JSON-Dateien veröffentlicht.

Visual-Studio-Ablauf (wie vereinbart: Debug / Any CPU):
1. Gesamte Projektmappe neu erstellen.
2. Das Projekt AutomaticBackupMaker.SetupBuilder erzeugt automatisch
   bin\Debug\Installer\AutomaticBackupMaker_Setup.exe.
3. Ausschließlich diese Setup-EXE vom Arbeits-PC auf den vorhandenen Update-Server kopieren.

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
