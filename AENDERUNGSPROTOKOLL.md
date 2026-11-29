## Version 5.5.72.0 – Durchsuchbare PLC-Änderungshistorie (29.11.2026)

- PLC Change Intelligence zeigt die erkannten Änderungen an Bausteinen, Aktionen, Variablen und Strukturen für das ausgewählte Projekt. Die neuesten Sicherungen stehen oben.
- Die Historie vergleicht aufeinanderfolgende ZIPs derselben Quelle. Später rückgängig gemachte Änderungen bleiben sichtbar.
- Ein Doppelklick öffnet die beiden zugehörigen Sicherungen und wählt die betroffene Datei. Bei Bausteinen, Aktionen und Strukturen mit lesbarem Quelltext öffnet sich der Vorher-/Nachher-Vergleich.

## Version 5.5.71.0 – Kumulatives Update für PLC-Vergleich und Daily Mail (29.11.2026)

- Das gemeinsame Update enthält die Ressourcenzuordnung im TPY-Vergleich aus 5.5.69.0 und den Vergleich je ZIP in der Daily Mail aus 5.5.70.0.
- Die Dateien zum Ersetzen enthalten beide Änderungen und können ab Version 5.5.68.0 verwendet werden.

## Version 5.5.70.0 – PLC-Änderungen je ZIP-Sicherung in der Daily Mail (29.11.2026)

- Unter jeder PLC-Sicherung im Berichtszeitraum steht der Vergleich mit der unmittelbar vorherigen ZIP desselben Projekts und Quellpfads.
- Die erste ZIP im Zeitraum verwendet bei vorhandener Historie den letzten Stand vor dem Zeitraum. Ohne früheren Stand wird die ZIP als erste PLC-Sicherung angezeigt.
- Die Zeitraumübersicht bleibt im Abschnitt PLC Change Intelligence verfügbar.

## Version 5.5.69.0 – Ressourcenliste im PLC-Variablenvergleich (29.11.2026)

- Im TPY-Vergleich steht die Ressourcenliste bei globalen Variablen, wenn sie sich aus dem zugehörigen PRO-Projekt eindeutig ermitteln lässt.
- Bei entfernten Variablen verwendet der Vergleich die vorherige Sicherung. Bei Typänderungen wird jede Seite aus der jeweiligen Sicherung zugeordnet.
- Die Daily Mail übernimmt den Ressourcennamen bei erkannten Variablenänderungen.

## Version 5.5.68.0 – Eigener Abschnitt für neue PLC-Bausteine (29.11.2026)

- Der PRO-Vergleich zeigt neu hinzugefügte Bausteine unter „Neue Bausteine“ oberhalb der Codeänderungen, damit einzelne Einträge eindeutig zugeordnet sind.

## Version 5.5.67.0 – Gelöschte TwinCAT-Aktionen im PLC-Vergleich (29.11.2026)

- Der Vergleich ordnet Aktionen anhand des gespeicherten Projektbaums ihrem Baustein zu.
- Entfernte Aktionen erscheinen als einzelner Eintrag mit Baustein- und Aktionsnamen im PLC-Vergleich und in der Daily Mail.

## Version 5.5.66.0 – Vollständige Beschriftung der Speichern-Schaltfläche (29.11.2026)

- Die Projektverwaltung bemisst die grüne Schaltfläche nach der Beschriftung und der Schriftgröße. Beim Sprachwechsel wird der Platz neu berechnet.

## Version 5.5.65.0 – TwinCAT-Aktionen im PLC-Vergleich (29.11.2026)

- Hinzugefügte, entfernte und lesbar geänderte Aktionen erscheinen mit dem Namen ihres übergeordneten Bausteins im PLC-Vergleich und in der Daily Mail.
- Leere Aktionen werden anhand ihres gespeicherten Namens erkannt.

## Version 5.5.64.0 – Ein Fenster für PLC Change Intelligence (29.11.2026)

- Weitere Klicks bringen das vorhandene Fenster nach vorne. Die aktuelle Auswahl und das angezeigte Vergleichsergebnis bleiben erhalten.
- Nach dem Schließen kann das Fenster aus der Hauptmaske erneut geöffnet werden.

## Version 5.5.63.0 – PLC-Vergleich pro Berichtszeitraum (29.11.2026)

- Die Daily Mail vergleicht je SPS die letzte ZIP vor dem Berichtszeitraum mit der neuesten ZIP im Zeitraum und nennt beide Stände.
- Der Zeitraum beginnt am gespeicherten Ende des letzten erfolgreich versendeten Berichts. Ohne gespeicherten Versand verwendet die erste Mail die letzten 24 Stunden.
- Der PLC-Bericht verwendet die ZIP-Historie und kann sie auch nach einem Neustart auswerten.

## Version 5.5.62.0 – PLC-Vergleich ohne Fensteröffnung (29.11.2026)

- Automatische PLC-Vergleiche erfassen Änderungen für Historie und Daily Mail, ohne das Vergleichsfenster zu öffnen oder einen geöffneten Vergleich zu überschreiben.
- PLC Change Intelligence wird über die Schaltfläche in der Hauptmaske geöffnet.

## Version 5.5.61.0 – Update-Abbruch beim Beenden behoben (29.11.2026)

- Das Hauptfenster gibt die Unterfenster nach dem Schließvorgang frei. Dadurch bleibt die Fensterliste während des Beendens für das Update unverändert.
- Updatefehler werden mit der betroffenen Phase und dem vollständigen Fehlertext protokolliert.

## Version 5.5.60.0 – Daily-Mail-Terminfix (29.11.2026)

- Die Daily Mail prüft die Versandzeit unabhängig vom Backup-Intervall. Ohne Ereignisse wartet der Bericht auf die nächste Sicherung oder Fehlermeldung.
- Nach einem Versandfehler erfolgt ein neuer Versuch nach fünf Minuten. Der Versand verwendet den vollständigen konfigurierten Verteiler.
- Anwendung und Setup-Builder tragen die Version 5.5.60.0.

## Version 5.5.59.0 – PLC Change Intelligence (29.11.2026)

- Neues Modul „PLC Change Intelligence“ mit eigenem Einstieg in der Hauptnavigation.
- Nach jeder erfolgreich geprüften TwinCAT-2-Projektsicherung mit `.pro`- oder `.EXP`-Dateien wird automatisch ein Vergleich zur unmittelbar vorherigen erfolgreichen Sicherung desselben Projekts gestartet.
- Die erste erkannte Sicherung wird als Referenzbasis registriert; es wird noch kein Änderungsbericht vorgetäuscht.
- Alle ZIP-Dateien bleiben unverändert. Vergleichs-Metadaten werden separat im versteckten Unterordner `.PLCChangeIntelligence` des Sicherungsziels abgelegt.
- Alle Archivdateien werden über SHA-256 verglichen; neue, geänderte und gelöschte Dateien werden getrennt ausgewiesen.
- `.EXP`-Dateien erhalten einen zeilenweisen Textvergleich mit hinzugefügten und entfernten Zeilen. Sehr große Exporte werden speicherschonend über geänderte Bereiche zusammengefasst.
- `.pro`-Dateien werden als Binärdateien per SHA-256 auf Änderungen geprüft; eine nicht unterstützte Dekodierung der Binärstruktur findet nicht statt.
- Bereits vorhandene TwinCAT-Projekt-ZIPs werden beim Öffnen des Moduls erstmals indexiert und stehen danach ebenfalls für historische Vergleiche zur Verfügung.
- Historische Vergleiche zwischen zwei frei auswählbaren Sicherungen desselben Projekts sind im Modul möglich.
- Vorhandene ZIP-Sicherungen werden bei einem Dateinamenkonflikt nicht mehr gelöscht oder überschrieben; ein eindeutiger Zusatz wird vergeben.
- Die verbliebenen temporären Git-Synchronisationstestdateien `GIT_TEST.txt` und `BITTE_ENTFERNEN.txt` wurden aus dem Projekt entfernt.
- Fehler der Vergleichsanalyse machen eine bereits erfolgreich erstellte und geprüfte ZIP-Sicherung nicht nachträglich ungültig.
- AssemblyVersion und AssemblyFileVersion der Anwendung und des Setup-Builders auf 5.5.59.0 erhöht.
- Geänderte Dateien: `Form1.vb`, `PlcChangeIntelligence.vb`, `FrmPlcChangeIntelligence.vb`, `AutomaticBackupMaker.vbproj`, beide `AssemblyInfo.vb`-Dateien, `AENDERUNGSPROTOKOLL.md`; temporäre Dateien `GIT_TEST.txt` und `BITTE_ENTFERNEN.txt` gelöscht.
- Prüfstatus: Quelltext-/Projektstruktur, Versionsangaben, XML/RESX und ZIP-Paket werden geprüft; Windows-Build und Laufzeittest müssen in Visual Studio auf Windows erfolgen.

## Version 5.5.58.0 – Tray-only Hauptfenster und Versionsanzeige (29.11.2026)

- Hauptfenster bleibt dauerhaft aus der Windows-Taskleiste ausgeblendet, auch wenn es über „Show“, bei einer erneuten Programminstanz oder zur Passworteingabe geöffnet wird.
- Tray-Symbol bleibt der zentrale Zugriffspunkt; Anzeigen, Minimieren und Passwortdialoge erzeugen keinen Taskleisteneintrag.
- Hauptmasken-Untertitel zeigt wieder „BACKUP MANAGEMENT SYSTEM“ und ergänzt dynamisch die tatsächliche Assembly-Version.
- Temporärer Zusatz „UPDATE-TEST 5.5.57.0“ entfernt.
- Keine Änderungen an ZIP-, COPY-, WATCH-, Wiederherstellungs-, Mail-, TwinCAT-/Kamera- oder Setup-/Updatefunktionen.
- AssemblyVersion und AssemblyFileVersion der Anwendung und des Setup-Builders auf 5.5.58.0 erhöht.
- Geänderte Dateien: Form1.vb, ApplicationEvents.vb, beide AssemblyInfo.vb-Dateien, AENDERUNGSPROTOKOLL.md.
- Prüfstatus: Quelltext-, Versions- und XML-Prüfung; Windows-Build und Tray-Laufzeittest noch offen.

