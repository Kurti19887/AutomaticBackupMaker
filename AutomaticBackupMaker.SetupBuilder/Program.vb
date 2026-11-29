Option Explicit On
Option Strict On

Imports System
Imports System.Collections.Generic
Imports System.Diagnostics
Imports System.IO
Imports System.IO.Compression
Imports System.Linq
Imports System.Reflection
Imports System.Security.Cryptography
Imports System.Text
Imports System.Windows.Forms

Module Program
    Private Const PackageMagic As String = "ABMSET01"
    Private Const ManifestName As String = "_ABM_SETUP_MANIFEST.txt"
    Private Const MainExeName As String = "AutomaticBackupMaker.exe"

    Private Class FileChange
        Public Property TargetPath As String
        Public Property BackupPath As String
        Public Property NewPath As String
        Public Property HadOriginal As Boolean
    End Class

    Private Class PackageFile
        Public Property RelativePath As String
        Public Property Sha256 As String
    End Class

    <STAThread()>
    Public Sub Main(args As String())
        Try
            If args IsNot Nothing AndAlso args.Length > 0 Then
                Select Case args(0).ToLowerInvariant()
                    Case "--pack"
                        If args.Length < 3 Then Throw New ArgumentException("Aufruf: --pack <Programm-Ausgabeordner> <Ziel-EXE>")
                        BuildPackage(args(1), args(2))
                        Return
                    Case "--apply-package"
                        If args.Length < 5 Then Throw New ArgumentException("Die Installationsparameter sind unvollstaendig.")
                        ApplyFromCommandLine(args)
                        Return
                End Select
            End If
            RunInteractiveInstall()
        Catch ex As Exception
            Environment.ExitCode = 1
            MessageBox.Show("Automatic Backup Maker Setup konnte nicht ausgefuehrt werden:" & Environment.NewLine & Environment.NewLine & ex.Message,
                            "Automatic Backup Maker Setup", MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

    Private Sub BuildPackage(sourceDirectory As String, outputExe As String)
        sourceDirectory = Path.GetFullPath(sourceDirectory)
        outputExe = Path.GetFullPath(outputExe)
        If Not Directory.Exists(sourceDirectory) Then Throw New DirectoryNotFoundException("Der Programm-Ausgabeordner wurde nicht gefunden: " & sourceDirectory)

        Dim mainExe As String = Path.Combine(sourceDirectory, MainExeName)
        If Not File.Exists(mainExe) Then Throw New FileNotFoundException("Die Hauptanwendung fehlt im Debug-Ausgabeordner.", mainExe)

        Dim packageVersion As Version = Assembly.GetExecutingAssembly().GetName().Version
        Dim applicationVersion As Version = AssemblyName.GetAssemblyName(mainExe).Version
        If packageVersion.CompareTo(applicationVersion) <> 0 Then
            Throw New InvalidOperationException("Die Version des Setups (" & packageVersion.ToString() & ") stimmt nicht mit der Hauptanwendung (" & applicationVersion.ToString() & ") ueberein. Bitte beide AssemblyInfo-Dateien gemeinsam aktualisieren.")
        End If

        Dim files As List(Of String) = CollectPackageFiles(sourceDirectory)
        If Not files.Any(Function(p) String.Equals(GetRelativePathCompat(sourceDirectory, p), MainExeName, StringComparison.OrdinalIgnoreCase)) Then
            Throw New InvalidOperationException("Die Hauptanwendung wurde nicht in das Setup aufgenommen.")
        End If

        Dim tempZip As String = Path.Combine(Path.GetTempPath(), "ABM_Package_" & Guid.NewGuid().ToString("N") & ".zip")
        Dim tempOutputExe As String = outputExe & ".tmp_" & Guid.NewGuid().ToString("N")
        Dim outputDirectory As String = Path.GetDirectoryName(outputExe)
        If Not Directory.Exists(outputDirectory) Then Directory.CreateDirectory(outputDirectory)
        Try
            Using archive As ZipArchive = ZipFile.Open(tempZip, ZipArchiveMode.Create)
                Dim manifest As New List(Of PackageFile)()
                For Each filePath As String In files
                    Dim relativePath As String = GetRelativePathCompat(sourceDirectory, filePath).Replace(Path.DirectorySeparatorChar, "/"c)
                    archive.CreateEntryFromFile(filePath, relativePath, CompressionLevel.Optimal)
                    manifest.Add(New PackageFile With {.RelativePath = relativePath, .Sha256 = ComputeSha256(filePath)})
                Next

                Dim manifestEntry As ZipArchiveEntry = archive.CreateEntry(ManifestName, CompressionLevel.Optimal)
                Using manifestStream As Stream = manifestEntry.Open()
                    Using writer As New StreamWriter(manifestStream, New UTF8Encoding(False))
                        For Each item As PackageFile In manifest
                            writer.WriteLine(item.RelativePath & "|" & item.Sha256)
                        Next
                    End Using
                End Using
            End Using

            Dim stubPath As String = Assembly.GetExecutingAssembly().Location
            Using output As New FileStream(tempOutputExe, FileMode.Create, FileAccess.Write, FileShare.None)
                Using stub As FileStream = File.OpenRead(stubPath)
                    stub.CopyTo(output)
                End Using
                Dim archiveOffset As Long = output.Position
                Using zipStream As FileStream = File.OpenRead(tempZip)
                    zipStream.CopyTo(output)
                End Using
                Dim archiveLength As Long = output.Position - archiveOffset
                Using writer As New BinaryWriter(output, Encoding.ASCII, True)
                    writer.Write(Encoding.ASCII.GetBytes(PackageMagic))
                    writer.Write(archiveOffset)
                    writer.Write(archiveLength)
                    writer.Flush()
                End Using
            End Using
            If File.Exists(outputExe) Then
                Try
                    ' Bevorzugt atomaren Austausch, damit die bisherige Serverdatei bis zur Fertigstellung erhalten bleibt.
                    File.Replace(tempOutputExe, outputExe, Nothing, True)
                Catch
                    ' Netzwerkfreigaben unterstuetzen File.Replace nicht immer; dann mit Ruecksicherung austauschen.
                    Dim previousOutputExe As String = outputExe & ".previous_" & Guid.NewGuid().ToString("N")
                    File.Move(outputExe, previousOutputExe)
                    Try
                        File.Move(tempOutputExe, outputExe)
                    Catch
                        If Not File.Exists(outputExe) AndAlso File.Exists(previousOutputExe) Then
                            File.Move(previousOutputExe, outputExe)
                        End If
                        Throw
                    End Try
                    If File.Exists(previousOutputExe) Then File.Delete(previousOutputExe)
                End Try
            Else
                File.Move(tempOutputExe, outputExe)
            End If
        Finally
            Try
                If File.Exists(tempZip) Then File.Delete(tempZip)
                If File.Exists(tempOutputExe) Then File.Delete(tempOutputExe)
            Catch
            End Try
        End Try
    End Sub

    Private Function CollectPackageFiles(sourceDirectory As String) As List(Of String)
        Dim result As New List(Of String)()
        For Each filePath As String In Directory.GetFiles(sourceDirectory, "*", SearchOption.AllDirectories)
            Dim relativePath As String = GetRelativePathCompat(sourceDirectory, filePath)
            If IsExcludedPackageFile(relativePath) Then Continue For
            result.Add(filePath)
        Next
        result.Sort(StringComparer.OrdinalIgnoreCase)
        Return result
    End Function

    Private Function IsExcludedPackageFile(relativePath As String) As Boolean
        Dim normalized As String = relativePath.Replace("/", "\")
        Dim fileName As String = Path.GetFileName(normalized)
        Dim extension As String = Path.GetExtension(fileName)
        If String.Equals(fileName, ManifestName, StringComparison.OrdinalIgnoreCase) Then Return True
        If String.Equals(extension, ".pdb", StringComparison.OrdinalIgnoreCase) OrElse
           String.Equals(extension, ".xml", StringComparison.OrdinalIgnoreCase) OrElse
           String.Equals(extension, ".user", StringComparison.OrdinalIgnoreCase) OrElse
           fileName.IndexOf(".vshost.", StringComparison.OrdinalIgnoreCase) >= 0 Then Return True
        If String.Equals(fileName, "AutomaticBackupMaker_Setup.exe", StringComparison.OrdinalIgnoreCase) OrElse
           String.Equals(fileName, "AutomaticBackupMaker_Update.exe", StringComparison.OrdinalIgnoreCase) OrElse
           String.Equals(fileName, "settings.csv", StringComparison.OrdinalIgnoreCase) OrElse
           String.Equals(fileName, "Daten.csv", StringComparison.OrdinalIgnoreCase) OrElse
           String.Equals(fileName, "camera_alarm.config", StringComparison.OrdinalIgnoreCase) OrElse
           String.Equals(fileName, "camera_alarm.state", StringComparison.OrdinalIgnoreCase) OrElse
           String.Equals(fileName, "DailyMailLastSent.state", StringComparison.OrdinalIgnoreCase) OrElse
           fileName.StartsWith("DailyMailLastSent.state.", StringComparison.OrdinalIgnoreCase) OrElse
           String.Equals(fileName, "UpdateUnterbrechung.txt", StringComparison.OrdinalIgnoreCase) Then Return True
        If normalized.StartsWith("Logs\", StringComparison.OrdinalIgnoreCase) OrElse
           normalized.StartsWith("FolderStates\", StringComparison.OrdinalIgnoreCase) OrElse
           normalized.StartsWith("Installer\", StringComparison.OrdinalIgnoreCase) Then Return True
        Return False
    End Function

    Private Sub ApplyFromCommandLine(args As String())
        Dim parentProcessId As Integer
        If Not Integer.TryParse(args(1), parentProcessId) Then Throw New ArgumentException("Die Prozess-ID ist ungueltig.")
        Dim targetExePath As String = Path.GetFullPath(args(2))
        Dim updateRoot As String = Path.GetFullPath(args(3))
        Dim readyFile As String = Path.GetFullPath(args(4))
        If Not Directory.Exists(updateRoot) Then Directory.CreateDirectory(updateRoot)
        File.WriteAllText(readyFile, Process.GetCurrentProcess().Id.ToString())
        WaitForParent(parentProcessId, 60000)
        ApplyPackage(targetExePath, updateRoot, False)
    End Sub

    Private Sub RunInteractiveInstall()
        Dim defaultDirectory As String = "C:\AutomaticBackupMaker"
        Try
            If Not Directory.Exists(defaultDirectory) Then Directory.CreateDirectory(defaultDirectory)
        Catch
            defaultDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Automatic Backup Maker")
            If Not Directory.Exists(defaultDirectory) Then Directory.CreateDirectory(defaultDirectory)
        End Try

        Using dialog As New FolderBrowserDialog()
            dialog.Description = "Installationsordner auswählen. Ein leerer Ordner wird neu installiert; eine vorhandene Installation wird aktualisiert."
            dialog.ShowNewFolderButton = True
            dialog.SelectedPath = defaultDirectory
            If dialog.ShowDialog() <> DialogResult.OK Then Return

            Dim targetDirectory As String = Path.GetFullPath(dialog.SelectedPath)
            If Not Directory.Exists(targetDirectory) Then Directory.CreateDirectory(targetDirectory)
            Dim targetExe As String = Path.Combine(targetDirectory, MainExeName)
            Dim isFreshInstall As Boolean = Not File.Exists(targetExe)

            If Not isFreshInstall Then
                Dim running As Process() = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(MainExeName))
                If running.Length > 0 Then
                    MessageBox.Show("Automatic Backup Maker läuft noch. Bitte die Anwendung vollständig beenden und dieselbe Setup-Datei erneut starten.",
                                    "Automatic Backup Maker Setup", MessageBoxButtons.OK, MessageBoxIcon.Warning)
                    Return
                End If
            End If

            Dim setupRoot As String = Path.Combine(Path.GetTempPath(), "ABM_Setup_" & Guid.NewGuid().ToString("N"))
            Directory.CreateDirectory(setupRoot)
            If Not ApplyPackage(targetExe, setupRoot, True) Then Return

            Dim resultText As String = If(isFreshInstall,
                "Automatic Backup Maker wurde erfolgreich installiert.",
                "Automatic Backup Maker wurde erfolgreich aktualisiert.")
            MessageBox.Show(resultText, "Automatic Backup Maker Setup", MessageBoxButtons.OK, MessageBoxIcon.Information)
        End Using
    End Sub

    Private Function ApplyPackage(targetExePath As String, updateRoot As String, Optional allowFreshInstall As Boolean = False) As Boolean
        Dim stageDirectory As String = Path.Combine(updateRoot, "Stage")
        Dim zipPath As String = Path.Combine(updateRoot, "Payload.zip")
        Dim changes As New List(Of FileChange)()
        Dim rollbackSucceeded As Boolean = True

        Try
            Dim targetExists As Boolean = File.Exists(targetExePath)
            If Not targetExists AndAlso Not allowFreshInstall Then Throw New FileNotFoundException("Die installierte Hauptanwendung wurde nicht gefunden.", targetExePath)
            Dim targetDirectory As String = Path.GetDirectoryName(Path.GetFullPath(targetExePath))
            If Not Directory.Exists(targetDirectory) Then Directory.CreateDirectory(targetDirectory)
            If Directory.Exists(stageDirectory) Then Directory.Delete(stageDirectory, True)
            Directory.CreateDirectory(stageDirectory)
            ExtractEmbeddedArchive(Assembly.GetExecutingAssembly().Location, zipPath)
            ExtractZipSafely(zipPath, stageDirectory)

            Dim manifestPath As String = Path.Combine(stageDirectory, ManifestName)
            If Not File.Exists(manifestPath) Then Throw New InvalidDataException("Das Setup enthaelt kein Integritaetsmanifest.")
            Dim packageFiles As List(Of PackageFile) = ReadAndValidateManifest(manifestPath, stageDirectory)
            Dim stagedMainExe As String = Path.Combine(stageDirectory, MainExeName)
            If Not File.Exists(stagedMainExe) Then Throw New FileNotFoundException("Die Hauptanwendung fehlt im Setup.", stagedMainExe)
            Dim stagedAssembly As AssemblyName = AssemblyName.GetAssemblyName(stagedMainExe)
            Dim targetAssembly As AssemblyName = Nothing
            Dim packageVersion As Version = Assembly.GetExecutingAssembly().GetName().Version
            If Not String.Equals(stagedAssembly.Name, "AutomaticBackupMaker", StringComparison.OrdinalIgnoreCase) Then
                Throw New InvalidDataException("Das Setup-Paket gehoert nicht zum Automatic Backup Maker.")
            End If
            If stagedAssembly.Version.CompareTo(packageVersion) <> 0 Then Throw New InvalidDataException("Die Version im Paketinhalt stimmt nicht mit der Setup-Version ueberein.")
            If targetExists Then
                targetAssembly = AssemblyName.GetAssemblyName(targetExePath)
                If Not String.Equals(targetAssembly.Name, "AutomaticBackupMaker", StringComparison.OrdinalIgnoreCase) Then
                    Throw New InvalidDataException("Das Installationsziel gehoert nicht zum Automatic Backup Maker.")
                End If
                If packageVersion.CompareTo(targetAssembly.Version) < 0 Then
                    Throw New InvalidOperationException("Ein Downgrade ist nicht erlaubt. Installierte Version: " & targetAssembly.Version.ToString() & "; Setup-Version: " & packageVersion.ToString())
                End If
            ElseIf Not allowFreshInstall Then
                Throw New FileNotFoundException("Die installierte Hauptanwendung wurde nicht gefunden.", targetExePath)
            End If

            For Each item As PackageFile In packageFiles
                ValidateRelativePath(item.RelativePath)
                Dim relativePath As String = item.RelativePath.Replace("/", Path.DirectorySeparatorChar.ToString())
                Dim stagedFile As String = Path.GetFullPath(Path.Combine(stageDirectory, relativePath))
                Dim targetFile As String = Path.GetFullPath(Path.Combine(targetDirectory, relativePath))
                If Not IsChildPath(stageDirectory, stagedFile) OrElse Not IsChildPath(targetDirectory, targetFile) Then
                    Throw New InvalidDataException("Ungueltiger Dateipfad im Setup: " & item.RelativePath)
                End If
                Dim parentDirectory As String = Path.GetDirectoryName(targetFile)
                If Not Directory.Exists(parentDirectory) Then Directory.CreateDirectory(parentDirectory)
                If String.Equals(relativePath, MainExeName & ".config", StringComparison.OrdinalIgnoreCase) AndAlso File.Exists(targetFile) Then Continue For

                Dim newFile As String = targetFile & ".abm_new_" & Guid.NewGuid().ToString("N")
                Dim backupFile As String = targetFile & ".abm_backup_" & Guid.NewGuid().ToString("N")
                CopyAndVerify(stagedFile, newFile)
                Dim change As New FileChange With {.TargetPath = targetFile, .BackupPath = backupFile, .NewPath = newFile, .HadOriginal = File.Exists(targetFile)}
                changes.Add(change)

                If change.HadOriginal Then
                    Try
                        File.Replace(newFile, targetFile, backupFile, True)
                    Catch
                        If File.Exists(targetFile) AndAlso Not File.Exists(backupFile) Then
                            File.Copy(targetFile, backupFile, False)
                            File.Delete(targetFile)
                            File.Move(newFile, targetFile)
                        Else
                            Throw
                        End If
                    End Try
                Else
                    File.Move(newFile, targetFile)
                End If

                If Not String.Equals(ComputeSha256(stagedFile), ComputeSha256(targetFile), StringComparison.OrdinalIgnoreCase) Then
                    Throw New IOException("Die installierte Datei konnte nicht verifiziert werden: " & relativePath)
                End If
            Next

            Dim startInfo As New ProcessStartInfo() With {.FileName = targetExePath, .WorkingDirectory = targetDirectory, .UseShellExecute = False}
            Dim updatedProcess As Process = Process.Start(startInfo)
            If updatedProcess Is Nothing Then Throw New InvalidOperationException("Die installierte Anwendung konnte nicht gestartet werden.")
            Using updatedProcess
                If updatedProcess.WaitForExit(3000) Then Throw New InvalidOperationException("Die aktualisierte Anwendung wurde unmittelbar nach dem Start beendet.")
            End Using

            For Each change As FileChange In changes
                If change.HadOriginal AndAlso File.Exists(change.BackupPath) Then
                    Try
                        File.Delete(change.BackupPath)
                    Catch
                    End Try
                End If
            Next
            ScheduleCleanup(updateRoot)
            Return True
        Catch ex As Exception
            For index As Integer = changes.Count - 1 To 0 Step -1
                Dim change As FileChange = changes(index)
                Try
                    If change.HadOriginal Then
                        If File.Exists(change.BackupPath) Then
                            File.Copy(change.BackupPath, change.TargetPath, True)
                            File.Delete(change.BackupPath)
                        End If
                    ElseIf File.Exists(change.TargetPath) Then
                        File.Delete(change.TargetPath)
                    End If
                    If File.Exists(change.NewPath) Then File.Delete(change.NewPath)
                Catch rollbackEx As Exception
                    rollbackSucceeded = False
                    Debug.WriteLine("Update-Rollback fehlgeschlagen: " & rollbackEx.Message)
                End Try
            Next

            Dim restartText As String = String.Empty
            If rollbackSucceeded AndAlso File.Exists(targetExePath) Then
                Try
                    Dim restartInfo As New ProcessStartInfo() With {.FileName = targetExePath, .WorkingDirectory = Path.GetDirectoryName(targetExePath), .UseShellExecute = False}
                    Process.Start(restartInfo)
                    restartText = Environment.NewLine & "Die vorherige Programmversion wurde wieder gestartet."
                Catch restartEx As Exception
                    restartText = Environment.NewLine & "Die vorherige Programmversion konnte nicht gestartet werden: " & restartEx.Message
                End Try
            End If
            If Not rollbackSucceeded Then restartText &= Environment.NewLine & "ACHTUNG: Die Wiederherstellung war nicht vollstaendig."
            MessageBox.Show("Installation oder Update konnte nicht abgeschlossen werden:" & Environment.NewLine & Environment.NewLine & ex.Message & restartText,
                            "Automatic Backup Maker Setup - Fehler", MessageBoxButtons.OK, MessageBoxIcon.Error)
            If rollbackSucceeded Then ScheduleCleanup(updateRoot)
            Return False
        End Try
    End Function

    Private Sub ExtractZipSafely(zipPath As String, destinationDirectory As String)
        Using archive As ZipArchive = ZipFile.OpenRead(zipPath)
            For Each entry As ZipArchiveEntry In archive.Entries
                If String.IsNullOrWhiteSpace(entry.FullName) Then Continue For
                ValidateRelativePath(entry.FullName)
                Dim relativePath As String = entry.FullName.Replace("/", Path.DirectorySeparatorChar.ToString())
                Dim destinationPath As String = Path.GetFullPath(Path.Combine(destinationDirectory, relativePath))
                If Not IsChildPath(destinationDirectory, destinationPath) Then Throw New InvalidDataException("Ungueltiger Archivpfad: " & entry.FullName)
                If entry.FullName.EndsWith("/", StringComparison.Ordinal) OrElse entry.FullName.EndsWith("\", StringComparison.Ordinal) Then
                    Directory.CreateDirectory(destinationPath)
                Else
                    Dim parentDirectory As String = Path.GetDirectoryName(destinationPath)
                    If Not Directory.Exists(parentDirectory) Then Directory.CreateDirectory(parentDirectory)
                    Using source As Stream = entry.Open()
                        Using destination As New FileStream(destinationPath, FileMode.Create, FileAccess.Write, FileShare.None)
                            source.CopyTo(destination)
                        End Using
                    End Using
                End If
            Next
        End Using
    End Sub

    Private Function ReadAndValidateManifest(manifestPath As String, stageDirectory As String) As List(Of PackageFile)
        Dim result As New List(Of PackageFile)()
        For Each line As String In File.ReadAllLines(manifestPath, Encoding.UTF8)
            If String.IsNullOrWhiteSpace(line) Then Continue For
            Dim separator As Integer = line.LastIndexOf("|"c)
            If separator <= 0 Then Throw New InvalidDataException("Ein Manifest-Eintrag ist ungueltig.")
            Dim item As New PackageFile With {.RelativePath = line.Substring(0, separator), .Sha256 = line.Substring(separator + 1)}
            ValidateRelativePath(item.RelativePath)
            Dim stagedPath As String = Path.GetFullPath(Path.Combine(stageDirectory, item.RelativePath.Replace("/", Path.DirectorySeparatorChar.ToString())))
            If Not IsChildPath(stageDirectory, stagedPath) OrElse Not File.Exists(stagedPath) Then Throw New InvalidDataException("Eine Paketdatei fehlt: " & item.RelativePath)
            If Not String.Equals(ComputeSha256(stagedPath), item.Sha256, StringComparison.OrdinalIgnoreCase) Then Throw New InvalidDataException("SHA-256-Pruefung fehlgeschlagen: " & item.RelativePath)
            result.Add(item)
        Next
        If result.Count = 0 OrElse Not result.Any(Function(x) String.Equals(x.RelativePath, MainExeName, StringComparison.OrdinalIgnoreCase)) Then
            Throw New InvalidDataException("Das Setup enthaelt keine gueltige Hauptanwendung.")
        End If
        Return result
    End Function

    Private Sub ExtractEmbeddedArchive(executablePath As String, zipPath As String)
        Const trailerLength As Integer = 24
        Using source As New FileStream(executablePath, FileMode.Open, FileAccess.Read, FileShare.Read)
            If source.Length < trailerLength Then Throw New InvalidDataException("Das Setup ist unvollstaendig.")
            source.Position = source.Length - trailerLength
            Using reader As New BinaryReader(source, Encoding.ASCII, True)
                Dim magic As String = Encoding.ASCII.GetString(reader.ReadBytes(8))
                Dim offset As Long = reader.ReadInt64()
                Dim length As Long = reader.ReadInt64()
                If Not String.Equals(magic, PackageMagic, StringComparison.Ordinal) OrElse offset < 0 OrElse length <= 0 OrElse
                   offset > source.Length - trailerLength OrElse length > source.Length - trailerLength - offset Then
                    Throw New InvalidDataException("Das eingebettete Updatearchiv wurde nicht gefunden oder ist beschaedigt.")
                End If
                source.Position = offset
                Using destination As New FileStream(zipPath, FileMode.Create, FileAccess.Write, FileShare.None)
                    Dim buffer(81919) As Byte
                    Dim remaining As Long = length
                    While remaining > 0
                        Dim readCount As Integer = source.Read(buffer, 0, CInt(Math.Min(buffer.Length, remaining)))
                        If readCount <= 0 Then Throw New EndOfStreamException("Das Updatearchiv ist unvollstaendig.")
                        destination.Write(buffer, 0, readCount)
                        remaining -= readCount
                    End While
                End Using
            End Using
        End Using
    End Sub

    Private Function ComputeSha256(filePath As String) As String
        Using sha As SHA256 = SHA256.Create()
            Using stream As FileStream = File.OpenRead(filePath)
                Return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", String.Empty)
            End Using
        End Using
    End Function

    Private Sub CopyAndVerify(sourcePath As String, destinationPath As String)
        File.Copy(sourcePath, destinationPath, True)
        Dim sourceInfo As New FileInfo(sourcePath)
        Dim destinationInfo As New FileInfo(destinationPath)
        If sourceInfo.Length = 0 OrElse sourceInfo.Length <> destinationInfo.Length OrElse
           Not String.Equals(ComputeSha256(sourcePath), ComputeSha256(destinationPath), StringComparison.OrdinalIgnoreCase) Then
            Throw New IOException("Die Datei konnte nicht vollstaendig und unveraendert kopiert werden: " & Path.GetFileName(sourcePath))
        End If
    End Sub

    Private Sub ValidateRelativePath(relativePath As String)
        If String.IsNullOrWhiteSpace(relativePath) OrElse Path.IsPathRooted(relativePath) OrElse relativePath.Contains("..") OrElse relativePath.IndexOf(ChrW(0)) >= 0 Then
            Throw New InvalidDataException("Ungueltiger relativer Dateipfad: " & relativePath)
        End If
    End Sub

    Private Function IsChildPath(parentDirectory As String, candidatePath As String) As Boolean
        Dim parent As String = Path.GetFullPath(parentDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) & Path.DirectorySeparatorChar
        Dim candidate As String = Path.GetFullPath(candidatePath)
        Return candidate.StartsWith(parent, StringComparison.OrdinalIgnoreCase)
    End Function

    Private Sub WaitForParent(processId As Integer, timeoutMilliseconds As Integer)
        If processId <= 0 Then Return
        Try
            Using parent As Process = Process.GetProcessById(processId)
                If Not parent.WaitForExit(timeoutMilliseconds) Then Throw New TimeoutException("Die laufende Anwendung wurde nicht innerhalb von 60 Sekunden beendet.")
            End Using
        Catch ex As ArgumentException
            ' Hauptanwendung ist bereits beendet.
        End Try
    End Sub

    Private Sub ScheduleCleanup(directoryPath As String)
        Try
            Dim startInfo As New ProcessStartInfo()
            startInfo.FileName = Path.Combine(Environment.SystemDirectory, "cmd.exe")
            startInfo.Arguments = "/c ping 127.0.0.1 -n 3 > nul & rmdir /s /q " & ChrW(34) & directoryPath & ChrW(34)
            startInfo.CreateNoWindow = True
            startInfo.UseShellExecute = False
            startInfo.WindowStyle = ProcessWindowStyle.Hidden
            Process.Start(startInfo)
        Catch ex As Exception
            Debug.WriteLine("Temporaerer Updateordner konnte nicht entfernt werden: " & ex.Message)
        End Try
    End Sub

    Private Function GetRelativePathCompat(baseDirectory As String, fullPath As String) As String
        Dim basePath As String = Path.GetFullPath(baseDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) & Path.DirectorySeparatorChar
        Dim candidate As String = Path.GetFullPath(fullPath)
        If Not candidate.StartsWith(basePath, StringComparison.OrdinalIgnoreCase) Then Throw New InvalidOperationException("Datei liegt ausserhalb des Paket-Ausgabeordners.")
        Return candidate.Substring(basePath.Length)
    End Function
End Module
