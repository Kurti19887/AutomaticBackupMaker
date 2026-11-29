Imports System.IO
Imports System.Linq
Imports System.Drawing
Imports System.Windows.Forms
Imports System.Runtime.InteropServices

Partial Public Class FrmPlcChangeIntelligence
    Private ReadOnly _backupTargetFolders As List(Of String)
    Private _snapshots As List(Of PlcChangeSnapshot) = New List(Of PlcChangeSnapshot)()
    Private _currentComparison As PlcChangeComparison
    Private _prepared As Boolean = False
    Private _english As Boolean

    Public Sub New()
        InitializeComponent()
    End Sub

    Public Sub New(backupTargetFolders As IEnumerable(Of String))
        Me.New()
        _backupTargetFolders = If(backupTargetFolders Is Nothing,
                                  New List(Of String)(),
                                  backupTargetFolders.Where(Function(item) Not String.IsNullOrWhiteSpace(item)).Distinct(StringComparer.OrdinalIgnoreCase).ToList())
        ConfigureInterface()
        _prepared = True
        RefreshSnapshots()
    End Sub

    Private Sub ConfigureInterface()
        IndustrialTheme.ApplySecondaryShell(Me, "PLC Change Intelligence", AddressOf Close, False)
        Me.StartPosition = FormStartPosition.CenterScreen

        Me.lblProject.ForeColor = IndustrialTheme.Muted
        Me.lblPrevious.ForeColor = IndustrialTheme.Muted
        Me.lblCurrent.ForeColor = IndustrialTheme.Muted
        Me.lblStatus.ForeColor = IndustrialTheme.Navy
        Me.lblDetails.ForeColor = IndustrialTheme.Muted
        StyleActionButton(btnCompare, True)
        AddHandler btnCompare.Click, AddressOf CompareButton_Click
        StyleActionButton(btnRefresh, False)
        AddHandler btnRefresh.Click, AddressOf RefreshButton_Click
        StyleActionButton(btnHistory, False)
        AddHandler btnHistory.Click, AddressOf HistoryButton_Click
        StyleActionButton(btnShow, False)
        AddHandler btnShow.Click, AddressOf ShowBlockButton_Click
        gridChanges.ColumnHeadersDefaultCellStyle.BackColor = IndustrialTheme.Navy
        gridChanges.ColumnHeadersDefaultCellStyle.ForeColor = Color.White
        gridChanges.ColumnHeadersDefaultCellStyle.Font = New Font("Segoe UI", 8.5F, FontStyle.Bold)
        gridChanges.DefaultCellStyle.Font = New Font("Segoe UI", 9.0F, FontStyle.Regular)
        gridChanges.DefaultCellStyle.SelectionBackColor = Color.FromArgb(218, 231, 243)
        gridChanges.DefaultCellStyle.SelectionForeColor = IndustrialTheme.Navy
        gridChanges.Columns.Add(New DataGridViewTextBoxColumn With {.Name = "ColumnChangeType", .HeaderText = "STATUS", .Width = 115, .SortMode = DataGridViewColumnSortMode.NotSortable})
        gridChanges.Columns.Add(New DataGridViewTextBoxColumn With {.Name = "ColumnFile", .HeaderText = "DATEI / PFAD", .Width = 490, .SortMode = DataGridViewColumnSortMode.NotSortable})
        gridChanges.Columns.Add(New DataGridViewTextBoxColumn With {.Name = "ColumnDetails", .HeaderText = "ERKENNUNG", .AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, .SortMode = DataGridViewColumnSortMode.NotSortable})
        AddHandler gridChanges.SelectionChanged, AddressOf GridChanges_SelectionChanged
        AddHandler cmbProject.SelectedIndexChanged, AddressOf ProjectSelection_Changed
        ApplyLanguagePreference()
    End Sub

    Private Function Localize(german As String, english As String) As String
        Return If(_english, english, german)
    End Function

    Friend Sub ApplyLanguagePreference()
        _english = String.Equals(My.Settings.PlcChangeLanguage, "EN", StringComparison.OrdinalIgnoreCase)
        lblProject.Text = Localize("PLC-PROJEKT", "PLC PROJECT")
        lblPrevious.Text = Localize("VORHERIGE SICHERUNG", "PREVIOUS BACKUP")
        lblCurrent.Text = Localize("AKTUELLE / ZU VERGLEICHENDE SICHERUNG", "CURRENT / COMPARISON BACKUP")
        btnCompare.Text = Localize("VERGLEICH STARTEN", "START COMPARISON")
        btnRefresh.Text = Localize("AKTUALISIEREN", "REFRESH")
        btnHistory.Text = Localize("ÄNDERUNGSHISTORIE", "CHANGE HISTORY")
        lblDetails.Text = Localize("DETAILS / VARIABLEN- UND CODEVERGLEICH", "DETAILS / VARIABLE AND CODE COMPARISON")
        btnShow.AccessibleName = Localize("Bausteinstände anzeigen", "Show block versions")
        Controls("SecondaryNavigation").Controls("SecondaryBackButton").Text = Localize("ZURÜCK ZUR ÜBERSICHT", "BACK TO OVERVIEW")
        Controls("SecondaryHeader").Controls("SecondaryHeaderSubtitle").Text =
            Localize("PLC CHANGE INTELLIGENCE  |  SICHERUNGSVERWALTUNG", "PLC CHANGE INTELLIGENCE  |  BACKUP MANAGEMENT SYSTEM")
        gridChanges.Columns("ColumnFile").HeaderText = Localize("DATEI / PFAD", "FILE / PATH")
        gridChanges.Columns("ColumnDetails").HeaderText = Localize("ERKENNUNG", "FINDING")

        If _currentComparison Is Nothing Then
            SetHistoryStatus()
        Else
            Dim selection As PlcChangeEntry = Nothing
            If gridChanges.SelectedRows.Count > 0 Then selection = TryCast(gridChanges.SelectedRows(0).Tag, PlcChangeEntry)
            RenderComparison(_currentComparison, selection)
        End If
    End Sub

    Private Sub SetHistoryStatus()
        lblStatus.ForeColor = IndustrialTheme.Navy
        If _snapshots.Count = 0 Then
            lblStatus.Text = Localize("Noch keine PLC-Projektsicherungen mit .pro- oder .EXP-Dateien registriert.",
                                      "No PLC project backups with .pro or .EXP files have been registered yet.")
        Else
            lblStatus.Text = Localize("Zwei Sicherungen zum Vergleich auswählen.", "Select two backups to compare.")
        End If
    End Sub

    Private Shared Sub StyleActionButton(button As Button, primary As Boolean)
        button.FlatStyle = FlatStyle.Flat
        button.FlatAppearance.BorderSize = 1
        button.FlatAppearance.BorderColor = If(primary, IndustrialTheme.Blue, IndustrialTheme.Border)
        button.BackColor = If(primary, IndustrialTheme.Blue, Color.White)
        button.ForeColor = If(primary, Color.White, IndustrialTheme.Navy)
        button.FlatAppearance.MouseOverBackColor = If(primary, IndustrialTheme.BlueHover, IndustrialTheme.Canvas)
        button.Font = New Font("Segoe UI", 8.0F, FontStyle.Bold)
        button.Cursor = Cursors.Hand
        button.UseVisualStyleBackColor = False
    End Sub

    Public Sub RefreshSnapshots()
        If Not _prepared Then Return
        _snapshots = PlcChangeIntelligence.LoadSnapshots(_backupTargetFolders)
        Dim previousProject As String = If(cmbProject.SelectedItem Is Nothing, String.Empty, Convert.ToString(cmbProject.SelectedItem))
        cmbProject.BeginUpdate()
        Try
            cmbProject.Items.Clear()
            For Each projectName As String In _snapshots.Select(Function(item) item.ProjectName).
                Where(Function(item) Not String.IsNullOrWhiteSpace(item)).
                Distinct(StringComparer.OrdinalIgnoreCase).
                OrderBy(Function(item) item, StringComparer.OrdinalIgnoreCase)
                cmbProject.Items.Add(projectName)
            Next
            If cmbProject.Items.Count > 0 Then
                Dim selectedIndex As Integer = cmbProject.Items.IndexOf(previousProject)
                cmbProject.SelectedIndex = If(selectedIndex >= 0, selectedIndex, 0)
            Else
                cmbPrevious.Items.Clear()
                cmbCurrent.Items.Clear()
                SetHistoryStatus()
                gridChanges.Rows.Clear()
                txtDetails.Clear()
            End If
        Finally
            cmbProject.EndUpdate()
        End Try
        If _currentComparison Is Nothing Then SetHistoryStatus()
    End Sub

    Public Sub ShowAutomaticResult(comparison As PlcChangeComparison)
        If comparison Is Nothing OrElse Not _prepared Then Return
        RefreshSnapshots()
        SelectProject(comparison.ProjectName)
        If comparison.PreviousSnapshot Is Nothing Then
            cmbPrevious.SelectedIndex = -1
        Else
            SelectSnapshot(cmbPrevious, comparison.PreviousSnapshot.BackupPath)
        End If
        SelectSnapshot(cmbCurrent, comparison.CurrentSnapshot.BackupPath)
        RenderComparison(comparison)
    End Sub

    Private Sub SelectProject(projectName As String)
        For index As Integer = 0 To cmbProject.Items.Count - 1
            If String.Equals(Convert.ToString(cmbProject.Items(index)), projectName, StringComparison.OrdinalIgnoreCase) Then
                cmbProject.SelectedIndex = index
                Return
            End If
        Next
    End Sub

    Private Sub SelectSnapshot(combo As ComboBox, backupPath As String)
        If String.IsNullOrWhiteSpace(backupPath) Then Return
        For index As Integer = 0 To combo.Items.Count - 1
            Dim snapshot As PlcChangeSnapshot = TryCast(combo.Items(index), PlcChangeSnapshot)
            If snapshot IsNot Nothing AndAlso String.Equals(snapshot.BackupPath, backupPath, StringComparison.OrdinalIgnoreCase) Then
                combo.SelectedIndex = index
                Return
            End If
        Next
    End Sub

    Private Sub ProjectSelection_Changed(sender As Object, e As EventArgs)
        btnHistory.Enabled = cmbProject.SelectedItem IsNot Nothing
        If cmbProject.SelectedItem Is Nothing Then Return
        Dim projectName As String = Convert.ToString(cmbProject.SelectedItem)
        Dim projectSnapshots As List(Of PlcChangeSnapshot) = _snapshots.
            Where(Function(item) String.Equals(item.ProjectName, projectName, StringComparison.OrdinalIgnoreCase)).
            OrderByDescending(Function(item) item.CreatedAt).ToList()
        cmbPrevious.BeginUpdate()
        cmbCurrent.BeginUpdate()
        Try
            cmbPrevious.Items.Clear()
            cmbCurrent.Items.Clear()
            For Each snapshot As PlcChangeSnapshot In projectSnapshots
                cmbPrevious.Items.Add(snapshot)
                cmbCurrent.Items.Add(snapshot)
            Next
            If projectSnapshots.Count > 0 Then
                cmbCurrent.SelectedIndex = 0
                cmbPrevious.SelectedIndex = If(projectSnapshots.Count > 1, 1, 0)
            End If
        Finally
            cmbPrevious.EndUpdate()
            cmbCurrent.EndUpdate()
        End Try
    End Sub

    Private Sub CompareButton_Click(sender As Object, e As EventArgs)
        Dim previousSnapshot As PlcChangeSnapshot = TryCast(cmbPrevious.SelectedItem, PlcChangeSnapshot)
        Dim currentSnapshot As PlcChangeSnapshot = TryCast(cmbCurrent.SelectedItem, PlcChangeSnapshot)
        If previousSnapshot Is Nothing OrElse currentSnapshot Is Nothing Then
            MessageBox.Show(Me, Localize("Bitte zwei Sicherungen auswählen.", "Select two backups."), "PLC Change Intelligence", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If
        If String.Equals(previousSnapshot.BackupPath, currentSnapshot.BackupPath, StringComparison.OrdinalIgnoreCase) Then
            MessageBox.Show(Me, Localize("Bitte zwei unterschiedliche Sicherungen auswählen.", "Select two different backups."), "PLC Change Intelligence", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If

        Try
            RenderComparison(PlcChangeIntelligence.CompareSnapshots(previousSnapshot, currentSnapshot))
        Catch ex As FileNotFoundException
            MessageBox.Show(Me, Localize("Eine ausgewählte Sicherung wurde nicht gefunden.", "One of the selected backups could not be found."),
                            "PLC Change Intelligence", MessageBoxButtons.OK, MessageBoxIcon.Error)
        Catch ex As Exception
            MessageBox.Show(Me, Localize("Der Vergleich konnte nicht durchgeführt werden.", "The comparison could not be completed.") & Environment.NewLine & ex.Message,
                            "PLC Change Intelligence", MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

    Private Sub HistoryButton_Click(sender As Object, e As EventArgs)
        Dim projectName As String = Convert.ToString(cmbProject.SelectedItem)
        If String.IsNullOrWhiteSpace(projectName) Then Return
        Dim projectSnapshots As List(Of PlcChangeSnapshot) = _snapshots.
            Where(Function(item) String.Equals(item.ProjectName, projectName, StringComparison.OrdinalIgnoreCase)).ToList()
        Using history As New FrmPlcChangeHistory(projectName, projectSnapshots, _english, ClientSize)
            If history.ShowDialog(Me) <> DialogResult.OK Then Return
            Dim finding As PlcHistoryFinding = history.SelectedFinding
            Try
                Dim comparison As PlcChangeComparison = PlcChangeIntelligence.CompareSnapshots(finding.Previous, finding.Current)
                Dim file As PlcChangeEntry = comparison.Changes.FirstOrDefault(
                    Function(item) String.Equals(item.RelativePath, finding.RelativePath, StringComparison.OrdinalIgnoreCase))
                SelectSnapshot(cmbPrevious, finding.Previous.BackupPath)
                SelectSnapshot(cmbCurrent, finding.Current.BackupPath)
                RenderComparison(comparison, file)
                If file Is Nothing OrElse file.ProBlocks Is Nothing Then Return
                Dim block As PlcProBlockComparison = file.ProBlocks.FirstOrDefault(
                    Function(item) String.Equals(item.BlockName, finding.Change.Name, StringComparison.OrdinalIgnoreCase))
                If block IsNot Nothing Then ShowBlockComparison(file, block)
            Catch ex As Exception
                MessageBox.Show(Me, Localize("Der Vergleich konnte nicht durchgeführt werden.", "The comparison could not be completed.") & Environment.NewLine & ex.Message,
                                "PLC Change Intelligence", MessageBoxButtons.OK, MessageBoxIcon.Error)
            End Try
        End Using
    End Sub

    Private Sub RefreshButton_Click(sender As Object, e As EventArgs)
        RefreshSnapshots()
        If _currentComparison IsNot Nothing Then ShowAutomaticResult(_currentComparison)
    End Sub

    Private Sub RenderComparison(comparison As PlcChangeComparison, Optional selectedChange As PlcChangeEntry = Nothing)
        _currentComparison = comparison
        btnShow.Enabled = False
        gridChanges.Rows.Clear()
        txtDetails.Clear()

        If comparison Is Nothing Then Return
        If comparison.IsBaseline OrElse comparison.PreviousSnapshot Is Nothing Then
            lblStatus.Text = String.Format(Localize("REFERENZBASIS ANGELEGT  |  {0}  |  {1} Dateien erfasst. Ab der nächsten erfolgreichen Sicherung werden Änderungen erkannt.",
                                                    "BASELINE CREATED  |  {0}  |  {1} files recorded. Changes will be detected starting with the next successful backup."),
                                           comparison.ProjectName, comparison.CurrentSnapshot.Files.Count)
            lblStatus.ForeColor = IndustrialTheme.Success
            txtDetails.Text = Localize("Diese Sicherung ist die erste PLC-Projektsicherung und dient als Vergleichsbasis." & Environment.NewLine &
                                       "Das Original-ZIP bleibt unverändert. Die Vergleichs-Metadaten werden separat gespeichert.",
                                       "This is the first PLC project backup and serves as the comparison baseline." & Environment.NewLine &
                                       "The original ZIP is unchanged. Comparison metadata is stored separately.")
            Return
        End If

        lblStatus.Text = String.Format(Localize("ERGEBNIS  |  {0}  |  {1} geändert  |  {2} neu  |  {3} gelöscht",
                                                "RESULT  |  {0}  |  {1} modified  |  {2} added  |  {3} deleted"),
                                       comparison.ProjectName, comparison.ModifiedCount, comparison.AddedCount, comparison.DeletedCount)
        lblStatus.ForeColor = If(comparison.Changes.Count = 0, IndustrialTheme.Success, IndustrialTheme.Navy)

        If comparison.Changes.Count = 0 Then
            txtDetails.Text = Localize("Keine Dateiänderungen zwischen den ausgewählten Sicherungen erkannt." & Environment.NewLine &
                                       "Verglichen wurden alle Dateien im ZIP-Archiv anhand ihres SHA-256-Inhalts.",
                                       "No file changes were found between the selected backups." & Environment.NewLine &
                                       "All files in the ZIP archives were compared using SHA-256.")
            Return
        End If

        Dim symbolRowIndex As Integer = -1
        Dim proCodeRowIndex As Integer = -1
        Dim proPreferredRowIndex As Integer = -1
        Dim selectedRowIndex As Integer = -1
        For Each change As PlcChangeEntry In comparison.Changes
            Dim status As String = change.ChangeType
            Select Case change.ChangeType
                Case "ADDED"
                    status = Localize("NEU", "ADDED")
                Case "DELETED"
                    status = Localize("GELÖSCHT", "DELETED")
                Case "MODIFIED"
                    status = Localize("GEÄNDERT", "MODIFIED")
            End Select
            Dim rowIndex As Integer = gridChanges.Rows.Add(status, change.RelativePath, Localize(change.Details, If(change.EnglishDetails, change.Details)))
            gridChanges.Rows(rowIndex).Tag = change
            If change Is selectedChange Then selectedRowIndex = rowIndex
            If change.HasSymbolChanges AndAlso symbolRowIndex < 0 Then symbolRowIndex = rowIndex
            If change.HasProCodeChanges AndAlso proCodeRowIndex < 0 Then proCodeRowIndex = rowIndex
            If proPreferredRowIndex < 0 AndAlso
               (change.RemovedProCodeLines > 0 OrElse
                (change.ProBlocks IsNot Nothing AndAlso change.ProBlocks.Any(Function(block) block.PreviousSource Is Nothing OrElse block.CurrentSource Is Nothing))) Then
                proPreferredRowIndex = rowIndex
            End If
            Select Case change.ChangeType
                Case "ADDED"
                    gridChanges.Rows(rowIndex).Cells(0).Style.ForeColor = IndustrialTheme.Success
                Case "DELETED"
                    gridChanges.Rows(rowIndex).Cells(0).Style.ForeColor = IndustrialTheme.Danger
                Case Else
                    gridChanges.Rows(rowIndex).Cells(0).Style.ForeColor = IndustrialTheme.Warning
            End Select
        Next

        If gridChanges.Rows.Count > 0 Then
            Dim preferredRowIndex As Integer = If(symbolRowIndex >= 0, symbolRowIndex, Math.Max(0, proCodeRowIndex))
            If proPreferredRowIndex >= 0 Then preferredRowIndex = proPreferredRowIndex
            If selectedRowIndex >= 0 Then preferredRowIndex = selectedRowIndex
            Dim row As DataGridViewRow = gridChanges.Rows(preferredRowIndex)
            gridChanges.CurrentCell = row.Cells(0)
            gridChanges.ClearSelection()
            row.Selected = True
            ShowChangeDetails(TryCast(row.Tag, PlcChangeEntry))
        End If
    End Sub

    Private Sub GridChanges_SelectionChanged(sender As Object, e As EventArgs)
        Dim change As PlcChangeEntry = Nothing
        If gridChanges.SelectedRows.Count > 0 Then change = TryCast(gridChanges.SelectedRows(0).Tag, PlcChangeEntry)
        ShowChangeDetails(change)
    End Sub

    Private Sub ShowChangeDetails(change As PlcChangeEntry)
        btnShow.Enabled = change IsNot Nothing AndAlso change.ProBlocks IsNot Nothing AndAlso change.ProBlocks.Count > 0
        If change Is Nothing Then Return
        Dim diff As String = Localize(change.DiffText, If(change.EnglishDiffText, change.DiffText))
        If Not String.IsNullOrWhiteSpace(diff) Then
            SetDiffText(diff)
        Else
            Dim builder As New System.Text.StringBuilder()
            builder.AppendLine(Localize(change.Details, If(change.EnglishDetails, change.Details)))
            builder.AppendLine(Localize("Datei: ", "File: ") & change.RelativePath)
            If Not String.IsNullOrWhiteSpace(change.OldHash) Then
                builder.AppendLine(Localize("Vorher SHA-256: ", "Previous SHA-256: ") & change.OldHash)
                builder.AppendLine(Localize("Vorher Größe: ", "Previous size: ") & change.OldLength.ToString("N0") & Localize(" Byte", " bytes"))
            End If
            If Not String.IsNullOrWhiteSpace(change.NewHash) Then
                builder.AppendLine(Localize("Nachher SHA-256: ", "Current SHA-256: ") & change.NewHash)
                builder.AppendLine(Localize("Nachher Größe: ", "Current size: ") & change.NewLength.ToString("N0") & Localize(" Byte", " bytes"))
            End If
            If String.Equals(Path.GetExtension(change.RelativePath), ".pro", StringComparison.OrdinalIgnoreCase) Then
                builder.AppendLine()
                builder.AppendLine(Localize("Der Zeilenvergleich umfasst lesbare Textblöcke im unterstützten .pro-Format.",
                                            "The line comparison covers readable text blocks in the supported .pro format."))
            End If
            txtDetails.Text = builder.ToString()
        End If
        txtDetails.SelectionStart = 0
        txtDetails.SelectionLength = 0
    End Sub

    Private Sub ShowBlockButton_Click(sender As Object, e As EventArgs)
        If gridChanges.SelectedRows.Count = 0 OrElse _currentComparison Is Nothing Then Return
        Dim change As PlcChangeEntry = TryCast(gridChanges.SelectedRows(0).Tag, PlcChangeEntry)
        If change Is Nothing OrElse change.ProBlocks Is Nothing OrElse change.ProBlocks.Count = 0 Then Return
        ShowBlockComparison(change)
    End Sub

    Private Sub ShowBlockComparison(change As PlcChangeEntry, Optional selectedBlock As PlcProBlockComparison = Nothing)
        Dim pageTitle As String = Localize("Bausteinvergleich", "Block comparison")
        Dim comparisonSize As New Size(1150, 650)
        Using codeFont As New Font("Consolas", 9.0F),
              headingFont As New Font("Segoe UI", 9.0F, FontStyle.Bold),
              dialog As New BlockComparisonWindow With {
            .Name = "PlcBlockComparison",
            .ClientSize = comparisonSize
        }
            IndustrialTheme.ApplySecondaryShell(dialog, pageTitle, AddressOf dialog.Close, False)
            dialog.MinimumSize = New Size(720, 400)
            dialog.ClientSize = comparisonSize
            dialog.StartPosition = FormStartPosition.CenterParent
            dialog.Text = "PLC Change Intelligence – " & pageTitle
            Dim header As Control = dialog.Controls("SecondaryHeader")
            header.Controls("SecondaryHeaderSubtitle").Text =
                Localize("PLC CHANGE INTELLIGENCE  |  SICHERUNGSVERWALTUNG", "PLC CHANGE INTELLIGENCE  |  BACKUP MANAGEMENT SYSTEM")
            AddHandler header.MouseDown, AddressOf dialog.MoveFromHeader
            For Each headerControl As Control In header.Controls
                AddHandler headerControl.MouseDown, AddressOf dialog.MoveFromHeader
            Next

            Dim closeButton As New Button With {
                .Name = "ButtonCloseComparison",
                .Text = "✕",
                .AccessibleName = Localize("Fenster schließen", "Close window"),
                .DialogResult = DialogResult.Cancel,
                .Location = New Point(header.ClientSize.Width - 52, 12),
                .Size = New Size(38, 30),
                .Anchor = AnchorStyles.Top Or AnchorStyles.Right
            }
            IndustrialTheme.Primary(closeButton)
            header.Controls.Add(closeButton)
            closeButton.BringToFront()
            dialog.CancelButton = closeButton
            For Each label As Control In {header.Controls("SecondaryHeaderTitle"), header.Controls("SecondaryHeaderSubtitle")}
                label.Width = closeButton.Left - label.Left - 12
                label.Anchor = AnchorStyles.Top Or AnchorStyles.Left Or AnchorStyles.Right
            Next

            Dim navigation As Control = dialog.Controls("SecondaryNavigation")
            Dim backButton As Button = DirectCast(navigation.Controls("SecondaryBackButton"), Button)
            backButton.Left = navigation.ClientSize.Width - backButton.Width - 10
            Dim pageLabel As Control = navigation.Controls("SecondaryPageTitle")
            pageLabel.Width = backButton.Left - pageLabel.Left - 12
            pageLabel.Anchor = AnchorStyles.Top Or AnchorStyles.Left Or AnchorStyles.Right
            backButton.Text = Localize("ZURÜCK ZUM VERGLEICH", "BACK TO COMPARISON")

            Dim layout As New TableLayoutPanel With {
                .Name = "BlockComparisonLayout",
                .Anchor = AnchorStyles.Top Or AnchorStyles.Bottom Or AnchorStyles.Left Or AnchorStyles.Right,
                .ColumnCount = 2,
                .RowCount = 3
            }
            Dim contentTop As Integer = navigation.Bottom + 12
            layout.SetBounds(navigation.Left, contentTop, navigation.Width, dialog.ClientSize.Height - contentTop - 12)
            layout.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 50.0F))
            layout.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 50.0F))
            layout.RowStyles.Add(New RowStyle(SizeType.Absolute, 36))
            layout.RowStyles.Add(New RowStyle(SizeType.Absolute, 32))
            layout.RowStyles.Add(New RowStyle(SizeType.Percent, 100.0F))
            dialog.Controls.Add(layout)

            Dim blocks As New ComboBox With {
                .Name = "ChangedBlocks",
                .AccessibleName = Localize("Geänderter Baustein oder Struktur", "Changed block or structure"),
                .DropDownStyle = ComboBoxStyle.DropDownList,
                .DisplayMember = NameOf(PlcProBlockComparison.BlockName),
                .Dock = DockStyle.Fill
            }
            blocks.Items.AddRange(change.ProBlocks.ToArray())
            layout.Controls.Add(blocks, 0, 0)
            layout.SetColumnSpan(blocks, 2)

            Dim previousCaption As String = Localize("VORHERIGE SICHERUNG   ", "PREVIOUS BACKUP   ") & _currentComparison.PreviousSnapshot.CreatedAt.ToString("dd.MM.yyyy HH:mm:ss")
            Dim currentCaption As String = Localize("AKTUELLE SICHERUNG   ", "CURRENT BACKUP   ") & _currentComparison.CurrentSnapshot.CreatedAt.ToString("dd.MM.yyyy HH:mm:ss")
            Dim before As RichTextBox = AddBlockPane(layout, 0, previousCaption, "PreviousBlockSource", codeFont, headingFont)
            Dim after As RichTextBox = AddBlockPane(layout, 1, currentCaption, "CurrentBlockSource", codeFont, headingFont)

            AddHandler blocks.SelectedIndexChanged,
                Sub()
                    Dim block As PlcProBlockComparison = TryCast(blocks.SelectedItem, PlcProBlockComparison)
                    If block Is Nothing Then Return
                    Dim previousChange As Integer = FirstChangedLine(block.PreviousSource, block.PreviousHighlights)
                    Dim currentChange As Integer = FirstChangedLine(block.CurrentSource, block.CurrentHighlights)
                    SetBlockSource(before, block.PreviousSource, block.PreviousHighlights, Color.MistyRose, Math.Max(0, If(previousChange >= 0, previousChange, currentChange)))
                    SetBlockSource(after, block.CurrentSource, block.CurrentHighlights, Color.Honeydew, Math.Max(0, If(currentChange >= 0, currentChange, previousChange)))
                End Sub
            AddHandler dialog.Shown, Sub() blocks.SelectedIndex = If(selectedBlock Is Nothing, 0, blocks.Items.IndexOf(selectedBlock))
            dialog.ShowDialog(Me)
        End Using
    End Sub

    Private NotInheritable Class BlockComparisonWindow
        Inherits Form

        Private Const WindowCaptionStyle As Integer = &HC00000
        Private Const WindowSizingFrameStyle As Integer = &H40000
        Private Const NonClientLeftButtonDown As Integer = &HA1
        Private Const CaptionHitArea As Integer = 2

        Protected Overrides ReadOnly Property CreateParams As CreateParams
            Get
                Dim parameters As CreateParams = MyBase.CreateParams
                parameters.Style = (parameters.Style And Not WindowCaptionStyle) Or WindowSizingFrameStyle
                Return parameters
            End Get
        End Property

        <DllImport("user32.dll")>
        Private Shared Function ReleaseCapture() As Boolean
        End Function

        <DllImport("user32.dll", CharSet:=CharSet.Auto)>
        Private Shared Function SendMessage(hWnd As IntPtr, message As Integer, wParam As IntPtr, lParam As IntPtr) As IntPtr
        End Function

        Public Sub MoveFromHeader(sender As Object, e As MouseEventArgs)
            If e.Button <> MouseButtons.Left Then Return
            ReleaseCapture()
            SendMessage(Handle, NonClientLeftButtonDown, New IntPtr(CaptionHitArea), IntPtr.Zero)
        End Sub
    End Class

    Private Shared Function AddBlockPane(layout As TableLayoutPanel, column As Integer, caption As String,
                                         controlName As String, codeFont As Font, headingFont As Font) As RichTextBox
        layout.Controls.Add(New Label With {
            .Text = caption,
            .Dock = DockStyle.Fill,
            .Margin = New Padding(3, 0, 3, 0),
            .Padding = New Padding(10, 0, 0, 0),
            .BackColor = IndustrialTheme.Blue,
            .ForeColor = Color.White,
            .Font = headingFont,
            .TextAlign = ContentAlignment.MiddleLeft
        }, column, 1)
        Dim source As New RichTextBox With {
            .Name = controlName,
            .AccessibleName = caption,
            .Dock = DockStyle.Fill,
            .ReadOnly = True,
            .WordWrap = False,
            .DetectUrls = False,
            .ScrollBars = RichTextBoxScrollBars.Both,
            .BorderStyle = BorderStyle.FixedSingle,
            .BackColor = Color.White,
            .Font = codeFont
        }
        layout.Controls.Add(source, column, 2)
        Return source
    End Function

    Private Shared Function FirstChangedLine(lines As List(Of String), highlights As List(Of String)) As Integer
        If lines Is Nothing OrElse highlights.Count = 0 Then Return -1
        Dim changed As New HashSet(Of String)(highlights, StringComparer.Ordinal)
        Return lines.FindIndex(Function(line) changed.Contains(line.Trim()))
    End Function

    Private Sub SetBlockSource(pane As RichTextBox, lines As List(Of String), highlights As List(Of String),
                               color As Color, focusLine As Integer)
        If lines Is Nothing Then
            pane.Text = Localize("Baustein in dieser Sicherung nicht vorhanden.", "This block is not present in this backup.")
            Return
        End If
        If lines.Count = 0 Then
            pane.Text = Localize("Kein lesbarer Code vorhanden.", "No readable code available.")
            Return
        End If

        pane.Text = String.Join(vbLf, lines)
        Dim changed As New HashSet(Of String)(highlights, StringComparer.Ordinal)
        For index As Integer = 0 To lines.Count - 1
            If Not changed.Contains(lines(index).Trim()) Then Continue For
            Dim position As Integer = pane.GetFirstCharIndexFromLine(index)
            If position < 0 Then Continue For
            pane.Select(position, lines(index).Length)
            pane.SelectionBackColor = color
        Next
        Dim focusPosition As Integer = pane.GetFirstCharIndexFromLine(Math.Min(focusLine, Math.Max(0, lines.Count - 1)))
        pane.Select(Math.Max(0, focusPosition), 0)
        pane.ScrollToCaret()
    End Sub

    Private Sub SetDiffText(value As String)
        txtDetails.Text = If(value, String.Empty)
        Dim startIndex As Integer = 0
        For Each line As String In txtDetails.Lines
            If line.StartsWith("+", StringComparison.Ordinal) Then
                txtDetails.Select(startIndex, line.Length)
                txtDetails.SelectionColor = IndustrialTheme.Success
            ElseIf line.StartsWith("-", StringComparison.Ordinal) Then
                txtDetails.Select(startIndex, line.Length)
                txtDetails.SelectionColor = IndustrialTheme.Danger
            ElseIf line.StartsWith("  ", StringComparison.Ordinal) Then
                txtDetails.Select(startIndex, line.Length)
                txtDetails.SelectionColor = IndustrialTheme.Muted
            End If
            startIndex += line.Length + 1
        Next
        txtDetails.Select(0, 0)
        txtDetails.SelectionColor = IndustrialTheme.Ink
    End Sub
End Class