## Version 5.5.57.0 – Sichtbarer Update-Test fuer den Server-Updateablauf (29.11.2026)

- Hauptfenster-Untertitel um den eindeutig sichtbaren Hinweis „UPDATE-TEST 5.5.57.0“ erweitert.
- Die Aenderung dient ausschliesslich dazu, das Update auf dem bereits installierten Arbeits-PC sichtbar zu verifizieren.
- Einheitliche AutomaticBackupMaker_Setup.exe fuer Erstinstallation und Updates sowie die direkte Release-Ausgabe auf den Update-Server bleiben unveraendert.
- Keine Aenderungen an ZIP-, COPY-, WATCH-, Wiederherstellungs-, Mail-, TwinCAT-/Kamera- oder Passwortfunktionen.
- AssemblyVersion und AssemblyFileVersion der Anwendung und des Setup-Builders auf 5.5.57.0 erhoeht.
- Geaenderte Dateien: Form1.vb, My Project/AssemblyInfo.vb, AutomaticBackupMaker.SetupBuilder/My Project/AssemblyInfo.vb, AENDERUNGSPROTOKOLL.md.
- Pruefstatus: Quelltext-, Versions- und XML-Pruefung; Windows-Build und echter Server-Update-Laufzeittest noch offen.

## Version 5.5.56.0 – Release-Build veröffentlicht Setup direkt auf dem Update-Server (29.11.2026)

- Debug / Any CPU erzeugt die einheitliche AutomaticBackupMaker_Setup.exe weiterhin lokal unter bin\Debug\Installer.
- Release / Any CPU erzeugt AutomaticBackupMaker_Setup.exe direkt im bestehenden Update-Serverordner X:\WEI\FW_Elektro\elo_data\000_ELODATA_seit_12.04.2022\005_Software\Automatic Backup Maker.
- Release-Build bricht mit einer klaren Fehlermeldung ab, wenn der Serverordner nicht erreichbar ist oder keine Schreibberechtigung besteht; kein stiller lokaler Fallback.
- Vorhandene Setup-Datei bleibt erhalten, bis das neue Paket vollständig erstellt wurde. Der Austausch nutzt File.Replace und bei nicht unterstützten Netzwerkfreigaben einen abgesicherten Ersatz mit Wiederherstellung der vorherigen Datei bei Fehlern.
- Setup-Paketierung und Installations-/Updatefunktion bleiben ein einziges Setup-EXE-Verfahren.
- Keine Änderungen an ZIP-, COPY-, WATCH-, Wiederherstellungs-, Mail-, TwinCAT-/Kamera- oder Passwortfunktionen.
- AssemblyVersion und AssemblyFileVersion der Anwendung und des Setup-Builders auf 5.5.56.0 erhöht.
- Betroffene Dateien: AutomaticBackupMaker.SetupBuilder\AutomaticBackupMaker.SetupBuilder.vbproj, AutomaticBackupMaker.SetupBuilder\Program.vb, beide AssemblyInfo.vb-Dateien, README_EINBAU.txt, UPDATE-INTEGRIERT.txt, AENDERUNGSPROTOKOLL.md.
- Prüfstatus: MSBuild-XML, Versionsangaben und Quelltextstruktur geprüft; Windows Release-Build und Zugriff auf den tatsächlichen Arbeits-PC-Serverordner noch offen.

## Version 5.5.55.0 – Git-Synchronisationstest vollständig entfernt (29.11.2026)

- Hauptfenster-Untertitel ist ausschließlich „BACKUP MANAGEMENT SYSTEM“; der temporäre Zusatz „GIT-SYNC TEST“ ist nicht Bestandteil des Anwendungscodes.
- Veraltete Sonderbehandlung für die temporäre Datei `GIT_TEST.txt` aus dem Setup-Paketierer entfernt.
- Einheitliches Setup-/Updateverfahren aus Version 5.5.54.0 unverändert beibehalten: dieselbe `AutomaticBackupMaker_Setup.exe` für Erstinstallation und Updates.
- Keine Änderungen an ZIP-, COPY-, WATCH-, Wiederherstellungs-, Mail-, TwinCAT-/Kamera- oder Passwortfunktionen.
- AssemblyVersion und AssemblyFileVersion der Anwendung und des Setup-Builders auf 5.5.55.0 erhöht.
- Betroffene Dateien: `Form1.vb` (Untertitel bereits korrekt in 5.5.54.0), `AutomaticBackupMaker.SetupBuilder\Program.vb`, beide AssemblyInfo-Dateien, `README_EINBAU.txt`, `AENDERUNGSPROTOKOLL.md`.
- Prüfstatus: Quelltext und Versionsangaben geprüft; ZIP-/XML-Prüfung durchgeführt; Windows-Build und Setup-/Update-Laufzeittest noch offen.

## Version 5.5.54.0 – Eine Setup-EXE für Erstinstallation und Updates (28.11.2026)

- Einheitliche Datei `AutomaticBackupMaker_Setup.exe` ersetzt die bisherigen separaten Update-/Paketnamen.
- Dieselbe selbstenthaltende EXE unterstützt Erstinstallation per Ordnerauswahl und In-Place-Updates aus der Anwendung.
- Updateprüfung liest Produktname, Setup-Beschreibung und Version aus den EXE-Versionsinformationen.
- Der Arbeits-PC erstellt die Setup-EXE beim Neu-Erstellen der Projektmappe unter `bin\Debug\Installer`.
- Auf dem Server wird ausschließlich `AutomaticBackupMaker_Setup.exe` veröffentlicht; keine JSON-Datei und keine losen DLL-/Resources-Dateien.
- SHA-256-Manifest, temporäre Staging-Kopie, Dateisicherung und Rollback bleiben Bestandteil des Setups.
- Downgrades werden verhindert; bestehende Installationspfade werden beim Update automatisch verwendet.
- Lokale Einstellungen und Nutzdaten bleiben erhalten: settings.csv, Daten.csv, camera_alarm.config/state, Logs, FolderStates und vorhandene EXE.config.
- Temporärer Git-Synchronisationstest aus dem Hauptfenster entfernt.
- AssemblyVersion und AssemblyFileVersion auf 5.5.54.0 erhöht.
- Betroffene Dateien: Form1.vb, FormConfig.vb, UpdateManager.vb, My Project\AssemblyInfo.vb, My Project\Application.Designer.vb, AutomaticBackupMaker.slnx, SetupBuilder-Projekt, README_EINBAU.txt, UPDATE-INTEGRIERT.txt.
- Prüfstatus: Quelltext-/Projektstruktur und XML geprüft; Windows-Build, Setup-Erstellung und Update-Laufzeittest noch offen.

## Version 5.5.51.0 – Sichtbarer Git-Synchronisationstest (28.11.2026)

- Untertitel der Hauptmaske um den sichtbaren Hinweis „GIT-SYNC TEST“ ergänzt.
- Dient ausschließlich als einfacher Funktionstest für Commit, Push und Pull zwischen Entwicklungs-PC und Arbeitslaptop.
- Keine Backup-, Update-, Kamera- oder Konfigurationslogik geändert.
- AssemblyVersion und AssemblyFileVersion auf 5.5.51.0 erhöht.
- Geänderte Dateien: Form1.vb, My Project/AssemblyInfo.vb, AENDERUNGSPROTOKOLL.md.
- Prüfstatus: Quelltext-/Versionsprüfung durchgeführt; Windows-Build und visueller Laufzeittest offen.

## Version 5.5.50.0 – Footer-Hinweiszeilen vollständig entfernt (28.11.2026)

- Beide wiederkehrenden Hinweiszeilen „Manage your backup projects…“ aus der Hauptmaske entfernt.
- DashboardFooter und ProjectsFooter samt Erzeugung, Layoutpositionierung und Sichtbarkeitslogik entfernt.
- Keine Auswirkungen auf Projektliste, Add/Delete/Save, Statusmeldungen im Header oder Backup-Funktionen.
- Geänderte Dateien: Form1.vb, My Project/AssemblyInfo.vb, AENDERUNGSPROTOKOLL.md.
- Prüfstatus: Quelltext- und Strukturprüfung durchgeführt; Windows-Build und visueller Laufzeittest offen.

## Version 5.5.49.0 – Footer-Ansichten getrennt und fest positioniert (28.11.2026)

### Fehlerursache
- In Version 5.5.48.0 wurde dasselbe DashboardFooter-Control beim Wechsel zwischen Dashboard und Projektverwaltung an zwei unterschiedliche Y-Positionen verschoben. Unter bestimmten WinForms-Neuzeichenbedingungen blieb die alte Textdarstellung sichtbar.

### Aenderungen
- Eigenes, festes `DashboardFooter` fuer die Hauptuebersicht und `ProjectsFooter` fuer die Projektverwaltung.
- Die Controls werden nicht mehr zwischen den Ansichten verschoben.
- Beim Ansichtswechsel wird das jeweils andere Footer-Control explizit ausgeblendet.
- `LabelInfoBar` bleibt eine separate Statusmeldung im Header und wird in der Projektverwaltung ausgeblendet.
- Bei einer Aenderung der Projektzeilen wird nur der alte/neue Bereich von `ProjectsFooter` invalidiert.

### Betroffene Dateien
- `Form1.vb`
- `My Project/AssemblyInfo.vb`
- `AENDERUNGSPROTOKOLL.md`

### Prüfstatus
- Quellcode-/Sichtbarkeitslogik geprüft.
- ZIP-/XML-Prüfung durchgeführt.
- Windows-Build und visueller Laufzeittest noch offen.

## Version 5.5.48.0 – Footer-Neuzeichnung beim Ansichtswechsel korrigiert (28.11.2026)

### Fehlerursache
- Der Footer-Text war im Quellcode nur einmal vorhanden. Er wurde jedoch innerhalb eines `SuspendLayout`-/`ResumeLayout(False)`-Durchlaufs zwischen der Dashboard- und Projektansicht verschoben.
- Das vorherige Ausblenden und direkte Wiedereinblenden innerhalb desselben Layoutdurchlaufs konnte dazu fuehren, dass WinForms die alte Zeichenflaeche nicht sichtbar loeschte. Dadurch blieb der Footer optisch an der alten Position stehen und erschien doppelt.

