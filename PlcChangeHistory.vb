Imports System.IO
Imports System.Linq
Imports System.Threading

Friend NotInheritable Class PlcChangeHistory
    Public ReadOnly Property Findings As New List(Of PlcHistoryFinding)()
    Public ReadOnly Property UnavailableComparisons As Integer
    Public ReadOnly Property ComparisonCount As Integer

    Private Sub New(snapshots As IEnumerable(Of PlcChangeSnapshot), cancellation As CancellationToken)
        Dim preceding As New Dictionary(Of String, PlcChangeSnapshot)(StringComparer.OrdinalIgnoreCase)
        Dim pairs As New List(Of (Previous As PlcChangeSnapshot, Current As PlcChangeSnapshot))()
        For Each current As PlcChangeSnapshot In PlcChangeIntelligence.OrderSnapshots(snapshots)
            cancellation.ThrowIfCancellationRequested()
            If String.IsNullOrWhiteSpace(current.SourcePath) Then Continue For
            Dim key As String = current.ProjectName & ChrW(0) & current.SourcePath
            Dim previous As PlcChangeSnapshot = Nothing
            If preceding.TryGetValue(key, previous) Then pairs.Add((previous, current))
            preceding(key) = current
        Next

        ComparisonCount = pairs.Count
        pairs.Reverse()
        For Each pair In pairs
            cancellation.ThrowIfCancellationRequested()
            Dim comparison As PlcChangeComparison = PlcChangeIntelligence.TryCompareSnapshots(pair.Previous, pair.Current)
            If comparison Is Nothing Then
                UnavailableComparisons += 1
                Continue For
            End If

            ' Keep the source-file finding when PRO and TPY report the same object.
            Dim seen As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
            For Each file As PlcChangeEntry In comparison.Changes.OrderByDescending(Function(item) item.HasProCodeChanges)
                If file.ReportChanges Is Nothing Then Continue For
                For Each change As PlcReportChange In file.ReportChanges
                    Dim key As String = CInt(change.Kind).ToString() & ChrW(0) & change.Name & ChrW(0) &
                        Path.ChangeExtension(file.RelativePath, Nothing)
                    If seen.Add(key) Then Findings.Add(New PlcHistoryFinding(pair.Previous, pair.Current, file.RelativePath, change))
                Next
            Next
        Next
        cancellation.ThrowIfCancellationRequested()
    End Sub

    Public Shared Function Scan(snapshots As IEnumerable(Of PlcChangeSnapshot), cancellation As CancellationToken) As PlcChangeHistory
        Return New PlcChangeHistory(snapshots, cancellation)
    End Function
End Class

Friend NotInheritable Class PlcHistoryFinding
    Public ReadOnly Property Previous As PlcChangeSnapshot
    Public ReadOnly Property Current As PlcChangeSnapshot
    Public ReadOnly Property RelativePath As String
    Public ReadOnly Property Change As PlcReportChange

    Public Sub New(previous As PlcChangeSnapshot, current As PlcChangeSnapshot, relativePath As String, change As PlcReportChange)
        Me.Previous = previous
        Me.Current = current
        Me.RelativePath = relativePath
        Me.Change = change
    End Sub
End Class
