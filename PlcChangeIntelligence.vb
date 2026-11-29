Imports System.Globalization
Imports System.IO
Imports System.IO.Compression
Imports System.Linq
Imports System.Security.Cryptography
Imports System.Text
Imports System.Text.RegularExpressions
Imports System.Xml
Imports System.Xml.Linq

Public NotInheritable Class PlcChangeIntelligence
    Private Const MetadataFolderName As String = ".PLCChangeIntelligence"
    Private Const MaximumLcsCells As Long = 1500000L
    Private Const MaximumStructuredDiffLines As Integer = 5000
    Private Shared ReadOnly ProBlockDeclaration As New Regex(
        "^\s*(?:PROGRAM|FUNCTION_BLOCK|FUNCTION)\s+([A-Za-z_][A-Za-z0-9_]*)\b", RegexOptions.IgnoreCase Or RegexOptions.CultureInvariant)
    Private Const ProStructureKeyPrefix As String = "TYPE "
    Private Const ProActionKeyPrefix As String = "ACTION "
    Private Shared ReadOnly ProStructureDeclaration As New Regex(
        "^\s*TYPE[ \t]+([A-Za-z_][A-Za-z0-9_]*)[ \t]*:\s*(?:\(\*[\s\S]*?\*\)\s*)*STRUCT\b",
        RegexOptions.IgnoreCase Or RegexOptions.CultureInvariant)
    Private Shared ReadOnly ProVariableDeclaration As New Regex(
        "^([A-Za-z_][A-Za-z0-9_]*)\s*(?:AT\s+[^:]+)?\s*:\s*[^=;\s][^;]*;\s*(?:\(\*.*\*\)\s*)?$",
        RegexOptions.IgnoreCase Or RegexOptions.CultureInvariant)
    Private Shared ReadOnly ProResourceCommentsAndLiterals As New Regex(
        "\(\*(?>[^*(]+|\((?!\*)|\*(?!\))|\(\*(?<depth>)|\*\)(?<-depth>))*(?(depth)(?!))\*\)|//[^\r\n]*|'(?:\$[\s\S]|[^'$])*'|""(?:\$[\s\S]|[^""$])*""",
        RegexOptions.CultureInvariant)
    Private Shared ReadOnly ProGlobalDeclaration As New Regex(
        "^\s*VAR_GLOBAL\b(?<declarations>[\s\S]*?)\bEND_VAR\b", RegexOptions.IgnoreCase Or RegexOptions.CultureInvariant)
    Private Shared ReadOnly ProGlobalVariable As New Regex(
        "(?:\A|;)\s*(?:(?:CONSTANT|PERSISTENT|RETAIN)\s+)*(?<names>[A-Za-z_][A-Za-z0-9_]*(?:\s*,\s*[A-Za-z_][A-Za-z0-9_]*)*)\s*(?:AT\s+[^:;]+)?\s*:(?!=)",
        RegexOptions.IgnoreCase Or RegexOptions.CultureInvariant)

    Private Sub New()
    End Sub

    Public Shared Function RegisterSuccessfulBackup(projectName As String,
                                                     sourcePath As String,
                                                     backupZipPath As String,
                                                     backupTargetFolder As String) As PlcChangeComparison
        If String.IsNullOrWhiteSpace(projectName) OrElse
           String.IsNullOrWhiteSpace(sourcePath) OrElse
           String.IsNullOrWhiteSpace(backupZipPath) OrElse
           String.IsNullOrWhiteSpace(backupTargetFolder) Then Return Nothing

        If Not File.Exists(backupZipPath) OrElse Not IsTwinCatProjectArchive(backupZipPath) Then Return Nothing

        Dim currentSnapshot As PlcChangeSnapshot = BuildSnapshot(projectName, sourcePath, backupZipPath)
        ImportHistoricalBackups(projectName, sourcePath, backupTargetFolder, backupZipPath)
        Dim snapshots As List(Of PlcChangeSnapshot) = LoadSnapshots(New String() {backupTargetFolder})

        Dim normalizedSource As String = NormalizePath(sourcePath)
        Dim previousSnapshot As PlcChangeSnapshot = snapshots.
            Where(Function(item) String.Equals(item.ProjectName, projectName, StringComparison.OrdinalIgnoreCase) AndAlso
                                 String.Equals(NormalizePath(item.SourcePath), normalizedSource, StringComparison.OrdinalIgnoreCase) AndAlso
                                 Not String.Equals(NormalizePath(item.BackupPath), NormalizePath(backupZipPath), StringComparison.OrdinalIgnoreCase)).
            OrderByDescending(Function(item) item.CreatedAt).
            FirstOrDefault()

        Dim comparison As New PlcChangeComparison With {
            .ProjectName = projectName,
            .PreviousSnapshot = previousSnapshot,
            .CurrentSnapshot = currentSnapshot,
            .IsBaseline = (previousSnapshot Is Nothing)
        }

        If previousSnapshot IsNot Nothing Then
            comparison = CompareSnapshots(previousSnapshot, currentSnapshot)
        End If

        SaveSnapshot(currentSnapshot, backupTargetFolder)
        Return comparison
    End Function

    Public Shared Function ImportHistoricalBackups(projectName As String,
                                                    sourcePath As String,
                                                    backupTargetFolder As String,
                                                    Optional excludedBackupPath As String = Nothing) As Integer
        If String.IsNullOrWhiteSpace(projectName) OrElse
           String.IsNullOrWhiteSpace(sourcePath) OrElse
           String.IsNullOrWhiteSpace(backupTargetFolder) OrElse
           Not Directory.Exists(backupTargetFolder) Then Return 0

        Dim sourceFolderName As String = Path.GetFileName(NormalizePath(sourcePath))
        If String.IsNullOrWhiteSpace(sourceFolderName) Then Return 0
        Dim expectedPrefix As String = sourceFolderName & "_"
        Dim existingSnapshots As List(Of PlcChangeSnapshot) = LoadSnapshots(New String() {backupTargetFolder})
        Dim knownPaths As New HashSet(Of String)(
            existingSnapshots.
                Where(Function(item) String.Equals(item.ProjectName, projectName, StringComparison.OrdinalIgnoreCase) AndAlso
                                     String.Equals(NormalizePath(item.SourcePath), NormalizePath(sourcePath), StringComparison.OrdinalIgnoreCase)).
                Select(Function(item) NormalizePath(item.BackupPath)),
            StringComparer.OrdinalIgnoreCase)

        Dim imported As Integer = 0
        Dim zipFiles() As String
        Try
            zipFiles = Directory.GetFiles(backupTargetFolder, "*.zip", SearchOption.TopDirectoryOnly)
        Catch
            Return 0
        End Try

        For Each zipPath As String In zipFiles
            If Not Path.GetFileName(zipPath).StartsWith(expectedPrefix, StringComparison.OrdinalIgnoreCase) Then Continue For
            If Not String.IsNullOrWhiteSpace(excludedBackupPath) AndAlso
               String.Equals(NormalizePath(zipPath), NormalizePath(excludedBackupPath), StringComparison.OrdinalIgnoreCase) Then Continue For
            If Not knownPaths.Add(NormalizePath(zipPath)) Then Continue For
            If Not IsTwinCatProjectArchive(zipPath) Then Continue For

            Try
                Dim snapshot As PlcChangeSnapshot = BuildSnapshot(projectName, sourcePath, zipPath)
                SaveSnapshot(snapshot, backupTargetFolder)
                imported += 1
            Catch
                ' Einzelne alte oder unlesbare ZIP-Dateien ueberspringen; andere Historie bleibt verfuegbar.
            End Try
        Next

        Return imported
    End Function

    Public Shared Function LoadSnapshots(backupTargetFolders As IEnumerable(Of String)) As List(Of PlcChangeSnapshot)
        Dim result As New List(Of PlcChangeSnapshot)()
        Dim seen As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
        If backupTargetFolders Is Nothing Then Return result

        For Each targetFolder As String In backupTargetFolders
            If String.IsNullOrWhiteSpace(targetFolder) Then Continue For
            Dim metadataFolder As String = Path.Combine(targetFolder, MetadataFolderName)
            If Not Directory.Exists(metadataFolder) Then Continue For

            Dim metadataFiles() As String
            Try
                metadataFiles = Directory.GetFiles(metadataFolder, "*.xml", SearchOption.TopDirectoryOnly)
            Catch
                Continue For
            End Try

            For Each metadataFile As String In metadataFiles
                Try
                    Dim snapshot As PlcChangeSnapshot = LoadSnapshot(metadataFile)
                    If snapshot Is Nothing OrElse String.IsNullOrWhiteSpace(snapshot.BackupPath) Then Continue For
                    If Not File.Exists(snapshot.BackupPath) Then Continue For
                    Dim key As String = NormalizePath(snapshot.BackupPath)
                    If seen.Add(key) Then result.Add(snapshot)
                Catch
                    ' Eine defekte Metadatendatei darf die uebrige Historie nicht blockieren.
                End Try
            Next
        Next

        Return result.OrderByDescending(Function(item) item.CreatedAt).ToList()
    End Function

    Friend Shared Function OrderSnapshots(snapshots As IEnumerable(Of PlcChangeSnapshot)) As IOrderedEnumerable(Of PlcChangeSnapshot)
        Return snapshots.OrderBy(Function(item) item.CreatedAt.ToUniversalTime()).
            ThenBy(Function(item) ArchiveSequence(item.BackupPath)).
            ThenBy(Function(item) item.BackupPath, StringComparer.OrdinalIgnoreCase)
    End Function

    Private Shared Function ArchiveSequence(backupPath As String) As Integer
        Dim name As String = Path.GetFileNameWithoutExtension(backupPath)
        Dim separator As Integer = name.LastIndexOf("_"c)
        If separator < 15 Then Return 0
        Dim timestamp As DateTime
        Dim sequence As Integer
        If DateTime.TryParseExact(name.Substring(separator - 15, 15), "yyyyMMdd_HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, timestamp) AndAlso
           Integer.TryParse(name.Substring(separator + 1), NumberStyles.None, CultureInfo.InvariantCulture, sequence) Then Return sequence
        Return 0
    End Function

    Friend Shared Function TryCompareSnapshots(previous As PlcChangeSnapshot, current As PlcChangeSnapshot) As PlcChangeComparison
        If previous Is Nothing Then Return Nothing
        Try
            Return CompareSnapshots(previous, current)
        Catch ex As IOException
        Catch ex As InvalidDataException
        Catch ex As UnauthorizedAccessException
        End Try
        Return Nothing
    End Function

    Public Shared Function CompareSnapshots(previousSnapshot As PlcChangeSnapshot,
                                             currentSnapshot As PlcChangeSnapshot) As PlcChangeComparison
        If previousSnapshot Is Nothing Then Throw New ArgumentNullException(NameOf(previousSnapshot))
        If currentSnapshot Is Nothing Then Throw New ArgumentNullException(NameOf(currentSnapshot))
        If Not File.Exists(previousSnapshot.BackupPath) Then Throw New FileNotFoundException("Die vorherige Sicherung wurde nicht gefunden.", previousSnapshot.BackupPath)
        If Not File.Exists(currentSnapshot.BackupPath) Then Throw New FileNotFoundException("Die aktuelle Sicherung wurde nicht gefunden.", currentSnapshot.BackupPath)

        Dim comparison As New PlcChangeComparison With {
            .ProjectName = currentSnapshot.ProjectName,
            .PreviousSnapshot = previousSnapshot,
            .CurrentSnapshot = currentSnapshot,
            .IsBaseline = False
        }

        Dim previousFiles As New Dictionary(Of String, PlcChangeFileEntry)(StringComparer.OrdinalIgnoreCase)
        Dim currentFiles As New Dictionary(Of String, PlcChangeFileEntry)(StringComparer.OrdinalIgnoreCase)
        For Each item As PlcChangeFileEntry In previousSnapshot.Files
            previousFiles(item.RelativePath) = item
        Next
        For Each item As PlcChangeFileEntry In currentSnapshot.Files
            currentFiles(item.RelativePath) = item
        Next

        For Each oldItem As PlcChangeFileEntry In previousSnapshot.Files
            Dim newItem As PlcChangeFileEntry = Nothing
            If Not currentFiles.TryGetValue(oldItem.RelativePath, newItem) Then
                comparison.Changes.Add(CreateChange("DELETED", oldItem.RelativePath, oldItem, Nothing,
                                                    previousSnapshot.BackupPath, currentSnapshot.BackupPath))
            ElseIf Not String.Equals(oldItem.Sha256, newItem.Sha256, StringComparison.OrdinalIgnoreCase) Then
                comparison.Changes.Add(CreateChange("MODIFIED", oldItem.RelativePath, oldItem, newItem,
                                                    previousSnapshot.BackupPath, currentSnapshot.BackupPath))
            End If
        Next

        For Each newItem As PlcChangeFileEntry In currentSnapshot.Files
            If Not previousFiles.ContainsKey(newItem.RelativePath) Then
                comparison.Changes.Add(CreateChange("ADDED", newItem.RelativePath, Nothing, newItem,
                                                    previousSnapshot.BackupPath, currentSnapshot.BackupPath))
            End If
        Next

        comparison.Changes = comparison.Changes.
            OrderBy(Function(item) item.RelativePath, StringComparer.OrdinalIgnoreCase).
            ToList()
        Return comparison
    End Function

    Public Shared Function IsTwinCatProjectArchive(zipPath As String) As Boolean
        If String.IsNullOrWhiteSpace(zipPath) OrElse Not File.Exists(zipPath) Then Return False
        Try
            Using archive As ZipArchive = ZipFile.OpenRead(zipPath)
                For Each entry As ZipArchiveEntry In archive.Entries
                    If String.IsNullOrWhiteSpace(entry.Name) Then Continue For
                    Dim extension As String = Path.GetExtension(entry.FullName)
                    If String.Equals(extension, ".pro", StringComparison.OrdinalIgnoreCase) OrElse
                       String.Equals(extension, ".EXP", StringComparison.OrdinalIgnoreCase) Then
                        Return True
                    End If
                Next
            End Using
        Catch
            Return False
        End Try
        Return False
    End Function

    Private Shared Function BuildSnapshot(projectName As String, sourcePath As String, zipPath As String) As PlcChangeSnapshot
        Dim snapshot As New PlcChangeSnapshot With {
            .ProjectName = projectName.Trim(),
            .SourcePath = NormalizePath(sourcePath),
            .BackupPath = NormalizePath(zipPath),
            .CreatedAt = GetBackupCreatedAt(zipPath, sourcePath),
            .Files = New List(Of PlcChangeFileEntry)()
        }

        Using archive As ZipArchive = ZipFile.OpenRead(zipPath)
            For Each entry As ZipArchiveEntry In archive.Entries
                If String.IsNullOrWhiteSpace(entry.Name) Then Continue For
                Dim relativePath As String = NormalizeArchivePath(entry.FullName)
                If String.IsNullOrWhiteSpace(relativePath) Then Continue For
                Using stream As Stream = entry.Open()
                    Using sha As SHA256 = SHA256.Create()
                        Dim hashBytes() As Byte = sha.ComputeHash(stream)
                        snapshot.Files.Add(New PlcChangeFileEntry With {
                            .RelativePath = relativePath,
                            .Sha256 = BitConverter.ToString(hashBytes).Replace("-", String.Empty),
                            .Length = entry.Length
                        })
                    End Using
                End Using
            Next
        End Using

        snapshot.Files = snapshot.Files.OrderBy(Function(item) item.RelativePath, StringComparer.OrdinalIgnoreCase).ToList()
        Return snapshot
    End Function

    Private Shared Function CreateChange(changeType As String,
                                         relativePath As String,
                                         oldItem As PlcChangeFileEntry,
                                         newItem As PlcChangeFileEntry,
                                         oldZipPath As String,
                                         newZipPath As String) As PlcChangeEntry
        Dim extension As String = Path.GetExtension(relativePath)
        Dim detail As New PlcDisplayText("Dateiinhalt per SHA-256 verglichen", "File contents compared using SHA-256")
        Dim diffText As PlcDisplayText = Nothing
        Dim hasSymbolChanges As Boolean = False
        Dim hasProCodeChanges As Boolean = False
        Dim removedProCodeLines As Integer = 0
        Dim proBlocks As List(Of PlcProBlockComparison) = Nothing
        Dim reportChanges As New List(Of PlcReportChange)()

        If String.Equals(extension, ".EXP", StringComparison.OrdinalIgnoreCase) Then
            detail = New PlcDisplayText("EXP-Datei: zeilenweiser Textvergleich", "EXP file: line-by-line comparison")
            If changeType = "MODIFIED" Then
                diffText = BuildExpDiff(oldZipPath, newZipPath, relativePath)
            ElseIf changeType = "ADDED" Then
                diffText = BuildSingleSideExpDiff(newZipPath, relativePath, "+")
            ElseIf changeType = "DELETED" Then
                diffText = BuildSingleSideExpDiff(oldZipPath, relativePath, "-")
            End If
        ElseIf String.Equals(extension, ".tpy", StringComparison.OrdinalIgnoreCase) Then
            diffText = BuildTpyDiff(If(oldItem Is Nothing, Nothing, oldZipPath),
                                   If(newItem Is Nothing, Nothing, newZipPath),
                                   relativePath, detail, reportChanges)
            hasSymbolChanges = diffText IsNot Nothing
        ElseIf String.Equals(extension, ".pro", StringComparison.OrdinalIgnoreCase) Then
            detail = New PlcDisplayText("PRO-Datei: binaere Aenderung erkannt (SHA-256)", "PRO file: binary change detected (SHA-256)")
            If oldItem IsNot Nothing AndAlso newItem IsNot Nothing Then
                proBlocks = New List(Of PlcProBlockComparison)()
                diffText = BuildProCodeDiff(oldZipPath, newZipPath, relativePath, detail, removedProCodeLines, proBlocks, reportChanges)
                hasProCodeChanges = diffText IsNot Nothing
            End If
        End If

        Return New PlcChangeEntry With {
            .ChangeType = changeType,
            .RelativePath = relativePath,
            .Details = detail.German,
            .EnglishDetails = detail.English,
            .OldHash = If(oldItem Is Nothing, String.Empty, oldItem.Sha256),
            .NewHash = If(newItem Is Nothing, String.Empty, newItem.Sha256),
            .OldLength = If(oldItem Is Nothing, 0L, oldItem.Length),
            .NewLength = If(newItem Is Nothing, 0L, newItem.Length),
            .DiffText = If(diffText Is Nothing, String.Empty, diffText.German),
            .EnglishDiffText = If(diffText Is Nothing, String.Empty, diffText.English),
            .HasSymbolChanges = hasSymbolChanges,
            .HasProCodeChanges = hasProCodeChanges,
            .RemovedProCodeLines = removedProCodeLines,
            .ProBlocks = proBlocks,
            .ReportChanges = reportChanges
        }
    End Function

    Private Shared Function BuildProCodeDiff(oldZipPath As String, newZipPath As String,
                                             relativePath As String, ByRef detail As PlcDisplayText, ByRef removed As Integer,
                                             comparisons As List(Of PlcProBlockComparison),
                                             reportChanges As List(Of PlcReportChange)) As PlcDisplayText
        Dim oldLines = ReadProCodeLines(oldZipPath, relativePath)
        Dim newLines = ReadProCodeLines(newZipPath, relativePath)
        If oldLines.Count = 0 OrElse newLines.Count = 0 Then Return Nothing

        Dim newBlocks As New PlcTextBuilder()
        Dim body As New PlcTextBuilder()
        Dim changedBlocks As New List(Of String)()
        Dim displayed As Integer = 0
        Dim added As Integer = 0
        Dim addedBlocks As Integer = 0
        Dim addedStructures As Integer = 0
        Dim removedStructures As Integer = 0
        Dim addedActions As Integer = 0
        Dim removedActions As Integer = 0
        Dim truncated As Boolean = False
        Dim blockNames = oldLines.Keys.Union(newLines.Keys, StringComparer.OrdinalIgnoreCase).
            OrderBy(Function(name) name, StringComparer.OrdinalIgnoreCase)
        For Each blockKey As String In blockNames
            Dim isStructure As Boolean = blockKey.StartsWith(ProStructureKeyPrefix, StringComparison.Ordinal)
            Dim isAction As Boolean = blockKey.StartsWith(ProActionKeyPrefix, StringComparison.Ordinal)
            Dim blockName As String = If(isAction, blockKey.Substring(ProActionKeyPrefix.Length),
                                         If(isStructure, blockKey.Substring(ProStructureKeyPrefix.Length), blockKey))
            If isAction Then
                Dim owner As String = blockName.Substring(0, blockName.IndexOf("."c))
                If Not oldLines.ContainsKey(owner) OrElse Not newLines.ContainsKey(owner) Then Continue For
            End If
            Dim previousSource As List(Of String) = Nothing
            Dim currentSource As List(Of String) = Nothing
            oldLines.TryGetValue(blockKey, previousSource)
            newLines.TryGetValue(blockKey, currentSource)
            If blockName.Length > 0 AndAlso (previousSource Is Nothing OrElse ((isStructure OrElse isAction) AndAlso currentSource Is Nothing)) Then
                If isAction Then
                    If previousSource Is Nothing Then
                        addedActions += 1
                        reportChanges.Add(New PlcReportChange(PlcReportChangeKind.ActionAdded, blockName))
                    Else
                        removedActions += 1
                        reportChanges.Add(New PlcReportChange(PlcReportChangeKind.ActionRemoved, blockName))
                    End If
                ElseIf Not isStructure Then
                    addedBlocks += 1
                    reportChanges.Add(New PlcReportChange(PlcReportChangeKind.BlockAdded, blockName))
                ElseIf previousSource Is Nothing Then
                    addedStructures += 1
                    reportChanges.Add(New PlcReportChange(PlcReportChangeKind.StructureAdded, blockName))
                Else
                    removedStructures += 1
                    reportChanges.Add(New PlcReportChange(PlcReportChangeKind.StructureRemoved, blockName))
                End If
                changedBlocks.Add(blockName)
                comparisons.Add(New PlcProBlockComparison With {
                    .BlockName = blockName,
                    .PreviousSource = ProDisplaySource(oldLines, blockKey, previousSource),
                    .CurrentSource = ProDisplaySource(newLines, blockKey, currentSource),
                    .PreviousHighlights = New List(Of String)(),
                    .CurrentHighlights = New List(Of String)()
                })
                If displayed < MaximumStructuredDiffLines Then
                    Dim isNewBlock As Boolean = Not isAction AndAlso Not isStructure
                    If Not isNewBlock Then body.AppendLine()
                    If isAction Then
                        If previousSource Is Nothing Then
                            body.AppendLine("+ Aktion hinzugefügt: " & blockName, "+ Action added: " & blockName)
                        Else
                            body.AppendLine("- Aktion entfernt: " & blockName, "- Action removed: " & blockName)
                        End If
                    ElseIf Not isStructure Then
                        newBlocks.AppendLine("+ Baustein hinzugefügt: " & blockName, "+ Block added: " & blockName)
                    ElseIf previousSource Is Nothing Then
                        body.AppendLine("+ Struktur hinzugefügt: " & blockName, "+ Structure added: " & blockName)
                    Else
                        body.AppendLine("- Struktur entfernt: " & blockName, "- Structure removed: " & blockName)
                    End If
                    displayed += 1
                Else
                    truncated = True
                End If
                Continue For
            End If
            Dim oldBlock = CountProLines(previousSource)
            Dim newBlock = CountProLines(currentSource)
            Dim oldVariables = ReadProVariables(If(isAction, Nothing, previousSource), isStructure)
            Dim newVariables = ReadProVariables(If(isAction, Nothing, currentSource), isStructure)
            Dim addedVariableLines As New HashSet(Of String)(NewVariableLines(newVariables, oldVariables), StringComparer.Ordinal)
            Dim removedVariableLines As New HashSet(Of String)(NewVariableLines(oldVariables, newVariables), StringComparer.Ordinal)

            Dim blockChanged As Boolean = False
            Dim previousHighlights As New List(Of String)()
            Dim currentHighlights As New List(Of String)()
            Dim lines = oldBlock.Keys.Union(newBlock.Keys, StringComparer.Ordinal).OrderBy(Function(line) line, StringComparer.Ordinal)
            For Each line As String In lines
                Dim oldCount As Integer
                Dim newCount As Integer
                oldBlock.TryGetValue(line, oldCount)
                newBlock.TryGetValue(line, newCount)
                Dim difference As Integer = newCount - oldCount
                If difference = 0 Then Continue For

                added += Math.Max(0, difference)
                removed += Math.Max(0, -difference)
                If difference < 0 AndAlso oldCount = 1 Then previousHighlights.Add(line)
                If difference > 0 AndAlso newCount = 1 Then currentHighlights.Add(line)
                If Not blockChanged Then
                    changedBlocks.Add(blockName)
                    blockChanged = True
                    If displayed < MaximumStructuredDiffLines Then
                        body.AppendLine()
                        body.AppendLine(If(blockName.Length = 0, "Baustein nicht zugeordnet", If(isAction, "Aktion: ", If(isStructure, "Struktur: ", "Baustein: ")) & blockName),
                                        If(blockName.Length = 0, "Unassigned block", If(isAction, "Action: ", If(isStructure, "Structure: ", "Block: ")) & blockName))
                    End If
                End If
                If displayed >= MaximumStructuredDiffLines Then
                    truncated = True
                    Continue For
                End If

                Dim suffix As String = If(Math.Abs(difference) > 1, "  (" & Math.Abs(difference).ToString() & "×)", String.Empty)
                If difference > 0 AndAlso addedVariableLines.Contains(line) Then
                    body.AppendLine("+ Variable hinzugefügt: " & line & suffix, "+ Variable added: " & line & suffix)
                ElseIf difference < 0 AndAlso removedVariableLines.Contains(line) Then
                    body.AppendLine("- Variable entfernt: " & line & suffix, "- Variable removed: " & line & suffix)
                Else
                    body.AppendLine(If(difference > 0, "+ ", "- ") & line & suffix)
                End If
                displayed += 1
            Next
            If blockChanged AndAlso blockName.Length > 0 Then
                Dim kind As PlcReportChangeKind = If(isAction, PlcReportChangeKind.ActionChanged,
                                                      If(currentSource Is Nothing, PlcReportChangeKind.BlockRemoved,
                                                         If(isStructure, PlcReportChangeKind.StructureChanged, PlcReportChangeKind.BlockChanged)))
                reportChanges.Add(New PlcReportChange(kind, blockName))
                If currentSource IsNot Nothing Then
                    For Each name As String In newVariables.Keys.Except(oldVariables.Keys, StringComparer.OrdinalIgnoreCase)
                        reportChanges.Add(New PlcReportChange(PlcReportChangeKind.VariableAdded, blockName & "." & name))
                    Next
                    For Each name As String In oldVariables.Keys.Except(newVariables.Keys, StringComparer.OrdinalIgnoreCase)
                        reportChanges.Add(New PlcReportChange(PlcReportChangeKind.VariableRemoved, blockName & "." & name))
                    Next
                End If
                comparisons.Add(New PlcProBlockComparison With {
                    .BlockName = blockName,
                    .PreviousSource = ProDisplaySource(oldLines, blockKey, previousSource),
                    .CurrentSource = ProDisplaySource(newLines, blockKey, currentSource),
                    .PreviousHighlights = previousHighlights,
                    .CurrentHighlights = currentHighlights
                })
            End If
        Next

        If changedBlocks.Count = 0 Then
            detail = New PlcDisplayText("PRO-Datei: Binäränderung, lesbare Codezeilen unverändert",
                                        "PRO file: binary change, readable code lines unchanged")
            Return Nothing
        End If

        Dim german As String = String.Empty
        Dim english As String = String.Empty
        If added > 0 OrElse removed > 0 Then
            german = String.Format("PRO-Codezeilen: {0} hinzugefügt, {1} entfernt", added, removed)
            english = String.Format("PRO code lines: {0} added, {1} removed", added, removed)
        End If
        If addedBlocks > 0 Then
            Dim summary As PlcDisplayText = AddedBlockSummary(addedBlocks)
            german = If(german.Length = 0, summary.German, summary.German & " | " & german)
            english = If(english.Length = 0, summary.English, summary.English & " | " & english)
        End If
        If addedStructures > 0 OrElse removedStructures > 0 Then
            Dim germanStructures As String = String.Format("Strukturen: {0} neu, {1} entfernt", addedStructures, removedStructures)
            Dim englishStructures As String = String.Format("Structures: {0} added, {1} removed", addedStructures, removedStructures)
            german = If(german.Length = 0, germanStructures, germanStructures & " | " & german)
            english = If(english.Length = 0, englishStructures, englishStructures & " | " & english)
        End If
        If addedActions > 0 OrElse removedActions > 0 Then
            Dim germanActions As String = String.Format("Aktionen: {0} neu, {1} entfernt", addedActions, removedActions)
            Dim englishActions As String = String.Format("Actions: {0} added, {1} removed", addedActions, removedActions)
            german = If(german.Length = 0, germanActions, germanActions & " | " & german)
            english = If(english.Length = 0, englishActions, englishActions & " | " & english)
        End If
        If changedBlocks.Count = 1 AndAlso changedBlocks(0).Length > 0 Then
            Dim prefix As String = changedBlocks(0) & " | "
            german = prefix & german
            english = prefix & english
        End If
        detail = New PlcDisplayText(german, english)
        Dim builder As New PlcTextBuilder()
        builder.AppendLine(german, english)
        builder.AppendLine("Verglichen wurden lesbare Textblöcke der .pro-Datei.", "Readable text blocks in the .pro file were compared.")
        Dim newBlockText As PlcDisplayText = newBlocks.ToDisplayText()
        If newBlockText.German.Length > 0 Then
            builder.AppendLine()
            builder.AppendLine("Neue Bausteine", "New blocks")
            builder.AppendText(newBlockText)
        End If
        builder.AppendText(body.ToDisplayText())
        If truncated Then builder.AppendLine("... Anzeige auf 5000 Einträge begrenzt ...", "... Display limited to 5000 entries ...")
        Return builder.ToDisplayText()
    End Function

    Private Shared Function ProDisplaySource(blocks As Dictionary(Of String, List(Of String)), key As String,
                                            source As List(Of String)) As List(Of String)
        If source Is Nothing OrElse key.Contains(" "c) Then Return source
        Dim prefix As String = ProActionKeyPrefix & key & "."
        Dim combined As New List(Of String)(source)
        For Each item In blocks
            If Not item.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) OrElse item.Value.Count = 0 Then Continue For
            combined.Add(String.Empty)
            combined.AddRange(item.Value)
        Next
        Return combined
    End Function

    Private Shared Function CountProLines(source As List(Of String)) As Dictionary(Of String, Integer)
        Dim counts As New Dictionary(Of String, Integer)(StringComparer.Ordinal)
        If source Is Nothing Then Return counts

        For Each line As String In source
            Dim trimmed As String = line.Trim()
            If trimmed.Length = 0 Then Continue For
            Dim count As Integer
            counts.TryGetValue(trimmed, count)
            counts(trimmed) = count + 1
        Next
        Return counts
    End Function

    Private Shared Function ReadProVariables(source As List(Of String), isStructure As Boolean) As Dictionary(Of String, String)
        Dim variables As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)
        If source Is Nothing OrElse source.Count = 0 Then Return variables
        If Not isStructure AndAlso Not ProBlockDeclaration.IsMatch(source(0)) Then Return variables

        Dim inDeclarations As Boolean = False
        Dim commentOpen As Boolean = False
        For Each line As String In source
            Dim text As String = line.Trim()
            If text.StartsWith("(*", StringComparison.Ordinal) AndAlso Not text.Contains("*)") Then commentOpen = True
            If commentOpen Then
                If text.Contains("*)") Then commentOpen = False
                Continue For
            End If

            Dim keyword As String = text.Split(" "c, ControlChars.Tab)(0).ToUpperInvariant()
            If isStructure Then
                If keyword = "STRUCT" OrElse (keyword = "TYPE" AndAlso ProStructureDeclaration.IsMatch(text)) Then inDeclarations = True
                If keyword = "END_STRUCT" Then Exit For
            ElseIf keyword.StartsWith("VAR", StringComparison.Ordinal) AndAlso (keyword = "VAR" OrElse keyword.StartsWith("VAR_", StringComparison.Ordinal)) Then
                inDeclarations = True
            ElseIf keyword = "END_VAR" Then
                inDeclarations = False
            End If
            If Not inDeclarations Then Continue For
            Dim declaration As Match = ProVariableDeclaration.Match(text)
            If declaration.Success Then variables(declaration.Groups(1).Value) = text
        Next
        Return variables
    End Function

    Private Shared Function NewVariableLines(current As Dictionary(Of String, String),
                                             previous As Dictionary(Of String, String)) As IEnumerable(Of String)
        Return current.Where(Function(item) Not previous.ContainsKey(item.Key)).Select(Function(item) item.Value)
    End Function

    Private Shared Function ReadProCodeLines(zipPath As String, relativePath As String) As Dictionary(Of String, List(Of String))
        Dim result As New Dictionary(Of String, List(Of String))(StringComparer.OrdinalIgnoreCase)
        Dim data As Byte() = ReadLegacyProBytes(zipPath, relativePath)
        If data Is Nothing Then Return result

        Dim textEncoding As Encoding = Encoding.GetEncoding(1252)
        Dim blockOwners As New Dictionary(Of Integer, List(Of KeyValuePair(Of Integer, String)))()
        Dim declarations As New List(Of KeyValuePair(Of Integer, String))()
        Dim unassigned As New List(Of KeyValuePair(Of Integer, String))()
        Dim offset As Integer = 8
        Dim implementationOffset As Integer = -1
        Dim precedingBlockName As String = Nothing
        While offset <= data.Length - 4
            ' In the legacy format a little-endian byte count precedes each candidate text block.
            Dim length As Integer = BitConverter.ToInt32(data, offset)
            Dim start As Integer = offset + 4
            If length < 8 OrElse length > data.Length - start OrElse Not IsProTextBlock(data, start, length) Then
                offset += 1
                Continue While
            End If

            Dim contentText As String = textEncoding.GetString(data, start, length)
            Dim declaration As Match = ProBlockDeclaration.Match(contentText)
            Dim blockName As String = If(offset = implementationOffset, precedingBlockName, String.Empty)
            Dim recordOffset As Integer = offset
            offset = start + length
            If declaration.Success Then
                blockName = declaration.Groups(1).Value
                declarations.Add(New KeyValuePair(Of Integer, String)(recordOffset, blockName))
                RecordProBlockOwner(data, start, textEncoding.GetBytes(blockName), blockName, blockOwners)
                ' Legacy projects place a one-byte marker between declaration and implementation.
                If offset < data.Length AndAlso (data(offset) = &HA OrElse data(offset) = &H12) Then
                    offset += 1
                    implementationOffset = offset
                    precedingBlockName = blockName
                End If
            ElseIf blockName.Length = 0 Then
                Dim structureDeclaration As Match = ProStructureDeclaration.Match(contentText)
                If structureDeclaration.Success Then blockName = ProStructureKeyPrefix & structureDeclaration.Groups(1).Value
            End If

            If blockName.Length = 0 Then
                unassigned.Add(New KeyValuePair(Of Integer, String)(recordOffset, contentText))
            Else
                AddProText(result, blockName, contentText)
            End If
        End While
        Dim actionTree = ReadProActionTree(data, textEncoding, declarations)
        Dim actionRanges = ReadProActions(data, textEncoding, blockOwners, declarations, actionTree, result)
        Dim actionIndex As Integer = 0
        For Each item In unassigned
            While actionIndex < actionRanges.Count AndAlso item.Key >= actionRanges(actionIndex).Value
                actionIndex += 1
            End While
            If actionIndex < actionRanges.Count AndAlso item.Key >= actionRanges(actionIndex).Key Then Continue For
            AddProText(result, String.Empty, item.Value)
        Next
        Return result
    End Function

    Private Shared Function ReadLegacyProBytes(zipPath As String, relativePath As String) As Byte()
        If zipPath Is Nothing Then Return Nothing
        Try
            Dim data As Byte() = ReadArchiveEntryBytes(zipPath, relativePath)
            If data IsNot Nothing AndAlso data.Length >= 8 AndAlso Encoding.ASCII.GetString(data, 0, 8) = "CoDeSys+" Then Return data
        Catch ex As IOException
        Catch ex As InvalidDataException
        Catch ex As UnauthorizedAccessException
        End Try
        Return Nothing
    End Function

    Private Shared Function ReadProGlobalResources(zipPath As String, tpyPath As String) As Dictionary(Of String, String)
        Dim resources As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)
        Dim data As Byte() = ReadLegacyProBytes(zipPath, Path.ChangeExtension(tpyPath, ".pro"))
        If data Is Nothing Then Return resources

        Dim textEncoding As Encoding = Encoding.GetEncoding(1252)
        Const recordMarker As UInteger = &H20002UI
        Const sourceHeaderLength As Integer = 45
        Dim lastHeader As Integer = data.Length - sourceHeaderLength
        Dim nameStart As Integer = 20
        While nameStart < lastHeader
            ' The name record is preceded by repeated markers. Its byte count includes
            ' any compiled symbol data between the name and the source header.
            If data(nameStart - 6) <> 2 OrElse BitConverter.ToUInt32(data, nameStart - 8) <> recordMarker OrElse
               BitConverter.ToUInt32(data, nameStart - 12) <> recordMarker Then
                nameStart += 1
                Continue While
            End If
            Dim recordLength As Integer = BitConverter.ToInt32(data, nameStart - 4)
            If recordLength <= 0 OrElse recordLength > lastHeader - nameStart Then
                nameStart += 1
                Continue While
            End If
            Dim header As Integer = nameStart + recordLength
            Dim nameEnd As Integer = nameStart
            While nameEnd < header AndAlso IsProIdentifierByte(data(nameEnd))
                nameEnd += 1
            End While
            If nameEnd = nameStart OrElse data(nameEnd) <> 0 OrElse data(header) <> 0 OrElse data(header + 6) <> 9 OrElse
               BitConverter.ToUInt32(data, header + 25) <> recordMarker OrElse BitConverter.ToUInt32(data, header + 37) <> recordMarker Then
                nameStart += 1
                Continue While
            End If
            Dim sourceStart As Integer = header + sourceHeaderLength
            Dim sourceLength As Integer = BitConverter.ToInt32(data, sourceStart - 4)
            If sourceLength < 8 OrElse sourceLength > data.Length - sourceStart OrElse Not IsProTextBlock(data, sourceStart, sourceLength) Then
                nameStart += 1
                Continue While
            End If

            Dim source As String = textEncoding.GetString(data, sourceStart, sourceLength)
            Dim declaration As Match = ProGlobalDeclaration.Match(ProResourceCommentsAndLiterals.Replace(source, " "))
            If declaration.Success Then
                Dim resource As String = textEncoding.GetString(data, nameStart, nameEnd - nameStart)
                For Each variable As Match In ProGlobalVariable.Matches(declaration.Groups("declarations").Value)
                    For Each name As String In variable.Groups("names").Value.Split(","c)
                        Dim key As String = name.Trim()
                        Dim owner As String = Nothing
                        If Not resources.TryGetValue(key, owner) Then
                            resources.Add(key, resource)
                        ElseIf Not String.Equals(owner, resource, StringComparison.OrdinalIgnoreCase) Then
                            resources(key) = String.Empty
                        End If
                    Next
                Next
            End If
            nameStart = sourceStart + sourceLength
        End While
        Return resources
    End Function

    Private Shared Function ReadProActionTree(data As Byte(), textEncoding As Encoding,
                                              declarations As List(Of KeyValuePair(Of Integer, String))) As Dictionary(Of String, List(Of String))
        Dim tree As New Dictionary(Of String, List(Of String))(StringComparer.OrdinalIgnoreCase)
        If declarations.Count = 0 Then Return tree

        ' The project tree follows the POU records and lists each program's action children by name.
        Dim tailStart As Integer = declarations(declarations.Count - 1).Key
        Dim tail As String = textEncoding.GetString(data, tailStart, data.Length - tailStart)
        For Each parent As String In declarations.Select(Function(item) item.Value).Distinct(StringComparer.OrdinalIgnoreCase)
            Dim searchEnd As Integer = tail.Length - 1
            While searchEnd >= 0
                Dim relativeStart As Integer = tail.LastIndexOf(parent, searchEnd, StringComparison.Ordinal)
                If relativeStart < 0 Then Exit While
                Dim nameStart As Integer = tailStart + relativeStart
                If nameStart >= 4 AndAlso BitConverter.ToInt32(data, nameStart - 4) = parent.Length Then
                    Dim children = ReadProTreeChildren(data, textEncoding, nameStart + parent.Length)
                    If children IsNot Nothing Then
                        tree.Add(parent, children)
                        Exit While
                    End If
                End If
                searchEnd = relativeStart - 1
            End While
        Next
        Return tree
    End Function

    Private Shared Function ReadProTreeChildren(data As Byte(), textEncoding As Encoding, header As Integer) As List(Of String)
        If header > data.Length - 16 Then Return Nothing
        Dim count As Integer = BitConverter.ToInt32(data, header)
        If count <= 0 OrElse count > 4096 OrElse BitConverter.ToInt32(data, header + 4) <> 0 OrElse
           BitConverter.ToUInt16(data, header + 8) <> 0 OrElse BitConverter.ToInt32(data, header + 10) <> 1 OrElse
           BitConverter.ToUInt16(data, header + 14) <> 1 Then Return Nothing

        Dim children As New List(Of String)(count)
        Dim offset As Integer = header + 16
        For childIndex As Integer = 0 To count - 1
            If offset > data.Length - 24 Then Return Nothing
            Dim length As Integer = BitConverter.ToInt32(data, offset)
            Dim nameStart As Integer = offset + 4
            If length <= 0 OrElse length > 255 OrElse length > data.Length - nameStart - 20 Then Return Nothing
            Dim nameEnd As Integer = nameStart + length
            For position As Integer = nameStart To nameEnd - 1
                If Not IsProIdentifierByte(data(position)) Then Return Nothing
            Next
            If BitConverter.ToUInt16(data, nameEnd) <> 0 OrElse BitConverter.ToInt32(data, nameEnd + 2) <= 0 OrElse
               BitConverter.ToUInt16(data, nameEnd + 18) <> If(childIndex < count - 1, 1, 0) Then Return Nothing

            children.Add(textEncoding.GetString(data, nameStart, length))
            offset = nameEnd + 20
        Next
        Return children
    End Function

    Private Shared Sub AddProText(blocks As Dictionary(Of String, List(Of String)), key As String, text As String)
        Dim lines As List(Of String) = Nothing
        If Not blocks.TryGetValue(key, lines) Then
            lines = New List(Of String)()
            blocks.Add(key, lines)
        ElseIf lines.Count > 0 AndAlso text.Length > 0 Then
            lines.Add(String.Empty)
        End If
        Using reader As New StringReader(text)
            Dim line As String = reader.ReadLine()
            While line IsNot Nothing
                lines.Add(line)
                line = reader.ReadLine()
            End While
        End Using
    End Sub

    Private Shared Sub RecordProBlockOwner(data As Byte(), sourceStart As Integer, nameBytes As Byte(),
                                           blockName As String, owners As Dictionary(Of Integer, List(Of KeyValuePair(Of Integer, String))))
        ' The object header preceding a declaration contains the stored name and its owner identifier.
        For position As Integer = sourceStart - nameBytes.Length - 10 To Math.Max(4, sourceStart - 128) Step -1
            Dim trailer As Integer = position + nameBytes.Length
            If data(trailer) <> 0 OrElse data(trailer + 1) <> 8 OrElse
               BitConverter.ToInt32(data, position - 4) <> nameBytes.Length Then Continue For

            Dim matches As Boolean = True
            For index As Integer = 0 To nameBytes.Length - 1
                If data(position + index) = nameBytes(index) Then Continue For
                matches = False
                Exit For
            Next
            If Not matches Then Continue For

            Dim identifier As Integer = BitConverter.ToInt32(data, trailer + 2)
            Dim locations As List(Of KeyValuePair(Of Integer, String)) = Nothing
            If Not owners.TryGetValue(identifier, locations) Then
                locations = New List(Of KeyValuePair(Of Integer, String))()
                owners.Add(identifier, locations)
            End If
            locations.Add(New KeyValuePair(Of Integer, String)(position, blockName))
            Return
        Next
    End Sub

    Private Shared Function ReadProActions(data As Byte(), textEncoding As Encoding,
                                           owners As Dictionary(Of Integer, List(Of KeyValuePair(Of Integer, String))),
                                           declarations As List(Of KeyValuePair(Of Integer, String)),
                                           actionTree As Dictionary(Of String, List(Of String)),
                                           blocks As Dictionary(Of String, List(Of String))) As List(Of KeyValuePair(Of Integer, Integer))
        Dim ranges As New List(Of KeyValuePair(Of Integer, Integer))()
        If owners.Count = 0 AndAlso actionTree.Count = 0 Then Return ranges
        Dim treeParents = actionTree.SelectMany(Function(branch) branch.Value.Select(Function(action) New KeyValuePair(Of String, String)(action, branch.Key))).
            ToLookup(Function(item) item.Key, Function(item) item.Value, StringComparer.OrdinalIgnoreCase)
        Dim declarationIndex As Integer = -1

        ' Check the action header, rather than searching only for printable source.
        ' The length-prefixed name is followed by its parent ID, a language marker and a payload length.
        Dim nameEnd As Integer = 12
        While nameEnd <= data.Length - 11
            If data(nameEnd) <> 0 OrElse data(nameEnd + 1) <> 8 OrElse
               (data(nameEnd + 6) <> &HA AndAlso data(nameEnd + 6) <> &H12) Then
                nameEnd += 1
                Continue While
            End If
            Dim nameStart As Integer = nameEnd
            While nameStart > 4 AndAlso IsProIdentifierByte(data(nameStart - 1))
                nameStart -= 1
            End While
            Dim lengthOffset As Integer = nameEnd + 7
            Dim sourceStart As Integer = lengthOffset + 4
            Dim sourceLength As Integer = BitConverter.ToInt32(data, lengthOffset)
            If nameStart = nameEnd OrElse BitConverter.ToInt32(data, nameStart - 4) <> nameEnd - nameStart OrElse
               sourceLength < 0 OrElse sourceLength > data.Length - sourceStart Then
                nameEnd += 1
                Continue While
            End If

            Dim actionName As String = textEncoding.GetString(data, nameStart, nameEnd - nameStart)
            While declarationIndex + 1 < declarations.Count AndAlso declarations(declarationIndex + 1).Key < nameStart
                declarationIndex += 1
            End While
            Dim nearbyOwner As String = If(declarationIndex >= 0, declarations(declarationIndex).Value, String.Empty)
            Dim candidates = treeParents(actionName)
            Dim owner As String = Nothing
            ' A stored source record can outlive its tree entry. A reused binary ID
            ' must not make such a record appear under another POU.
            Dim missingFromTree As Boolean = actionTree.ContainsKey(nearbyOwner) AndAlso Not candidates.Any()
            If candidates.Contains(nearbyOwner, StringComparer.OrdinalIgnoreCase) Then
                owner = nearbyOwner
            ElseIf candidates.Count() = 1 Then
                owner = candidates.First()
            ElseIf Not missingFromTree Then
                Dim locations As List(Of KeyValuePair(Of Integer, String)) = Nothing
                If owners.TryGetValue(BitConverter.ToInt32(data, nameEnd + 2), locations) Then
                    owner = If(locations.Count = 1, locations(0).Value,
                               locations.LastOrDefault(Function(location) location.Key < nameStart).Value)
                End If
                If Not String.IsNullOrEmpty(owner) AndAlso actionTree.ContainsKey(owner) AndAlso
                   Not candidates.Contains(owner, StringComparer.OrdinalIgnoreCase) Then owner = Nothing
            End If

            If String.IsNullOrEmpty(owner) AndAlso Not actionTree.ContainsKey(nearbyOwner) Then
                nameEnd += 1
                Continue While
            End If
            If Not String.IsNullOrEmpty(owner) Then
                Dim content As String = If(IsProTextBlock(data, sourceStart, sourceLength, False),
                                            textEncoding.GetString(data, sourceStart, sourceLength), String.Empty)
                AddProText(blocks, ProActionKeyPrefix & owner & "." & actionName, content)
            End If
            nameEnd = sourceStart + sourceLength
            ranges.Add(New KeyValuePair(Of Integer, Integer)(lengthOffset, nameEnd))
        End While
        For Each branch In actionTree
            For Each actionName As String In branch.Value
                Dim key As String = ProActionKeyPrefix & branch.Key & "." & actionName
                If Not blocks.ContainsKey(key) Then AddProText(blocks, key, String.Empty)
            Next
        Next
        Return ranges
    End Function

    Private Shared Function IsProIdentifierByte(value As Byte) As Boolean
        Return value = 95 OrElse (value >= 48 AndAlso value <= 57) OrElse
            (value >= 65 AndAlso value <= 90) OrElse (value >= 97 AndAlso value <= 122)
    End Function

    Private Shared Function IsProTextBlock(data As Byte(), start As Integer, length As Integer, Optional requireNewline As Boolean = True) As Boolean
        Dim newlines As Integer = 0
        For index As Integer = start To start + length - 1
            Dim value As Byte = data(index)
            If value = 10 Then
                newlines += 1
            ElseIf value <> 9 AndAlso value <> 13 AndAlso (value < 32 OrElse value = 127) Then
                Return False
            End If
        Next
        Return Not requireNewline OrElse newlines > 0
    End Function

    Private Shared Function BuildTpyDiff(oldZipPath As String, newZipPath As String,
                                         relativePath As String, ByRef detail As PlcDisplayText,
                                         reportChanges As List(Of PlcReportChange)) As PlcDisplayText
        Dim oldPrograms As HashSet(Of String) = Nothing
        Dim newPrograms As HashSet(Of String) = Nothing
        Dim oldSymbols As Dictionary(Of String, String) = ReadTpySymbols(oldZipPath, relativePath, oldPrograms)
        Dim newSymbols As Dictionary(Of String, String) = ReadTpySymbols(newZipPath, relativePath, newPrograms)
        If oldSymbols Is Nothing OrElse newSymbols Is Nothing Then
            detail = New PlcDisplayText("TPY-Datei: Symbolliste nicht verfügbar. Dateiinhalt per SHA-256 verglichen.",
                                        "TPY file: symbol list unavailable. File contents compared using SHA-256.")
            Return Nothing
        End If

        Dim added As Integer = 0
        Dim removed As Integer = 0
        Dim typeChanged As Integer = 0
        Dim oldResources As New Lazy(Of Dictionary(Of String, String))(Function() ReadProGlobalResources(oldZipPath, relativePath))
        Dim newResources As New Lazy(Of Dictionary(Of String, String))(Function() ReadProGlobalResources(newZipPath, relativePath))
        Dim lines As New List(Of PlcDisplayText)()
        Dim addedPrograms As New Dictionary(Of String, Integer)(StringComparer.OrdinalIgnoreCase)
        Dim removedPrograms As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
        If oldPrograms IsNot Nothing AndAlso newPrograms IsNot Nothing Then
            For Each program As String In newPrograms.Except(oldPrograms, StringComparer.OrdinalIgnoreCase)
                addedPrograms.Add(program, 0)
                reportChanges.Add(New PlcReportChange(PlcReportChangeKind.BlockAdded, program))
            Next
            For Each program As String In oldPrograms.Except(newPrograms, StringComparer.OrdinalIgnoreCase)
                removedPrograms.Add(program)
                reportChanges.Add(New PlcReportChange(PlcReportChangeKind.BlockRemoved, program))
            Next
        End If
        Dim names = oldSymbols.Keys.Union(newSymbols.Keys, StringComparer.OrdinalIgnoreCase).
            OrderBy(Function(name) name, StringComparer.OrdinalIgnoreCase)
        For Each name As String In names
            Dim oldType As String = Nothing
            Dim newType As String = Nothing
            Dim inOld As Boolean = oldSymbols.TryGetValue(name, oldType)
            Dim inNew As Boolean = newSymbols.TryGetValue(name, newType)
            If Not inOld Then
                Dim separator As Integer = name.IndexOf("."c)
                If separator > 0 Then
                    Dim owner As String = name.Substring(0, separator)
                    Dim count As Integer
                    If addedPrograms.TryGetValue(owner, count) Then
                        addedPrograms(owner) = count + 1
                        Continue For
                    End If
                End If
                added += 1
                Dim resource As String = FindGlobalResource(name, newResources)
                reportChanges.Add(New PlcReportChange(PlcReportChangeKind.VariableAdded, resource & name))
                lines.Add(FormatSymbolLine("+", name, newType, resource))
            ElseIf Not inNew Then
                removed += 1
                Dim separator As Integer = name.IndexOf("."c)
                Dim resource As String = FindGlobalResource(name, oldResources)
                If separator <= 0 OrElse Not removedPrograms.Contains(name.Substring(0, separator)) Then
                    reportChanges.Add(New PlcReportChange(PlcReportChangeKind.VariableRemoved, resource & name))
                End If
                lines.Add(FormatSymbolLine("-", name, oldType, resource))
            ElseIf Not String.Equals(oldType, newType, StringComparison.OrdinalIgnoreCase) Then
                typeChanged += 1
                Dim previousResource As String = FindGlobalResource(name, oldResources)
                Dim currentResource As String = FindGlobalResource(name, newResources)
                reportChanges.Add(New PlcReportChange(PlcReportChangeKind.VariableTypeChanged, If(currentResource.Length = 0, previousResource, currentResource) & name))
                lines.Add(FormatSymbolLine("-", name, oldType, previousResource))
                lines.Add(FormatSymbolLine("+", name, newType, currentResource))
            End If
        Next

        If lines.Count = 0 AndAlso addedPrograms.Count = 0 Then
            detail = New PlcDisplayText("TPY-Datei: Symbolnamen und Typen unverändert", "TPY file: symbol names and types unchanged")
            Return Nothing
        End If

        Dim german As String = String.Format("TPY-Variablen: {0} neu, {1} entfernt, {2} Typ geändert", added, removed, typeChanged)
        Dim english As String = String.Format("TPY variables: {0} added, {1} removed, {2} type changes", added, removed, typeChanged)
        If addedPrograms.Count > 0 Then
            Dim summary As PlcDisplayText = AddedBlockSummary(addedPrograms.Count)
            german = If(lines.Count = 0, summary.German, summary.German & " | " & german)
            english = If(lines.Count = 0, summary.English, summary.English & " | " & english)
        End If
        detail = New PlcDisplayText(german, english)
        Dim builder As New PlcTextBuilder()
        builder.AppendLine(german, english)
        builder.AppendLine()
        Dim programLines = addedPrograms.OrderBy(Function(item) item.Key, StringComparer.OrdinalIgnoreCase).
            Select(Function(item) New PlcDisplayText(
                "+ Baustein hinzugefügt: " & item.Key & If(item.Value = 0, String.Empty, If(item.Value = 1, " (1 Variable)", " (" & item.Value.ToString() & " Variablen)")),
                "+ Block added: " & item.Key & If(item.Value = 0, String.Empty, If(item.Value = 1, " (1 variable)", " (" & item.Value.ToString() & " variables)"))))
        For Each line As PlcDisplayText In programLines.Concat(lines).Take(MaximumStructuredDiffLines)
            builder.AppendLine(line.German, line.English)
        Next
        If CLng(lines.Count) + addedPrograms.Count > MaximumStructuredDiffLines Then
            builder.AppendLine("... Anzeige auf 5000 Zeilen begrenzt ...", "... Display limited to 5000 lines ...")
        End If
        Return builder.ToDisplayText()
    End Function

    Private Shared Function AddedBlockSummary(count As Integer) As PlcDisplayText
        Return New PlcDisplayText(If(count = 1, "1 neuer Baustein", count.ToString() & " neue Bausteine"),
                                  If(count = 1, "1 new block", count.ToString() & " new blocks"))
    End Function

    Private Shared Function FindGlobalResource(name As String, resources As Lazy(Of Dictionary(Of String, String))) As String
        If Not name.StartsWith(".", StringComparison.Ordinal) Then Return String.Empty
        ' The TPY name may address a member or an element of the global variable.
        Dim rootEnd As Integer = name.IndexOfAny(New Char() {"."c, "["c}, 1)
        If rootEnd < 0 Then rootEnd = name.Length
        Dim resource As String = Nothing
        resources.Value.TryGetValue(name.Substring(1, rootEnd - 1), resource)
        Return If(resource, String.Empty)
    End Function

    Private Shared Function FormatSymbolLine(prefix As String, name As String, symbolType As String, resource As String) As PlcDisplayText
        Dim label As String = prefix & " " & name & " : "
        Dim germanResource As String = If(resource.Length = 0, String.Empty, "  [Ressource: " & resource & "]")
        Dim englishResource As String = If(resource.Length = 0, String.Empty, "  [Resource: " & resource & "]")
        Return New PlcDisplayText(label & If(symbolType.Length = 0, "Typ unbekannt", symbolType) & germanResource,
                                  label & If(symbolType.Length = 0, "unknown type", symbolType) & englishResource)
    End Function

    Private Shared Function ReadTpySymbols(zipPath As String, relativePath As String, ByRef programs As HashSet(Of String)) As Dictionary(Of String, String)
        Dim result As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)
        If zipPath Is Nothing Then Return result

        Try
            Using archive As ZipArchive = ZipFile.OpenRead(zipPath)
                Dim entry As ZipArchiveEntry = archive.Entries.FirstOrDefault(
                    Function(item) String.Equals(NormalizeArchivePath(item.FullName), relativePath, StringComparison.OrdinalIgnoreCase))
                If entry Is Nothing Then Return Nothing

                Using stream As Stream = entry.Open()
                    Dim settings As New XmlReaderSettings With {.DtdProcessing = DtdProcessing.Prohibit, .XmlResolver = Nothing}
                    Using reader As XmlReader = XmlReader.Create(stream, settings)
                        Dim root As XElement = XDocument.Load(reader).Root
                        If root Is Nothing OrElse root.Name.LocalName <> "PlcProjectInfo" Then Return Nothing

                        Dim xmlNamespace As XNamespace = root.Name.Namespace
                        Dim symbols As XElement = root.Element(xmlNamespace + "Symbols")
                        If symbols Is Nothing Then Return Nothing

                        Dim programList As XElement = root.Element(xmlNamespace + "Programs")
                        If programList IsNot Nothing Then
                            programs = New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
                            For Each program As XElement In programList.Elements(xmlNamespace + "Program")
                                Dim name As String = If(CStr(program.Element(xmlNamespace + "Name")), String.Empty).Trim()
                                If name.Length > 0 Then programs.Add(name)
                            Next
                        End If

                        For Each symbol As XElement In symbols.Elements(xmlNamespace + "Symbol")
                            Dim name As String = If(CStr(symbol.Element(xmlNamespace + "Name")), String.Empty).Trim()
                            If name.Length = 0 Then Continue For

                            Dim symbolType As String = If(CStr(symbol.Element(xmlNamespace + "Type")), String.Empty).Trim()
                            result(name) = symbolType
                        Next
                    End Using
                End Using
            End Using
        Catch ex As XmlException
            Return Nothing
        Catch ex As IOException
            Return Nothing
        Catch ex As InvalidDataException
            Return Nothing
        Catch ex As UnauthorizedAccessException
            Return Nothing
        End Try
        Return result
    End Function

    Private Shared Function BuildExpDiff(oldZipPath As String, newZipPath As String, relativePath As String) As PlcDisplayText
        Dim oldLines As List(Of String) = ReadExpLines(oldZipPath, relativePath)
        Dim newLines As List(Of String) = ReadExpLines(newZipPath, relativePath)
        Return BuildLineDiff(oldLines, newLines)
    End Function

    Private Shared Function BuildSingleSideExpDiff(zipPath As String, relativePath As String, prefix As String) As PlcDisplayText
        Dim lines As List(Of String) = ReadExpLines(zipPath, relativePath)
        Dim builder As New PlcTextBuilder()
        For index As Integer = 0 To lines.Count - 1
            builder.Append(prefix).Append(" ").Append((index + 1).ToString("0000")).Append(" | ").AppendLine(lines(index))
            If index >= 4999 Then
                builder.AppendLine("... Anzeige auf 5000 Zeilen begrenzt ...", "... Display limited to 5000 lines ...")
                Exit For
            End If
        Next
        Return builder.ToDisplayText()
    End Function

    Private Shared Function ReadExpLines(zipPath As String, relativePath As String) As List(Of String)
        Dim result As New List(Of String)()
        Dim fileBytes() As Byte = ReadArchiveEntryBytes(zipPath, relativePath)
        If fileBytes Is Nothing Then Return result

        Dim textContent As String = String.Empty
        Dim hasBom As Boolean = fileBytes.Length >= 2 AndAlso
            ((fileBytes(0) = &HEF AndAlso fileBytes(1) = &HBB) OrElse
             (fileBytes(0) = &HFF AndAlso fileBytes(1) = &HFE) OrElse
             (fileBytes(0) = &HFE AndAlso fileBytes(1) = &HFF))
        If hasBom Then
            Using memory As New MemoryStream(fileBytes)
                Using reader As New StreamReader(memory, Encoding.UTF8, True)
                    textContent = reader.ReadToEnd()
                End Using
            End Using
        Else
            Try
                textContent = New UTF8Encoding(False, True).GetString(fileBytes)
            Catch
                textContent = Encoding.Default.GetString(fileBytes)
            End Try
        End If

        Using reader As New StringReader(textContent)
            While True
                Dim line As String = reader.ReadLine()
                If line Is Nothing Then Exit While
                result.Add(line)
            End While
        End Using
        Return result
    End Function

    Private Shared Function ReadArchiveEntryBytes(zipPath As String, relativePath As String) As Byte()
        Using archive As ZipArchive = ZipFile.OpenRead(zipPath)
            Dim entry As ZipArchiveEntry = archive.Entries.FirstOrDefault(
                Function(item) String.Equals(NormalizeArchivePath(item.FullName), relativePath, StringComparison.OrdinalIgnoreCase))
            If entry Is Nothing Then Return Nothing
            Using stream As Stream = entry.Open()
                Using memory As New MemoryStream()
                    stream.CopyTo(memory)
                    Return memory.ToArray()
                End Using
            End Using
        End Using
    End Function

    Private Shared Function BuildLineDiff(oldLines As List(Of String), newLines As List(Of String)) As PlcDisplayText
        Dim builder As New PlcTextBuilder()
        Dim oldCount As Integer = oldLines.Count
        Dim newCount As Integer = newLines.Count

        If CLng(oldCount + 1) * CLng(newCount + 1) > MaximumLcsCells Then
            builder.AppendLine("Große EXP-Datei: geänderte Bereiche werden zeilenweise zusammengefasst.",
                               "Large EXP file: changed sections are summarized by line.")
            Dim prefixCount As Integer = 0
            While prefixCount < oldCount AndAlso prefixCount < newCount AndAlso
                  String.Equals(oldLines(prefixCount), newLines(prefixCount), StringComparison.Ordinal)
                prefixCount += 1
            End While
            Dim suffixCount As Integer = 0
            While suffixCount < oldCount - prefixCount AndAlso suffixCount < newCount - prefixCount AndAlso
                  String.Equals(oldLines(oldCount - suffixCount - 1), newLines(newCount - suffixCount - 1), StringComparison.Ordinal)
                suffixCount += 1
            End While
            If prefixCount > 0 Then builder.AppendLine("  ... " & prefixCount.ToString() & " unveränderte Anfangszeilen ...",
                                                       "  ... " & prefixCount.ToString() & " unchanged lines at the start ...")
            Dim fallbackRows As Integer = 0
            For index As Integer = prefixCount To oldCount - suffixCount - 1
                builder.Append("- ").Append((index + 1).ToString("0000")).Append(" | ").AppendLine(oldLines(index))
                fallbackRows += 1
                If fallbackRows >= 2500 Then Exit For
            Next
            For index As Integer = prefixCount To newCount - suffixCount - 1
                If fallbackRows >= 5000 Then Exit For
                builder.Append("+ ").Append((index + 1).ToString("0000")).Append(" | ").AppendLine(newLines(index))
                fallbackRows += 1
            Next
            If fallbackRows >= 5000 Then builder.AppendLine("... Anzeige auf 5000 Diff-Zeilen begrenzt ...", "... Display limited to 5000 diff lines ...")
            If suffixCount > 0 Then builder.AppendLine("  ... " & suffixCount.ToString() & " unveränderte Endzeilen ...",
                                                       "  ... " & suffixCount.ToString() & " unchanged lines at the end ...")
            Return builder.ToDisplayText()
        End If

        Dim lcs(oldCount, newCount) As Integer
        For i As Integer = oldCount - 1 To 0 Step -1
            For j As Integer = newCount - 1 To 0 Step -1
                If String.Equals(oldLines(i), newLines(j), StringComparison.Ordinal) Then
                    lcs(i, j) = lcs(i + 1, j + 1) + 1
                Else
                    lcs(i, j) = Math.Max(lcs(i + 1, j), lcs(i, j + 1))
                End If
            Next
        Next

        Dim oldIndex As Integer = 0
        Dim newIndex As Integer = 0
        Dim displayed As Integer = 0
        While oldIndex < oldCount OrElse newIndex < newCount
            If oldIndex < oldCount AndAlso newIndex < newCount AndAlso
               String.Equals(oldLines(oldIndex), newLines(newIndex), StringComparison.Ordinal) Then
                builder.Append("  ").Append((oldIndex + 1).ToString("0000")).Append("/ ").Append((newIndex + 1).ToString("0000")).Append(" | ").AppendLine(oldLines(oldIndex))
                oldIndex += 1
                newIndex += 1
            ElseIf oldIndex < oldCount AndAlso
                   (newIndex >= newCount OrElse lcs(oldIndex + 1, newIndex) >= lcs(oldIndex, newIndex + 1)) Then
                builder.Append("- ").Append((oldIndex + 1).ToString("0000")).Append("    | ").AppendLine(oldLines(oldIndex))
                oldIndex += 1
            ElseIf newIndex < newCount Then
                builder.Append("+      ").Append((newIndex + 1).ToString("0000")).Append(" | ").AppendLine(newLines(newIndex))
                newIndex += 1
            End If

            displayed += 1
            If displayed >= 5000 AndAlso (oldIndex < oldCount OrElse newIndex < newCount) Then
                builder.AppendLine("... Anzeige auf 5000 Diff-Zeilen begrenzt ...", "... Display limited to 5000 diff lines ...")
                Exit While
            End If
        End While
        Return builder.ToDisplayText()
    End Function

    Private Shared Sub SaveSnapshot(snapshot As PlcChangeSnapshot, targetFolder As String)
        Dim metadataFolder As String = Path.Combine(targetFolder, MetadataFolderName)
        Directory.CreateDirectory(metadataFolder)
        Try
            Dim info As New DirectoryInfo(metadataFolder)
            info.Attributes = info.Attributes Or FileAttributes.Hidden
        Catch
            ' Das Setzen des Hidden-Attributs ist fuer die Funktion nicht erforderlich.
        End Try

        Dim filesElement As New XElement("Files")
        For Each item As PlcChangeFileEntry In snapshot.Files
            filesElement.Add(New XElement("File",
                New XAttribute("Path", item.RelativePath),
                New XAttribute("Sha256", item.Sha256),
                New XAttribute("Length", item.Length)))
        Next

        Dim document As New XDocument(
            New XElement("PlcChangeSnapshot",
                New XAttribute("ProjectName", snapshot.ProjectName),
                New XAttribute("SourcePath", snapshot.SourcePath),
                New XAttribute("BackupPath", snapshot.BackupPath),
                New XAttribute("CreatedAt", snapshot.CreatedAt.ToString("o", Globalization.CultureInfo.InvariantCulture)),
                filesElement))

        Dim metadataPath As String = Path.Combine(metadataFolder, Guid.NewGuid().ToString("N") & ".xml")
        document.Save(metadataPath)
    End Sub

    Private Shared Function LoadSnapshot(metadataPath As String) As PlcChangeSnapshot
        Dim document As XDocument = XDocument.Load(metadataPath)
        Dim root As XElement = document.Root
        If root Is Nothing Then Return Nothing
        Dim createdAt As DateTime = DateTime.MinValue
        DateTime.TryParse(CStr(root.Attribute("CreatedAt")),
                          Globalization.CultureInfo.InvariantCulture,
                          Globalization.DateTimeStyles.RoundtripKind,
                          createdAt)

        Dim snapshot As New PlcChangeSnapshot With {
            .ProjectName = CStr(root.Attribute("ProjectName")),
            .SourcePath = CStr(root.Attribute("SourcePath")),
            .BackupPath = CStr(root.Attribute("BackupPath")),
            .CreatedAt = createdAt,
            .Files = New List(Of PlcChangeFileEntry)()
        }

        Dim filesElement As XElement = root.Element("Files")
        If filesElement IsNot Nothing Then
            For Each element As XElement In filesElement.Elements("File")
                Dim length As Long = 0
                Long.TryParse(CStr(element.Attribute("Length")), length)
                snapshot.Files.Add(New PlcChangeFileEntry With {
                    .RelativePath = CStr(element.Attribute("Path")),
                    .Sha256 = CStr(element.Attribute("Sha256")),
                    .Length = length
                })
            Next
        End If
        Return snapshot
    End Function

    Private Shared Function GetBackupCreatedAt(zipPath As String, sourcePath As String) As DateTime
        Try
            Dim sourceFolderName As String = Path.GetFileName(NormalizePath(sourcePath))
            Dim fileName As String = Path.GetFileNameWithoutExtension(zipPath)
            Dim prefix As String = sourceFolderName & "_"
            If fileName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) Then
                Dim timestampText As String = fileName.Substring(prefix.Length)
                If timestampText.Length >= 15 Then timestampText = timestampText.Substring(0, 15)
                Dim parsed As DateTime
                If DateTime.TryParseExact(timestampText,
                                          "yyyyMMdd_HHmmss",
                                          Globalization.CultureInfo.InvariantCulture,
                                          Globalization.DateTimeStyles.None,
                                          parsed) Then Return parsed
            End If
        Catch
        End Try
        Return File.GetCreationTime(zipPath)
    End Function

    Private Shared Function NormalizeArchivePath(value As String) As String
        Return If(value, String.Empty).Replace("/", "\").TrimStart("\"c)
    End Function

    Private Shared Function NormalizePath(value As String) As String
        If String.IsNullOrWhiteSpace(value) Then Return String.Empty
        Try
            Dim fullPath As String = Path.GetFullPath(value)
            Dim rootPath As String = Path.GetPathRoot(fullPath)
            If fullPath.Length > If(rootPath Is Nothing, 0, rootPath.Length) Then
                fullPath = fullPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            End If
            Return fullPath
        Catch
            Return value.Trim()
        End Try
    End Function
End Class

Public Class PlcChangeSnapshot
    Public Property ProjectName As String
    Public Property SourcePath As String
    Public Property BackupPath As String
    Public Property CreatedAt As DateTime
    Public Property Files As List(Of PlcChangeFileEntry)

    Public Overrides Function ToString() As String
        Return CreatedAt.ToString("yyyy-MM-dd HH:mm:ss") & "  |  " & Path.GetFileName(BackupPath)
    End Function
End Class

Public Class PlcChangeFileEntry
    Public Property RelativePath As String
    Public Property Sha256 As String
    Public Property Length As Long
End Class

Public Class PlcChangeEntry
    Public Property ChangeType As String
    Public Property RelativePath As String
    Public Property Details As String
    Friend Property EnglishDetails As String
    Public Property OldHash As String
    Public Property NewHash As String
    Public Property OldLength As Long
    Public Property NewLength As Long
    Public Property DiffText As String
    Friend Property EnglishDiffText As String
    Public Property HasSymbolChanges As Boolean
    Public Property HasProCodeChanges As Boolean
    Public Property RemovedProCodeLines As Integer
    Friend Property ProBlocks As List(Of PlcProBlockComparison)
    Friend Property ReportChanges As List(Of PlcReportChange)
End Class

Friend Enum PlcReportChangeKind
    BlockAdded
    BlockRemoved
    ActionAdded
    ActionRemoved
    StructureAdded
    StructureRemoved
    VariableAdded
    VariableRemoved
    VariableTypeChanged
    BlockChanged
    ActionChanged
    StructureChanged
End Enum

Friend NotInheritable Class PlcReportChange
    Public ReadOnly Property Kind As PlcReportChangeKind
    Public ReadOnly Property Name As String

    Public Sub New(kind As PlcReportChangeKind, name As String)
        Me.Kind = kind
        Me.Name = name
    End Sub

    Public Function Describe(english As Boolean) As String
        Select Case Kind
            Case PlcReportChangeKind.BlockAdded
                Return If(english, "Block added", "Baustein hinzugefügt")
            Case PlcReportChangeKind.BlockRemoved
                Return If(english, "Block removed", "Baustein entfernt")
            Case PlcReportChangeKind.ActionAdded
                Return If(english, "Action added", "Aktion hinzugefügt")
            Case PlcReportChangeKind.ActionRemoved
                Return If(english, "Action removed", "Aktion entfernt")
            Case PlcReportChangeKind.ActionChanged
                Return If(english, "Action changed", "Aktion geändert")
            Case PlcReportChangeKind.StructureAdded
                Return If(english, "Structure added", "Struktur hinzugefügt")
            Case PlcReportChangeKind.StructureRemoved
                Return If(english, "Structure removed", "Struktur entfernt")
            Case PlcReportChangeKind.StructureChanged
                Return If(english, "Structure changed", "Struktur geändert")
            Case PlcReportChangeKind.VariableAdded
                Return If(english, "Variable added", "Variable hinzugefügt")
            Case PlcReportChangeKind.VariableRemoved
                Return If(english, "Variable removed", "Variable entfernt")
            Case PlcReportChangeKind.VariableTypeChanged
                Return If(english, "Variable type changed", "Variablentyp geändert")
            Case Else
                Return If(english, "Block changed", "Baustein geändert")
        End Select
    End Function
End Class

Friend NotInheritable Class PlcDisplayText
    Public ReadOnly Property German As String
    Public ReadOnly Property English As String

    Public Sub New(german As String, english As String)
        Me.German = german
        Me.English = english
    End Sub
End Class

Friend NotInheritable Class PlcTextBuilder
    Private ReadOnly german As New StringBuilder()
    Private ReadOnly english As New StringBuilder()

    Public Function Append(value As String) As PlcTextBuilder
        german.Append(value)
        english.Append(value)
        Return Me
    End Function

    Public Sub AppendLine(Optional value As String = "", Optional translation As String = Nothing)
        german.AppendLine(value)
        english.AppendLine(If(translation, value))
    End Sub

    Public Sub AppendText(text As PlcDisplayText)
        german.Append(text.German)
        english.Append(text.English)
    End Sub

    Public Function ToDisplayText() As PlcDisplayText
        Return New PlcDisplayText(german.ToString(), english.ToString())
    End Function
End Class

Friend Class PlcProBlockComparison
    Public Property BlockName As String
    Public Property PreviousSource As List(Of String)
    Public Property CurrentSource As List(Of String)
    Public Property PreviousHighlights As List(Of String)
    Public Property CurrentHighlights As List(Of String)
End Class

Public Class PlcChangeComparison
    Public Property ProjectName As String
    Public Property PreviousSnapshot As PlcChangeSnapshot
    Public Property CurrentSnapshot As PlcChangeSnapshot
    Public Property IsBaseline As Boolean
    Public Property Changes As List(Of PlcChangeEntry)

    Public Sub New()
        Changes = New List(Of PlcChangeEntry)()
    End Sub

    Public ReadOnly Property AddedCount As Integer
        Get
            Return Enumerable.Count(Changes, Function(item) item.ChangeType = "ADDED")
        End Get
    End Property

    Public ReadOnly Property ModifiedCount As Integer
        Get
            Return Enumerable.Count(Changes, Function(item) item.ChangeType = "MODIFIED")
        End Get
    End Property

    Public ReadOnly Property DeletedCount As Integer
        Get
            Return Enumerable.Count(Changes, Function(item) item.ChangeType = "DELETED")
        End Get
    End Property
End Class