### Aenderungen
- Footer wird beim Erzeugen initial ausgeblendet, bis seine erste Zielposition gesetzt ist.
- Kein zwischenzeitliches Hide/Show mehr waehrend `ApplyMainWindowLayout`.
- Alte und neue Footer-Flaeche werden nach dem Layoutwechsel explizit invalidiert und neu gezeichnet.
- Es bleibt genau eine Footer-Control-Instanz erhalten.

### Betroffene Dateien
- `Form1.vb`
- `My Project/AssemblyInfo.vb`
- `AENDERUNGSPROTOKOLL.md`

### Teststatus
- Quellcode- und Versionspruefung durchgefuehrt.
- ZIP-Integritaet und XML/RESX-Pruefung durchgefuehrt.
- Git-Patch gegen Version 5.5.47.0 geprueft.
- Windows-Build und visueller Laufzeittest nicht ausgefuehrt.

## Version 5.5.47.0 – Doppelte Footer-Instanz entfernt (28.11.2026)

- Ursache im Code beseitigt: zwei voneinander unabhaengige Footer-Labels mit demselben Text wurden gleichzeitig im Hauptfenster erzeugt.
- `ProjectsFooter` entfernt. Ein einziges `DashboardFooter` wird in der Projektverwaltung unter den Buttons und in der Hauptansicht an seiner festen Position verwendet.
- Sichtbarkeit wird beim Layoutwechsel zuerst abgeschaltet und anschliessend nur fuer die aktive Ansicht gesetzt.
- `LabelInfoBar` bleibt im Projektmodus ausgeblendet und ist nicht Bestandteil des Footers.
- Betroffene Dateien: `Form1.vb`, `My Project/AssemblyInfo.vb`, `AENDERUNGSPROTOKOLL.md`.
- Pruefstatus: statische Quellcodepruefung, ZIP-Integritaet und Patch-Anwendbarkeit; Windows-Build und Laufzeittest nicht ausgefuehrt.

## Version 5.5.46.0 – Tray-Rueckkehr auf Hauptuebersicht stabilisiert (28.11.2026)

### Fehlerbehebung
- Beim Anzeigen aus dem Infobereich wird die Projektverwaltung vor dem Sichtbarwerden explizit geschlossen.
- DataGridView, Projekt-Aktionsbuttons, Bestaetigungsbutton und Speicherstatus werden vor dem Dashboard-Aufbau ausgeblendet.
- Projekt-Footer wird beim Verlassen der Projektverwaltung explizit versteckt.
- Hauptuebersicht wird nach dem Anzeigen vollstaendig invalidiert und neu gezeichnet, damit keine alten Projektlistenbereiche am Fensterrand stehen bleiben.
- Logout/Wiederanmeldung verwenden dieselbe bereinigte Dashboard-Rueckkehr.

### Betroffene Dateien
- `Form1.vb`
- `My Project/AssemblyInfo.vb`
- `AENDERUNGSPROTOKOLL.md`

### Teststatus
- Quellcode-/Versionspruefung durchgefuehrt.
- ZIP-Integritaet und Patch-Anwendbarkeit geprueft.
- Windows-Build und visueller Laufzeittest noch offen.

## Version 5.5.45.0 – Footer ohne Zeichenreste (28.11.2026)

- Dashboard und Projektverwaltung verwenden getrennte, jeweils fest positionierte Footer-Labels.
- Kein Verschieben desselben Labels zwischen zwei unterschiedlichen Positionen mehr.
- In der Projektverwaltung wird die allgemeine Statuszeile explizit ausgeblendet.
- Die bisherige Invalidation der alten Footer-Position wurde entfernt, da sie sichtbare Zeichenreste hinterlassen konnte.
- Betroffene Dateien: `Form1.vb`, `My Project/AssemblyInfo.vb`, `AENDERUNGSPROTOKOLL.md`.
- Prüfstatus: Quelltext-/Versionsprüfung und ZIP-/Patch-Prüfung; Windows-Build und visueller Laufzeittest offen.

## Version 5.5.44.0 – Doppelte Footer-Anzeige an der Ursache behoben (28.11.2026)

### Änderungen
- Das separate `ProjectFooter`-Label vollständig entfernt.
- `DashboardFooter` ist jetzt das einzige statische Hinweistext-Control fuer Dashboard und Projektverwaltung.
- Im Projektmodus wird dasselbe Label unterhalb der Aktionsbuttons positioniert.
- Im Dashboard-Modus wird es an der bisherigen Dashboard-Position positioniert.
- Die alte und neue Footer-Fläche werden gezielt invalidiert, damit keine Textreste stehen bleiben.
- Keine Backup-, Update-, Kamera- oder Konfigurationseinstellungen geändert.

### Betroffene Dateien
- `Form1.vb`
- `My Project/AssemblyInfo.vb`
- `AENDERUNGSPROTOKOLL.md`

### Teststatus
- Quellcode geprüft: genau eine statische Footer-Textinstanz; keine `ProjectFooter`-Referenzen.
- ZIP-/XML-Prüfung und Git-Patch-Prüfung durchgeführt.
- Windows-Build und visueller Laufzeittest müssen noch ausgeführt werden.

## Version 5.5.43.0 – Footer-Anzeige ohne Zeichenreste (28.11.2026)

### Änderungen
- Dashboard und Projektverwaltung verwenden jeweils ein eigenes Footer-Label mit identischem Hinweistext.
- Beide Footer bleiben an ihrer jeweiligen Position; beim Ansichtswechsel wird nur die Sichtbarkeit umgeschaltet.
- Das bisherige Verschieben desselben Labels zwischen zwei Y-Positionen wurde entfernt, um stehenbleibende Textpixel bzw. doppelte Anzeige zu vermeiden.
- Beide Footer-Bereiche werden nach dem Layoutwechsel explizit neu gezeichnet.

### Betroffene Dateien
- `Form1.vb`
- `My Project/AssemblyInfo.vb`
- `AENDERUNGSPROTOKOLL.md`

### Teststatus
- Quellcode- und Versionsprüfung durchgeführt.
- ZIP-Integrität und Patch-Anwendbarkeit geprüft.
- Windows-Build und visueller Laufzeittest müssen noch ausgeführt werden.

## Version 5.5.42.0 – Einzelner Footer in Projektverwaltung (28.11.2026)

### Änderungen
- Doppelte Footer-Hinweiszeile in der Projektverwaltung beseitigt.
- Dashboard- und Projektansicht verwenden jetzt dasselbe Footer-Label.
- Das eine Label wird abhängig von der aktiven Ansicht nur an eine Position gesetzt.
- Separaten ProjectFooterHost und ProjectFooterLabel entfernt.
- Bestehende Projektverwaltung, Statusmeldungen und Backup-Funktionen unverändert.

### Betroffene Dateien
- `Form1.vb`
- `My Project/AssemblyInfo.vb`
- `AENDERUNGSPROTOKOLL.md`

### Teststatus
- Quellcode auf doppelte Footer-Controls geprüft.
- ZIP-Integrität und Patch-Anwendbarkeit geprüft.
- Windows-Build und visueller Laufzeittest noch offen.

## Version 5.5.41.0 – Footer-Duplikat dauerhaft behoben (28.11.2026)

- Dashboard-Footer und Projektverwaltungs-Footer in getrennte Controls aufgeteilt.
- Kein Verschieben desselben Labels mehr zwischen unterschiedlichen Positionen.
- Projektansicht zeigt ausschließlich den Projekt-Footer; Hauptansicht ausschließlich den Dashboard-Footer.
- Footer-Host wird beim Ansichtswechsel explizit ein-/ausgeblendet, um alte Zeichenreste zu vermeiden.
- Bestehende Projektverwaltung, Statusmeldungen und Speichervorgänge unverändert.
- Betroffene Dateien: `Form1.vb`, `My Project/AssemblyInfo.vb`, `AENDERUNGSPROTOKOLL.md`.
- Prüfstatus: Quelltext-/ZIP-Prüfung; Windows-Build und visueller Laufzeittest offen.

## Version 5.5.40.0 – Doppelte Projekt-Infzeile entfernt (28.11.2026)

- In der Projektverwaltung wird nur noch der dedizierte Projekt-Footer angezeigt.
- Die allgemeine Header-Statuszeile wird waehrend der Projektansicht ausgeblendet und bei Rueckkehr zur Hauptansicht wieder eingeblendet.
- Footer-Panel wird vor dem Verschieben ausgeblendet und die alten/neuen Zeichenbereiche werden invalidiert, um stehenbleibende Textreste zu vermeiden.
- ShowInfo blendet die allgemeine Statuszeile im Projektmodus nicht erneut ein.
- Geaenderte Dateien: Form1.vb, My Project/AssemblyInfo.vb, AENDERUNGSPROTOKOLL.md
- Teststatus: Quelltext-/Versionspruefung; Windows-Build und visueller Laufzeittest offen.

## Version 5.5.39.0 – Projekt-Footer sauber und dynamisch dargestellt (28.11.2026)

- Infotext unterhalb der Projektliste in einen eigenen, deckenden Footer-Container verschoben.
- Verhindert transparente Label-Neuzeichnungsartefakte und abgeschnittene Textfragmente.
- Footer-Container wird bei jeder Änderung der Projektzeilen zusammen mit Tabelle und Aktionsbuttons neu positioniert.
- Fensterhöhenberechnung berücksichtigt weiterhin den Platz für Tabelle, Aktionen und Footer; bei Bildschirmgrenze bleibt die Tabelle intern scrollbar.
- Bestehende Projekt-, Backup- und Speicherlogik unverändert.
- Betroffene Dateien: `Form1.vb`, `My Project/AssemblyInfo.vb`, `AENDERUNGSPROTOKOLL.md`.
- Prüfstatus: Quelltext-/Projektstrukturprüfung durchgeführt; Windows-Build und visueller Laufzeittest offen.

## Version 5.5.38.0 – Projektlisten-Footer folgt Tabellenhöhe (28.11.2026)

