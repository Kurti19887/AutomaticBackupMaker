Imports System.Globalization
Imports System.IO
Imports System.Linq

Friend NotInheritable Class PlcDailyMailReport
    Public ReadOnly Property StartUtc As DateTime
    Public ReadOnly Property EndUtc As DateTime
    Public ReadOnly Property Entries As IReadOnlyList(Of PlcDailyMailEntry)
    Public ReadOnly Property BackupComparisons As IReadOnlyDictionary(Of String, PlcDailyMailEntry)

    Private Sub New(startUtc As DateTime, endUtc As DateTime, entries As List(Of PlcDailyMailEntry),
                    backupComparisons As Dictionary(Of String, PlcDailyMailEntry))
        Me.StartUtc = startUtc
        Me.EndUtc = endUtc
        Me.Entries = entries
        Me.BackupComparisons = backupComparisons
    End Sub

    Public Shared Function FromBackups(targetFolders As IEnumerable(Of String), startUtc As DateTime, endUtc As DateTime) As PlcDailyMailReport
        Dim entries As New List(Of PlcDailyMailEntry)()
        Dim backupComparisons As New Dictionary(Of String, PlcDailyMailEntry)(StringComparer.OrdinalIgnoreCase)
        Dim snapshots = PlcChangeIntelligence.LoadSnapshots(targetFolders).
            Where(Function(item) Not String.IsNullOrWhiteSpace(item.ProjectName) AndAlso Not String.IsNullOrWhiteSpace(item.SourcePath)).
            GroupBy(Function(item) item.ProjectName & ChrW(0) & item.SourcePath, StringComparer.OrdinalIgnoreCase)

        For Each project In snapshots
            Dim ordered = project.OrderBy(Function(item) item.CreatedAt.ToUniversalTime()).
                ThenBy(Function(item) ArchiveSequence(item.BackupPath)).
                ThenBy(Function(item) item.BackupPath, StringComparer.OrdinalIgnoreCase).ToList()
            Dim inPeriod = ordered.Where(Function(item) item.CreatedAt.ToUniversalTime() > startUtc AndAlso
                                                         item.CreatedAt.ToUniversalTime() <= endUtc).ToList()
            If inPeriod.Count = 0 Then Continue For

            Dim latest As PlcChangeSnapshot = inPeriod(inPeriod.Count - 1)
            Dim previous As PlcChangeSnapshot = ordered.LastOrDefault(Function(item) item.CreatedAt.ToUniversalTime() <= startUtc)
            Dim referenceInsidePeriod As Boolean = previous Is Nothing AndAlso inPeriod.Count > 1
            Dim periodReference As PlcChangeSnapshot = If(referenceInsidePeriod, inPeriod(0), previous)
            Dim periodComparison As PlcChangeComparison = Nothing

            For Each current As PlcChangeSnapshot In inPeriod
                Dim comparison As PlcChangeComparison = CompareBackup(previous, current)
                backupComparisons.Add(current.BackupPath, New PlcDailyMailEntry(current, previous, comparison, 1, False))
                If current Is latest Then
                    periodComparison = If(previous Is periodReference, comparison, CompareBackup(periodReference, current))
                End If
                previous = current
            Next
            entries.Add(New PlcDailyMailEntry(latest, periodReference, periodComparison, inPeriod.Count, referenceInsidePeriod))
        Next
        Return New PlcDailyMailReport(startUtc, endUtc, entries, backupComparisons)
    End Function

    Private Shared Function CompareBackup(previous As PlcChangeSnapshot, current As PlcChangeSnapshot) As PlcChangeComparison
        If previous Is Nothing Then Return Nothing
        Try
            Return PlcChangeIntelligence.CompareSnapshots(previous, current)
        Catch ex As IOException
        Catch ex As InvalidDataException
        Catch ex As UnauthorizedAccessException
        End Try
        Return Nothing
    End Function

    Private Shared Function ArchiveSequence(backupPath As String) As Integer
        ' Backup names carry an increasing suffix when several backups share a timestamp.
        Dim name As String = Path.GetFileNameWithoutExtension(backupPath)
        Dim separator As Integer = name.LastIndexOf("_"c)
        If separator <= 0 Then Return 0
        Dim stem As String = name.Substring(0, separator)
        Dim timestamp As DateTime
        Dim sequence As Integer
        If stem.Length >= 15 AndAlso
           DateTime.TryParseExact(stem.Substring(stem.Length - 15), "yyyyMMdd_HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, timestamp) AndAlso
           Integer.TryParse(name.Substring(separator + 1), NumberStyles.None, CultureInfo.InvariantCulture, sequence) Then Return sequence
        Return 0
    End Function
End Class

Friend NotInheritable Class PlcDailyMailEntry
    Public ReadOnly Property ProjectName As String
    Public ReadOnly Property BackupTime As DateTime
    Public ReadOnly Property ReferenceTime As DateTime?
    Public ReadOnly Property ReferenceArchiveName As String
    Public ReadOnly Property BackupCount As Integer
    Public ReadOnly Property ReferenceInsidePeriod As Boolean
    Public ReadOnly Property IsBaseline As Boolean
    Public ReadOnly Property ComparisonUnavailable As Boolean
    Public ReadOnly Property ModifiedCount As Integer
    Public ReadOnly Property AddedCount As Integer
    Public ReadOnly Property DeletedCount As Integer
    Public ReadOnly Property Changes As IReadOnlyList(Of PlcReportChange)

    Public Sub New(current As PlcChangeSnapshot, previous As PlcChangeSnapshot, comparison As PlcChangeComparison,
                   backupCount As Integer, referenceInsidePeriod As Boolean)
        ProjectName = current.ProjectName
        BackupTime = current.CreatedAt
        If previous IsNot Nothing Then
            ReferenceTime = previous.CreatedAt
            ReferenceArchiveName = Path.GetFileName(previous.BackupPath)
        End If
        Me.BackupCount = backupCount
        Me.ReferenceInsidePeriod = referenceInsidePeriod
        IsBaseline = previous Is Nothing
        ComparisonUnavailable = Not IsBaseline AndAlso comparison Is Nothing
        Changes = Array.Empty(Of PlcReportChange)()
        If comparison Is Nothing Then Return
        ModifiedCount = comparison.ModifiedCount
        AddedCount = comparison.AddedCount
        DeletedCount = comparison.DeletedCount
        Changes = comparison.Changes.Where(Function(change) change.ReportChanges IsNot Nothing).
            SelectMany(Function(change) change.ReportChanges).
            GroupBy(Function(change) CInt(change.Kind).ToString() & "|" & change.Name, StringComparer.OrdinalIgnoreCase).
            Select(Function(group) group.First()).
            OrderBy(Function(change) change.Kind).
            ThenBy(Function(change) change.Name, StringComparer.OrdinalIgnoreCase).ToList()
    End Sub
End Class
