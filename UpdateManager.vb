Imports System.Diagnostics
Imports System.IO
Imports System.Reflection
Imports System.Security.Cryptography
Imports System.Collections.Generic
Imports System.Linq
Imports System.Text

Public Class UpdateManager
    Private Const SetupFileName As String = "AutomaticBackupMaker_Setup.exe"

    Public Shared Function CheckForUpdate(setupPath As String) As Version
        Try
            If String.IsNullOrWhiteSpace(setupPath) OrElse Not File.Exists(setupPath) Then Return Nothing

            Dim setupInfo As FileVersionInfo = FileVersionInfo.GetVersionInfo(setupPath)
            If Not String.Equals(setupInfo.ProductName, "Automatic Backup Maker", StringComparison.OrdinalIgnoreCase) OrElse
               Not String.Equals(setupInfo.FileDescription, "Automatic Backup Maker Setup", StringComparison.OrdinalIgnoreCase) OrElse
               Not HasValidSetupContainer(setupPath) Then
                Debug.WriteLine("Update abgebrochen: Die Datei ist nicht das offizielle Automatic Backup Maker Setup.")
                Return Nothing
            End If

            Dim setupVersion As Version = ParseVersion(setupInfo.ProductVersion)
            If setupVersion Is Nothing Then setupVersion = ParseVersion(setupInfo.FileVersion)
            If setupVersion Is Nothing Then Return Nothing

            Dim installedVersion As Version = Assembly.GetExecutingAssembly().GetName().Version
            If setupVersion.CompareTo(installedVersion) > 0 Then Return setupVersion
        Catch ex As Exception
            Debug.WriteLine("Updatepruefung fehlgeschlagen: " & ex.Message)
        End Try
        Return Nothing
    End Function

    Public Shared Sub StartSetupPackageUpdate(setupPath As String, targetExePath As String, currentProcessId As Integer)
        Dim setupRoot As String = Path.Combine(Path.GetTempPath(), "ABM_SetupUpdate_" & Guid.NewGuid().ToString("N"))
        Try
            Dim newVersion As Version = CheckForUpdate(setupPath)
            If newVersion Is Nothing Then Throw New InvalidOperationException("Auf dem Server wurde keine gültige neuere Setup-Version gefunden.")
            If Not File.Exists(targetExePath) Then Throw New FileNotFoundException("Die installierte Programmdatei wurde nicht gefunden.", targetExePath)

            Directory.CreateDirectory(setupRoot)
            Dim localSetup As String = Path.Combine(setupRoot, SetupFileName)
            CopyAndVerify(setupPath, localSetup)
            Try
                File.Delete(localSetup & ":Zone.Identifier")
            Catch
            End Try

            Dim readyFile As String = Path.Combine(setupRoot, "SetupReady.txt")
            Dim startInfo As New ProcessStartInfo()
            startInfo.FileName = localSetup
            startInfo.Arguments = BuildCommandLine(New String() {
                "--apply-package", currentProcessId.ToString(), Path.GetFullPath(targetExePath), setupRoot, readyFile
            })
            startInfo.WorkingDirectory = setupRoot
            startInfo.UseShellExecute = False
            startInfo.CreateNoWindow = True
            startInfo.WindowStyle = ProcessWindowStyle.Hidden

            Dim setupProcess As Process = Process.Start(startInfo)
            If setupProcess Is Nothing Then Throw New InvalidOperationException("Das Setup konnte nicht gestartet werden.")

            Dim waitStarted As DateTime = DateTime.UtcNow
            Do While Not File.Exists(readyFile) AndAlso (DateTime.UtcNow - waitStarted).TotalSeconds < 10
                If setupProcess.HasExited Then Throw New InvalidOperationException("Das Setup wurde unmittelbar nach dem Start beendet.")
                Threading.Thread.Sleep(100)
            Loop
            If Not File.Exists(readyFile) Then
                Try
                    setupProcess.Kill()
                    setupProcess.WaitForExit(3000)
                Catch
                End Try
                Throw New TimeoutException("Das Setup hat den Start nicht bestätigt. Die Anwendung bleibt geöffnet.")
            End If
        Catch
            Try
                If Directory.Exists(setupRoot) Then Directory.Delete(setupRoot, True)
            Catch
            End Try
            Throw
        End Try
    End Sub

    Private Shared Function HasValidSetupContainer(setupPath As String) As Boolean
        Const trailerLength As Integer = 24
        Const expectedMagic As String = "ABMSET01"
        Using source As New FileStream(setupPath, FileMode.Open, FileAccess.Read, FileShare.Read)
            If source.Length < trailerLength Then Return False
            source.Position = source.Length - trailerLength
            Using reader As New BinaryReader(source, Encoding.ASCII, True)
                Dim magic As String = Encoding.ASCII.GetString(reader.ReadBytes(8))
                Dim offset As Long = reader.ReadInt64()
                Dim length As Long = reader.ReadInt64()
                Return String.Equals(magic, expectedMagic, StringComparison.Ordinal) AndAlso
                       offset >= 0 AndAlso length > 0 AndAlso
                       offset <= source.Length - trailerLength AndAlso
                       length <= source.Length - trailerLength - offset
            End Using
        End Using
    End Function

    Private Shared Function ParseVersion(value As String) As Version
        If String.IsNullOrWhiteSpace(value) Then Return Nothing
        Dim parsed As Version = Nothing
        If Version.TryParse(value.Trim(), parsed) Then Return parsed
        Return Nothing
    End Function

    Private Shared Sub CopyAndVerify(sourcePath As String, destinationPath As String)
        File.Copy(sourcePath, destinationPath, True)
        Dim sourceInfo As New FileInfo(sourcePath)
        Dim destinationInfo As New FileInfo(destinationPath)
        If sourceInfo.Length = 0 OrElse sourceInfo.Length <> destinationInfo.Length OrElse
           Not String.Equals(ComputeSha256(sourcePath), ComputeSha256(destinationPath), StringComparison.OrdinalIgnoreCase) Then
            Throw New IOException("Die Setup-Datei konnte nicht vollständig und unverändert kopiert werden.")
        End If
    End Sub

    Private Shared Function ComputeSha256(filePath As String) As String
        Using sha As SHA256 = SHA256.Create()
            Using stream As FileStream = File.OpenRead(filePath)
                Return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", String.Empty)
            End Using
        End Using
    End Function

    Private Shared Function BuildCommandLine(arguments As IEnumerable(Of String)) As String
        Return String.Join(" ", arguments.Select(Function(argument) QuoteArgument(argument)))
    End Function

    Private Shared Function QuoteArgument(value As String) As String
        Return ChrW(34) & value.Replace(ChrW(34), ChrW(34) & ChrW(34)) & ChrW(34)
    End Function
End Class