- Footer-Text der Hauptmaske bleibt in der Projektverwaltung sichtbar und wird dynamisch unter die Tabelle und Aktionsbuttons verschoben.
- Bei zusätzlichen Projektzeilen wächst die Fenster-/Tabellenansicht weiter; der Footer überlappt nicht mehr die Aktionsbuttons oder Tabellenzeilen.
- Im Dashboard bleibt die bisherige Footer-Position unverändert.
- Betroffene Dateien: `Form1.vb`, `My Project/AssemblyInfo.vb`, `AENDERUNGSPROTOKOLL.md`.
- Prüfstatus: Quelltext-/Versionsprüfung durchgeführt; Windows-Build und visueller Laufzeittest offen.

## Version 5.5.37.0 – Statuszeile im Header nach links verschoben (28.11.2026)

### Änderungen
- Status-/Infozeile aus dem rechten oberen Headerbereich nach links unter den Anwendungstitel verschoben.
- Statuszeile nutzt die verfügbare Breite links neben Passwort-/Logout-/Sitzungssteuerung.
- Textausrichtung auf linksbündig umgestellt.
- AutoEllipsis deaktiviert, damit Meldungen nicht mit Auslassungspunkten abgeschnitten werden; mehrzeilige Anzeige innerhalb der Headerhöhe möglich.
- Statusfarben und bestehende Meldungslogik unverändert beibehalten.

### Betroffene Dateien
- `Form1.vb`
- `My Project/AssemblyInfo.vb`
- `AENDERUNGSPROTOKOLL.md`

### Teststatus
- Quelltextänderung und Versionsnummern geprüft.
- ZIP-/Patch-Integrität wird vor Auslieferung geprüft.
- Windows-Build und visueller Laufzeittest müssen auf dem Zielsystem erfolgen.

## Version 5.5.36.0 – Kamera-Karten nutzen die gesamte Tab-Breite (28.11.2026)

### Änderungen
- ADS-, SPS-Symbol- und Alarm-E-Mail-Karte werden proportional auf die tatsaechliche Breite der sichtbaren Kamera-TabPage verteilt.
- Die feste Mindest-/Maximalbegrenzung, die rechts ungenutzten Leerraum verursacht hat, wurde entfernt.
- Neue Methode `RefreshResponsiveLayout()` berechnet das Layout nach dem Groessenabgleich beim Anzeigen der Konfiguration erneut.
- Der Hintergrund-Preload mit kleiner Mindestgroesse bleibt erhalten; beim Anzeigen wird die finale Hauptmaskengroesse angewendet.
- Bestehende Kamera-Einstellungen, ADS-Symbole, Mail-Verteiler und Alarmierungslogik bleiben unveraendert.

### Betroffene Dateien
- `FormConfig.vb`
- `Form1.vb`
- `My Project/AssemblyInfo.vb`
- `AENDERUNGSPROTOKOLL.md`

### Teststatus
- Quelltext-/Strukturpruefung durchgefuehrt.
- ZIP-Integritaet und Patch-Anwendbarkeit werden vor Auslieferung geprueft.
- Windows-Build und visueller Laufzeittest sind noch auf dem Zielsystem auszufuehren.

## Version 5.5.35.0 – Kamera-Konfiguration sauber ausgerichtet (28.11.2026)

### Änderungen
- Kamera-Karten ohne globale Skalierung der X-/Y-Abstände angeordnet.
- ADS-, SPS-Symbol- und Alarm-Mail-Karte proportional auf die verfügbare Breite verteilt.
- Vertikale Abstände und Feldhöhen vereinheitlicht; Überlappungen der SPS-Beschriftungen beseitigt.
- AMS-Net-ID-, SMTP- und Verteilerfelder mit nutzbarer Mindestbreite versehen.
- Status- und Testschaltflächen auf eine gemeinsame untere Zeile gesetzt.
- Bestehende ADS-, Mail- und Alarmierungslogik unverändert.

### Betroffene Dateien
- `FormConfig.vb`
- `My Project/AssemblyInfo.vb`
- `AENDERUNGSPROTOKOLL.md`

### Teststatus
- Quellcode-/Layoutprüfung durchgeführt.
- Windows-Build und visueller Laufzeittest müssen in Visual Studio erfolgen.

## Version 5.5.34.0 – Kamera-Kartenbreite beim Preload korrigiert (28.11.2026)

### Änderungen
- Kamera-Kartenlayout verwendet nicht mehr die noch unveränderte Designer-Standardbreite der TabPage beim Vorbereiten der Konfiguration.
- Verfügbare Breite wird aus der tatsächlichen Hauptfenster-/TabControl-Breite abgeleitet.
- TabControl-Layout wird vor der Berechnung der Reiterinhalte synchronisiert.
- ADS-, SPS-Symbol- und Alarm-E-Mail-Karten erhalten wieder die vorgesehenen breiten Proportionen statt schmaler Spalten.
- Kartenhöhe wird aus der verfügbaren Tab-Höhe abgeleitet.

### Betroffene Dateien
- `FormConfig.vb`
- `My Project/AssemblyInfo.vb`
- `AENDERUNGSPROTOKOLL.md`

### Teststatus
- Quelltext-/Layoutprüfung durchgeführt.
- ZIP-Integrität und Patch-Anwendbarkeit werden vor Auslieferung geprüft.
- Windows-Build und visueller Laufzeittest müssen auf dem Zielsystem erfolgen.

## Version 5.5.33.0 – Kamera-Konfiguration: Platzaufteilung optimiert (28.11.2026)

### Änderungen
- Dreikarten-Layout auf die abgestimmte Aufteilung angepasst: ADS ca. 220 px, SPS-Symbole ca. 430 px, Alarm-E-Mail mindestens ca. 330 px.
- Kartenbreiten nutzen jetzt dynamisch die gesamte verfügbare Tab-Breite; ungenutzter Leerraum rechts wird vermieden.
- Bei schmaleren Fenstern werden die Karten proportional verkleinert, damit alle drei Bereiche innerhalb der Konfiguration bleiben.
- Mail-Felder und Statuszeile nutzen die erweiterte Breite der Alarm-E-Mail-Karte.
- Keine Änderung an ADS-, Alarm-, SMTP- oder Speicherlogik.

### Betroffene Dateien
- `FormConfig.vb`
- `My Project/AssemblyInfo.vb`
- `AENDERUNGSPROTOKOLL.md`

### Teststatus
- Quelltext und Layoutkoordinaten geprüft.
- ZIP-Struktur wird nach Erstellung geprüft.
- Windows-Build und visueller Laufzeittest müssen auf dem Zielsystem erfolgen.

## Version 5.5.32.0 – Kamera-Konfiguration nach Referenz aufgeteilt (28.11.2026)

### Änderungen
- TwinCAT/Kamera-Reiter exakt nach der vorgegebenen Dreikarten-Aufteilung angeordnet.
- Linke Karte: Kamera-Alarm aktivieren, AMS Net ID, ADS-Port, Ident-Frist, ADS-Test und Testergebnis.
- Mittlere Karte: drei SPS-Symbolfelder mit Beschriftung oberhalb und breiter Eingabe.
- Rechte Karte: SMTP-Server, Port, Absender, einzeiliger Mail-Verteiler, Alarm-Testmail und Status.
- Zusätzliche Karten-Kopfzeilen entfernt, damit die Inhalte wie in der Referenz direkt am Kartenanfang beginnen.
- Semikolon-Trennung des Kamera-Mail-Verteilers und alle bisherigen Einstellungen/Funktionen beibehalten.
- Keine Änderung an ADS-Kommunikation oder Alarmierungslogik.

### Betroffene Dateien
- `FormConfig.vb`
- `My Project/AssemblyInfo.vb`
- `AENDERUNGSPROTOKOLL.md`

### Teststatus
- Layoutkoordinaten und Control-Zuordnungen im Quellcode geprüft.
- ZIP-Integrität und RESX/XML-Prüfung nach Paketierung.
- Windows-Build und visueller Laufzeittest müssen auf dem Entwicklungsrechner ausgeführt werden.

## Version 5.5.31.0 – Mail-Verteiler vereinheitlicht und Kamera-Reiter geschützt (28.11.2026)

### Änderungen
- Daily-Mail-Empfänger in der Konfiguration durch ein gemeinsames Eingabefeld mit Semikolon-Trennung ersetzt.
- Bestehende fünf Empfängerfelder werden beim Laden automatisch zusammengeführt.
- Speicherung bleibt rückwärtskompatibel: Die ersten fünf Empfänger werden weiterhin in den bisherigen CSV-Positionen abgelegt; der vollständige Verteiler wird zusätzlich in einem neuen Feld gespeichert.
- Empfänger werden getrimmt, leere Einträge ignoriert und doppelte Adressen entfernt.
- TwinCAT/Kamera-Reiter ist standardmäßig ausgeblendet.
- Kamera-Reiter wird nur angezeigt, wenn die Konfiguration mit gedrückter Umschalttaste geöffnet wird (Hauptfenster oder Tray-Menü).
- Kamera-Konfiguration und gespeicherte ADS-/SMTP-Werte bleiben unverändert erhalten.

### Betroffene Dateien
- `FormConfig.vb`
- `Form1.vb`
- `My Project/AssemblyInfo.vb`
- `AENDERUNGSPROTOKOLL.md`

### Teststatus
- Quellcode-/Layoutstruktur geprüft.
- Kompatibilitätslogik für alte fünf Empfängerfelder geprüft.
- ZIP-Integrität und RESX/XML-Prüfung nach Paketierung.
- Windows-Build und visueller Laufzeittest müssen auf dem Windows-Entwicklungsrechner ausgeführt werden.

## Version 5.5.30.0 – Kamera-Konfiguration neu strukturiert (28.11.2026)

### Änderungen
- TwinCAT/Kamera-Reiter in drei klar getrennte Karten gegliedert: ADS-Verbindung, SPS-Symbole und Alarm-E-Mail.
- Ueberschneidung zwischen Mail-Konfigurationsueberschrift und Testmail-Schaltflaeche beseitigt.
- SPS-Symbolfelder erhalten innerhalb der mittleren Karte die volle verfuegbare Breite; vollstaendige Werte bleiben per Tooltip sichtbar.
- ADS-Verbindungsparameter und Ident-Einschaltfrist links kompakt angeordnet.
- SMTP-Server, Port, Absender und einzeiliger Mail-Verteiler rechts sauber ausgerichtet.
- Testmail und Statusanzeige in eine eigene untere Zeile verschoben.
- Semikolon-Trennung mehrerer Empfaenger bleibt erhalten; keine Konfigurationsschluessel oder Speicherlogik geaendert.
- Keine Aenderung an Alarmierungslogik, ADS-Kommunikation oder Backup-Funktionen.

