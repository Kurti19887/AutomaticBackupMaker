Imports System.Drawing
Imports System.IO
Imports System.Linq
Imports System.Threading
Imports System.Threading.Tasks
Imports System.Windows.Forms

Friend NotInheritable Class FrmPlcChangeHistory
    Inherits Form

    Private ReadOnly _snapshots As List(Of PlcChangeSnapshot)
    Private ReadOnly _english As Boolean
    Private ReadOnly _search As New TextBox With {.Name = "HistorySearch", .Dock = DockStyle.Fill}
    Private ReadOnly _status As New Label With {.Name = "HistoryStatus", .Dock = DockStyle.Fill, .TextAlign = ContentAlignment.MiddleLeft}
    Private ReadOnly _open As New Button With {.Name = "OpenHistoryComparison", .Dock = DockStyle.Fill, .Enabled = False}
    Private ReadOnly _grid As New DataGridView With {
        .Name = "HistoryGrid", .Dock = DockStyle.Fill, .ReadOnly = True, .VirtualMode = True,
        .AllowUserToAddRows = False, .AllowUserToDeleteRows = False, .AllowUserToResizeRows = False,
        .RowHeadersVisible = False, .MultiSelect = False, .SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        .BackgroundColor = Color.White, .EnableHeadersVisualStyles = False
    }
    Private _scanCancellation As CancellationTokenSource
    Private _history As PlcChangeHistory
    Private _visible As New List(Of PlcHistoryFinding)()
    Public ReadOnly Property SelectedFinding As PlcHistoryFinding
        Get
            Return _selectedFinding
        End Get
    End Property
    Private _selectedFinding As PlcHistoryFinding

    Public Sub New(projectName As String, snapshots As List(Of PlcChangeSnapshot), english As Boolean, size As Size)
        _snapshots = snapshots
        _english = english
        Name = "PlcChangeHistory"
        ClientSize = size
        IndustrialTheme.ApplySecondaryShell(Me, Localize("Änderungshistorie", "Change history"), AddressOf Close, False)
        StartPosition = FormStartPosition.CenterParent

        Dim navigation As Control = Controls("SecondaryNavigation")
        Dim back As Button = DirectCast(navigation.Controls("SecondaryBackButton"), Button)
        back.Text = Localize("ZURÜCK ZUM VERGLEICH", "BACK TO COMPARISON")
        back.Left = navigation.ClientSize.Width - back.Width - 10
        back.DialogResult = DialogResult.Cancel
        CancelButton = back

        Dim layout As New TableLayoutPanel With {
            .ColumnCount = 2, .RowCount = 4,
            .Anchor = AnchorStyles.Top Or AnchorStyles.Bottom Or AnchorStyles.Left Or AnchorStyles.Right
        }
        Dim contentTop As Integer = navigation.Bottom + 12
        layout.SetBounds(navigation.Left, contentTop, navigation.Width, ClientSize.Height - contentTop - 12)
        layout.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100.0F))
        layout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 176.0F))
        layout.RowStyles.Add(New RowStyle(SizeType.Absolute, 24.0F))
        layout.RowStyles.Add(New RowStyle(SizeType.Absolute, 32.0F))
        layout.RowStyles.Add(New RowStyle(SizeType.Percent, 100.0F))
        layout.RowStyles.Add(New RowStyle(SizeType.Absolute, 36.0F))
        Controls.Add(layout)

        Dim caption As New Label With {
            .Text = Localize("Baustein, Aktion, Variable oder Struktur suchen", "Search for a block, action, variable or structure") & "  |  " & projectName,
            .ForeColor = IndustrialTheme.Navy, .Dock = DockStyle.Fill, .AutoEllipsis = True
        }
        _search.AccessibleName = caption.Text
        layout.Controls.Add(caption, 0, 0)
        layout.SetColumnSpan(caption, 2)
        layout.Controls.Add(_search, 0, 1)
        layout.SetColumnSpan(_search, 2)

        _grid.ColumnHeadersDefaultCellStyle.BackColor = IndustrialTheme.Navy
        _grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White
        _grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(218, 231, 243)
        _grid.DefaultCellStyle.SelectionForeColor = IndustrialTheme.Navy
        AddColumn(Localize("SICHERUNG", "BACKUP"), 148)
        AddColumn(Localize("ÄNDERUNG", "CHANGE"), 170)
        AddColumn(Localize("NAME", "NAME"), 275)
        AddColumn(Localize("DATEI / PFAD", "FILE / PATH"), 160)
        _grid.Columns(3).AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill
        layout.Controls.Add(_grid, 0, 2)
        layout.SetColumnSpan(_grid, 2)
        layout.Controls.Add(_status, 0, 3)
        _open.Text = Localize("VERGLEICH ÖFFNEN", "OPEN COMPARISON")
        IndustrialTheme.Primary(_open)
        layout.Controls.Add(_open, 1, 3)
        ActiveControl = _search

        AddHandler _search.TextChanged, AddressOf FilterResults
        AddHandler _grid.CellValueNeeded, AddressOf ShowCellValue
        AddHandler _grid.CellToolTipTextNeeded, AddressOf ShowArchivePair
        AddHandler _grid.SelectionChanged, Sub() _open.Enabled = _grid.CurrentCell IsNot Nothing AndAlso _grid.CurrentCell.RowIndex < _visible.Count
        AddHandler _grid.CellDoubleClick, Sub(sender, args) OpenFinding(args.RowIndex)
        AddHandler _open.Click, Sub() If _grid.CurrentCell IsNot Nothing Then OpenFinding(_grid.CurrentCell.RowIndex)
        AcceptButton = _open
        AddHandler Shown, AddressOf LoadHistory
    End Sub

    Protected Overrides Sub OnFormClosing(e As FormClosingEventArgs)
        MyBase.OnFormClosing(e)
        If Not e.Cancel AndAlso _scanCancellation IsNot Nothing Then _scanCancellation.Cancel()
    End Sub

    Private Async Sub LoadHistory(sender As Object, e As EventArgs)
        _status.Text = Localize("Änderungshistorie wird aus den Sicherungen gelesen …", "Reading change history from the backups …")
        Using cancellation As New CancellationTokenSource()
            _scanCancellation = cancellation
            Try
                Dim token As CancellationToken = cancellation.Token
                _history = Await Task.Run(Function() PlcChangeHistory.Scan(_snapshots, token), token)
                If Not token.IsCancellationRequested AndAlso Not IsDisposed Then FilterResults(Nothing, EventArgs.Empty)
            Catch ex As OperationCanceledException
            Catch ex As Exception
                If Not cancellation.IsCancellationRequested AndAlso Not IsDisposed Then
                    _status.Text = Localize("Die Historie konnte nicht gelesen werden.", "The history could not be loaded.")
                End If
            Finally
                _scanCancellation = Nothing
            End Try
        End Using
    End Sub

    Private Sub FilterResults(sender As Object, e As EventArgs)
        If _history Is Nothing Then Return
        Dim query As String = _search.Text.Trim()
        _visible = _history.Findings.Where(Function(item) item.Change.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0).ToList()
        _grid.RowCount = _visible.Count
        _grid.Invalidate()
        _open.Enabled = _visible.Count > 0 AndAlso _grid.CurrentCell IsNot Nothing

        If _history.ComparisonCount = 0 Then
            _status.Text = Localize("Für die Historie werden zwei Sicherungen derselben Quelle benötigt.", "History requires two backups of the same source.")
        Else
            _status.Text = If(_visible.Count = 0,
                Localize("Keine passenden Änderungen gefunden.", "No matching changes found."),
                String.Format(Localize("{0} Treffer. Doppelklick öffnet den Vergleich.", "{0} matches. Double-click to open the comparison."), _visible.Count))
            If _history.UnavailableComparisons > 0 Then
                _status.Text &= " " & String.Format(Localize("{0} Vergleiche nicht verfügbar.", "{0} comparisons unavailable."), _history.UnavailableComparisons)
            End If
        End If
    End Sub

    Private Sub ShowCellValue(sender As Object, e As DataGridViewCellValueEventArgs)
        If e.RowIndex < 0 OrElse e.RowIndex >= _visible.Count Then Return
        Dim finding As PlcHistoryFinding = _visible(e.RowIndex)
        Select Case e.ColumnIndex
            Case 0
                e.Value = finding.Current.CreatedAt.ToString("dd.MM.yyyy HH:mm:ss")
            Case 1
                e.Value = finding.Change.Describe(_english)
            Case 2
                e.Value = finding.Change.Name
            Case 3
                e.Value = finding.RelativePath
        End Select
    End Sub

    Private Sub ShowArchivePair(sender As Object, e As DataGridViewCellToolTipTextNeededEventArgs)
        If e.RowIndex < 0 OrElse e.RowIndex >= _visible.Count Then Return
        Dim finding As PlcHistoryFinding = _visible(e.RowIndex)
        e.ToolTipText = Path.GetFileName(finding.Previous.BackupPath) & " → " & Path.GetFileName(finding.Current.BackupPath)
    End Sub

    Private Sub OpenFinding(index As Integer)
        If index < 0 OrElse index >= _visible.Count Then Return
        _selectedFinding = _visible(index)
        DialogResult = DialogResult.OK
    End Sub

    Private Sub AddColumn(title As String, width As Integer)
        _grid.Columns.Add(New DataGridViewTextBoxColumn With {
            .HeaderText = title, .Width = width, .SortMode = DataGridViewColumnSortMode.NotSortable
        })
    End Sub

    Private Function Localize(german As String, english As String) As String
        Return If(_english, english, german)
    End Function
End Class
