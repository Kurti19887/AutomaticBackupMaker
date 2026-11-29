Public Class FormRestore

    ' SHA-256-Prüfwerte der Sicherheitskopien
    Private ReadOnly _sicherungsHashes As New Dictionary(Of String, String)(
    StringComparer.OrdinalIgnoreCase)

    Private _restoreAktiv As Boolean = False
    Private prepared As Boolean = False
    Private english As Boolean
    Private ReadOnly selectLanguage As Action(Of String)
    Private germanFlag As Button
    Private englishFlag As Button

    Public ReadOnly Property RestoreAktiv As Boolean
        Get
            Return _restoreAktiv
        End Get
    End Property

    Public Sub PrepareForFirstDisplay(targetSize As Size)
        If prepared OrElse Me.IsDisposed Then Return
        Me.ClientSize = targetSize
        IndustrialTheme.ApplyRestore(Me)
        AddLanguageButtons()
        ApplyLanguagePreference()
        DataGridViewBackups.AutoGenerateColumns = False
        Me.CreateControl()
        DataGridViewBackups.CreateControl()
        prepared = True
    End Sub

    Private Sub FormRestore_Load(sender As Object, e As EventArgs) Handles MyBase.Load
        PrepareForFirstDisplay(Me.ClientSize)
        AktualisiereRestoreZiel()
        LadeProjekte()
    End Sub


    Public Sub RefreshRestoreData()
        If Me.IsDisposed Then Return
        LadeProjekte()
        DataGridViewBackups.Rows.Clear()
        AktualisiereRestoreZiel()
    End Sub

    Private Sub AddLanguageButtons()
        If selectLanguage Is Nothing Then Return
        Dim navigation As Control = Controls("SecondaryNavigation")
        Dim right As Integer = navigation.Controls("SecondaryBackButton").Left - 8
        germanFlag = IndustrialTheme.CreateLanguageButton("DE", "Deutsch", False, selectLanguage)
        englishFlag = IndustrialTheme.CreateLanguageButton("EN", "English", True, selectLanguage)
        englishFlag.SetBounds(right - 62, 17, 62, 24)
        germanFlag.SetBounds(englishFlag.Left - 68, 17, 62, 24)
        For Each button As Button In {germanFlag, englishFlag}
            button.Anchor = AnchorStyles.Top Or AnchorStyles.Right
            navigation.Controls.Add(button)
            button.BringToFront()
        Next
    End Sub

    Friend Sub ApplyLanguagePreference()
        english = String.Equals(My.Settings.PlcChangeLanguage, "EN", StringComparison.OrdinalIgnoreCase)
        Text = "Automatic Backup Maker - " & RestoreTitle()
        LabelProject.Text = Localize("Projekt auswählen:", "Select project:")
        ButtonLoadBackups.Text = Localize("Sicherungen anzeigen", "Show backups")
        ColumnBackupDate.HeaderText = Localize("Datum / Uhrzeit", "Date / time")
        ColumnBackupName.HeaderText = Localize("Sicherungsdatei", "Backup file")
        ColumnBackupSize.HeaderText = Localize("Größe", "Size")
        GroupBoxRestoreTarget.Text = Localize("Wiederherstellungsziel", "Restore destination")
        RadioButtonOriginal.Text = Localize("Im Originalordner wiederherstellen", "Restore to the original folder")
        RadioButtonCustom.Text = Localize("In einem separaten Ordner wiederherstellen", "Restore to a separate folder")
        ButtonBrowseRestore.Text = Localize("Durchsuchen...", "Browse...")
        ButtonStartRestore.Text = RestoreTitle()
        ButtonCloseRestore.Text = Localize("Schließen", "Close")

        Dim navigation As Control = Controls("SecondaryNavigation")
        If navigation IsNot Nothing Then
            navigation.Controls("SecondaryPageTitle").Text = Localize("WIEDERHERSTELLUNG", "RESTORE")
            navigation.Controls("SecondaryBackButton").Text = Localize("ZURÜCK ZUR ÜBERSICHT", "BACK TO OVERVIEW")
            Controls("SecondaryHeader").Controls("SecondaryHeaderSubtitle").Text =
                Localize("WIEDERHERSTELLUNG  |  SICHERUNGSVERWALTUNG", "RESTORE  |  BACKUP MANAGEMENT SYSTEM")
        End If
        If germanFlag IsNot Nothing Then
            IndustrialTheme.StyleLanguageButton(germanFlag, Not english, english)
            IndustrialTheme.StyleLanguageButton(englishFlag, english, english)
        End If
    End Sub

    Private Function Localize(german As String, englishText As String) As String
        Return If(english, englishText, german)
    End Function

    Private Function RestoreTitle() As String
        Return Localize("Wiederherstellen", "Restore")
    End Function

    Private Sub ButtonBrowseRestore_Click(
                     sender As Object,
                    e As EventArgs
                    ) Handles ButtonBrowseRestore.Click

        Using dialog As New FolderBrowserDialog()

            dialog.Description = Localize("Ordner für die Wiederherstellung auswählen", "Select a folder for the restore")

            If dialog.ShowDialog() = DialogResult.OK Then
                TextBoxRestorePath.Text = dialog.SelectedPath
                AktualisiereRestoreButton()
            End If

        End Using

    End Sub

    Private Sub AktualisiereRestoreZiel()

        Dim separat As Boolean = RadioButtonCustom.Checked

        TextBoxRestorePath.Enabled = separat
        ButtonBrowseRestore.Enabled = separat

        AktualisiereRestoreButton()

    End Sub

    Private Sub RestoreZiel_CheckedChanged(
    sender As Object,
    e As EventArgs
        ) Handles RadioButtonOriginal.CheckedChanged,
          RadioButtonCustom.CheckedChanged

        AktualisiereRestoreZiel()

    End Sub

    Private ReadOnly _backupGrid As DataGridView

    Public Sub New(backupGrid As DataGridView, Optional onSelectLanguage As Action(Of String) = Nothing)

        InitializeComponent()

        _backupGrid = backupGrid
        selectLanguage = onSelectLanguage

    End Sub

    Private Sub LadeProjekte()

        ComboBoxProject.Items.Clear()

        For Each row As DataGridViewRow In _backupGrid.Rows

            If row.IsNewRow Then Continue For

            Dim projektName As String =
                Convert.ToString(row.Cells(1).Value).Trim()

            Dim backupModus As String =
                Convert.ToString(row.Cells(5).Value).Trim().ToUpperInvariant()

            If String.IsNullOrWhiteSpace(projektName) Then Continue For

            If backupModus = "ZIP" OrElse
               backupModus = "ZIP_FOLDER" OrElse
               backupModus = "COPY" OrElse
               backupModus = "WATCH" Then

                ComboBoxProject.Items.Add(projektName)

            End If

        Next

        If ComboBoxProject.Items.Count > 0 Then
            ComboBoxProject.SelectedIndex = 0
        End If

    End Sub

    Private Function ErmittleBackupOrdner() As String

        If ComboBoxProject.SelectedItem Is Nothing Then
            Return String.Empty
        End If

        Dim projektName As String =
            ComboBoxProject.SelectedItem.ToString()

        For Each row As DataGridViewRow In _backupGrid.Rows

            If row.IsNewRow Then Continue For

            Dim name As String =
                Convert.ToString(row.Cells(1).Value).Trim()

            If name = projektName Then

                Dim zelle As DataGridViewCell = row.Cells(3)

                If zelle.Tag IsNot Nothing Then
                    Return zelle.Tag.ToString()
                End If

                Return Convert.ToString(zelle.Value)

            End If

        Next

        Return String.Empty

    End Function

    Private Sub LadeSicherungen()

        DataGridViewBackups.Rows.Clear()

        Dim backupOrdner As String = ErmittleBackupOrdner()

        If String.IsNullOrWhiteSpace(backupOrdner) OrElse
           Not IO.Directory.Exists(backupOrdner) Then

            MessageBox.Show(
                Localize("Der Sicherungsordner wurde nicht gefunden.", "The backup folder could not be found."),
                RestoreTitle(),
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning)

            Exit Sub
        End If

        Dim quellPfad As String = ErmittleProjektQuellpfad()

        If String.IsNullOrWhiteSpace(quellPfad) Then
            MessageBox.Show(Localize("Kein Projektpfad vorhanden.", "No project path is configured."))
            Exit Sub
        End If

        Dim ordnerName As String

        If IO.Directory.Exists(quellPfad) Then

            ' ZIP_FOLDER: Name des Rezeptordners
            ordnerName = IO.Path.GetFileName(
        quellPfad.TrimEnd(
            IO.Path.DirectorySeparatorChar,
            IO.Path.AltDirectorySeparatorChar))

        Else

            ' ZIP: Name des Ordners, in dem die Projektdatei liegt
            ordnerName = IO.Path.GetFileName(
        IO.Path.GetDirectoryName(quellPfad))

        End If

        Dim backupModus As String = ErmittleBackupModus()
        Dim dateien As String()

        If backupModus = "COPY" Then

            ' COPY: Dateiname mit Zeitstempel und Original-Endung
            Dim dateiName As String =
        IO.Path.GetFileNameWithoutExtension(quellPfad)

            Dim dateiEndung As String =
        IO.Path.GetExtension(quellPfad)

            dateien = IO.Directory.GetFiles(
        backupOrdner,
        dateiName & "_????????_??????" & dateiEndung)

        ElseIf backupModus = "ZIP" OrElse
       backupModus = "ZIP_FOLDER" Then

            ' ZIP: Sicherungen des Projektordners
            dateien = IO.Directory.GetFiles(
        backupOrdner,
        ordnerName & "_????????_??????.zip")

        Else

            ' WATCH behandeln wir später gesondert
            dateien = New String() {}

        End If

        Array.Sort(dateien)
        Array.Reverse(dateien)

        For Each datei As String In dateien

            Dim info As New IO.FileInfo(datei)

            Dim groesseKB As Double = info.Length / 1024.0

            Dim index As Integer =
                DataGridViewBackups.Rows.Add(
                    info.LastWriteTime.ToString("dd.MM.yyyy HH:mm:ss"),
                    info.Name,
                    groesseKB.ToString("N1") & " KB")

            ' Vollständigen Dateipfad intern speichern
            DataGridViewBackups.Rows(index).Tag = info.FullName

        Next

    End Sub

    Private Sub ButtonLoadBackups_Click(
    sender As Object,
    e As EventArgs
        ) Handles ButtonLoadBackups.Click

        LadeSicherungen()

    End Sub

    Private Function ErmittleProjektQuellpfad() As String

        If ComboBoxProject.SelectedItem Is Nothing Then
            Return String.Empty
        End If

        Dim projektName As String =
            ComboBoxProject.SelectedItem.ToString()

        For Each row As DataGridViewRow In _backupGrid.Rows

            If row.IsNewRow Then Continue For

            Dim name As String =
                Convert.ToString(row.Cells(1).Value).Trim()

            If name = projektName Then

                Dim zelle As DataGridViewCell = row.Cells(2)

                If zelle.Tag IsNot Nothing Then
                    Return zelle.Tag.ToString()
                End If

                Return Convert.ToString(zelle.Value)

            End If

        Next

        Return String.Empty

    End Function

    Private Function ErmittleBackupModus() As String

        If ComboBoxProject.SelectedItem Is Nothing Then
            Return String.Empty
        End If

        Dim projektName As String =
            ComboBoxProject.SelectedItem.ToString()

        For Each row As DataGridViewRow In _backupGrid.Rows

            If row.IsNewRow Then Continue For

            Dim name As String =
                Convert.ToString(row.Cells(1).Value).Trim()

            If name = projektName Then

                Return Convert.ToString(
                    row.Cells(5).Value).Trim().ToUpperInvariant()

            End If

        Next

        Return String.Empty

    End Function

    Private Function ErmittleAusgewaehlteSicherung() As String

        If DataGridViewBackups.SelectedRows.Count = 0 Then
            Return String.Empty
        End If

        Dim zeile As DataGridViewRow =
        DataGridViewBackups.SelectedRows(0)

        If zeile.IsNewRow OrElse zeile.Tag Is Nothing Then
            Return String.Empty
        End If

        Dim dateiPfad As String = zeile.Tag.ToString()

        If Not IO.File.Exists(dateiPfad) Then

            MessageBox.Show(
            Localize("Die ausgewählte Sicherungsdatei wurde nicht gefunden.", "The selected backup file could not be found."),
            RestoreTitle(),
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning)

            Return String.Empty

        End If

        Return dateiPfad

    End Function

    Private Sub ButtonCloseRestore_Click(
    sender As Object,
    e As EventArgs
        ) Handles ButtonCloseRestore.Click

        Me.DialogResult = DialogResult.Cancel

    End Sub

    Private Sub AktualisiereRestoreButton()

        Dim sicherungAusgewaehlt As Boolean =
        DataGridViewBackups.SelectedRows.Count > 0

        Dim modus As String = ErmittleBackupModus()

        Dim zielGueltig As Boolean =
        (RadioButtonCustom.Checked AndAlso
         Not String.IsNullOrWhiteSpace(TextBoxRestorePath.Text)) OrElse
        (RadioButtonOriginal.Checked AndAlso
         (modus = "COPY" OrElse
          modus = "ZIP" OrElse
          modus = "ZIP_FOLDER"))

        ButtonStartRestore.Enabled =
        sicherungAusgewaehlt AndAlso zielGueltig

    End Sub

    Private Sub DataGridViewBackups_SelectionChanged(
    sender As Object,
    e As EventArgs
        ) Handles DataGridViewBackups.SelectionChanged

        AktualisiereRestoreButton()

    End Sub

    Private Function IstSeparatesRestoreZielSicher(
    quellPfad As String,
    zielPfad As String
) As Boolean

        If String.IsNullOrWhiteSpace(quellPfad) OrElse
           String.IsNullOrWhiteSpace(zielPfad) Then
            Return False
        End If

        Try
            Dim originalOrdner As String

            If ErmittleBackupModus() = "ZIP_FOLDER" OrElse
               ErmittleBackupModus() = "WATCH" Then

                originalOrdner = quellPfad

            Else
                originalOrdner = IO.Path.GetDirectoryName(quellPfad)
            End If

            Dim originalVollPfad As String =
                IO.Path.GetFullPath(originalOrdner).TrimEnd(
                    IO.Path.DirectorySeparatorChar,
                    IO.Path.AltDirectorySeparatorChar) &
                IO.Path.DirectorySeparatorChar

            Dim zielVollPfad As String =
                IO.Path.GetFullPath(zielPfad).TrimEnd(
                    IO.Path.DirectorySeparatorChar,
                    IO.Path.AltDirectorySeparatorChar) &
                IO.Path.DirectorySeparatorChar

            ' Originalordner und dessen Unterordner ausschließen
            Return Not zielVollPfad.StartsWith(
                originalVollPfad,
                StringComparison.OrdinalIgnoreCase)

        Catch
            Return False
        End Try

    End Function

    Private Sub ButtonStartRestore_Click(
    sender As Object,
    e As EventArgs) Handles ButtonStartRestore.Click

        Dim hauptForm As Form1 = TryCast(Me.Owner, Form1)

        If hauptForm Is Nothing Then
            MessageBox.Show(
            Localize("Das Hauptfenster wurde nicht gefunden.", "The main window could not be found."),
            RestoreTitle(),
            MessageBoxButtons.OK,
            MessageBoxIcon.Error)
            Return
        End If

        Dim wiederherstellungGestartet As Boolean = False

        Try

            ' Andere Backup-Vorgänge während Restore sperren
            hauptForm.BeginneWiederherstellung()
            wiederherstellungGestartet = True

            Dim sicherungsDatei As String =
            ErmittleAusgewaehlteSicherung()

            Dim quellPfad As String =
            ErmittleProjektQuellpfad()

            Dim modus As String =
            ErmittleBackupModus()

            If String.IsNullOrWhiteSpace(sicherungsDatei) OrElse
           Not IO.File.Exists(sicherungsDatei) Then

                MessageBox.Show(
                Localize("Bitte eine gültige Sicherung auswählen.", "Select a valid backup."),
                RestoreTitle(),
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning)
                Return

            End If

            Select Case modus

                Case "COPY", "ZIP", "ZIP_FOLDER"
                    ' Unterstützter Sicherungsmodus

                Case Else
                    MessageBox.Show(
                    Localize("Dieser Sicherungsmodus wird nicht unterstützt.", "This backup mode is not supported."),
                    RestoreTitle(),
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning)
                    Return

            End Select

            ' ==========================================
            ' Wiederherstellung in separaten Ordner
            ' ==========================================

            If RadioButtonCustom.Checked Then

                Dim zielPfad As String =
                TextBoxRestorePath.Text.Trim()

                If String.IsNullOrWhiteSpace(zielPfad) Then

                    MessageBox.Show(
                    Localize("Bitte einen Zielordner auswählen.", "Select a destination folder."),
                    RestoreTitle(),
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning)
                    Return

                End If

                If Not IstSeparatesRestoreZielSicher(
                quellPfad, zielPfad) Then
                    Return
                End If

                Dim antwort As DialogResult =
                MessageBox.Show(
                    Localize("Soll die ausgewählte Sicherung in einen separaten Ordner wiederhergestellt werden?",
                             "Restore the selected backup to a separate folder?"),
                    RestoreTitle(),
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question)

                If antwort <> DialogResult.Yes Then
                    Return
                End If

                Select Case modus

                    Case "COPY"

                        StelleCopySeparatWiederHer(
                        sicherungsDatei,
                        zielPfad)

                    Case "ZIP", "ZIP_FOLDER"

                        StelleZipSeparatWiederHer(
                        sicherungsDatei,
                        zielPfad)

                End Select

                ' ==========================================
                ' Wiederherstellung am Originalspeicherort
                ' ==========================================

            ElseIf RadioButtonOriginal.Checked Then

                If String.IsNullOrWhiteSpace(quellPfad) Then

                    Throw New IO.IOException(
                    "Der ursprüngliche Projektpfad fehlt.")

                End If

                If Not BestaetigeOriginalRestore() Then
                    Return
                End If

                Select Case modus

                    Case "COPY"

                        StelleCopyOriginalWiederHer(
                        sicherungsDatei,
                        quellPfad)

                    Case "ZIP", "ZIP_FOLDER"

                        Dim originalOrdner As String

                        If modus = "ZIP" Then

                            originalOrdner =
                            IO.Path.GetDirectoryName(quellPfad)

                        Else

                            originalOrdner = quellPfad

                        End If

                        StelleZipOriginalWiederHer(
                        sicherungsDatei,
                        originalOrdner)

                End Select

            Else

                MessageBox.Show(
                Localize("Bitte einen Wiederherstellungsort auswählen.", "Select a restore destination."),
                RestoreTitle(),
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning)
                Return

            End If

            MessageBox.Show(
            Localize("Die Wiederherstellung wurde erfolgreich abgeschlossen.", "The restore completed successfully."),
            RestoreTitle(),
            MessageBoxButtons.OK,
            MessageBoxIcon.Information)

        Catch ex As Exception

            MessageBox.Show(
            Localize("Fehler bei der Wiederherstellung:", "Restore failed:") &
            Environment.NewLine &
            ex.Message,
            RestoreTitle(),
            MessageBoxButtons.OK,
            MessageBoxIcon.Error)

        Finally

            If wiederherstellungGestartet Then
                hauptForm.BeendeWiederherstellung()
            End If

        End Try

    End Sub

    Private Sub StelleZipOriginalWiederHer(
    sicherungsDatei As String,
    originalOrdner As String)

        If String.IsNullOrWhiteSpace(sicherungsDatei) OrElse
       Not IO.File.Exists(sicherungsDatei) Then

            Throw New IO.FileNotFoundException(
            "Die ZIP-Sicherung wurde nicht gefunden.",
            sicherungsDatei)
        End If

        If String.IsNullOrWhiteSpace(originalOrdner) OrElse
       Not IO.Directory.Exists(originalOrdner) Then

            Throw New IO.DirectoryNotFoundException(
            "Der Originalordner wurde nicht gefunden.")
        End If

        Dim zielPfad As String =
        IO.Path.GetFullPath(originalOrdner)

        Dim backupPfad As String =
        IO.Path.GetFullPath(sicherungsDatei)

        Dim tempOrdner As String = String.Empty
        Dim sicherheitsOrdner As String = String.Empty

        ' Originalordner und Sicherungsdatei prüfen
        PruefeVerzeichnisverknuepfungen(zielPfad)
        PruefeDateiverknuepfungen(zielPfad)

        PruefeVerzeichnisverknuepfungen(
        IO.Path.GetDirectoryName(backupPfad))

        If (IO.File.GetAttributes(backupPfad) And
        IO.FileAttributes.ReparsePoint) <> 0 Then

            Throw New IO.IOException(
            "Die ZIP-Sicherung ist eine Verknüpfung.")
        End If

        Try

            ' ZIP prüfen und temporär entpacken
            tempOrdner = EntpackeRestoreZipTemp(backupPfad)

            ' Verhindern, dass das ZIP eine zusätzliche
            ' übergeordnete Ordnerebene enthält
            Dim unterordner As String() =
            IO.Directory.GetDirectories(tempOrdner)

            Dim dateien As String() =
            IO.Directory.GetFiles(tempOrdner)

            If unterordner.Length <> 1 OrElse
                dateien.Length <> 0 Then

                Throw New IO.IOException(
                    "Die ZIP-Ordnerstruktur ist ungültig." &
                    Environment.NewLine &
                    "Es wird genau ein Projektordner erwartet.")
            End If

            ' Projektordner innerhalb des ZIP verwenden
            Dim projektOrdner As String = unterordner(0)

            ' Sicherstellen, dass der Projektordner zum Ziel passt
            If Not String.Equals(
                IO.Path.GetFileName(projektOrdner),
                IO.Path.GetFileName(zielPfad.TrimEnd("\"c, "/"c)),
                StringComparison.OrdinalIgnoreCase) Then

                Throw New IO.IOException(
                    "Der Projektordner im ZIP stimmt nicht " &
                    "mit dem ursprünglichen Projektordner überein.")
            End If

            ' Originalordner vollständig sichern
            sicherheitsOrdner =
            ErstelleOrdnerSicherheitskopie(zielPfad)

            If String.IsNullOrWhiteSpace(sicherheitsOrdner) Then
                Throw New IO.IOException(
                "Die Sicherheitskopie konnte nicht erstellt werden.")
            End If

            ' Dateien aus dem ZIP wiederherstellen
            For Each quellDatei As String In
            IO.Directory.GetFiles(
                projektOrdner,
                    "*",
                IO.SearchOption.AllDirectories)

                Dim relativerPfad As String =
                quellDatei.Substring(projektOrdner.Length).
                TrimStart("\"c, "/"c)

                Dim zielDatei As String =
                IO.Path.Combine(zielPfad, relativerPfad)

                Dim zielOrdner As String =
                IO.Path.GetDirectoryName(zielDatei)

                IO.Directory.CreateDirectory(zielOrdner)

                PruefeVerzeichnisverknuepfungen(zielOrdner)

                Dim tempDatei As String =
                zielDatei & ".restore_temp_" &
                Guid.NewGuid().ToString("N")

                Try

                    IO.File.Copy(quellDatei, tempDatei, False)

                    PruefeDateiSicherheitskopie(
                    quellDatei, tempDatei)

                    If IO.File.Exists(zielDatei) Then

                        If (IO.File.GetAttributes(zielDatei) And
                        IO.FileAttributes.ReparsePoint) <> 0 Then

                            Throw New IO.IOException(
                            "Die Zieldatei ist eine Verknüpfung: " &
                            zielDatei)
                        End If

                        Dim rueckfallDatei As String =
                        zielDatei & ".vor_restore_" &
                        Guid.NewGuid().ToString("N") & ".bak"

                        IO.File.Replace(
                        tempDatei,
                        zielDatei,
                        Nothing)

                    Else

                        If IO.Directory.Exists(zielDatei) Then
                            Throw New IO.IOException(
                            "Am Zieldateipfad existiert ein Ordner: " &
                            zielDatei)
                        End If

                        IO.File.Move(tempDatei, zielDatei)

                    End If

                    PruefeDateiSicherheitskopie(
                    quellDatei, zielDatei)

                Finally

                    If IO.File.Exists(tempDatei) Then
                        Try
                            IO.File.Delete(tempDatei)
                        Catch ex As Exception
                            System.Diagnostics.Debug.WriteLine(
                            ex.Message)
                        End Try
                    End If

                End Try

            Next

        Catch ex As Exception

            Dim meldung As String =
            "Die ZIP-Wiederherstellung ist fehlgeschlagen." &
            Environment.NewLine &
            "Bereits wiederhergestellte Dateien wurden " &
            "nicht automatisch zurückgesetzt."

            If Not String.IsNullOrWhiteSpace(sicherheitsOrdner) Then
                meldung &= Environment.NewLine &
                       "Sicherheitskopie: " & sicherheitsOrdner
            End If

            Throw New IO.IOException(meldung, ex)

        Finally

            If Not String.IsNullOrWhiteSpace(tempOrdner) Then
                BereinigeRestoreTempOrdner(tempOrdner)
            End If

        End Try

    End Sub

    Private Sub StelleZipSeparatWiederHer(
    sicherungsDatei As String,
    zielOrdner As String
)
        ' Eindeutigen Pfad für eine temporäre ZIP-Arbeitskopie vorbereiten
        Dim tempZipDatei As String =
            IO.Path.Combine(
        IO.Path.GetTempPath(),
        "BackupMaker_Zip_" &
        Guid.NewGuid().ToString("N") & ".zip")

        'Merken, ob der Wiederherstellungsordner angelegt wurde
        Dim restoreOrdnerErstellt As Boolean = False

        If Not IO.File.Exists(sicherungsDatei) Then
            Throw New IO.FileNotFoundException(
                "Die Sicherungsdatei wurde nicht gefunden.",
                sicherungsDatei)
        End If

        ' ZIP-Sicherungsdatei auf Verknüpfungen prüfen
        Dim sicherungsAttribute As IO.FileAttributes =
             IO.File.GetAttributes(sicherungsDatei)

        If (sicherungsAttribute And IO.FileAttributes.ReparsePoint) <> 0 Then

            Throw New IO.IOException(
        "Die ZIP-Sicherungsdatei ist eine Verknüpfung:" &
        Environment.NewLine &
        sicherungsDatei)

        End If

        ' Übergeordnete Verzeichnisse der ZIP-Sicherung prüfen
        Dim sicherungsOrdner As String =
    IO.Path.GetDirectoryName(
        IO.Path.GetFullPath(sicherungsDatei))

        PruefeVerzeichnisverknuepfungen(sicherungsOrdner)

        If Not String.Equals(
            IO.Path.GetExtension(sicherungsDatei),
            ".zip",
            StringComparison.OrdinalIgnoreCase) Then

            Throw New IO.InvalidDataException(
                "Die ausgewählte Sicherung ist keine ZIP-Datei.")
        End If


        ' Für jede Wiederherstellung einen neuen Unterordner erstellen
        Dim restoreOrdner As String = IO.Path.Combine(
            zielOrdner,
            "Restore_" &
            DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") & "_" &
            Guid.NewGuid().ToString("N"))

        If IO.Directory.Exists(restoreOrdner) Then
            Throw New IO.IOException(
                "Der Wiederherstellungsordner existiert bereits.")
        End If

        Try

            ' Temporäre ZIP-Arbeitskopie ausschließlich neu erstellen
            ' Bereits vorhandene Dateien dürfen nicht überschrieben werden
            Using quellStream As New IO.FileStream(
            sicherungsDatei,
            IO.FileMode.Open,
            IO.FileAccess.Read,
            IO.FileShare.Read)

                Using zielStream As New IO.FileStream(
                tempZipDatei,
                IO.FileMode.CreateNew,
                IO.FileAccess.Write,
                IO.FileShare.None)

                    quellStream.CopyTo(zielStream)
                    zielStream.Flush(True)

                End Using

            End Using

            ' Temporäre ZIP-Arbeitskopie mit der Sicherung vergleichen
            ' Vollständigen Dateiinhalt mittels SHA-256 prüfen
            PruefeDateiSicherheitskopie(
            sicherungsDatei,
            tempZipDatei)

            ' Temporäre ZIP-Arbeitskopie auf Verknüpfungen prüfen
            Dim tempAttribute As IO.FileAttributes =
            IO.File.GetAttributes(tempZipDatei)

            If (tempAttribute And IO.FileAttributes.ReparsePoint) <> 0 Then

                Throw New IO.IOException(
        "Die temporäre ZIP-Arbeitskopie ist eine Verknüpfung:" &
        Environment.NewLine &
        tempZipDatei)

            End If

            ' Übergeordnete Verzeichnisse der Arbeitskopie prüfen
            PruefeVerzeichnisverknuepfungen(
            IO.Path.GetDirectoryName(
            IO.Path.GetFullPath(tempZipDatei)))

            ' ZIP-Arbeitskopie vollständig prüfen
            PruefeRestoreZip(tempZipDatei)


            ' Verhindern, dass ein bereits vorhandener Ordner verwendet wird
            If IO.Directory.Exists(restoreOrdner) OrElse
                IO.File.Exists(restoreOrdner) Then

                Throw New IO.IOException(
                  "Der Wiederherstellungspfad ist bereits vorhanden: " &
                     restoreOrdner)

            End If

            ' Wiederherstellungsordner anlegen
            ' Der Zielpfad wurde zuvor auf vorhandene Dateien und Ordner geprüft
            Dim neuerRestoreOrdner As IO.DirectoryInfo =
                IO.Directory.CreateDirectory(restoreOrdner)

            ' Prüfen, ob der Ordner erfolgreich angelegt wurde
            If Not neuerRestoreOrdner.Exists Then

                Throw New IO.IOException(
                 "Der Wiederherstellungsordner konnte nicht erstellt werden: " &
                    restoreOrdner)

            End If

            restoreOrdnerErstellt = True

            ' Wiederherstellungsordner und übergeordnete Verzeichnisse
            ' auf symbolische Verknüpfungen und Junctions prüfen
            PruefeVerzeichnisverknuepfungen(restoreOrdner)

            ' Geprüfte Arbeitskopie in den Wiederherstellungsordner entpacken
            IO.Compression.ZipFile.ExtractToDirectory(
                tempZipDatei,
                restoreOrdner)

            ' Entpackten Ordner auf Verzeichnisverknüpfungen prüfen
            PruefeVerzeichnisverknuepfungen(restoreOrdner)

            ' Entpackte Dateien auf symbolische Verknüpfungen prüfen
            PruefeDateiverknuepfungen(restoreOrdner)

        Catch ex As Exception

            ' Keine automatische Löschung des Wiederherstellungsordners.
            ' So vermeiden wir das versehentliche Löschen fremder Dateien.
            If restoreOrdnerErstellt AndAlso
                IO.Directory.Exists(restoreOrdner) Then


                Try

                    MessageBox.Show(
                    Localize("Die ZIP-Wiederherstellung ist fehlgeschlagen.", "The ZIP restore failed.") &
                    Environment.NewLine &
                    Environment.NewLine &
                    Localize("Ein möglicherweise unvollständiger Wiederherstellungsordner bleibt erhalten:",
                             "The restore folder was kept and may be incomplete:") &
                    Environment.NewLine &
                    restoreOrdner &
                    Environment.NewLine &
                    Environment.NewLine &
                    Localize("Bitte den Ordner vor einer manuellen Löschung überprüfen.", "Check the folder before deleting it."),
                    Localize("Wiederherstellung - Prüfung erforderlich", "Restore - review required"),
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning)

                Catch meldungsFehler As Exception

                    System.Diagnostics.Debug.WriteLine(
                    "ZIP-Restore: Warnmeldung konnte nicht angezeigt werden: " &
                    meldungsFehler.Message)

                End Try

            End If

            ' Ursprünglichen Fehler weitergeben
            Throw

        Finally

            ' Temporäre ZIP-Arbeitskopie entfernen
            If IO.File.Exists(tempZipDatei) Then

                Try
                    IO.File.Delete(tempZipDatei)

                Catch loeschFehler As Exception

                    MessageBox.Show(
                Localize("Die temporäre ZIP-Arbeitskopie konnte nicht gelöscht werden:", "The temporary ZIP copy could not be deleted:") &
                Environment.NewLine &
                tempZipDatei &
                Environment.NewLine &
                loeschFehler.Message,
                RestoreTitle(),
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning)

                End Try

            End If

        End Try

    End Sub

    Private Sub StelleCopyOriginalWiederHer(
    sicherungsDatei As String,
    originalDatei As String)

        If String.IsNullOrWhiteSpace(sicherungsDatei) OrElse
       Not IO.File.Exists(sicherungsDatei) Then

            Throw New IO.FileNotFoundException(
            "Die COPY-Sicherung wurde nicht gefunden.",
            sicherungsDatei)
        End If

        If String.IsNullOrWhiteSpace(originalDatei) Then
            Throw New IO.IOException("Der Originalpfad fehlt.")
        End If

        Dim backupPfad As String = IO.Path.GetFullPath(sicherungsDatei)
        Dim zielPfad As String = IO.Path.GetFullPath(originalDatei)
        Dim zielOrdner As String = IO.Path.GetDirectoryName(zielPfad)
        Dim backupOrdner As String = IO.Path.GetDirectoryName(backupPfad)

        If String.Equals(backupPfad, zielPfad,
                     StringComparison.OrdinalIgnoreCase) Then
            Throw New IO.IOException(
            "Sicherung und Original dürfen nicht identisch sein.")
        End If

        If Not IO.Directory.Exists(zielOrdner) Then
            Throw New IO.DirectoryNotFoundException(
            "Der Originalordner existiert nicht.")
        End If

        If IO.Directory.Exists(zielPfad) Then
            Throw New IO.IOException(
            "Am Originalpfad befindet sich ein Verzeichnis.")
        End If

        ' Verknüpfungen ausschließen
        PruefeVerzeichnisverknuepfungen(backupOrdner)
        PruefeVerzeichnisverknuepfungen(zielOrdner)

        If (IO.File.GetAttributes(backupPfad) And
        IO.FileAttributes.ReparsePoint) <> 0 Then

            Throw New IO.IOException(
            "Die Sicherungsdatei ist eine Verknüpfung.")
        End If

        If IO.File.Exists(zielPfad) Then

            If (IO.File.GetAttributes(zielPfad) And
            IO.FileAttributes.ReparsePoint) <> 0 Then

                Throw New IO.IOException(
                "Die Originaldatei ist eine Verknüpfung.")
            End If

        End If

        Dim tempDatei As String =
        zielPfad & ".restore_temp_" & Guid.NewGuid().ToString("N")

        Dim sicherheitskopie As String = String.Empty
        Dim rueckfallDatei As String = String.Empty

        Try

            ' Sicherung in den Originalordner kopieren und prüfen
            IO.File.Copy(backupPfad, tempDatei, False)

            PruefeDateiSicherheitskopie(backupPfad, tempDatei)

            ' Vorhandene Originaldatei absichern
            If IO.File.Exists(zielPfad) Then

                sicherheitskopie = ErstelleSicherheitskopie(zielPfad)

                If String.IsNullOrWhiteSpace(sicherheitskopie) Then
                    Throw New IO.IOException(
                    "Die Sicherheitskopie konnte nicht erstellt werden.")
                End If

                PruefeDateiSicherheitskopie(
                zielPfad, sicherheitskopie)

                IO.File.Replace(tempDatei, zielPfad, Nothing)

            Else

                ' Originaldatei fehlt: geprüfte Datei neu anlegen
                If IO.File.Exists(zielPfad) OrElse
               IO.Directory.Exists(zielPfad) Then

                    Throw New IO.IOException(
                    "Der Originalpfad ist inzwischen belegt.")
                End If

                IO.File.Move(tempDatei, zielPfad)

            End If

            ' Ergebnis kontrollieren
            PruefeDateiSicherheitskopie(backupPfad, zielPfad)

        Catch ex As Exception

            Dim hinweis As String =
            "Die COPY-Wiederherstellung ist fehlgeschlagen."

            If Not String.IsNullOrWhiteSpace(sicherheitskopie) Then
                hinweis &= Environment.NewLine &
                       "Sicherheitskopie: " & sicherheitskopie
            End If

            If Not String.IsNullOrWhiteSpace(rueckfallDatei) AndAlso
           IO.File.Exists(rueckfallDatei) Then

                hinweis &= Environment.NewLine &
                       "Rückfallkopie: " & rueckfallDatei
            End If

            hinweis &= Environment.NewLine &
                   "Bitte die Originaldatei vor einem erneuten " &
                   "Versuch kontrollieren."

            Throw New IO.IOException(hinweis, ex)

        Finally

            ' Temporäre Arbeitsdatei bereinigen
            If IO.File.Exists(tempDatei) Then

                Try
                    IO.File.Delete(tempDatei)

                Catch loeschFehler As Exception

                    System.Diagnostics.Debug.WriteLine(
                    "Temporäre COPY-Datei konnte nicht gelöscht werden: " &
                    tempDatei & " - " & loeschFehler.Message)

                End Try

            End If

        End Try

    End Sub

    Private Sub StelleCopySeparatWiederHer(
    sicherungsDatei As String,
    zielOrdner As String
)

        If Not IO.File.Exists(sicherungsDatei) Then
            Throw New IO.FileNotFoundException(
                "Die Sicherungsdatei wurde nicht gefunden.",
                sicherungsDatei)
        End If

        ' Sicherungsdatei auf symbolische Verknüpfungen prüfen
        Dim sicherungsAttribute As IO.FileAttributes =
            IO.File.GetAttributes(sicherungsDatei)

        If (sicherungsAttribute And IO.FileAttributes.ReparsePoint) <> 0 Then

            Throw New IO.IOException(
        "Die ausgewählte Sicherungsdatei ist eine Verknüpfung:" &
        Environment.NewLine &
        sicherungsDatei)

        End If

        ' Übergeordnete Verzeichnisse der Sicherung prüfen
        Dim sicherungsOrdner As String =
    IO.Path.GetDirectoryName(
        IO.Path.GetFullPath(sicherungsDatei))

        PruefeVerzeichnisverknuepfungen(sicherungsOrdner)

        ' Eindeutigen Wiederherstellungsordner erstellen
        Dim restoreOrdner As String = IO.Path.Combine(
    zielOrdner,
    "Restore_" &
    DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") & "_" &
    Guid.NewGuid().ToString("N"))



        ' Merken, ob der Wiederherstellungsordner angelegt wurde
        Dim restoreOrdnerErstellt As Boolean = False

        Try
            ' Zielpfad unmittelbar vor dem Anlegen erneut prüfen
            If IO.Directory.Exists(restoreOrdner) OrElse
                    IO.File.Exists(restoreOrdner) Then

                Throw New IO.IOException(
                    "Der Wiederherstellungspfad ist bereits vorhanden: " &
                 restoreOrdner)

            End If

            IO.Directory.CreateDirectory(restoreOrdner)

            restoreOrdnerErstellt = True

            ' Wiederherstellungsordner und übergeordnete Verzeichnisse
            ' auf symbolische Verknüpfungen und Junctions prüfen
            PruefeVerzeichnisverknuepfungen(restoreOrdner)

            ' Ursprünglichen Dateinamen ermitteln
            Dim originalName As String =
                IO.Path.GetFileName(ErmittleProjektQuellpfad())

            If String.IsNullOrWhiteSpace(originalName) Then
                Throw New IO.IOException(
                    "Der ursprüngliche Dateiname konnte nicht ermittelt werden.")
            End If

            Dim zielDatei As String =
                IO.Path.Combine(restoreOrdner, originalName)

            ' Sicherungsdatei kopieren
            IO.File.Copy(sicherungsDatei, zielDatei, False)

            ' Kopierte Datei mit der Sicherung vergleichen
            ' SHA-256-Prüfung des vollständigen Dateiinhalts
            PruefeDateiSicherheitskopie(
                sicherungsDatei,
                zielDatei)

            ' Wiederhergestellte Datei auf Verknüpfungen prüfen
            Dim zielAttribute As IO.FileAttributes =
                IO.File.GetAttributes(zielDatei)

            If (zielAttribute And IO.FileAttributes.ReparsePoint) <> 0 Then

                Throw New IO.IOException(
                    "Die wiederhergestellte Datei ist eine Verknüpfung:" &
                    Environment.NewLine &
                    zielDatei)

            End If

            ' Zielordner nach dem Kopieren erneut kontrollieren
            ' Symbolische Verknüpfungen und Junctions erkennen
            PruefeVerzeichnisverknuepfungen(restoreOrdner)

        Catch ex As Exception

            ' Keine automatische Löschung des Wiederherstellungsordners.
            ' Dadurch werden versehentliche Löschungen fremder Daten vermieden.
            If restoreOrdnerErstellt AndAlso
                IO.Directory.Exists(restoreOrdner) Then

                Try

                    MessageBox.Show(
            Localize("Die COPY-Wiederherstellung ist fehlgeschlagen.", "The COPY restore failed.") &
            Environment.NewLine &
            Environment.NewLine &
            Localize("Ein möglicherweise unvollständiger Wiederherstellungsordner bleibt erhalten:",
                     "The restore folder was kept and may be incomplete:") &
            Environment.NewLine &
            restoreOrdner &
            Environment.NewLine &
            Environment.NewLine &
            Localize("Bitte den Ordner vor einer manuellen Löschung überprüfen.", "Check the folder before deleting it."),
            Localize("Wiederherstellung - Prüfung erforderlich", "Restore - review required"),
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning)

                Catch meldungsFehler As Exception

                    System.Diagnostics.Debug.WriteLine(
            "COPY-Restore: Warnmeldung konnte nicht angezeigt werden: " &
            meldungsFehler.Message)

                End Try

            End If

            ' Ursprünglichen Fehler weitergeben
            Throw

        End Try

    End Sub

    Private Function BestaetigeOriginalRestore() As Boolean

        Dim originalPfad As String = ErmittleProjektQuellpfad()

        If String.IsNullOrWhiteSpace(originalPfad) Then
            MessageBox.Show(
                Localize("Der ursprüngliche Projektpfad ist nicht bekannt.", "The original project path is unknown."),
                RestoreTitle(),
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning)

            Return False
        End If

        Dim antwort As DialogResult = MessageBox.Show(
            Localize("ACHTUNG: Wiederherstellung am Originalspeicherort!", "WARNING: Restoring to the original location!") &
            Environment.NewLine & Environment.NewLine &
            Localize("Originalpfad:", "Original path:") & Environment.NewLine &
            originalPfad &
            Environment.NewLine & Environment.NewLine &
            Localize("Bestehende Dateien könnten überschrieben werden.", "Existing files may be overwritten.") &
            Environment.NewLine &
            Localize("Eine laufende Anlage oder SPS könnte dadurch beeinträchtigt werden.",
                     "This could affect running equipment or a PLC.") &
            Environment.NewLine & Environment.NewLine &
            Localize("Möchtest du fortfahren?", "Do you want to continue?"),
            Localize("Original-Wiederherstellung bestätigen", "Confirm restore to the original location"),
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning,
            MessageBoxDefaultButton.Button2)

        Return antwort = DialogResult.Yes

    End Function

    Private Function ErstelleSicherheitskopie(
    dateiPfad As String) As String

        If String.IsNullOrWhiteSpace(dateiPfad) OrElse
       Not IO.File.Exists(dateiPfad) Then

            Throw New IO.FileNotFoundException(
            "Die Originaldatei wurde nicht gefunden.",
            dateiPfad)
        End If

        ' Zentraler Ordner für Sicherheitskopien
        Dim sicherungsOrdner As String =
        IO.Path.Combine(
            Application.StartupPath,
            "Restore_Sicherungen")

        IO.Directory.CreateDirectory(sicherungsOrdner)

        ' Eindeutiger Dateiname
        Dim sicherungsPfad As String =
        IO.Path.Combine(
            sicherungsOrdner,
            IO.Path.GetFileName(dateiPfad) &
            ".pre_restore_" &
            DateTime.Now.ToString("yyyyMMdd_HHmmss") &
            "_" & Guid.NewGuid().ToString("N") &
            ".bak")

        ' Sicherheitskopie erstellen
        IO.File.Copy(dateiPfad, sicherungsPfad, False)

        ' Sicherheitskopie überprüfen
        PruefeDateiSicherheitskopie(
        dateiPfad,
        sicherungsPfad)

        ' Hash für spätere Rücksicherung merken
        _sicherungsHashes(sicherungsPfad) =
        BerechneDateiHash(sicherungsPfad)

        Return sicherungsPfad

    End Function

    Private Function ErstelleOrdnerSicherheitskopie(
    originalOrdner As String) As String

        If Not IO.Directory.Exists(originalOrdner) Then
            Return String.Empty
        End If

        ' Originalordner prüfen
        PruefeVerzeichnisverknuepfungen(originalOrdner)
        PruefeDateiverknuepfungen(originalOrdner)

        ' Zentraler Speicherort
        Dim basisOrdner As String =
        "C:\BackupMaker_Restore_Sicherungen"

        Dim originalPfad As String =
        IO.Path.GetFullPath(originalOrdner).TrimEnd("\"c, "/"c)

        ' Sicherheitskopie darf nicht innerhalb des Originals liegen
        Dim basisPfad As String =
        IO.Path.GetFullPath(basisOrdner).TrimEnd("\"c, "/"c)

        If basisPfad.StartsWith(
        originalPfad & "\",
        StringComparison.OrdinalIgnoreCase) OrElse
       String.Equals(basisPfad, originalPfad,
                     StringComparison.OrdinalIgnoreCase) Then

            Throw New IO.IOException(
            "Der Sicherheitsordner darf nicht im Projektordner liegen.")
        End If

        IO.Directory.CreateDirectory(basisOrdner)
        PruefeVerzeichnisverknuepfungen(basisOrdner)

        ' Eindeutigen Ordner für jede Wiederherstellung anlegen
        Dim sicherungsOrdner As String =
        IO.Path.Combine(
            basisOrdner,
            IO.Path.GetFileName(originalPfad) &
            ".pre_restore_" &
            DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") &
            "_" & Guid.NewGuid().ToString("N"))

        If IO.Directory.Exists(sicherungsOrdner) OrElse
       IO.File.Exists(sicherungsOrdner) Then

            Throw New IO.IOException(
            "Der Sicherheitsordner existiert bereits.")
        End If

        IO.Directory.CreateDirectory(sicherungsOrdner)

        Try

            PruefeVerzeichnisverknuepfungen(sicherungsOrdner)

            ' Alle Dateien einschließlich Unterordner kopieren
            For Each datei As String In
            IO.Directory.GetFiles(
                originalPfad,
                "*",
                IO.SearchOption.AllDirectories)

                Dim relativerPfad As String =
                datei.Substring(originalPfad.Length).
                TrimStart("\"c, "/"c)

                Dim zielDatei As String =
                IO.Path.Combine(sicherungsOrdner, relativerPfad)

                IO.Directory.CreateDirectory(
                IO.Path.GetDirectoryName(zielDatei))

                IO.File.Copy(datei, zielDatei, False)

                ' Inhalt prüfen
                PruefeDateiSicherheitskopie(datei, zielDatei)

                ' Hash speichern
                _sicherungsHashes(zielDatei) =
                BerechneDateiHash(zielDatei)

            Next

            PruefeVerzeichnisverknuepfungen(sicherungsOrdner)
            PruefeDateiverknuepfungen(sicherungsOrdner)

            ' Vollständigkeit prüfen
            PruefeOrdnerSicherheitskopie(
            originalPfad,
            sicherungsOrdner)

        Catch ex As Exception

            ' Hash-Einträge der unvollständigen Sicherung entfernen
            Dim praefix As String =
            IO.Path.GetFullPath(sicherungsOrdner).
            TrimEnd("\"c, "/"c) & "\"

            For Each hashPfad As String In
            New List(Of String)(_sicherungsHashes.Keys)

                If hashPfad.StartsWith(
                praefix,
                StringComparison.OrdinalIgnoreCase) Then

                    _sicherungsHashes.Remove(hashPfad)

                End If

            Next

            ' Unvollständige Sicherheitskopie entfernen
            Try
                If IO.Directory.Exists(sicherungsOrdner) Then
                    IO.Directory.Delete(sicherungsOrdner, True)
                End If
            Catch loeschFehler As Exception
                Throw New IO.IOException(
                "Sicherheitskopie fehlgeschlagen. " &
                "Unvollständiger Ordner konnte nicht gelöscht werden: " &
                sicherungsOrdner,
                New AggregateException(ex, loeschFehler))
            End Try

            Throw

        End Try

        Return sicherungsOrdner

    End Function

    Private Sub PruefeRestoreZip(zipPfad As String)

        If Not IO.File.Exists(zipPfad) Then
            Throw New IO.FileNotFoundException(
                "Die ausgewählte Sicherung wurde nicht gefunden.",
                zipPfad)
        End If

        ' Dateigröße vor der ZIP-Prüfung erfassen
        Dim zipGroesseVorher As Long =
    New IO.FileInfo(zipPfad).Length

        ' ZIP-Archiv auf ungültige Windows-Dateinamen prüfen
        PruefeWindowsDateinamen(zipPfad)

        Using archiv As IO.Compression.ZipArchive =
            IO.Compression.ZipFile.OpenRead(zipPfad)

            ' Maximale entpackte Gesamtgröße: 10 GB
            Const maximaleEntpackteGroesse As Long =
             10L * 1024L * 1024L * 1024L

            Dim gesamteEntpackteGroesse As Long = 0

            If archiv.Entries.Count = 0 Then
                Throw New IO.InvalidDataException(
                    "Das ZIP-Archiv ist leer.")
            End If

            ' Maximale Anzahl von ZIP-Einträgen begrenzen
            Const maximaleAnzahlEintraege As Integer = 100000

            If archiv.Entries.Count > maximaleAnzahlEintraege Then

                Throw New IO.InvalidDataException(
        "Das ZIP-Archiv enthält zu viele Einträge." &
        Environment.NewLine &
        "Maximal erlaubt: " &
        maximaleAnzahlEintraege.ToString("N0") &
        Environment.NewLine &
        "Vorhanden: " &
        archiv.Entries.Count.ToString("N0"))

            End If

            ' Bereits verwendete ZIP-Pfade erfassen
            Dim verwendetePfade As New System.Collections.Generic.HashSet(Of String)(
                    StringComparer.OrdinalIgnoreCase)

            ' Dateieinträge getrennt von Verzeichnissen erfassen
            Dim dateiPfade As New System.Collections.Generic.HashSet(Of String)(
                    StringComparer.OrdinalIgnoreCase)

            For Each eintrag As IO.Compression.ZipArchiveEntry In archiv.Entries

                ' Symbolische Verknüpfungen im ZIP-Archiv erkennen
                ' Bei Unix-ZIP-Einträgen steht der Dateityp in den oberen 16 Bit.
                Dim unixDateityp As Integer =
                    (eintrag.ExternalAttributes >> 16) And &HF000

                If unixDateityp = &HA000 Then

                    Throw New IO.InvalidDataException(
                     "Das ZIP-Archiv enthält eine symbolische Verknüpfung:" &
                        Environment.NewLine &
                        eintrag.FullName)

                End If

                ' Windows-ReparsePoint-Attribut im ZIP-Eintrag prüfen
                ' Die Prüfung erfolgt vorsorglich unabhängig vom Herkunftssystem.
                Dim windowsAttribute As Integer =
                    eintrag.ExternalAttributes And &HFFFF

                If (windowsAttribute And CInt(IO.FileAttributes.ReparsePoint)) <> 0 Then

                    Throw New IO.InvalidDataException(
                        "Das ZIP-Archiv enthält einen Eintrag mit " &
                        "möglichem Windows-Verknüpfungsattribut:" &
                        Environment.NewLine &
                        eintrag.FullName)

                End If

                Dim pfad As String =
                    eintrag.FullName.Replace("/"c, "\"c)

                ' Doppelte Dateipfade verhindern
                Dim vergleichsPfad As String =
                    pfad.TrimEnd("\"c)

                If Not verwendetePfade.Add(vergleichsPfad) Then

                    Throw New IO.InvalidDataException(
                         "Doppelter Dateipfad im ZIP-Archiv: " &
                        eintrag.FullName)

                End If

                ' Tatsächliche Dateien im ZIP-Archiv erfassen
                If Not String.IsNullOrEmpty(eintrag.Name) Then

                    dateiPfade.Add(vergleichsPfad)

                End If

                If IO.Path.IsPathRooted(pfad) OrElse
                   pfad.StartsWith("\") OrElse
                   pfad.Split("\"c).Contains("..") OrElse
                   pfad.Contains(":"c) Then

                    Throw New IO.InvalidDataException(
                        "Unzulässiger Dateipfad im ZIP-Archiv: " &
                        eintrag.FullName)

                End If

                ' Auffällige Kompressionsverhältnisse erkennen
                If Not String.IsNullOrEmpty(eintrag.Name) Then

                    Const maximalesKompressionsverhaeltnis As Long = 1000

                    If eintrag.Length > 0 Then

                        If eintrag.CompressedLength = 0 OrElse
           eintrag.Length \ maximalesKompressionsverhaeltnis >
           eintrag.CompressedLength Then

                            Throw New IO.InvalidDataException(
                "Verdächtig hohes Kompressionsverhältnis " &
                "im ZIP-Archiv:" &
                Environment.NewLine &
                eintrag.FullName)

                        End If

                    End If

                End If

                ' Unkomprimierte Dateigrößen aufsummieren
                If Not String.IsNullOrEmpty(eintrag.Name) Then

                    Dim dateiGroesse As Long = eintrag.Length

                    ' Größenüberschreitung ohne Überlauf prüfen
                    If dateiGroesse > maximaleEntpackteGroesse -
                      gesamteEntpackteGroesse Then

                        Throw New IO.InvalidDataException(
                         "Das ZIP-Archiv überschreitet die maximal " &
                         "zulässige entpackte Gesamtgröße von 10 GB.")

                    End If

                    gesamteEntpackteGroesse += dateiGroesse

                End If

                ' Dateiinhalt vollständig auf Lesbarkeit prüfen
                If Not String.IsNullOrEmpty(eintrag.Name) Then

                    Using stream As IO.Stream = eintrag.Open()

                        Dim buffer(8191) As Byte
                        Dim geleseneBytes As Long = 0
                        Dim anzahlBytes As Integer

                        Do
                            anzahlBytes = stream.Read(buffer, 0, buffer.Length)

                            If anzahlBytes = 0 Then Exit Do

                            If CLng(anzahlBytes) > eintrag.Length - geleseneBytes Then

                                Throw New IO.InvalidDataException(
                "Die tatsächlich gelesenen ZIP-Daten " &
                "überschreiten die zulässige Gesamtgröße.")
                            End If

                            geleseneBytes += anzahlBytes

                        Loop

                        If geleseneBytes <> eintrag.Length Then

                            Throw New IO.InvalidDataException(
            "Die tatsächliche Dateigröße stimmt nicht " &
            "mit den ZIP-Angaben überein:" &
            Environment.NewLine &
            eintrag.FullName)

                        End If

                    End Using

                End If

            Next

            ' Prüfen, ob ein Dateipfad gleichzeitig
            ' als übergeordnetes Verzeichnis verwendet wird
            For Each dateiPfad As String In dateiPfade

                Dim pfadPraefix As String =
                    dateiPfad & IO.Path.DirectorySeparatorChar

                For Each verwendeterPfad As String In verwendetePfade

                    If verwendeterPfad.StartsWith(
                        pfadPraefix,
                        StringComparison.OrdinalIgnoreCase) Then

                        Throw New IO.InvalidDataException(
                            "Datei-Verzeichnis-Konflikt im ZIP-Archiv:" &
                            Environment.NewLine &
                            dateiPfad &
                            Environment.NewLine &
                            verwendeterPfad)

                    End If

                Next

            Next

        End Using

        ' Prüfen, ob sich die ZIP-Dateigröße verändert hat
        Dim zipGroesseNachher As Long =
            New IO.FileInfo(zipPfad).Length

        If zipGroesseVorher <> zipGroesseNachher Then

            Throw New IO.IOException(
                "Die ZIP-Sicherung wurde während der Prüfung verändert." &
                Environment.NewLine &
                "Die Wiederherstellung wird aus Sicherheitsgründen abgebrochen.")

        End If

    End Sub

    Private Function EntpackeRestoreZipTemp(zipPfad As String) As String

        ' ZIP-Archiv vorher prüfen
        PruefeRestoreZip(zipPfad)

        ' Eindeutigen temporären Ordner erstellen
        Dim tempOrdner As String =
            IO.Path.Combine(
                IO.Path.GetTempPath(),
                "BackupMaker_Restore_" &
                Guid.NewGuid().ToString("N"))

        IO.Directory.CreateDirectory(tempOrdner)

        Try

            ' ZIP vollständig in temporären Ordner entpacken
            IO.Compression.ZipFile.ExtractToDirectory(
                zipPfad, tempOrdner)

            ' Entpackten Ordner auf Verzeichnisverknüpfungen prüfen
            PruefeVerzeichnisverknuepfungen(tempOrdner)

            ' Entpackte Dateien auf symbolische Verknüpfungen prüfen
            PruefeDateiverknuepfungen(tempOrdner)

            Return tempOrdner

        Catch

            ' Temporären Ordner bei Fehler entfernen
            If IO.Directory.Exists(tempOrdner) Then
                IO.Directory.Delete(tempOrdner, True)
            End If

            Throw

        End Try

    End Function

    Private Sub LoescheRestoreTempOrdner(tempOrdner As String)

        If String.IsNullOrWhiteSpace(tempOrdner) Then Exit Sub

        Dim basisOrdner As String =
            IO.Path.GetFullPath(IO.Path.GetTempPath())

        Dim vollstaendigerPfad As String =
            IO.Path.GetFullPath(tempOrdner)

        ' Nur unmittelbar unterhalb des Temp-Verzeichnisses
        ' angelegte Restore-Ordner zulassen
        Dim elternOrdner As String =
            IO.Path.GetDirectoryName(
                vollstaendigerPfad.TrimEnd("\"c, "/"c))

        If Not String.Equals(
            elternOrdner.TrimEnd("\"c, "/"c),
            basisOrdner.TrimEnd("\"c, "/"c),
            StringComparison.OrdinalIgnoreCase) Then

            Throw New IO.IOException(
                "Ungültiger temporärer Wiederherstellungsordner.")

        End If

        If Not IO.Path.GetFileName(
            vollstaendigerPfad.TrimEnd("\"c, "/"c)).
            StartsWith("BackupMaker_Restore_",
                       StringComparison.OrdinalIgnoreCase) Then

            Throw New IO.IOException(
                "Der Ordner ist kein Wiederherstellungsordner.")

        End If

        If IO.Directory.Exists(vollstaendigerPfad) Then
            IO.Directory.Delete(vollstaendigerPfad, True)
        End If

    End Sub

    Private Sub BereinigeRestoreTempOrdner(tempOrdner As String)

        If String.IsNullOrWhiteSpace(tempOrdner) Then Exit Sub

        Try
            LoescheRestoreTempOrdner(tempOrdner)

        Catch ex As Exception

            MessageBox.Show(
                Localize("Der temporäre Wiederherstellungsordner konnte nicht gelöscht werden:", "The temporary restore folder could not be deleted:") &
                Environment.NewLine &
                tempOrdner &
                Environment.NewLine &
                ex.Message,
                Localize("Hinweis zur Wiederherstellung", "Restore notice"),
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning)

        End Try

    End Sub

    Private Sub PruefeOrdnerSicherheitskopie(
    originalOrdner As String,
    sicherungsOrdner As String)

        If String.IsNullOrWhiteSpace(sicherungsOrdner) OrElse
           Not IO.Directory.Exists(sicherungsOrdner) Then

            Throw New IO.IOException(
                "Die Sicherheitskopie wurde nicht gefunden.")

        End If

        For Each originalDatei As String In
            IO.Directory.GetFiles(
                originalOrdner, "*",
                IO.SearchOption.AllDirectories)

            Dim relativerPfad As String =
                originalDatei.Substring(
                    originalOrdner.TrimEnd("\"c).Length).
                    TrimStart("\"c)

            Dim sicherungsDatei As String =
                IO.Path.Combine(sicherungsOrdner, relativerPfad)

            If Not IO.File.Exists(sicherungsDatei) Then
                Throw New IO.IOException(
                    "Datei fehlt in der Sicherheitskopie: " &
                    relativerPfad)
            End If

            Dim originalInfo As New IO.FileInfo(originalDatei)
            Dim sicherungsInfo As New IO.FileInfo(sicherungsDatei)

            If originalInfo.Length <> sicherungsInfo.Length Then
                Throw New IO.IOException(
                    "Dateigröße stimmt nicht überein: " &
                    relativerPfad)
            End If

            ' Dateiinhalt mit SHA-256 vergleichen
            Dim originalHash As Byte()
            Dim sicherungsHash As Byte()

            Using sha As System.Security.Cryptography.SHA256 =
                System.Security.Cryptography.SHA256.Create()

                Using stream As IO.FileStream = IO.File.OpenRead(originalDatei)
                    originalHash = sha.ComputeHash(stream)
                End Using

                Using stream As IO.FileStream = IO.File.OpenRead(sicherungsDatei)
                    sicherungsHash = sha.ComputeHash(stream)
                End Using

            End Using

            If Not System.Linq.Enumerable.SequenceEqual(
                originalHash, sicherungsHash) Then

                Throw New IO.IOException(
                    "Dateiinhalt stimmt nicht überein: " &
                    relativerPfad)

            End If

        Next

        ' Prüfen, ob die Sicherheitskopie zusätzliche Dateien enthält
        For Each sicherungsDatei As String In
            IO.Directory.GetFiles(
                sicherungsOrdner, "*",
                IO.SearchOption.AllDirectories)

            Dim relativerPfad As String =
                sicherungsDatei.Substring(
                    sicherungsOrdner.TrimEnd("\"c).Length).
                    TrimStart("\"c)

            Dim originalDatei As String =
                IO.Path.Combine(originalOrdner, relativerPfad)

            If Not IO.File.Exists(originalDatei) Then

                Throw New IO.IOException(
                    "Zusätzliche Datei in der Sicherheitskopie: " &
                    relativerPfad)

            End If

        Next

    End Sub

    Private Sub PruefeDateiSicherheitskopie(
    originalDatei As String,
    sicherungsDatei As String)

        If Not IO.File.Exists(originalDatei) Then
            Throw New IO.FileNotFoundException(
                "Die Originaldatei wurde nicht gefunden.",
                originalDatei)
        End If

        If String.IsNullOrWhiteSpace(sicherungsDatei) OrElse
           Not IO.File.Exists(sicherungsDatei) Then

            Throw New IO.IOException(
                "Die Sicherheitskopie wurde nicht gefunden.")
        End If

        Dim originalHash As Byte()
        Dim sicherungsHash As Byte()

        Using sha As System.Security.Cryptography.SHA256 =
            System.Security.Cryptography.SHA256.Create()

            Using stream As IO.FileStream =
                IO.File.OpenRead(originalDatei)

                originalHash = sha.ComputeHash(stream)

            End Using

            Using stream As IO.FileStream =
                IO.File.OpenRead(sicherungsDatei)

                sicherungsHash = sha.ComputeHash(stream)

            End Using

        End Using

        If Not System.Linq.Enumerable.SequenceEqual(
            originalHash, sicherungsHash) Then

            Throw New IO.IOException(
                "Die Sicherheitskopie stimmt nicht " &
                "mit der Originaldatei überein.")

        End If

    End Sub

    Private Sub StelleOriginalDateiWiederHer(
    originalDatei As String,
    sicherungsDatei As String)

        If String.IsNullOrWhiteSpace(sicherungsDatei) OrElse
           Not IO.File.Exists(sicherungsDatei) Then

            Throw New IO.IOException(
                "Die Sicherheitskopie für die Rücksicherung fehlt.")

        End If

        ' Gespeicherten SHA-256-Prüfwert überprüfen
        Dim gespeicherterHash As String = Nothing

        If Not _sicherungsHashes.TryGetValue(
    sicherungsDatei, gespeicherterHash) Then

            Throw New IO.IOException(
        "Für die Sicherheitskopie ist kein Prüfwert vorhanden:" &
        Environment.NewLine &
        sicherungsDatei)

        End If

        Dim aktuellerHash As String =
    BerechneDateiHash(sicherungsDatei)

        If Not String.Equals(
    gespeicherterHash,
    aktuellerHash,
    StringComparison.OrdinalIgnoreCase) Then

            Throw New IO.IOException(
        "Die Sicherheitskopie wurde verändert:" &
        Environment.NewLine &
        sicherungsDatei)

        End If

        ' Ordner der Sicherheitskopie auf Verknüpfungen prüfen
        Dim sicherungsVerzeichnis As String =
          IO.Path.GetDirectoryName(
        IO.Path.GetFullPath(sicherungsDatei))

        PruefeVerzeichnisverknuepfungen(sicherungsVerzeichnis)

        ' Symbolische Dateiverknüpfungen nicht zulassen
        Dim sicherungsAttribute As IO.FileAttributes =
             IO.File.GetAttributes(sicherungsDatei)

        If (sicherungsAttribute And IO.FileAttributes.ReparsePoint) <> 0 Then

            Throw New IO.IOException(
        "Die Sicherheitskopie ist eine Dateiverknüpfung:" &
        Environment.NewLine &
        sicherungsDatei)

        End If

        Dim zielOrdner As String =
            IO.Path.GetDirectoryName(originalDatei)

        If Not IO.Directory.Exists(zielOrdner) Then
            Throw New IO.DirectoryNotFoundException(
                "Der ursprüngliche Zielordner existiert nicht mehr.")
        End If

        ' Zielordner einschließlich übergeordneter Ordner prüfen
        PruefeVerzeichnisverknuepfungen(zielOrdner)

        ' Vorhandene Originaldatei auf Verknüpfungen prüfen
        If IO.File.Exists(originalDatei) Then

            Dim originalAttribute As IO.FileAttributes =
        IO.File.GetAttributes(originalDatei)

            If (originalAttribute And IO.FileAttributes.ReparsePoint) <> 0 Then

                Throw New IO.IOException(
            "Die Originaldatei ist eine symbolische Verknüpfung:" &
            Environment.NewLine &
            originalDatei)

            End If

        End If

        ' Zunächst eine temporäre Rücksicherungsdatei erstellen
        Dim tempDatei As String =
            IO.Path.Combine(
                zielOrdner,
                IO.Path.GetFileName(originalDatei) &
                ".rollback_" & Guid.NewGuid().ToString("N"))

        Dim rueckfallDatei As String = String.Empty

        Try

            IO.File.Copy(sicherungsDatei, tempDatei, False)

            ' Temporäre Datei mit Sicherheitskopie vergleichen
            PruefeDateiSicherheitskopie(
                sicherungsDatei, tempDatei)

            If IO.File.Exists(originalDatei) Then

                ' Originaldatei durch geprüfte Sicherheitskopie ersetzen
                IO.File.Replace(
                    tempDatei,
                    originalDatei,
                    Nothing)

            Else

                ' Originaldatei existiert nicht mehr
                IO.File.Move(tempDatei, originalDatei)

            End If

            ' Wiederhergestellte Originaldatei vollständig prüfen
            ' SHA-256-Vergleich mit der geprüften Sicherheitskopie
            PruefeDateiSicherheitskopie(
                sicherungsDatei,
                originalDatei)

        Catch ex As Exception

            ' Rückfallkopie bei einem Fehler erhalten
            If Not String.IsNullOrWhiteSpace(rueckfallDatei) AndAlso
               IO.File.Exists(rueckfallDatei) Then

                Throw New IO.IOException(
                    "Die Wiederherstellung ist fehlgeschlagen." &
                    Environment.NewLine &
                    "Die bisherige Originaldatei wurde als Rückfallkopie erhalten:" &
                    Environment.NewLine &
                    rueckfallDatei &
                    Environment.NewLine &
                    "Bitte die Dateien vor einer erneuten Wiederherstellung prüfen.",
                    ex)

            End If

            Throw

        Finally

            ' Temporäre Rücksicherungsdatei bereinigen
            If IO.File.Exists(tempDatei) Then

                Try

                    IO.File.Delete(tempDatei)

                Catch loeschFehler As Exception

                    System.Diagnostics.Debug.WriteLine(
                "Temporäre Rücksicherungsdatei konnte nicht gelöscht werden: " &
                tempDatei & " - " & loeschFehler.Message)

                    MessageBox.Show(
                Localize("Die temporäre Rücksicherungsdatei konnte nicht gelöscht werden:", "The temporary restore file could not be deleted:") &
                Environment.NewLine &
                tempDatei &
                Environment.NewLine &
                loeschFehler.Message,
                Localize("Wiederherstellung - Bereinigung fehlgeschlagen", "Restore - cleanup failed"),
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning)

                End Try

            End If

        End Try

    End Sub

    Private Sub StelleFehlendeOriginalDateienWiederHer(
    originalOrdner As String,
    sicherungsOrdner As String)

        If Not IO.Directory.Exists(sicherungsOrdner) Then
            Throw New IO.DirectoryNotFoundException(
                "Der Sicherheitsordner wurde nicht gefunden.")
        End If

        If Not IO.Directory.Exists(originalOrdner) Then
            Throw New IO.DirectoryNotFoundException(
                "Der Originalordner wurde nicht gefunden.")
        End If

        For Each sicherungsDatei As String In
            IO.Directory.GetFiles(
                sicherungsOrdner,
                "*",
                IO.SearchOption.AllDirectories)

            Dim relativerPfad As String =
                sicherungsDatei.Substring(
                    sicherungsOrdner.TrimEnd("\"c).Length).
                    TrimStart("\"c)

            Dim originalDatei As String =
                IO.Path.Combine(originalOrdner, relativerPfad)

            ' Nur fehlende Dateien wiederherstellen
            If Not IO.File.Exists(originalDatei) Then

                ' Verhindern, dass ein vorhandenes Verzeichnis
                ' als fehlende Datei behandelt wird
                If IO.Directory.Exists(originalDatei) Then

                    Throw New IO.IOException(
        "Am vorgesehenen Dateipfad existiert bereits " &
        "ein Verzeichnis:" &
        Environment.NewLine &
        originalDatei)

                End If

                Dim zielOrdner As String =
                    IO.Path.GetDirectoryName(originalDatei)

                IO.Directory.CreateDirectory(zielOrdner)

                ' Zielverzeichnis vor dem Kopieren auf Verknüpfungen prüfen
                PruefeVerzeichnisverknuepfungen(zielOrdner)

                ' Sicherheitskopie vor dem Kopieren auf Veränderungen prüfen
                Dim gespeicherterHash As String = Nothing

                If Not _sicherungsHashes.TryGetValue(
                    sicherungsDatei, gespeicherterHash) Then

                    Throw New IO.IOException(
                        "Für die Sicherheitskopie fehlt der SHA-256-Prüfwert:" &
                        Environment.NewLine &
                        sicherungsDatei)

                End If

                ' Sicherheitskopie vor der Wiederherstellung prüfen
                Dim aktuellerHash As String =
                     BerechneDateiHash(sicherungsDatei)

                If Not String.Equals(
                    gespeicherterHash,
                    aktuellerHash,
                    StringComparison.OrdinalIgnoreCase) Then

                    Throw New IO.IOException(
                     "Die Sicherheitskopie wurde verändert:" &
                        Environment.NewLine &
                        sicherungsDatei)

                End If

                ' Eindeutigen temporären Dateipfad vorbereiten
                Dim tempDatei As String =
                    IO.Path.Combine(
                    zielOrdner,
                    IO.Path.GetFileName(originalDatei) &
                    ".restore_temp_" & Guid.NewGuid().ToString("N"))

                Try

                    ' Sicherheitskopie zunächst temporär kopieren
                    IO.File.Copy(
                    sicherungsDatei,
                    tempDatei,
                     False)

                    ' Temporäre Datei auf Vollständigkeit prüfen
                    PruefeDateiSicherheitskopie(
                     sicherungsDatei,
                        tempDatei)

                    ' Erst nach erfolgreicher Prüfung am Ziel ablegen
                    ' Prüfen, ob der ursprüngliche Dateipfad inzwischen belegt ist
                    If IO.File.Exists(originalDatei) OrElse
                     IO.Directory.Exists(originalDatei) Then

                        Throw New IO.IOException(
                        "Der ursprüngliche Dateipfad ist inzwischen belegt:" &
                            Environment.NewLine &
                            originalDatei &
                            Environment.NewLine &
                            "Die vorhandenen Daten werden nicht überschrieben.")

                    End If
                    IO.File.Move(tempDatei, originalDatei)

                Catch ex As Exception

                    ' Fehlerhafte Zieldatei nicht automatisch löschen,
                    ' da sie zwischenzeitlich verändert worden sein könnte.
                    Throw New IO.IOException(
                    "Die Rücksicherung der Datei ist fehlgeschlagen:" &
                    Environment.NewLine &
                    originalDatei &
                    Environment.NewLine &
                    "Bitte die Zieldatei vor einem erneuten Versuch prüfen.",
                        ex)

                Finally

                    ' Temporäre Datei nach Möglichkeit entfernen
                    If IO.File.Exists(tempDatei) Then

                        Try
                            IO.File.Delete(tempDatei)

                        Catch loeschFehler As Exception

                            MessageBox.Show(
                            Localize("Die temporäre Wiederherstellungsdatei konnte nicht gelöscht werden:", "The temporary restore file could not be deleted:") &
                            Environment.NewLine &
                            tempDatei &
                            Environment.NewLine &
                            loeschFehler.Message,
                               RestoreTitle(),
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Warning)

                        End Try

                    End If

                End Try

            End If

        Next

    End Sub

    Private Sub StelleVorhandeneOriginalDateienWiederHer(
    originalOrdner As String,
    sicherungsOrdner As String)

        If Not IO.Directory.Exists(originalOrdner) Then
            Throw New IO.DirectoryNotFoundException(
                "Der Originalordner wurde nicht gefunden.")
        End If

        If Not IO.Directory.Exists(sicherungsOrdner) Then
            Throw New IO.DirectoryNotFoundException(
                "Der Sicherheitsordner wurde nicht gefunden.")
        End If

        For Each sicherungsDatei As String In
            IO.Directory.GetFiles(
                sicherungsOrdner,
                "*",
                IO.SearchOption.AllDirectories)

            Dim relativerPfad As String =
                sicherungsDatei.Substring(
                    sicherungsOrdner.TrimEnd("\"c).Length).
                    TrimStart("\"c)

            Dim originalDatei As String =
                IO.Path.Combine(originalOrdner, relativerPfad)

            ' Nur bereits vorhandene Dateien zurücksichern
            If IO.File.Exists(originalDatei) Then

                StelleOriginalDateiWiederHer(
                    originalDatei,
                    sicherungsDatei)

            End If

        Next

    End Sub

    Private Sub StelleOriginalOrdnerWiederHer(
    originalOrdner As String,
    sicherungsOrdner As String)

        ' Ordnerpfade überprüfen
        If String.IsNullOrWhiteSpace(originalOrdner) OrElse
   String.IsNullOrWhiteSpace(sicherungsOrdner) Then

            Throw New IO.IOException(
        "Original- oder Sicherheitsordner wurde nicht angegeben.")

        End If

        Dim originalPfad As String =
    IO.Path.GetFullPath(originalOrdner).TrimEnd("\"c, "/"c)

        Dim backupPfad As String =
    IO.Path.GetFullPath(sicherungsOrdner).TrimEnd("\"c, "/"c)

        If String.Equals(
    originalPfad,
    backupPfad,
    StringComparison.OrdinalIgnoreCase) Then

            Throw New IO.IOException(
        "Originalordner und Sicherheitsordner dürfen nicht identisch sein.")

        End If

        ' Verschachtelte Ordner verhindern
        Dim originalMitTrenner As String =
            originalPfad & IO.Path.DirectorySeparatorChar

        Dim backupMitTrenner As String =
            backupPfad & IO.Path.DirectorySeparatorChar

        If originalPfad.StartsWith(
            backupMitTrenner,
            StringComparison.OrdinalIgnoreCase) OrElse
            backupPfad.StartsWith(
            originalMitTrenner,
            StringComparison.OrdinalIgnoreCase) Then

            Throw New IO.IOException(
        "Originalordner und Sicherheitsordner " &
        "dürfen nicht ineinander liegen.")

        End If

        ' Originalordner und Sicherheitsordner
        ' auf Verzeichnisverknüpfungen prüfen
        PruefeVerzeichnisverknuepfungen(originalPfad)

        PruefeVerzeichnisverknuepfungen(backupPfad)

        ' Originaldateien und Sicherheitskopien
        ' auf symbolische Verknüpfungen prüfen
        PruefeDateiverknuepfungen(originalPfad)

        PruefeDateiverknuepfungen(backupPfad)

        ' Zuerst fehlende Dateien wiederherstellen
        StelleFehlendeOriginalDateienWiederHer(
            originalOrdner,
            sicherungsOrdner)

        ' Anschließend vorhandene Dateien zurücksichern
        StelleVorhandeneOriginalDateienWiederHer(
            originalOrdner,
            sicherungsOrdner)

    End Sub

    Private Sub PruefeVerzeichnisverknuepfungen(ordnerPfad As String)

        If Not IO.Directory.Exists(ordnerPfad) Then
            Throw New IO.DirectoryNotFoundException(
                "Der angegebene Ordner wurde nicht gefunden: " &
                ordnerPfad)
        End If

        Dim aktuellerPfad As String =
            IO.Path.GetFullPath(ordnerPfad)

        ' Auch übergeordnete Verzeichnisse prüfen
        While Not String.IsNullOrEmpty(aktuellerPfad)

            Dim info As New IO.DirectoryInfo(aktuellerPfad)

            If (info.Attributes And
                IO.FileAttributes.ReparsePoint) <> 0 Then

                Throw New IO.IOException(
                    "Eine Verzeichnisverknüpfung wurde erkannt: " &
                    aktuellerPfad)
            End If

            Dim elternOrdner As IO.DirectoryInfo = info.Parent

            If elternOrdner Is Nothing Then Exit While

            aktuellerPfad = elternOrdner.FullName

        End While

        ' Unterordner einzeln prüfen, bevor sie durchsucht werden
        Dim offeneOrdner As New Stack(Of String)

        offeneOrdner.Push(ordnerPfad)

        While offeneOrdner.Count > 0

            Dim aktuellerOrdner As String = offeneOrdner.Pop()

            For Each unterordner As String In
        IO.Directory.GetDirectories(
            aktuellerOrdner, "*",
            IO.SearchOption.TopDirectoryOnly)

                Dim attribute As IO.FileAttributes =
            IO.File.GetAttributes(unterordner)

                If (attribute And IO.FileAttributes.ReparsePoint) <> 0 Then

                    Throw New IO.IOException(
                "Eine Verzeichnisverknüpfung wurde erkannt: " &
                unterordner)

                End If

                offeneOrdner.Push(unterordner)

            Next

        End While

    End Sub

    Private Sub PruefeDateiverknuepfungen(ordnerPfad As String)

        If Not IO.Directory.Exists(ordnerPfad) Then
            Throw New IO.DirectoryNotFoundException(
                "Der angegebene Ordner wurde nicht gefunden: " &
                ordnerPfad)
        End If

        ' Vor der Dateisuche sämtliche Verzeichnisverknüpfungen prüfen
        PruefeVerzeichnisverknuepfungen(ordnerPfad)

        For Each datei As String In
            IO.Directory.GetFiles(
                ordnerPfad,
                "*",
                IO.SearchOption.AllDirectories)

            Dim attribute As IO.FileAttributes =
                IO.File.GetAttributes(datei)

            If (attribute And IO.FileAttributes.ReparsePoint) <> 0 Then

                Throw New IO.IOException(
                    "Eine Dateiverknüpfung wurde erkannt: " &
                    datei)

            End If

        Next

    End Sub

    Private Sub PruefeWindowsDateinamen(zipPfad As String)

        Dim reservierteNamen As New System.Collections.Generic.HashSet(Of String)(
            StringComparer.OrdinalIgnoreCase) From {
                "CON", "PRN", "AUX", "NUL",
                "COM1", "COM2", "COM3", "COM4", "COM5",
                "COM6", "COM7", "COM8", "COM9",
                "LPT1", "LPT2", "LPT3", "LPT4", "LPT5",
                "LPT6", "LPT7", "LPT8", "LPT9"
            }

        Using archiv As IO.Compression.ZipArchive =
            IO.Compression.ZipFile.OpenRead(zipPfad)

            For Each eintrag As IO.Compression.ZipArchiveEntry In archiv.Entries

                Dim bestandteile As String() =
                    eintrag.FullName.Replace("/"c, "\"c).Split("\"c)

                ' Leere Pfadbestandteile innerhalb des ZIP-Pfades verhindern
                For i As Integer = 0 To bestandteile.Length - 1

                    If String.IsNullOrEmpty(bestandteile(i)) Then

                        ' Abschließender Trenner ist bei Verzeichnissen erlaubt
                        If i <> bestandteile.Length - 1 Then

                            Throw New IO.InvalidDataException(
                "Ungültige Verzeichnisstruktur im ZIP-Archiv: " &
                eintrag.FullName)

                        End If

                    End If

                Next

                ' Leere oder ungültige ZIP-Einträge verhindern
                Dim eintragsPfad As String =
                    eintrag.FullName.Replace("/"c, "\"c)

                If String.IsNullOrWhiteSpace(eintragsPfad) OrElse
                    String.IsNullOrWhiteSpace(eintragsPfad.Trim("\"c)) Then

                    Throw New IO.InvalidDataException(
                        "Leerer oder ungültiger Dateipfad im ZIP-Archiv.")

                End If

                For Each name As String In bestandteile

                    ' Relative Verzeichnisangaben verhindern
                    If name = "." OrElse name = ".." Then

                        Throw New IO.InvalidDataException(
                        "Relative Verzeichnisangabe im ZIP-Archiv: " &
                        eintrag.FullName)

                    End If

                    If String.IsNullOrEmpty(name) Then Continue For

                    Dim basisName As String =
                        name.Split("."c)(0).TrimEnd(" "c)

                    If reservierteNamen.Contains(basisName) OrElse
                       name.EndsWith(".") OrElse
                       name.EndsWith(" ") OrElse
                       name.IndexOfAny(IO.Path.GetInvalidFileNameChars()) >= 0 Then

                        Throw New IO.InvalidDataException(
                            "Ungültiger Windows-Dateiname im ZIP-Archiv: " &
                            eintrag.FullName)

                    End If

                Next



            Next

        End Using

    End Sub

    Private Function BerechneDateiHash(dateiPfad As String) As String

        If Not IO.File.Exists(dateiPfad) Then
            Throw New IO.FileNotFoundException(
                "Die Datei für die Hashprüfung wurde nicht gefunden.",
                dateiPfad)
        End If

        Using sha As System.Security.Cryptography.SHA256 =
            System.Security.Cryptography.SHA256.Create()

            Using stream As IO.FileStream =
                IO.File.OpenRead(dateiPfad)

                Dim hash As Byte() = sha.ComputeHash(stream)

                Return BitConverter.ToString(hash).Replace("-", "")

            End Using

        End Using

    End Function

End Class