### Betroffene Dateien
- `FormConfig.vb`
- `My Project/AssemblyInfo.vb`
- `AENDERUNGSPROTOKOLL.md`

### Teststatus
- Quellcode-/Layoutstruktur geprueft.
- ZIP-Integritaet und RESX/XML-Pruefung nach Paketierung.
- Windows-Build und visueller Laufzeittest muessen auf dem Windows-Entwicklungsrechner ausgefuehrt werden.

## Version 5.5.29.0 – Unsichtbarer Start und kompakte Konfiguration (28.11.2026)

### Änderungen
- Hauptfenster wird bereits vor dem Load-Aufbau transparent und minimiert initialisiert; kein sichtbarer Zwischenaufbau beim Start.
- Hauptfenster wird erst durch "Show" im Infobereich wieder sichtbar.
- Zweitinstanz-Aktivierung stellt die Sichtbarkeit korrekt wieder her.
- Konfigurationsregister werden beim Vorbereiten systematisch durchlaufen und ihre Control-Hierarchien vorab erstellt.
- Program settings, Mail settings, Time / NTP und TwinCAT / Kamera innerhalb der verfügbaren Tab-Höhe neu angeordnet.
- Kamera-Alarm-Empfänger in ein einzeiliges Feld umgestellt; mehrere Adressen werden mit Semikolon getrennt gespeichert und geladen.
- ADS-Prüfergebnis kompakt in einer Zeile; vollständiger Prüfbericht bleibt als Tooltip verfügbar.
- Nicht verwendetes Reserve-Symbolfeld bleibt in der Konfiguration gespeichert, wird aber nicht mehr sichtbar angezeigt.

### Betroffene Dateien
- `Form1.vb`
- `FormConfig.vb`
- `ApplicationEvents.vb`
- `My Project/AssemblyInfo.vb`
- `AENDERUNGSPROTOKOLL.md`

### Teststatus
- Quellcode-/Strukturprüfung durchgeführt.
- ZIP-Integrität und RESX/XML-Prüfung nach Paketierung.
- Windows-Build und visueller Laufzeittest müssen auf dem Windows-Entwicklungsrechner ausgeführt werden.

## Version 5.5.28.0 – VB-Dateikodierung korrigiert (28.11.2026)

- Doppelte UTF-8-BOM-Markierungen aus FrmHelp.vb und FrmLogbook.vb entfernt.
- Dadurch werden die Imports-Anweisungen wieder korrekt erkannt; Path/File sind verfügbar.
- Keine Bedienlogik oder Maskengestaltung geändert.
- Betroffene Dateien: FrmHelp.vb, FrmLogbook.vb, My Project/AssemblyInfo.vb, AENDERUNGSPROTOKOLL.md.
- Prüfstatus: BOM-/Import-Prüfung bestanden; vollständiger Windows-Build auf Zielsystem erforderlich.

## Version 5.5.27.0 – Start-/Maskenaufbau und Projektlisten-Stabilität (28.11.2026)

### Änderungen
- Anwendung startet weiterhin direkt verborgen/minimiert im Infobereich; die Hauptmaske wird erst bei „Show“ angezeigt.
- Konfiguration, Hilfe, Logbuch und Wiederherstellung werden nach dem Start schrittweise im Hintergrund vorbereitet.
- Vorbereitete Masken behalten ihre Controls und ihr Layout; der Maskenwechsel setzt die Hauptmaske nicht mehr zurück.
- Konfigurationsvorbereitung setzt ihren Initialisierungsstatus erst nach erfolgreichem Aufbau.
- Logbuchdateien werden asynchron eingelesen, damit große Logs die Oberfläche nicht blockieren.
- Projekt-CSV wird gesammelt geladen; Zeilenereignisse lösen während des Ladens keine wiederholten Layout-/Resize-Durchläufe aus.
- Projektansicht blendet ihre Tabelle und Aktionsbuttons beim Verlassen ausdrücklich aus.
- Hauptfenster-Resize und Layout werden gegen rekursive Mehrfachdurchläufe abgesichert.
- Unnoetige `Application.DoEvents`-/Grid-Refresh-Aufrufe beim Start entfernt.
- WATCH-Nachsicherung nach Updateunterbrechung wird im Hintergrund ausgeführt und blockiert den Programmstart nicht.
- Log-Schreibzugriffe gegen parallele Hintergrundmeldungen abgesichert.

### Betroffene Dateien
- `Form1.vb`
- `FormConfig.vb`
- `FrmHelp.vb`
- `FrmLogbook.vb`
- `FormRestore.vb`
- `IndustrialTheme.vb`
- `My Project/AssemblyInfo.vb`
- `AENDERUNGSPROTOKOLL.md`

### Teststatus
- Quellcode-/Strukturpruefungen und ZIP-Pruefung vorgesehen.
- Vollstaendiger Windows-Build und visueller Laufzeittest muessen auf dem Windows-Entwicklungsrechner erfolgen.

## Version 5.5.26.0 – Konfiguration vorladen und Start in den Infobereich (28.11.2026)

### Änderungen
- Konfigurationsformular wird waehrend des verborgenen Programmstarts einmalig vorbereitet: Tabs, ADS-/Mail-Controls, Styling und Layout werden vor dem ersten Oeffnen aufgebaut.
- Form-Handle und Tab-Control-Hierarchie werden vorab erzeugt, ohne die Konfigurationsmaske sichtbar einzublenden.
- Beim Oeffnen werden nur die aktuellen lokalen Einstellungen neu geladen; Controls und Layout werden nicht erneut erstellt.
- Die Anwendung startet jetzt grundsaetzlich verborgen im Windows-Infobereich. Bei aktiviertem Passwortschutz erscheint die Passwortabfrage nach Auswahl von „Show“.
- Sekundaermasken werden beim Zurueckwechseln nicht mehr geschlossen/entsorgt, sondern ueber DialogResult beendet und fuer den naechsten Maskenwechsel wiederverwendet.
- Hilfe, Logbuch, Wiederherstellung und Konfiguration behalten ihre vorbereiteten Controls und Header.

### Betroffene Dateien
- `Form1.vb`
- `FormConfig.vb`
- `IndustrialTheme.vb`
- `FrmHelp.vb`
- `FrmLogbook.vb`
- `FormRestore.vb`
- `My Project/AssemblyInfo.vb`
- `AENDERUNGSPROTOKOLL.md`

### Teststatus
- Quellcode-/Strukturpruefung durchgefuehrt.
- Windows-Build und visueller Laufzeittest muessen in Visual Studio auf dem Zielrechner erfolgen.

## Version 5.5.25.0 – Maskenaufbau beschleunigt und vereinheitlicht (28.11.2026)

### Änderungen
- Sekundärmasken werden nach dem ersten Öffnen wiederverwendet statt bei jedem Wechsel neu erzeugt und verworfen.
- Logbuch wird beim erneuten Öffnen aktualisiert; Hilfeinhalt wird neu geladen; Wiederherstellungsprojektliste wird aktualisiert.
- Konfiguration wird beim erneuten Öffnen aus den lokalen Einstellungsdateien aktualisiert, ohne Registerkarten und Controls neu aufzubauen.
- Redundante vollständige Styling-Durchläufe beim Aufbau der Sekundärmasken entfernt.
- Konfigurationsmaske nutzt einen einzigen tab-spezifischen Styling-Durchlauf.
- Doppelpufferung für Sekundärfenster und deren Controls aktiviert, um sichtbares Neuzeichnen zu reduzieren.
- Mubea-Logo-Cropping wird zwischengespeichert, damit das Bild nicht bei jedem Maskenwechsel erneut pixelweise analysiert wird.
- Hilfeansicht setzt die Textauswahl beim Laden zurück und verhindert die dauerhaft blaue Auswahlfläche.
- Bestehende Maskengröße, dunkelblaues Design, Navigation und Fachfunktionen bleiben erhalten.

### Betroffene Dateien
- `Form1.vb`
- `FormConfig.vb`
- `FrmHelp.vb`
- `FrmLogbook.vb`
- `FormRestore.vb`
- `IndustrialTheme.vb`
- `My Project/AssemblyInfo.vb`
- `AENDERUNGSPROTOKOLL.md`

### Teststatus
- Quellcode-/Änderungsprüfung durchgeführt.
- ZIP- und Patch-Prüfung ausstehend.
- Windows-Build und visueller Laufzeittest müssen in Visual Studio auf dem Ziel-PC erfolgen.

## Version 5.5.24.0 – Flackerarmer Maskenwechsel (28.11.2026)

### Änderungen
- Unterseiten werden als modale Owner-Fenster direkt über der Hauptmaske geöffnet.
- Das bisherige Ausblenden und erneute Anzeigen der Hauptmaske beim Maskenwechsel entfällt.
- Das erneute Anwenden des Hauptmaskenlayouts nach jedem Schließen einer Unterseite entfällt.
- Fenstergröße, Position, rahmenloses Design und Zurück-Navigation bleiben erhalten.

### Betroffene Dateien
- `Form1.vb`
- `My Project/AssemblyInfo.vb`
- `AENDERUNGSPROTOKOLL.md`

### Teststatus
- Quellcodeänderung und Versionsnummern geprüft.
- ZIP-Struktur wird geprüft.
- Windows-Build und visueller Laufzeittest müssen auf dem Zielsystem erfolgen.

## Version 5.5.23.0 – Konfiguration ohne Seiten-Scrollen (28.11.2026)

