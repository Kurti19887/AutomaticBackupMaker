Imports System.Diagnostics
Imports System.IO
Imports System.Reflection
Imports System.Windows.Forms
Imports System.Security.Cryptography
Imports System.Collections.Generic
Imports System.Linq

Public Class UpdateManager

    Private Class UpdatedFileRecord
        Public Property TargetPath As String
        Public Property BackupPath As String
        Public Property NewPath As String
        Public Property HadOriginal As Boolean
    End Class

    Public Shared Function CheckForUpdate(updatePfad As String) As Version
        Try
            If String.IsNullOrWhiteSpace(updatePfad) OrElse Not File.Exists(updatePfad) Then
                Return Nothing
            End If

            Dim lokaleAssembly As AssemblyName = AssemblyName.GetAssemblyName(Application.ExecutablePath)
            Dim serverAssembly As AssemblyName = AssemblyName.GetAssemblyName(updatePfad)

            If Not String.Equals(lokaleAssembly.Name, serverAssembly.Name, StringComparison.OrdinalIgnoreCase) Then
                Debug.WriteLine("Update abgebrochen: Unterschiedliche Assembly-Namen.")
                Return Nothing
            End If

            If serverAssembly.Version.CompareTo(lokaleAssembly.Version) > 0 Then
                Return serverAssembly.Version
            End If
        Catch ex As Exception
            Debug.WriteLine("Updateprüfung fehlgeschlagen: " & ex.Message)
        End Try

        Return Nothing
    End Function

    ''' <summary>
    ''' Bereitet das Update vollständig vor und startet eine temporäre Kopie des
    ''' Automatic Backup Makers im integrierten Update-Helfermodus. Eine separate
    ''' AutomaticBackupUpdater.exe wird nicht mehr benötigt.
    ''' </summary>
    Public Shared Sub StartIntegratedUpdate(updateExePath As String, targetExePath As String, currentProcessId As Integer)
        Dim updateRoot As String = Nothing

        Try
            If Not File.Exists(updateExePath) Then
                Throw New FileNotFoundException("Die Update-EXE wurde nicht gefunden.", updateExePath)
            End If
            If Not File.Exists(targetExePath) Then
                Throw New FileNotFoundException("Die installierte Programm-EXE wurde nicht gefunden.", targetExePath)
            End If

            Dim sourceAssembly As AssemblyName = AssemblyName.GetAssemblyName(updateExePath)
            Dim targetAssembly As AssemblyName = AssemblyName.GetAssemblyName(targetExePath)
            If Not String.Equals(sourceAssembly.Name, targetAssembly.Name, StringComparison.OrdinalIgnoreCase) Then
                Throw New InvalidOperationException("Updatequelle und installiertes Programm haben unterschiedliche Assembly-Namen.")
            End If
            If sourceAssembly.Version.CompareTo(targetAssembly.Version) <= 0 Then
                Throw New InvalidOperationException("Die Updatequelle enthält keine höhere Programmversion.")
            End If

            Dim sourceDirectory As String = Path.GetDirectoryName(Path.GetFullPath(updateExePath))
            Dim updateFiles As List(Of String) = CollectUpdateFiles(sourceDirectory, updateExePath, targetExePath)
            If updateFiles.Count = 0 Then Throw New InvalidOperationException("Im Release-Ordner wurden keine aktualisierbaren Programmdateien gefunden.")

            updateRoot = Path.Combine(Path.GetTempPath(), "ABM_Update_" & Guid.NewGuid().ToString("N"))
            Dim stageDirectory As String = Path.Combine(updateRoot, "Stage")
            Directory.CreateDirectory(stageDirectory)

            For Each relativePath As String In updateFiles
                Dim sourceFile As String = Path.Combine(sourceDirectory, relativePath)
                Dim stagedFile As String = Path.Combine(stageDirectory, relativePath)
                Dim stagedParent As String = Path.GetDirectoryName(stagedFile)
                If Not Directory.Exists(stagedParent) Then Directory.CreateDirectory(stagedParent)
                CopyAndVerify(sourceFile, stagedFile)
            Next

            Dim manifestPath As String = Path.Combine(updateRoot, "UpdateManifest.txt")
            File.WriteAllLines(manifestPath, updateFiles.ToArray(), System.Text.Encoding.UTF8)

            ' Die aktuell laufende Anwendung wird temporär kopiert und übernimmt
            ' selbst den Austausch, nachdem der ursprüngliche Prozess beendet ist.
            Dim helperExe As String = Path.Combine(updateRoot, "AutomaticBackupMaker_UpdateHelper.exe")
            File.Copy(Application.ExecutablePath, helperExe, True)
            Try
                File.Delete(helperExe & ":Zone.Identifier")
            Catch
            End Try

            Dim helperConfig As String = Application.ExecutablePath & ".config"
            If File.Exists(helperConfig) Then File.Copy(helperConfig, helperExe & ".config", True)

            Dim startInfo As New ProcessStartInfo()
            startInfo.FileName = helperExe
            startInfo.Arguments = BuildCommandLine(New String() {
                "--apply-update",
                currentProcessId.ToString(),
                Path.GetFullPath(targetExePath),
                stageDirectory,
                manifestPath,
                updateRoot,
                sourceAssembly.Version.ToString()
            })
            startInfo.WorkingDirectory = updateRoot
            startInfo.UseShellExecute = False
            startInfo.CreateNoWindow = True
            startInfo.WindowStyle = ProcessWindowStyle.Hidden

            Dim helperProcess As Process = Process.Start(startInfo)
            If helperProcess Is Nothing Then Throw New InvalidOperationException("Der integrierte Update-Helfer konnte nicht gestartet werden.")

            ' Erst schließen, wenn die temporäre Kopie den Helfermodus bestätigt hat.
            Dim readyFile As String = Path.Combine(updateRoot, "HelperReady.txt")
            Dim waitStarted As DateTime = DateTime.UtcNow
            Do While Not File.Exists(readyFile) AndAlso (DateTime.UtcNow - waitStarted).TotalSeconds < 5
                If helperProcess.HasExited Then Throw New InvalidOperationException("Der integrierte Update-Helfer wurde unmittelbar nach dem Start beendet.")
                Threading.Thread.Sleep(100)
            Loop
            If Not File.Exists(readyFile) Then
                Try
                    helperProcess.Kill()
                    helperProcess.WaitForExit(3000)
                Catch
                End Try
                Throw New TimeoutException("Der integrierte Update-Helfer hat den Start nicht bestätigt. Das Hauptprogramm bleibt geöffnet.")
            End If
        Catch
            If Not String.IsNullOrWhiteSpace(updateRoot) Then
                Try
                    If Directory.Exists(updateRoot) Then Directory.Delete(updateRoot, True)
                Catch
                End Try
            End If
            Throw
        End Try
    End Sub

    ''' <summary>
    ''' Wird ausschließlich von der temporären Kopie der eigenen EXE aufgerufen.
    ''' </summary>
    Public Shared Sub RunUpdateHelper(arguments As System.Collections.ObjectModel.ReadOnlyCollection(Of String))
        Dim updateRoot As String = Nothing
        Dim targetExePath As String = Nothing
        Dim stageDirectory As String = Nothing
        Dim manifestPath As String = Nothing
        Dim appliedFiles As New List(Of UpdatedFileRecord)()
        Dim rollbackSucceeded As Boolean = True

        Try
            If arguments Is Nothing OrElse arguments.Count < 7 Then
                Throw New ArgumentException("Die Parameter für den integrierten Update-Helfer sind unvollständig.")
            End If

            Dim parentProcessId As Integer
            If Not Integer.TryParse(arguments(1), parentProcessId) Then
                Throw New ArgumentException("Die Prozess-ID des Hauptprogramms ist ungültig.")
            End If

            targetExePath = arguments(2)
            stageDirectory = arguments(3)
            manifestPath = arguments(4)
            updateRoot = arguments(5)
            Dim requestedVersion As String = arguments(6)

            File.WriteAllText(Path.Combine(updateRoot, "HelperReady.txt"), Process.GetCurrentProcess().Id.ToString())
            WaitForParentProcess(parentProcessId, 60000)

            If Not File.Exists(targetExePath) Then Throw New FileNotFoundException("Die lokale Programmdatei fehlt nach dem Beenden des Hauptprogramms.", targetExePath)
            If Not Directory.Exists(stageDirectory) Then Throw New DirectoryNotFoundException("Der vorbereitete Update-Ordner wurde nicht gefunden.")
            If Not File.Exists(manifestPath) Then Throw New FileNotFoundException("Die Update-Dateiliste wurde nicht gefunden.", manifestPath)

            Dim stagedMainExe As String = Path.Combine(stageDirectory, Path.GetFileName(targetExePath))
            If Not File.Exists(stagedMainExe) Then Throw New FileNotFoundException("Die vorbereitete neue Hauptanwendung fehlt.", stagedMainExe)
            Dim stagedVersion As Version = AssemblyName.GetAssemblyName(stagedMainExe).Version
            If Not String.Equals(stagedVersion.ToString(), requestedVersion, StringComparison.OrdinalIgnoreCase) Then
                Throw New InvalidOperationException("Die Versionsprüfung des vorbereiteten Updates ist fehlgeschlagen.")
            End If

            Dim targetDirectory As String = Path.GetDirectoryName(Path.GetFullPath(targetExePath))
            Dim relativeFiles As String() = File.ReadAllLines(manifestPath, System.Text.Encoding.UTF8)
            If relativeFiles.Length = 0 Then Throw New InvalidOperationException("Die Update-Dateiliste ist leer.")
            If Not relativeFiles.Contains(Path.GetFileName(targetExePath), StringComparer.OrdinalIgnoreCase) Then
                Throw New InvalidOperationException("Die Update-Dateiliste enthält nicht die Hauptanwendung.")
            End If

            For Each relativePath As String In relativeFiles
                If String.IsNullOrWhiteSpace(relativePath) Then Continue For
                ValidateRelativePath(relativePath)

                Dim stagedFile As String = Path.Combine(stageDirectory, relativePath)
                Dim targetFile As String = Path.GetFullPath(Path.Combine(targetDirectory, relativePath))
                If Not IsChildPath(targetDirectory, targetFile) Then Throw New InvalidOperationException("Ungültiger Update-Dateipfad: " & relativePath)
                If Not File.Exists(stagedFile) Then Throw New FileNotFoundException("Eine vorbereitete Update-Datei fehlt: " & relativePath, stagedFile)

                Dim targetParent As String = Path.GetDirectoryName(targetFile)
                If Not Directory.Exists(targetParent) Then Directory.CreateDirectory(targetParent)

                Dim newFile As String = targetFile & ".abm_new_" & Guid.NewGuid().ToString("N")
                Dim backupFile As String = targetFile & ".abm_backup_" & Guid.NewGuid().ToString("N")
                Try
                    CopyAndVerify(stagedFile, newFile)
                Catch
                    Try
                        If File.Exists(newFile) Then File.Delete(newFile)
                    Catch
                    End Try
                    Throw
                End Try

                Dim record As New UpdatedFileRecord With {
                    .TargetPath = targetFile,
                    .BackupPath = backupFile,
                    .NewPath = newFile,
                    .HadOriginal = File.Exists(targetFile)
                }
                appliedFiles.Add(record)

                If record.HadOriginal Then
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

                If Not FilesHaveSameHash(stagedFile, targetFile) Then
                    Throw New IOException("Die installierte Datei konnte nicht verifiziert werden: " & relativePath)
                End If
            Next

            Dim launchInfo As New ProcessStartInfo()
            launchInfo.FileName = targetExePath
            launchInfo.WorkingDirectory = targetDirectory
            launchInfo.UseShellExecute = False
            Dim newProcess As Process = Process.Start(launchInfo)
            If newProcess Is Nothing Then Throw New InvalidOperationException("Die aktualisierte Anwendung konnte nicht gestartet werden.")
            Using newProcess
                If newProcess.WaitForExit(2500) Then
                    Throw New InvalidOperationException("Die aktualisierte Anwendung wurde unmittelbar nach dem Start beendet.")
                End If
            End Using

            For Each record As UpdatedFileRecord In appliedFiles
                If record.HadOriginal AndAlso File.Exists(record.BackupPath) Then
                    Try
                        File.Delete(record.BackupPath)
                    Catch
                        ' Ein nicht entfernbares Backup beeinträchtigt das Update nicht.
                    End Try
                End If
            Next

            ScheduleTemporaryCleanup(updateRoot)

        Catch ex As Exception
            For index As Integer = appliedFiles.Count - 1 To 0 Step -1
                Dim record As UpdatedFileRecord = appliedFiles(index)
                Try
                    If record.HadOriginal Then
                        If File.Exists(record.BackupPath) Then
                            File.Copy(record.BackupPath, record.TargetPath, True)
                            Try
                                File.Delete(record.BackupPath)
                            Catch
                            End Try
                        ElseIf Not File.Exists(record.TargetPath) Then
                            Throw New IOException("Die Sicherungskopie für " & record.TargetPath & " fehlt.")
                        End If
                    ElseIf File.Exists(record.TargetPath) Then
                        File.Delete(record.TargetPath)
                    End If
                    If Not String.IsNullOrWhiteSpace(record.NewPath) AndAlso File.Exists(record.NewPath) Then
                        File.Delete(record.NewPath)
                    End If
                Catch rollbackEx As Exception
                    rollbackSucceeded = False
                    Debug.WriteLine("Update-Rollback fehlgeschlagen: " & rollbackEx.Message)
                End Try
            Next

            Dim restartText As String = ""
            If rollbackSucceeded AndAlso Not String.IsNullOrWhiteSpace(targetExePath) AndAlso File.Exists(targetExePath) Then
                Try
                    Dim restartInfo As New ProcessStartInfo()
                    restartInfo.FileName = targetExePath
                    restartInfo.WorkingDirectory = Path.GetDirectoryName(Path.GetFullPath(targetExePath))
                    restartInfo.UseShellExecute = False
                    Process.Start(restartInfo)
                    restartText = Environment.NewLine & "Die vorherige Programmversion wurde wieder gestartet."
                Catch restartEx As Exception
                    restartText = Environment.NewLine & "Die vorherige Programmversion konnte nicht automatisch gestartet werden: " & restartEx.Message
                End Try
            End If

            If Not rollbackSucceeded Then
                restartText &= Environment.NewLine & "ACHTUNG: Die Wiederherstellung war nicht vollständig. Bitte die .abm_backup-Dateien im Programmordner sichern und prüfen."
            End If

            MessageBox.Show(
                "Das Update konnte nicht abgeschlossen werden:" & Environment.NewLine & Environment.NewLine & ex.Message & restartText,
                "Automatic Backup Maker – Updatefehler",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error)

            If rollbackSucceeded AndAlso Not String.IsNullOrWhiteSpace(updateRoot) Then
                ScheduleTemporaryCleanup(updateRoot)
            End If
        End Try
    End Sub

    Private Shared Function CollectUpdateFiles(sourceDirectory As String, sourceExePath As String, targetExePath As String) As List(Of String)
        Dim result As New List(Of String)()
        Dim exeName As String = Path.GetFileName(sourceExePath)
        If Not String.Equals(exeName, Path.GetFileName(targetExePath), StringComparison.OrdinalIgnoreCase) Then
            Throw New InvalidOperationException("Die Update-EXE hat einen anderen Dateinamen als die installierte Anwendung.")
        End If
        result.Add(exeName)

        For Each dllPath As String In Directory.GetFiles(sourceDirectory, "*.dll", SearchOption.TopDirectoryOnly).OrderBy(Function(p) p, StringComparer.OrdinalIgnoreCase)
            AddUnique(result, Path.GetFileName(dllPath))
        Next

        Dim helpPath As String = Path.Combine(sourceDirectory, "Help.txt")
        If File.Exists(helpPath) Then AddUnique(result, "Help.txt")

        Dim sourceResources As String = Path.Combine(sourceDirectory, "Resources")
        If Directory.Exists(sourceResources) Then
            For Each resourcePath As String In Directory.GetFiles(sourceResources, "*", SearchOption.AllDirectories).OrderBy(Function(p) p, StringComparer.OrdinalIgnoreCase)
                Dim relativePath As String = "Resources" & resourcePath.Substring(sourceResources.Length).Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar)
                AddUnique(result, relativePath)
            Next
        End If

        ' Die lokale EXE-Konfiguration kann anlagenspezifisch sein. Nur anlegen,
        ' wenn auf dem Ziel-PC noch keine Konfiguration vorhanden ist.
        Dim sourceConfig As String = sourceExePath & ".config"
        Dim targetConfig As String = targetExePath & ".config"
        If File.Exists(sourceConfig) AndAlso Not File.Exists(targetConfig) Then
            AddUnique(result, Path.GetFileName(targetConfig))
        End If

        Return result
    End Function

    Private Shared Sub AddUnique(items As List(Of String), value As String)
        If Not items.Contains(value, StringComparer.OrdinalIgnoreCase) Then items.Add(value)
    End Sub

    Private Shared Sub CopyAndVerify(sourcePath As String, destinationPath As String)
        File.Copy(sourcePath, destinationPath, True)
        Dim sourceInfo As New FileInfo(sourcePath)
        Dim destinationInfo As New FileInfo(destinationPath)
        If sourceInfo.Length = 0 OrElse sourceInfo.Length <> destinationInfo.Length Then
            Throw New IOException("Die Datei wurde nicht vollständig kopiert: " & Path.GetFileName(sourcePath))
        End If
        If Not FilesHaveSameHash(sourcePath, destinationPath) Then
            Throw New IOException("Die SHA-256-Prüfsumme stimmt nicht überein: " & Path.GetFileName(sourcePath))
        End If
    End Sub

    Private Shared Function FilesHaveSameHash(firstPath As String, secondPath As String) As Boolean
        Using sha As SHA256 = SHA256.Create()
            Dim firstHash As Byte()
            Dim secondHash As Byte()
            Using firstStream As FileStream = File.OpenRead(firstPath)
                firstHash = sha.ComputeHash(firstStream)
            End Using
            Using secondStream As FileStream = File.OpenRead(secondPath)
                secondHash = sha.ComputeHash(secondStream)
            End Using
            Return firstHash.SequenceEqual(secondHash)
        End Using
    End Function

    Private Shared Sub WaitForParentProcess(processId As Integer, timeoutMilliseconds As Integer)
        Try
            Using parent As Process = Process.GetProcessById(processId)
                If Not parent.WaitForExit(timeoutMilliseconds) Then
                    Throw New TimeoutException("Das Hauptprogramm wurde nicht innerhalb von 60 Sekunden beendet.")
                End If
            End Using
        Catch ex As ArgumentException
            ' Der Hauptprozess ist bereits beendet.
        End Try
    End Sub

    Private Shared Sub ValidateRelativePath(relativePath As String)
        If Path.IsPathRooted(relativePath) OrElse relativePath.Contains("..") OrElse relativePath.IndexOf(ChrW(0)) >= 0 Then
            Throw New InvalidOperationException("Ungültiger relativer Updatepfad: " & relativePath)
        End If
    End Sub

    Private Shared Function IsChildPath(parentDirectory As String, candidatePath As String) As Boolean
        Dim parent As String = Path.GetFullPath(parentDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) & Path.DirectorySeparatorChar
        Dim candidate As String = Path.GetFullPath(candidatePath)
        Return candidate.StartsWith(parent, StringComparison.OrdinalIgnoreCase)
    End Function

    Private Shared Function BuildCommandLine(arguments As IEnumerable(Of String)) As String
        Dim quotedArguments As New List(Of String)()
        For Each value As String In arguments
            ' Windows-Dateipfade können kein Anführungszeichen enthalten.
            quotedArguments.Add(ChrW(34) & value & ChrW(34))
        Next
        Return String.Join(" ", quotedArguments.ToArray())
    End Function

    Private Shared Sub ScheduleTemporaryCleanup(directoryPath As String)
        Try
            Dim startInfo As New ProcessStartInfo()
            startInfo.FileName = Path.Combine(Environment.SystemDirectory, "cmd.exe")
            startInfo.Arguments = "/c ping 127.0.0.1 -n 3 > nul & rmdir /s /q """ & directoryPath & """"
            startInfo.CreateNoWindow = True
            startInfo.UseShellExecute = False
            startInfo.WindowStyle = ProcessWindowStyle.Hidden
            Process.Start(startInfo)
        Catch ex As Exception
            Debug.WriteLine("Temporärer Updateordner konnte nicht automatisch gelöscht werden: " & ex.Message)
        End Try
    End Sub

End Class
