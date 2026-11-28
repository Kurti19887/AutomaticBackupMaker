AUTOMATIC BACKUP MAKER - INDUSTRIAL SLATE UI

Stil: Weiss, hellgrau, schiefergrau. Keine gruenen Akzentbuttons und keine blaue Grid-Auswahl.

Einbau:
1. Vollstaendige Sicherung des Projekts erstellen.
2. Gleichnamige .vb-Dateien im Hauptprojekt ersetzen.
3. IndustrialTheme.vb als vorhandenes Element zum Hauptprojekt hinzufuegen.
4. Resources\Unbenannt.png unveraendert beibehalten.
5. Projektmappe neu erstellen und unter Win7 / Win11 pruefen.

Mail:
- Testmail wird ausschliesslich durch ButtonTestMail.Click ausgelost.
- Die Erfolgsmeldung erscheint erst nach smtp.Send(mail).
- Es wurde kein automatischer Testmail-Aufruf in den vorliegenden Dateien gefunden.
- Die DailyMail ist ein anderer Versandweg und bleibt zeitgesteuert aktiv.
- Falls beim Start weiter eine Mail kommt, Betreff und Zeitstempel pruefen.

Fenster:
- Keine System-Minimieren-/Maximieren-Buttons auf Form1.
- Der vorhandene eigene Minimize-Button bleibt.

Wichtig: Noch nicht in Visual Studio kompiliert oder unter Windows 7 getestet.


INTEGRIERTER UPDATER – VERSION 5.5.12.0

- Der Update-Ablauf ist Bestandteil der AutomaticBackupMaker.exe. Eine separate AutomaticBackupUpdater.exe wird ab Version 5.5.12.0 nicht mehr benötigt.
- Der konfigurierte Updatepfad bleibt der Pfad zur AutomaticBackupMaker.exe im Netzwerk-Release-Ordner.
- Im selben Ordner müssen die zum Release gehörenden DLL-Dateien, Help.txt und Resources vorhanden sein.
- Vor dem Verteilen in Visual Studio die Konfiguration Release neu erstellen. Die bereitgestellte Projekt-ZIP enthält keinen alten, vorkompilierten 5.5.11-Build.
- Beim einmaligen Upgrade von 5.5.11 auf 5.5.12 kann der bisherige lokale Updater der Installation verwendet werden. Ab 5.5.12 übernimmt die Anwendung alle folgenden Updates selbst.
- Lokale Einstellungen und Nutzdaten (settings.csv, Daten.csv, camera_alarm.config, camera_alarm.state, Logs, FolderStates) werden vom integrierten Update nicht überschrieben.