### Änderungen
- Alle fünf Konfigurationsreiter auf die feste Hauptmaskengröße abgestimmt.
- Program settings: Updatepfad und Aktionen kompakt in einer Zeile angeordnet.
- Mail settings: SMTP-Einstellungen kompakt, fünf Empfänger auf zwei Spalten verteilt.
- Save settings: Backup-Pfad und Statistik nebeneinander angeordnet.
- Time / NTP: Server, Betriebsart, Test und Ergebnis kompakt angeordnet.
- TwinCAT / Kamera: ADS-Einstellungen links und Alarm-Mail-Konfiguration rechts angeordnet.
- Vertikales AutoScroll der TabPages deaktiviert; alle regulären Einstellungen sind ohne Seiten-Scrollen sichtbar.
- Bestehende Controls, Eventhandler, Konfigurationsdateien und Speicherlogik beibehalten.

### Betroffene Dateien
- `FormConfig.vb`
- `My Project/AssemblyInfo.vb`
- `AENDERUNGSPROTOKOLL.md`

### Teststatus
- Layout-Code und Control-Zuordnungen geprüft.
- ZIP- und Patch-Prüfung nach Erstellung.
- Windows-Build und visueller Test auf Zielauflösung noch offen.

## Version 5.5.22.0 – Konfigurationsmasken im Industrial-Design (28.11.2026)

### Änderungen
- Alle Registerkarten der Konfiguration auf das dunkelblaue Industrial-Design abgestimmt.
- Tab-Leiste mit eigener Darstellung: Navy fuer aktive Registerkarte, Blau fuer inaktive Registerkarten, weisse gut lesbare Beschriftung.
- Einheitliche Schriftarten, Farben, Eingabefelder, Checkboxen, Dropdowns, Datumsfelder und Schaltflaechen.
- Eingabefelder und Aktionsbereiche auf der breiten Konfigurationsmaske besser ausgenutzt; Save-Settings-Statistiken als uebersichtliche Zweispalten-Karte angeordnet.
- Speichern-Schaltflaeche bleibt als gruener Primaerbutton hervorgehoben.
- Konfigurationsinhalte und Speicher-/Eventlogik unveraendert.

### Betroffene Dateien
- `FormConfig.vb`
- `My Project/AssemblyInfo.vb`
- `AENDERUNGSPROTOKOLL.md`

### Teststatus
- Quellcode-/Strukturpruefung durchgefuehrt.
- Windows-Build und visueller Laufzeittest auf Zielsystem noch offen.

## Version 5.5.21.0 – Logbuch-Reihenfolge und Mubea-Logo korrigiert (28.11.2026)

### Änderungen
- Logbuch zeigt die neuesten Tagesdateien zuerst.
- Innerhalb jeder Tagesdatei werden die neuesten Ereignisse zuerst angezeigt.
- Nach dem Laden springt die Logbuchansicht automatisch an den Anfang.
- Mubea-Logo in den einheitlichen Unterfenstern wird vor dem Anzeigen von weißen Randflächen beschnitten und dadurch in passender Größe dargestellt.
- Keine Änderung an der Protokollierung selbst oder an Backup-/Update-/Kamerafunktionen.

### Betroffene Dateien
- `FrmLogbook.vb`
- `IndustrialTheme.vb`
- `My Project/AssemblyInfo.vb`
- `AENDERUNGSPROTOKOLL.md`

### Prüfstatus
- Quellcode-/Änderungsprüfung durchgeführt.
- ZIP- und Patch-Integrität werden vor Auslieferung geprüft.
- Windows-Build und visueller Laufzeittest müssen in Visual Studio geprüft werden.

## Version 5.5.20.0 – Echter Maskenwechsel (28.11.2026)

### Fehlerkorrektur
- Hauptmaske wird beim Oeffnen von Konfiguration, Hilfe, Logbuch und Wiederherstellung ausgeblendet.
- Unterseiten werden ohne Windows-Titelleiste in derselben Groesse und Position wie die Hauptmaske angezeigt.
- Beim Zurueckkehren wird die Hauptmaske wiederhergestellt und neu angeordnet.
- Gemeinsame Masken-Navigation fuer alle vier Unterseiten eingefuehrt.
- Sekundaermasken uebernehmen die vorgegebene Clientgroesse statt auf eine feste/kleine Designer-Groesse zurueckzufallen.

### Betroffene Dateien
- `Form1.vb`
- `IndustrialTheme.vb`
- `FormConfig.vb`
- `My Project/AssemblyInfo.vb`
- `AENDERUNGSPROTOKOLL.md`

### Teststatus
- Quelltextaenderungen und Aufrufpfade geprueft.
- ZIP-/XML-Pruefung vorgesehen.
- Windows-Build und visueller Laufzeittest auf dem Ziel-PC noch offen.

## Version 5.5.19.0 – Einheitliche Maskenansicht (28.11.2026)

### Änderungen
- Konfiguration, Wiederherstellung, Hilfe und Logbuch verwenden jetzt dieselbe Fenstergröße wie die Hauptmaske bzw. übernehmen die Größe der Besitzer-Hauptmaske.
- Alle vier Masken sind rahmenlos und erhalten den dunkelblauen Mubea-Kopfbereich sowie eine einheitliche Navigationsleiste.
- Die jeweilige Maske zeigt ihren Namen im Navigationsbereich und bietet eine gemeinsame Schaltfläche „BACK TO OVERVIEW“.
- Konfiguration wird modal als echter Maskenwechsel geöffnet; beim Aufruf aus dem Tray wird die Hauptmaske zuerst sichtbar gemacht.
- Logbuch wird mit der Hauptmaske als Owner geöffnet, damit Position und Größe übereinstimmen.
- Bestehende Fachfunktionen, Kameraüberwachung, Backup- und Updateabläufe bleiben unverändert.

### Betroffene Dateien
- `IndustrialTheme.vb`
- `FormConfig.vb`
- `FormRestore.vb`
- `FrmHelp.vb`
- `FrmLogbook.vb`
- `Form1.vb`
- `My Project/AssemblyInfo.vb`
- `AENDERUNGSPROTOKOLL.md`

### Teststatus
- Statische Quelltext-/Projektprüfung durchgeführt.
- ZIP-Integrität und RESX-XML-Prüfung folgen.
- Windows-Build und visueller Laufzeittest müssen in Visual Studio durchgeführt werden.

## Version 5.5.18.0 – Tray-Show / Fensterwiederherstellung korrigiert (28.11.2026)

### Änderungen
- Tray-Menüpunkt „Show“ verwendet jetzt eine zentrale, robuste Fenster-Wiederherstellungsroutine.
- Reihenfolge beim Wiederherstellen korrigiert: minimierten Zustand aufheben, dann Fenster anzeigen.
- Fenster wird nach dem Anzeigen in den Vordergrund geholt und aktiviert.
- Bei einem Monitorwechsel ausserhalb des sichtbaren Arbeitsbereichs wird das Fenster auf dem aktuellen Bildschirm zentriert.
- Doppelklick auf das Tray-Symbol öffnet ebenfalls das Hauptfenster.
- Passwortschutz bleibt erhalten: bei gesperrter Sitzung wird weiterhin die Passwortabfrage angezeigt.

### Betroffene Dateien
- `Form1.vb`
- `My Project/AssemblyInfo.vb`
- `AENDERUNGSPROTOKOLL.md`

### Teststatus
- Quellcodeblock und Ereignisverdrahtung geprüft.
- ZIP-/Patch-Erstellung folgt.
- Windows-Build und Tray-Laufzeittest müssen auf dem Ziel-PC erfolgen.

## Version 5.5.17.0 – Minimize in Kopfbereich verlegt (28.11.2026)

- Minimize-Schaltfläche aus der Hauptnavigation entfernt.
- Neue Minimize-Schaltfläche im oberen Kopfbereich integriert.
- Navigation dadurch übersichtlicher und näher am ITW-WireSense-Stil.
- Logout-Funktion und Passwortstatus unverändert beibehalten.
- Geänderte Dateien: Form1.vb, My Project/AssemblyInfo.vb, AENDERUNGSPROTOKOLL.md
- Prüfstatus: Designer-/Textprüfung durchgeführt; Windows-Build und Laufzeittest offen.

## Version 5.5.16.0 – Titelleiste entfernt und Logout ergänzt (28.11.2026)

### Änderungen
- Windows-Titelleiste der Hauptmaske entfernt; das bestehende dunkelblaue Dashboard bleibt erhalten.
- Die eigene Kopfzeile kann per Maus gezogen werden, damit das randlose Fenster weiterhin verschoben werden kann.
- Logout-Schaltfläche im Kopfbereich ergänzt.
- Logout ist nur sichtbar, wenn der Passwortschutz aktiviert und die Sitzung angemeldet ist.
- Logout sperrt die geschützten Verwaltungsfunktionen sofort, setzt das 20-Minuten-Zugriffsfenster zurück und zeigt die Passwortanmeldung.
- Bei gesperrter Sitzung bleibt das Passwortfeld sichtbar und fokussierbar; nach erfolgreicher Anmeldung wird es ausgeblendet und Logout angezeigt.
- Tray-Minimieren, Tray-Exit und bestehende Passwort-/Timeout-Logik bleiben erhalten.

### Betroffene Dateien
- `Form1.vb`
- `IndustrialTheme.vb`
- `My Project/AssemblyInfo.vb`
- `AENDERUNGSPROTOKOLL.md`

### Teststatus
- Quelltextänderungen und Kontrollfluss statisch geprüft.
- Vollständiger Windows-Build sowie visueller Test für randloses Fenster, Drag-Funktion und Logout/Anmeldung müssen in Visual Studio auf dem Zielsystem erfolgen.

## Version 5.5.15.0 – Passwortschutz-Anmeldung korrigiert (28.11.2026)

### Änderungen
- Passwortschutz wird beim Programmstart eindeutig ausgewertet.
- Bei aktiviertem Passwortschutz wird die Hauptmaske als Anmeldemaske angezeigt und das Passwortfeld fokussiert.
- Nach dem Aktivieren des Passwortschutzes in der Konfiguration wird die laufende Sitzung sofort gesperrt.
- Passwortprüfung zeigt bei falscher Eingabe eine sichtbare Fehlermeldung.
- Leere Passwörter können bei aktiviertem Schutz nicht mehr gespeichert bzw. zum Entsperren verwendet werden.
- Erfolgreiche Anmeldung aktiviert die geschützten Verwaltungsfunktionen und startet das 20-Minuten-Zeitfenster.
- Tray-Wiederöffnung fokussiert bei aktivem Passwortschutz die Anmeldung.

