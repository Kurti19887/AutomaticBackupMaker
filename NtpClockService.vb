Imports System.Net
Imports System.Net.Sockets
Imports System.Runtime.InteropServices
Imports System.Globalization
Imports System.Diagnostics

' NTP und deutsche Ortszeit; kompatibel mit .NET Framework 4.7.2 / Windows 7.
Public NotInheritable Class NtpClockService
    Private Sub New()
    End Sub

    Private Const GermanZoneId As String = "W. Europe Standard Time"
    Private Const ToleranceSeconds As Double = 30.0R

    <StructLayout(LayoutKind.Sequential)> _
    Private Structure SYSTEMTIME
        Public Year As UShort
        Public Month As UShort
        Public DayOfWeek As UShort
        Public Day As UShort
        Public Hour As UShort
        Public Minute As UShort
        Public Second As UShort
        Public Milliseconds As UShort
    End Structure

    <DllImport("kernel32.dll", SetLastError:=True)> _
    Private Shared Function SetSystemTime(ByRef st As SYSTEMTIME) As Boolean
    End Function

    Public Shared Function Check(server As String, correct As Boolean) As String
        If String.IsNullOrWhiteSpace(server) Then Throw New ArgumentException("NTP-Server fehlt.")

        Dim offset As TimeSpan = GetOffset(server.Trim())
        Dim trustedUtc As DateTime = DateTime.UtcNow.Add(offset)
        Dim germanZone As TimeZoneInfo = TimeZoneInfo.FindSystemTimeZoneById(GermanZoneId)
        Dim germanTime As DateTime = TimeZoneInfo.ConvertTimeFromUtc(trustedUtc, germanZone)
        Dim pcZone As TimeZoneInfo = TimeZoneInfo.Local
        Dim pcLocal As DateTime = DateTime.Now
        Dim localDelta As TimeSpan = pcLocal - germanTime
        Dim wrongZone As Boolean = Not String.Equals(pcZone.Id, GermanZoneId, StringComparison.OrdinalIgnoreCase)
        Dim badClock As Boolean = Math.Abs(offset.TotalSeconds) > ToleranceSeconds
        Dim badDisplay As Boolean = Math.Abs(localDelta.TotalSeconds) > ToleranceSeconds

        ' Auch bei gleicher Zeitzonen-ID kann die automatische Sommerzeit deaktiviert sein.
        ' Verglichen werden die UTC-Offsets zum Zeitpunkt der NTP-Messung.
        Dim expectedUtcOffset As TimeSpan = germanZone.GetUtcOffset(trustedUtc)
        Dim pcUtcOffset As TimeSpan = pcZone.GetUtcOffset(trustedUtc)
        Dim wrongUtcOffset As Boolean = expectedUtcOffset <> pcUtcOffset
        Dim currentZoneSetting As String = ReadWindowsTimeZoneSetting()
        Dim daylightDisabled As Boolean = currentZoneSetting.EndsWith("_dstoff", StringComparison.OrdinalIgnoreCase)
        Dim badZoneSetting As Boolean = wrongZone OrElse wrongUtcOffset OrElse daylightDisabled

        Dim result As String = String.Format(CultureInfo.InvariantCulture,
            "NTP UTC: {0:yyyy-MM-dd HH:mm:ss}; Deutschland: {1:yyyy-MM-dd HH:mm:ss}; " &
            "Windows: {2:yyyy-MM-dd HH:mm:ss}; Windows-Zeitzone: {3}; " &
            "Windows-Zeitzoneneinstellung: {4}; Soll-UTC-Offset: {5}; Ist-UTC-Offset: {6}; " &
            "Anzeigeabweichung: {7:+0;-0;0} Sek.; UTC-Abweichung: {8:+0;-0;0} Sek.; " &
            "Zeitzone/Sommerzeit falsch: {9}",
            trustedUtc, germanTime, pcLocal, pcZone.Id, currentZoneSetting,
            expectedUtcOffset.ToString(), pcUtcOffset.ToString(),
            localDelta.TotalSeconds, offset.TotalSeconds, If(badZoneSetting, "JA", "NEIN"))

        If Not badClock AndAlso Not badDisplay AndAlso Not badZoneSetting Then
            Return "OK - " & result
        End If
        If Not correct Then Return "WARNUNG (nur prüfen) - " & result

        If Math.Abs(offset.TotalHours) > 24 Then
            Return "NICHT KORRIGIERT: UTC-Abweichung größer als 24 Stunden. " & result
        End If

        Dim actions As New System.Collections.Generic.List(Of String)()
        If badZoneSetting Then
            ' Ohne _dstoff wird die automatische Sommer-/Winterzeit aktiviert.
            SetGermanTimeZone()
            actions.Add("Windows-Zeitzone/Sommerzeit eingestellt")
        End If

        If badClock Then
            ' SetSystemTime erwartet UTC. Deutsche Ortszeit darf hier nie übergeben werden.
            Dim utc As DateTime = DateTime.UtcNow.Add(offset)
            Dim st As New SYSTEMTIME With {
                .Year = CUShort(utc.Year), .Month = CUShort(utc.Month), .Day = CUShort(utc.Day),
                .DayOfWeek = CUShort(CInt(utc.DayOfWeek)), .Hour = CUShort(utc.Hour),
                .Minute = CUShort(utc.Minute), .Second = CUShort(utc.Second),
                .Milliseconds = CUShort(utc.Millisecond)}
            If Not SetSystemTime(st) Then
                Throw New ComponentModel.Win32Exception(Marshal.GetLastWin32Error(),
                    "Systemzeit konnte nicht korrigiert werden (SeSystemtimePrivilege prüfen).")
            End If
            actions.Add("Systemzeit (UTC) eingestellt")
        End If

        ' Keine Erfolgsmeldung ausgeben, solange die angezeigte Windows-Zeit falsch ist.
        ' Bei fehlender Sommerzeitregelung trotz korrekter Zone wird dies sichtbar.
        Dim verifyOffset As TimeSpan = GetOffset(server.Trim())
        Dim verifyUtc As DateTime = DateTime.UtcNow.Add(verifyOffset)
        Dim verifyZone As TimeZoneInfo = TimeZoneInfo.FindSystemTimeZoneById(GermanZoneId)
        Dim verifyGerman As DateTime = TimeZoneInfo.ConvertTimeFromUtc(verifyUtc, verifyZone)
        Dim verifyWindows As DateTime = DateTime.Now
        Dim verifyDisplayDelta As Double = (verifyWindows - verifyGerman).TotalSeconds
        Dim verifyZoneSetting As String = ReadWindowsTimeZoneSetting()
        Dim verifyPcZone As TimeZoneInfo = TimeZoneInfo.Local
        Dim verifyZoneOk As Boolean = String.Equals(verifyPcZone.Id, GermanZoneId, StringComparison.OrdinalIgnoreCase) AndAlso
            verifyPcZone.GetUtcOffset(verifyUtc) = verifyZone.GetUtcOffset(verifyUtc) AndAlso
            Not verifyZoneSetting.EndsWith("_dstoff", StringComparison.OrdinalIgnoreCase)
        Dim verified As Boolean = Math.Abs(verifyOffset.TotalSeconds) <= ToleranceSeconds AndAlso
            Math.Abs(verifyDisplayDelta) <= ToleranceSeconds AndAlso verifyZoneOk

        Dim actionText As String = If(actions.Count = 0, "Keine Systemänderung erforderlich", String.Join(", ", actions.ToArray()))
        Dim verification As String = String.Format(CultureInfo.InvariantCulture,
            "; Nachprüfung: Windows {0:yyyy-MM-dd HH:mm:ss}; Deutschland {1:yyyy-MM-dd HH:mm:ss}; " &
            "Anzeigeabweichung {2:+0;-0;0} Sek.; UTC-Abweichung {3:+0;-0;0} Sek.; " &
            "Zeitzone/Sommerzeit OK: {4}",
            verifyWindows, verifyGerman, verifyDisplayDelta, verifyOffset.TotalSeconds,
            If(verifyZoneOk, "JA", "NEIN"))

        If verified Then Return "KORREKTUR ERFOLGREICH - " & actionText & verification
        Return "KORREKTUR NICHT ERFOLGREICH - " & actionText & verification &
            "; Bitte Windows-Zeitzone, Sommerzeit-Einstellung und Berechtigungen prüfen."
    End Function

    Private Shared Function ReadWindowsTimeZoneSetting() As String
        Dim psi As New ProcessStartInfo("tzutil.exe", "/g") With {
            .UseShellExecute = False, .CreateNoWindow = True,
            .RedirectStandardOutput = True, .RedirectStandardError = True}
        Using proc As Process = Process.Start(psi)
            If proc Is Nothing Then Throw New Exception("tzutil.exe konnte nicht gestartet werden.")
            Dim output As String = proc.StandardOutput.ReadToEnd().Trim()
            Dim errorText As String = proc.StandardError.ReadToEnd().Trim()
            If Not proc.WaitForExit(5000) Then
                proc.Kill()
                Throw New Exception("Zeitzonenabfrage hat zu lange gedauert.")
            End If
            If proc.ExitCode <> 0 Then Throw New Exception("Zeitzonenabfrage fehlgeschlagen: " & errorText)
            Return output
        End Using
    End Function

    Private Shared Sub SetGermanTimeZone()
        Dim psi As New ProcessStartInfo("tzutil.exe", "/s """ & GermanZoneId & """") With {
            .UseShellExecute = False, .CreateNoWindow = True,
            .RedirectStandardOutput = True, .RedirectStandardError = True}
        Using proc As Process = Process.Start(psi)
            If proc Is Nothing Then Throw New Exception("tzutil.exe konnte nicht gestartet werden.")
            Dim output As String = proc.StandardOutput.ReadToEnd()
            Dim errorText As String = proc.StandardError.ReadToEnd()
            If Not proc.WaitForExit(5000) Then
                proc.Kill()
                Throw New Exception("Zeitzonenänderung hat zu lange gedauert.")
            End If
            If proc.ExitCode <> 0 Then
                Throw New Exception("Zeitzone konnte nicht geändert werden (Berechtigungen prüfen): " & errorText)
            End If
        End Using
        TimeZoneInfo.ClearCachedData()
    End Sub

    Private Shared Function GetOffset(server As String) As TimeSpan
        Dim ip As IPAddress = Nothing
        For Each address As IPAddress In Dns.GetHostAddresses(server)
            If address.AddressFamily = AddressFamily.InterNetwork Then
                ip = address
                Exit For
            End If
        Next
        If ip Is Nothing Then Throw New Exception("Keine IPv4-Adresse für NTP-Server gefunden.")
        Using udp As New UdpClient(AddressFamily.InterNetwork)
            udp.Client.ReceiveTimeout = 3500
            udp.Client.SendTimeout = 3500
            udp.Connect(New IPEndPoint(ip, 123))
            Dim request(47) As Byte
            request(0) = &H1B
            Dim t1 As DateTime = DateTime.UtcNow
            udp.Send(request, request.Length)
            Dim endpoint As New IPEndPoint(IPAddress.Any, 0)
            Dim reply As Byte() = udp.Receive(endpoint)
            Dim t4 As DateTime = DateTime.UtcNow
            If reply.Length < 48 Then Throw New Exception("Ungültige NTP-Antwort.")
            If (reply(0) And 7) <> 4 Then Throw New Exception("Keine NTP-Serverantwort.")
            If reply(1) = 0 OrElse reply(1) > 15 Then Throw New Exception("NTP-Server nicht synchronisiert.")
            Dim t2 As DateTime = ReadNtpTime(reply, 32)
            Dim t3 As DateTime = ReadNtpTime(reply, 40)
            Return TimeSpan.FromTicks(CLng(((t2 - t1).Ticks + (t3 - t4).Ticks) / 2))
        End Using
    End Function

    Private Shared Function ReadNtpTime(bytes As Byte(), start As Integer) As DateTime
        Dim sec As ULong = 0UL
        Dim frac As ULong = 0UL
        For i As Integer = 0 To 3
            sec = (sec << 8) Or CULng(bytes(start + i))
            frac = (frac << 8) Or CULng(bytes(start + i + 4))
        Next
        Return New DateTime(1900, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(CDbl(sec) + CDbl(frac) / 4294967296.0R)
    End Function
End Class
