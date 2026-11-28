Imports System
Imports System.IO
Imports System.Net.Mail
Imports System.Collections.Generic
Imports System.Text

Friend NotInheritable Class CameraAlarmMonitor
    Private Sub New()
    End Sub

    Private Shared activeSignature As String = ""
    Private Shared previous As Nullable(Of Boolean) = Nothing
    Private Shared observedIdent As String = Nothing
    Private Shared reportedIdent As String = Nothing
    Private Shared pendingIdent As String = Nothing
    Private Shared retryAfter As DateTime = DateTime.MinValue
    Private Shared lastFault As String = ""
    Private Shared identGraceDeadline As DateTime = DateTime.MinValue
    Private Shared identGraceActive As Boolean = False
    Private Shared ReadOnly statePath As String = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "camera_alarm.state")

    Public Shared Function Poll() As String
        Dim cfgPath As String = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "camera_alarm.config")
        If Not File.Exists(cfgPath) Then Return Nothing
        Dim cfg As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)
        Try
            For Each line As String In File.ReadAllLines(cfgPath)
                Dim pos As Integer = line.IndexOf("="c)
                If pos > 0 Then cfg(line.Substring(0, pos).Trim()) = line.Substring(pos + 1)
            Next
        Catch ex As Exception
            Return Fault("Kamera-Konfiguration: " & ex.Message)
        End Try
        If Not String.Equals(GetValue(cfg, "Enabled"), "True", StringComparison.OrdinalIgnoreCase) Then
            previous = Nothing
            activeSignature = ""
            pendingIdent = Nothing
            identGraceActive = False
            lastFault = ""
            Return Nothing
        End If
        Dim ams As String = GetValue(cfg, "AmsNetId")
        Dim port As Integer
        If Not Integer.TryParse(GetValue(cfg, "AdsPort"), port) OrElse port < 1 OrElse port > 65535 Then
            Return Fault("Kamera-Alarm: Ungueltiger ADS-Port.")
        End If
        Dim syms As String() = {GetValue(cfg, "Symbol1"), GetValue(cfg, "Symbol2"), GetValue(cfg, "Symbol3")}
        Dim signature As String = ams & ":" & port.ToString() & "|" & String.Join("|", syms)
        If signature <> activeSignature Then
            activeSignature = signature
            previous = Nothing
            observedIdent = Nothing
            reportedIdent = ReadLastReported(signature)
            pendingIdent = Nothing
            identGraceActive = False
            lastFault = ""
            Return "Kamera-Alarm aktiv: " & ams & ":" & port.ToString() & "; erster Messwert wird nur als Ausgangszustand gelesen."
        End If

        Dim snap As CameraSnapshot
        Try
            snap = CameraAdsConnection.ReadSnapshot(ams, port, syms)
        Catch ex As Exception
            previous = Nothing ' Verbindungsluecke ist keine nachgewiesene Abschaltung.
            pendingIdent = Nothing
            identGraceActive = False
            Return Fault("Kamera-ADS nicht erreichbar: " & ex.Message)
        End Try
        Dim notification As String = Nothing
        If lastFault <> "" Then
            notification = "Kamera-ADS wieder erreichbar: " & ams
            lastFault = ""
        End If
        ' Beim Produktwechsel hat die SPS Zeit, die Federlageerkennung wieder
        ' einzuschalten. Die Frist ist pro Anlage konfigurierbar (Standard 15 s).
        Dim graceSeconds As Integer = 15
        Dim configuredGrace As Integer
        If Integer.TryParse(GetValue(cfg, "IdentGraceSeconds"), configuredGrace) AndAlso
           configuredGrace >= 0 AndAlso configuredGrace <= 300 Then
            graceSeconds = configuredGrace
        End If

        If observedIdent Is Nothing Then
            observedIdent = snap.Federident
        ElseIf Not String.Equals(observedIdent, snap.Federident, StringComparison.Ordinal) Then
            observedIdent = snap.Federident
            reportedIdent = Nothing
            pendingIdent = Nothing
            retryAfter = DateTime.MinValue
            identGraceActive = Not String.IsNullOrWhiteSpace(observedIdent)
            identGraceDeadline = DateTime.UtcNow.AddSeconds(graceSeconds)
            notification = "Kamera: neuer Federident '" & DisplayIdent(observedIdent) &
                           "' - Einschaltfrist " & graceSeconds.ToString() & " Sekunden gestartet."
        End If

        Dim switchedOff As Boolean = previous.HasValue AndAlso previous.Value AndAlso Not snap.Federlage
        previous = snap.Federlage

        ' Während der Einschaltfrist wird keine Mail versendet. Nach Ablauf
        ' wird auch ein bereits vor dem Identwechsel bestehender AUS-Zustand
        ' erkannt (dafür ist keine neue TRUE->FALSE-Flanke erforderlich).
        If identGraceActive AndAlso DateTime.UtcNow >= identGraceDeadline Then
            identGraceActive = False
            If Not snap.Federlage AndAlso Not String.IsNullOrWhiteSpace(snap.Federident) AndAlso
               Not String.Equals(reportedIdent, snap.Federident, StringComparison.Ordinal) Then
                pendingIdent = snap.Federident
                retryAfter = DateTime.MinValue
            End If
        End If

        If switchedOff AndAlso Not identGraceActive AndAlso
           Not String.Equals(reportedIdent, snap.Federident, StringComparison.Ordinal) Then
            If String.IsNullOrWhiteSpace(snap.Federident) Then
                notification = "Kamera abgeschaltet, aber Federident leer: keine Alarm-Mail (Identifikation fehlt)."
            Else
                pendingIdent = snap.Federident
                retryAfter = DateTime.MinValue
            End If
        End If

        ' Bei Rueckkehr auf EIN ist ein noch nicht verschickter Alarm hinfaellig.
        If snap.Federlage Then pendingIdent = Nothing

        If Not identGraceActive AndAlso pendingIdent IsNot Nothing AndAlso
           String.Equals(pendingIdent, snap.Federident, StringComparison.Ordinal) AndAlso
           Not snap.Federlage AndAlso DateTime.UtcNow >= retryAfter Then
            Try
                SendAlarm(cfg, ams, snap)
                reportedIdent = pendingIdent
                PersistLastReported(signature, reportedIdent)
                pendingIdent = Nothing
                notification = "KAMERA-ALARM: Federlageerkennung abgeschaltet, Mail an Verteiler uebergeben. Federident: " & DisplayIdent(snap.Federident)
            Catch ex As Exception
                retryAfter = DateTime.UtcNow.AddSeconds(30)
                notification = "KAMERA-ALARM: Mailversand fehlgeschlagen, neuer Versuch in 30 Sekunden: " & ex.Message
            End Try
        End If
        Return notification
    End Function

    Private Shared Function Fault(message As String) As String
        If message = lastFault Then Return Nothing
        lastFault = message
        Return message
    End Function

    Private Shared Function DisplayIdent(value As String) As String
        Return If(String.IsNullOrWhiteSpace(value), "(leer)", value)
    End Function

    Private Shared Function GetValue(cfg As Dictionary(Of String, String), key As String) As String
        Dim value As String = Nothing
        If cfg.TryGetValue(key, value) Then Return value.Trim()
        Return ""
    End Function

    Private Shared Sub SendAlarm(cfg As Dictionary(Of String, String), ams As String, snap As CameraSnapshot)
        Dim server As String = GetValue(cfg, "SmtpServer")
        Dim sender As String = GetValue(cfg, "Sender")
        Dim recipients As String = GetValue(cfg, "Recipients")
        Dim port As Integer
        If server = "" OrElse sender = "" OrElse recipients = "" OrElse Not Integer.TryParse(GetValue(cfg, "SmtpPort"), port) Then
            Throw New InvalidOperationException("SMTP-Server, Port, Absender oder Verteiler fehlen.")
        End If
        Dim eventTime As DateTime = DateTime.Now
        Using mail As New MailMessage()
            mail.From = New MailAddress(sender)
            For Each rawAddress As String In recipients.Split(New Char() {";"c, ","c}, StringSplitOptions.RemoveEmptyEntries)
                mail.To.Add(New MailAddress(rawAddress.Trim()))
            Next
            If mail.To.Count = 0 Then Throw New InvalidOperationException("Kein Alarm-Empfaenger eingetragen.")
            mail.Subject = "Kamera-Alarm | Federlageerkennung deaktiviert"
            mail.IsBodyHtml = True
            mail.BodyEncoding = Encoding.UTF8
            mail.SubjectEncoding = Encoding.UTF8
            mail.Body = BuildAlarmHtml(snap, eventTime)
            Using smtp As New SmtpClient(server, port)
                smtp.EnableSsl = False ' entspricht der separaten Kamera-Testmail
                smtp.UseDefaultCredentials = False
                smtp.Timeout = 15000
                smtp.Send(mail)
            End Using
        End Using
    End Sub

    Private Shared Function BuildAlarmHtml(snap As CameraSnapshot, eventTime As DateTime) As String
        Dim ident As String = System.Net.WebUtility.HtmlEncode(DisplayIdent(snap.Federident))
        Dim zeit As String = eventTime.ToString("dd.MM.yyyy '·' HH:mm:ss")
        Dim zwStatus As String = If(snap.ZwangsverkettungAus, "AUS", "EIN")
        Dim zwValue As String = If(snap.ZwangsverkettungAus, "TRUE", "FALSE")
        Return "<html><body style='margin:0;padding:0;background:#f4f6f8;font-family:Segoe UI,Arial,sans-serif;color:#1f2937;'>" &
               "<div style='max-width:760px;margin:0 auto;padding:24px;'>" &
               "<div style='background:#1f2937;color:#ffffff;border-radius:14px 14px 0 0;padding:20px 28px;'>" &
               "<div style='font-size:12px;letter-spacing:1.4px;text-transform:uppercase;opacity:0.85;'>Kameraüberwachung</div>" &
               "<div style='font-size:30px;font-weight:700;margin-top:6px;'>Alarmmeldung</div>" &
               "</div>" &
               "<div style='background:#ffffff;border:1px solid #d9e0e7;border-top:none;border-radius:0 0 14px 14px;padding:28px;'>" &
               "<div style='display:inline-block;background:#fff4e5;color:#9a3412;border:1px solid #fdba74;border-radius:999px;padding:6px 12px;font-size:12px;font-weight:700;letter-spacing:0.5px;text-transform:uppercase;'>Alarm · Federlagekontrolle</div>" &
               "<h1 style='margin:18px 0 10px 0;font-size:28px;line-height:1.2;color:#b91c1c;'>Federlageerkennung deaktiviert</h1>" &
               "<p style='margin:0 0 22px 0;font-size:15px;line-height:1.6;color:#475467;'>Die automatische Federlageerkennung wurde ausgeschaltet. Eine Überwachung der korrekten Federlage ist derzeit nicht gewährleistet.</p>" &
               "<div style='background:#f8fafc;border:1px solid #e2e8f0;border-radius:12px;padding:20px;margin-bottom:18px;'>" &
               "<div style='font-size:18px;font-weight:700;color:#111827;margin-bottom:16px;'>Aktueller Anlagenstatus</div>" &
               "<table role='presentation' style='width:100%;border-collapse:collapse;'>" &
               "<tr>" &
               "<td style='width:50%;vertical-align:top;padding:0 10px 0 0;'>" &
               "<div style='font-size:13px;color:#6b7280;text-transform:uppercase;letter-spacing:0.5px;'>Federlageerkennung</div>" &
               "<div style='margin-top:8px;font-size:26px;font-weight:700;color:#b91c1c;'>AUS</div>" &
               "<div style='margin-top:4px;font-size:13px;color:#6b7280;'>SPS-Wert: FALSE</div>" &
               "</td>" &
               "<td style='width:50%;vertical-align:top;padding:0 0 0 10px;'>" &
               "<div style='font-size:13px;color:#6b7280;text-transform:uppercase;letter-spacing:0.5px;'>Zwangsverkettung</div>" &
               "<div style='margin-top:8px;font-size:26px;font-weight:700;color:" & If(snap.ZwangsverkettungAus, "#b91c1c", "#166534") & ";'>" & zwStatus & "</div>" &
               "<div style='margin-top:4px;font-size:13px;color:#6b7280;'>SPS-Wert: " & zwValue & "</div>" &
               "</td>" &
               "</tr>" &
               "</table>" &
               "</div>" &
               "<div style='background:#ffffff;border:1px solid #e5e7eb;border-radius:12px;padding:18px 20px;margin-bottom:18px;'>" &
               "<div style='font-size:18px;font-weight:700;color:#111827;margin-bottom:12px;'>Produktionsinformationen</div>" &
               "<table role='presentation' style='width:100%;border-collapse:collapse;'>" &
               "<tr><td style='padding:8px 0;font-size:14px;color:#6b7280;width:220px;'>Federident</td><td style='padding:8px 0;font-size:15px;font-weight:600;color:#111827;'>" & ident & "</td></tr>" &
               "<tr><td style='padding:8px 0;font-size:14px;color:#6b7280;'>Ereignis</td><td style='padding:8px 0;font-size:15px;font-weight:600;color:#111827;'>Deaktivierung erkannt</td></tr>" &
               "<tr><td style='padding:8px 0;font-size:14px;color:#6b7280;'>Zeitpunkt</td><td style='padding:8px 0;font-size:15px;font-weight:600;color:#111827;'>" & zeit & "</td></tr>" &
               "</table>" &
               "</div>" &
               "<div style='background:#f8fafc;border-left:4px solid #1d4ed8;border-radius:10px;padding:16px 18px;'>" &
               "<div style='font-size:14px;font-weight:700;color:#1e3a8a;margin-bottom:6px;'>Hinweis zur Anlagenüberwachung</div>" &
               "<div style='font-size:14px;line-height:1.6;color:#475467;'>Bitte den Zustand der Federlageerkennung an der Anlage kontrollieren und die erforderlichen Maßnahmen einleiten.</div>" &
               "</div>" &
               "<div style='margin-top:22px;font-size:12px;letter-spacing:1px;text-transform:uppercase;color:#98a2b3;'>Automatische Systemmeldung</div>" &
               "<div style='margin-top:4px;font-size:13px;color:#6b7280;'>Kameraüberwachung · Diese Nachricht wurde automatisch erstellt.</div>" &
               "</div></div></body></html>"
    End Function

    Private Shared Function BuildAlarmText(snap As CameraSnapshot, eventTime As DateTime) As String
        Dim zwStatus As String = If(snap.ZwangsverkettungAus, "AUS", "EIN")
        Dim zwValue As String = If(snap.ZwangsverkettungAus, "TRUE", "FALSE")
        Dim sb As New StringBuilder()
        sb.AppendLine("Kameraüberwachung – Alarmmeldung")
        sb.AppendLine()
        sb.AppendLine("Federlageerkennung deaktiviert")
        sb.AppendLine("Die automatische Federlageerkennung wurde ausgeschaltet. Eine Überwachung der korrekten Federlage ist derzeit nicht gewährleistet.")
        sb.AppendLine()
        sb.AppendLine("Aktueller Anlagenstatus")
        sb.AppendLine("- Federlageerkennung: AUS (SPS-Wert: FALSE)")
        sb.AppendLine("- Zwangsverkettung: " & zwStatus & " (SPS-Wert: " & zwValue & ")")
        sb.AppendLine()
        sb.AppendLine("Produktionsinformationen")
        sb.AppendLine("- Federident: " & DisplayIdent(snap.Federident))
        sb.AppendLine("- Ereignis: Deaktivierung erkannt")
        sb.AppendLine("- Zeitpunkt: " & eventTime.ToString("dd.MM.yyyy HH:mm:ss"))
        sb.AppendLine()
        sb.AppendLine("Hinweis zur Anlagenüberwachung")
        sb.AppendLine("Bitte den Zustand der Federlageerkennung an der Anlage kontrollieren und die erforderlichen Maßnahmen einleiten.")
        sb.AppendLine()
        sb.AppendLine("Kameraüberwachung · Diese Nachricht wurde automatisch erstellt.")
        Return sb.ToString()
    End Function

    Private Shared Function ReadLastReported(signature As String) As String
        Try
            If Not File.Exists(statePath) Then Return Nothing
            Dim lines As String() = File.ReadAllLines(statePath)
            If lines.Length <> 2 Then Return Nothing
            If Encoding.UTF8.GetString(Convert.FromBase64String(lines(0))) <> signature Then Return Nothing
            Return Encoding.UTF8.GetString(Convert.FromBase64String(lines(1)))
        Catch
            Return Nothing
        End Try
    End Function

    Private Shared Sub PersistLastReported(signature As String, ident As String)
        Try
            File.WriteAllLines(statePath, New String() {
                Convert.ToBase64String(Encoding.UTF8.GetBytes(signature)),
                Convert.ToBase64String(Encoding.UTF8.GetBytes(ident))
            })
        Catch
            ' SMTP war erfolgreich; unmoegliche Speicherung darf keine zweite Mail ausloesen.
        End Try
    End Sub
End Class