### Betroffene Dateien
- `Form1.vb`
- `FormConfig.vb`
- `My Project/AssemblyInfo.vb`
- `AENDERUNGSPROTOKOLL.md`

### Teststatus
- Quellcode angepasst und statisch auf die Passwortpfade geprüft.
- Vollständiger Windows-Build und interaktiver Anmeldetest müssen in Visual Studio auf dem Zielsystem erfolgen.

## Version 5.5.14.0 – Kontrastverbesserung Passwortstatus (28.11.2026)

### Änderungen
- Statusanzeige oben rechts erhält einen expliziten dunkelblauen Hintergrund und eine kontrastreiche weiße Schrift.
- Status wird als `PASSWORD PROTECTION: OFF` klar und gut lesbar angezeigt.
- Countdown- und Ablaufzustände verwenden kontrastreiche Statusfarben auf dem dunkelblauen Feld.
- Position und Funktion des Passwortfeldes bleiben unverändert.

### Betroffene Dateien
- `IndustrialTheme.vb`
- `Form1.vb`
- `My Project/AssemblyInfo.vb`
- `AENDERUNGSPROTOKOLL.md`

### Teststatus
- Quelltextänderungen und Versionsnummern geprüft.
- Vollständiger Windows-/Visual-Studio-Build und visueller Laufzeittest müssen auf dem Zielsystem erfolgen.

## Version 5.5.13.0 – Industrial Dark Blue Hauptmaske (28.11.2026)

