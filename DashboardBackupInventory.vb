Imports System.Globalization
Imports System.IO
Imports System.Linq
Imports System.Security

Friend NotInheritable Class DashboardBackupInventory
    Friend Class Job
        Public Property Mode As String
        Public Property SourcePath As String
        Public Property TargetFolder As String
        Public Property IsFolder As Boolean
    End Class

    Friend Class Totals
        Public Property ZipCount As Integer
        Public Property CopyCount As Integer
        Public Property WatchCount As Integer
        Public ReadOnly UnavailableModes As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
    End Class

    Private Class FilePattern
        Public Property Mode As String
        Public Property Prefix As String
        Public Property Extension As String

        Public Function Matches(fileName As String, fileExtension As String) As Boolean
            If Not String.Equals(Extension, fileExtension, StringComparison.OrdinalIgnoreCase) OrElse
               Not fileName.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase) OrElse
               fileName.Length < Prefix.Length + 15 + Extension.Length Then Return False

            Dim stamp As String = fileName.Substring(Prefix.Length, 15)
            Dim backupTime As DateTime
            If Not DateTime.TryParseExact(stamp, "yyyyMMdd_HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, backupTime) Then Return False
            Dim suffixLength As Integer = fileName.Length - Prefix.Length - 15 - Extension.Length
            If suffixLength = 0 Then Return True

            Dim suffixStart As Integer = Prefix.Length + 15
            Dim collisionIndex As Integer
            Return Mode = "ZIP" AndAlso fileName(suffixStart) = "_"c AndAlso
                Integer.TryParse(fileName.Substring(suffixStart + 1, suffixLength - 1), NumberStyles.None, CultureInfo.InvariantCulture, collisionIndex) AndAlso
                collisionIndex > 0
        End Function
    End Class

    Public Shared Function CountFiles(jobs As List(Of Job)) As Totals
        Dim result As New Totals()
        Dim folders As New Dictionary(Of String, List(Of Job))(StringComparer.OrdinalIgnoreCase)
        For Each job As Job In jobs
            Try
                Dim folder As String = Path.GetFullPath(job.TargetFolder)
                If folder.Length > Path.GetPathRoot(folder).Length Then folder = folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                Dim folderJobs As List(Of Job) = Nothing
                If Not folders.TryGetValue(folder, folderJobs) Then
                    folderJobs = New List(Of Job)()
                    folders.Add(folder, folderJobs)
                End If
                folderJobs.Add(job)
            Catch ex As Exception When TypeOf ex Is ArgumentException OrElse TypeOf ex Is NotSupportedException OrElse
                                       TypeOf ex Is IOException OrElse TypeOf ex Is SecurityException
                result.UnavailableModes.Add(job.Mode)
            End Try
        Next

        For Each folder In folders
            Dim patterns As New List(Of FilePattern)()
            Dim includesWatch As Boolean = False
            For Each job In folder.Value.OrderBy(Function(item) item.Mode = "COPY")
                If job.Mode = "WATCH" Then
                    includesWatch = True
                    Continue For
                End If
                Try
                    patterns.Add(CreatePattern(job))
                Catch ex As Exception When TypeOf ex Is ArgumentException OrElse TypeOf ex Is NotSupportedException OrElse
                                           TypeOf ex Is IOException OrElse TypeOf ex Is SecurityException
                    result.UnavailableModes.Add(job.Mode)
                End Try
            Next

            Try
                For Each file As String In Directory.EnumerateFiles(folder.Key)
                    Dim name As String = Path.GetFileName(file)
                    Dim extension As String = Path.GetExtension(name)
                    Dim match As FilePattern = patterns.FirstOrDefault(Function(pattern) pattern.Matches(name, extension))
                    If match IsNot Nothing Then
                        If match.Mode = "ZIP" Then
                            result.ZipCount += 1
                        Else
                            result.CopyCount += 1
                        End If
                    ElseIf includesWatch AndAlso (String.Equals(extension, ".csv", StringComparison.OrdinalIgnoreCase) OrElse
                                                   String.Equals(extension, ".txt", StringComparison.OrdinalIgnoreCase)) Then
                        result.WatchCount += 1
                    End If
                Next
            Catch ex As DirectoryNotFoundException
                ' A backup job can create its target folder on the first run.
                If folder.Key.StartsWith("\\", StringComparison.Ordinal) Then
                    For Each job In folder.Value
                        result.UnavailableModes.Add(job.Mode)
                    Next
                End If
            Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException OrElse
                                       TypeOf ex Is SecurityException
                For Each job In folder.Value
                    result.UnavailableModes.Add(job.Mode)
                Next
            End Try
        Next
        Return result
    End Function

    Private Shared Function CreatePattern(job As Job) As FilePattern
        If job.Mode = "COPY" Then
            Return New FilePattern With {
                .Mode = "COPY",
                .Prefix = Path.GetFileNameWithoutExtension(job.SourcePath) & "_",
                .Extension = Path.GetExtension(job.SourcePath)
            }
        End If

        Dim source As String = Path.GetFullPath(job.SourcePath)
        Dim isFolder As Boolean = job.IsFolder OrElse Directory.Exists(source) OrElse
            (Not File.Exists(source) AndAlso Not Path.HasExtension(source))
        Dim sourceFolder As String = If(isFolder, source, Path.GetDirectoryName(source))
        Return New FilePattern With {
            .Mode = "ZIP",
            .Prefix = Path.GetFileName(sourceFolder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)) & "_",
            .Extension = ".zip"
        }
    End Function
End Class