### Änderungen
- Hauptmaske auf ein professionelles dunkelblaues Industrial-Design umgestellt.
- Neue Kopfzeile in Navy (#142B45) mit Mubea-Logo, Anwendungstitel und Zugangsanzeige.
- Navigationsleiste in Dunkelblau (#203D5B) mit einheitlichen Schaltflächen.
- Helle Arbeitsfläche (#EAF0F5) und drei übersichtliche Statuskarten für ZIP, COPY und WATCH.
- Konfigurierte Sicherungsaufträge werden anhand der bestehenden Daten.csv gezählt; ZIP_FOLDER wird unter ZIP geführt.
- Projektverwaltung bleibt erreichbar und nutzt eine passend positionierte Tabelle.
- Kameraüberwachung und ihre Konfiguration bleiben technisch erhalten, werden aber nicht auf der Hauptmaske als Dashboard-Funktion dargestellt.
- Ausschließlich optische und Layoutänderungen; Backup-, Restore-, Daily-Mail-, Kamera- und Updateabläufe bleiben unverändert.

### Betroffene Dateien
- `IndustrialTheme.vb`
- `Form1.vb`
- `Form1.Designer.vb`
- `My Project/AssemblyInfo.vb`
- `AENDERUNGSPROTOKOLL.md`

### Teststatus
- VB.NET-Quelltext und Projektstruktur geprüft.
- Windows-Forms-Laufzeittest und vollständiger .NET-Framework-Build müssen auf einem Windows-/Visual-Studio-System erfolgen.

## Version 5.5.12.0 – Updater in Automatic Backup Maker integriert (28.11.2026)

### Änderungen
- Update-Ablauf vollständig in `AutomaticBackupMaker.exe` integriert; die separate `AutomaticBackupUpdater.exe` wird nicht mehr benötigt.
- Versionsprüfung und bisheriger Netzwerk-Updatepfad bleiben erhalten.
- Die Anwendung bereitet die Update-Dateien vor und startet eine temporäre Kopie ihrer eigenen EXE im Update-Helfermodus, damit die laufende Programmdatei sicher ersetzt werden kann. Der Helfer bestätigt seinen Start, bevor das Hauptprogramm geschlossen wird.
- Mehrdateien-Update: Haupt-EXE, alle DLLs im Release-Stammordner, `Help.txt` und Dateien im `Resources`-Ordner werden übernommen, sofern vorhanden.
- `AutomaticBackupMaker.exe.config` wird nur angelegt, wenn lokal noch keine Konfiguration vorhanden ist.
- `settings.csv`, `Daten.csv`, `camera_alarm.config`, `camera_alarm.state`, `Logs`, `FolderStates` und sonstige lokale Nutzdaten werden nicht überschrieben.
- Dateien werden vor dem Austausch in einen lokalen Staging-Ordner kopiert und per SHA-256 geprüft.
- Austausch erfolgt dateiweise mit Sicherung der vorhandenen Dateien; bei Fehlern werden bereits ersetzte Dateien zurückgerollt und die vorherige Programmversion gestartet.
- Die Lösung enthält nur noch das Automatic-Backup-Maker-Projekt; der separate Updater-Projektverweis wurde entfernt.

### Betroffene Dateien
- `UpdateManager.vb`
- `FormConfig.vb`
- `My Project/Application.Designer.vb`
- `AutomaticBackupMaker.slnx`
- `My Project/AssemblyInfo.vb`
- `AENDERUNGSPROTOKOLL.md`

### Migration und Bedienung
- Der eingestellte Updatepfad bleibt der Pfad zur `AutomaticBackupMaker.exe` im Netzwerk-Release-Ordner.
- Der Netzwerkordner muss neben der EXE auch die benötigten Release-DLLs, `Help.txt` und den `Resources`-Ordner enthalten.
- Eine lokale `Update/AutomaticBackupUpdater.exe` ist ab Version 5.5.12.0 nicht mehr erforderlich. Beim einmaligen Wechsel von einer älteren Version kann deren bisheriger Updater noch für die Installation von 5.5.12.0 verwendet werden; alternativ kann die neue EXE einmalig manuell installiert werden. Alte Updater-Dateien können nach erfolgreichem Test entfernt werden.

### Teststatus
- Quellcode, Projektverweise und Update-Datei-Whitelist statisch geprüft.
- Vollständiger Windows-/Visual-Studio-Build und End-to-End-Update mit Rollback müssen auf einem Test-PC ausgeführt werden.

## Version 5.5.11.0 – Einschaltfrist beim Federidentwechsel (23.11.2026)

- Unter TwinCAT / Kamera ist die Einschaltfrist nach Identwechsel einstellbar (0 bis 300 Sekunden, Standard 15 Sekunden).
- Bei neuem Federident unterdrueckt die Anwendung waehrend der Frist Kamera-Alarmmails.
- Bleibt die Federlageerkennung nach Ablauf AUS, wird maximal eine Alarmmail fuer das neue Ident ausgeloest, auch wenn keine neue Abschaltflanke erfolgt.
- Schaltet die Federlageerkennung innerhalb der Frist wieder EIN, wird keine Mail ausgeloest.
- Wird sie nach Ablauf der Frist erneut abgeschaltet, erfolgt die uebliche Alarmierung.
- Ein vor dem Mailversand wieder eingeschalteter Zustand storniert ausstehende Alarmversuche.
- Bei ADS-Verbindungsabbruch wird keine Abschaltung angenommen.
- Bisherige Kamera-HTML-Mails, Backup-Funktionen und Mehrdateien-Updates bleiben erhalten.

Betroffene Dateien: `CameraAlarmMonitor.vb`, `FormConfig.vb`, `My Project/AssemblyInfo.vb`.
Teststatus: Quelltext- und ZIP-Pruefung; vollstaendiger Windows-Build und SPS-Test noch ausstehend.

## Version 5.5.10.0 – Professionelle Backup-Testmail (20.11.2026)

### Änderungen
- Backup-Testmail nutzt jetzt das gleiche HTML-Grundlayout wie die tägliche Backup-Mail.
- Eindeutige blaue TESTMAIL-Kennzeichnung: keine Sicherung ausgelöst.
- Zeigt ZIP-, COPY- und WATCH-Zähler sowie Fehlerübersicht aus der bestehenden Konfigurationsmaske.
- Testmail-Betreff mit eingestelltem Anlagen-/PC-Namen; UTF-8 HTML-Versand ohne Klartext-Alternative.
- Bestehende Mail-Empfänger, SMTP-Einstellungen und heutiger Log-Anhang bleiben erhalten.
- Keine Änderungen an Daily-Mail-Versandlogik, Kameraüberwachung oder Updatefunktion.

### Betroffene Dateien
- `FormConfig.vb`
- `DailyMailLayout.vb`
- `My Project/AssemblyInfo.vb`
- `AENDERUNGSPROTOKOLL.md`

### Teststatus
- Quellcode und ZIP-Struktur statisch geprüft; Windows-Build und realer E-Mail-Versand noch nicht getestet.

## Version 5.5.9.0 – Professionelle Daily-Mail (20.11.2026)

### Änderungen
- Tägliche Backup-Mail als professioneller HTML-Bericht: Tagesübersicht, ZIP/COPY/WATCH-Kennzahlen, Sicherungs- und Fehlerlisten.
- Dateinamen und Fehlermeldungen werden für HTML sicher kodiert.
- Mail-Betreff mit dem eingestellten Anlagennamen.
- Keine Änderungen an der Versandzeit, den bisherigen Bedingungen (keine Mail ohne Ereignisse), SMTP-Konfiguration, Loganhängen oder dem Zurücksetzen der Zähler nach erfolgreichem Versand.
- Kamera-Alarm-Mails und Mehrdateien-Updater bleiben unverändert.

### Betroffene Dateien
- `Form1.vb`
- `DailyMailLayout.vb` (neu)
- `AutomaticBackupMaker.vbproj`
- `My Project/AssemblyInfo.vb`
- `AENDERUNGSPROTOKOLL.md`

### Teststatus
- Projektstruktur und Änderungen statisch geprüft; kein Windows-Build oder realer Mailtest ausgeführt.

## Version 5.5.8.0 – Mehrdateien-Update (19.11.2026)

### Änderungen
- Updater 1.1.0.0 aktualisiert Programmdateien von der bestehenden Netzwerk-EXE-Quelle.
- Alle DLLs im Release-Stammverzeichnis, Help.txt und Resources-Unterordner werden kopiert (wenn vorhanden).
- Die .exe.config wird nur angelegt, wenn sie lokal noch nicht existiert.
- Lokale settings.csv, Daten.csv, camera_alarm.config, camera_alarm.state, Logs, FolderStates und Update bleiben unangetastet.
- Zusatzdateien werden zuerst in einen lokalen Temp-Ordner kopiert, per SHA256 geprüft und gesichert.
- Bei einem Updatefehler oder Startfehler werden sowohl Programmdateien als auch EXE zurückgesetzt.
- Ausschließlich höhere EXE-Assemblyversionen lösen einen Updatevorgang aus.
- Der neue Updater muss EINMALIG auf dem Test-PC unter Update/AutomaticBackupUpdater.exe bereitgestellt werden.

### Betroffene Dateien
- AutomaticBackupMaker/My Project/AssemblyInfo.vb
- AutomaticBackupMaker/AENDERUNGSPROTOKOLL.md
- AutomaticBackupUpdater/Form1.vb
- AutomaticBackupUpdater/ProgramFilesUpdate.vb
- AutomaticBackupUpdater/AutomaticBackupUpdater.vbproj
- AutomaticBackupUpdater/My Project/AssemblyInfo.vb

### Teststatus
- Quellcode und Sicherheits-Whitelist geprüft, kein Windows-Build verfügbar.
- End-to-End-Update, Abbruch/Wiederherstellung und TwinCAT-Anwendung an Test-PC prüfen.

## Version 5.5.7.0 – HTML-MIME-Korrektur Kamera-E-Mails (19.11.2026)

### Änderungen
- HTML-Mails verwenden ausschließlich den explizit gesetzten HTML-Nachrichtentext (`IsBodyHtml = True`) ohne konkurrierende Klartext-Alternative.
- Damit wird verhindert, dass das E-Mail-Programm den HTML-Quelltext als reinen Text darstellt.
- Korrektur für Alarm-Testmail und echte Kamera-Alarmmail.
- Inhalt, Design, ADS-Überwachung, Alarmregeln und bisherige Backup-Funktionen unverändert.

### Betroffene Dateien
- `FormConfig.vb`
- `CameraAlarmMonitor.vb`
- `My Project/AssemblyInfo.vb`
- `AENDERUNGSPROTOKOLL.md`

### Teststatus
- Statische Quellcode-/ZIP-Prüfung durchgeführt.
- Windows-Build und realer Versand mit SMTP/Outlook sind auf Zielsystem zu prüfen.

## Version 5.5.6.0 – Professionelle Kamera-Alarmmail (19.11.2026)

### Änderungen
- Kamera-Alarmmail auf professionelles HTML-Layout umgestellt.
- Betreff ohne "Automatic Backup Maker" und ohne Federident im Betreff.
- Federident nur noch im Mailinhalt.
- PC-Name und AMS Net ID aus der Alarmmail entfernt.
- Zwangsverkettung korrekt dargestellt: `TRUE` = AUS, `FALSE` = EIN.
- Alarm-Testmail im gleichen professionellen Stil überarbeitet.

### Betroffene Dateien
- `CameraAlarmMonitor.vb`
- `FormConfig.vb`
- `My Project/AssemblyInfo.vb`
- `AENDERUNGSPROTOKOLL.md`

### Teststatus
- Quellcode angepasst.
- ZIP-Struktur geprüft.
- Windows-Build und realer Mailtest müssen auf Zielsystem geprüft werden.

## Version 5.5.5.0 – ADS-Kameraalarm (19.11.2026)
- Hintergrundueberwachung per ADS alle zwei Sekunden, auch bei minimiertem Tray-Fenster. ADS ausschliesslich lesend.
- Federlageerkennung: Alarm nur bei nachgewiesener TRUE->FALSE-Flanke. Der erste Messwert sowie Wiederverbindungen erzeugen keine Alarm-Mail.
- Pro Federidentbezeichnung maximal eine Alarm-Mail; Wechsel der Federident gibt Alarm neu frei. Eine leere Federident erzeugt keine Mail.
- Zwangsverkettungsvariable wird nur zur Anzeige in der Alarm-Mail ausgelesen und loest keinen Alarm aus.
- SMTP-Einstellungen des Kamera-Reiters bleiben vom Backup-Mailversand getrennt; bei SMTP-Fehler 30-Sekunden-Wiederholungen, solange die Federident gleich bleibt.
- Nach erfolgreichem Mailversand wird die gemeldete Federident in camera_alarm.state fuer Neustarts gesichert.
- ADS-Fehler werden protokolliert und niemals als Kameraabschaltung interpretiert.
- Neue Standardsymbolpfade fuer TwinCAT-2-GVL mit fuehrendem Punkt; vorhandene gespeicherte Symbolpfade werden nicht ueberschrieben.
- Geaenderte Dateien: CameraAdsConnection.vb, CameraAlarmMonitor.vb, Form1.vb, FormConfig.vb, AutomaticBackupMaker.vbproj, My Project/AssemblyInfo.vb, AENDERUNGSPROTOKOLL.md.
- Teststatus: Quellen und ZIP-Struktur geprueft; echter Windows-Build, ADS-Dauertest und SMTP-Alarmtest auf der Test-SPS stehen aus.

## Version 5.5.4.0 – ADS-Compilerkorrektur (19.11.2026)
- CameraAdsConnection.vb: lokale Schleifenvariable `file` in `dllPath` umbenannt und `System.IO.File.Exists` explizit qualifiziert. Behebt den Namenskonflikt zwischen der Variablen `file` und dem Typ `File` (VB.NET ignoriert Gross-/Kleinschreibung).
- Keine Aenderung der ADS-Leselogik, des SMTP-Versands oder der Backup-Funktionen.
- Versionsangaben in AssemblyInfo.vb angepasst.
- Teststatus: Quellcode- und ZIP-Pruefung bestanden; Windows-Build/ADS-Hardwaretest hier nicht verfuegbar. Andere Warnungen im Screenshot wurden nicht als behoben verifiziert.

## Version 5.5.3.0 – ADS-Verbindungstest (19.11.2026)
- TwinCAT/Kamera: Button "ADS-Verbindung + Variablen testen" und mehrzeilige Ergebnisanzeige.
- Prüfung der AMS Net ID, Verbindung zur SPS über konfigurierte ADS-Route und Port (Standard 801).
- Leseprüfung der zwei BOOL-Variablen und der STRING[256]-Federidentbezeichnung; einzelne Symbolfehler werden angezeigt.
- Beckhoff TwinCAT.Ads.dll wird auf dem Ziel-PC zur Laufzeit geladen, ohne feste DLL-Projektreferenz.
- Ausschließlich lesender Verbindungstest; keine SPS-Ausgänge, kein automatischer Alarmversand.
- Betroffene Dateien: FormConfig.vb, CameraAdsConnection.vb, AutomaticBackupMaker.vbproj, AssemblyInfo.vb, AENDERUNGSPROTOKOLL.md.
- Teststatus: Projekt- und ZIP-Struktur geprüft; Windows-Visual-Studio-Build und echter ADS-Hardwaretest nicht verfügbar.

# Änderungsprotokoll

## 5.5.2.0 – SPS-Symbole vorgegeben (19.11.2026)
- Im Konfigurationsreiter „TwinCAT / Kamera“ drei SPS-Variablen mit ihrem originalen Namen vorbelegt: Federlageerkennung (BOOL), Zwangsverkettung_Aus (BOOL), Federidentbezeichnung (STRING[256]).
- Viertes Feld bleibt als Reserve erhalten. Bestehende, nichtleere Symbol-Einstellungen bleiben beim Laden unverändert.
- Die Alarmbedingung ist ausschließlich die Abschaltung der Federlageerkennung; Zwangsverkettung wird nicht zur Alarmierung genutzt. Produktwechsel dient spaeter zum Zuruecksetzen der einmaligen Alarmierung je Federident.
- Unveraendert: separate SMTP-Testmail und alle Backup-Funktionen; automatische ADS-Ueberwachung und Alarmversand sind noch nicht implementiert.
- Geaenderte Dateien: `FormConfig.vb`, `My Project/AssemblyInfo.vb`, `AENDERUNGSPROTOKOLL.md`.
- Teststatus: Quellen und ZIP-Struktur geprueft; Windows-Build und ADS-Livetest ausstehend.

## 5.5.1.0 – Automatische RESX-Freigabe (19.11.2026)
- Vor der Ressourcenverarbeitung in Visual Studio/MSBuild werden ausschließlich die `.resx`-Dateien dieses Projekts von einer eventuell vorhandenen Windows-Internet-Sicherheitsmarkierung befreit.
- Behebt die typischen MSBuild-Fehler für `Form1.resx`, `FormConfig.resx` und weitere `.resx`-Dateien nach dem Entpacken heruntergeladener ZIPs.
- Kein Eingriff in Kamera-, Backup-, SMTP- oder Updater-Logik.
- Geänderte Dateien: `AutomaticBackupMaker.vbproj`, `My Project/AssemblyInfo.vb`, `AENDERUNGSPROTOKOLL.md`.
- Teststatus: XML-Struktur und RESX-Dateien geprüft; Windows-Build in dieser Umgebung nicht verfügbar.


## 5.5.0.0 – TwinCAT/Kamera-Konfiguration (19.11.2026)
- Neuer Reiter „TwinCAT / Kamera“ in der Konfiguration.
- Konfigurierbare AMS Net ID, ADS-Port und vier BOOL-Symbolpfade.
- Separater SMTP-Server, Port, Absender und beliebig viele Alarm-Empfänger.
- Asynchrone Alarm-Testmail ohne Beeinflussung der bisherigen Backup-Mails.
- Speicherung separat in `camera_alarm.config`; `settings.csv` bleibt unverändert.
- **Noch nicht implementiert:** ADS-Verbindung, Zustandserkennung, automatischer Alarmversand und Wiederholungsversuche. Das Aktivierungsfeld ist daher vorerst nur eine gespeicherte Vorgabe.
- Geänderte Dateien: `FormConfig.vb`, `My Project/AssemblyInfo.vb`, `AENDERUNGSPROTOKOLL.md`.
- Teststatus: Quelltext geprüft; Windows-Build und Live-Tests mit TwinCAT/SMTP ausstehend.
