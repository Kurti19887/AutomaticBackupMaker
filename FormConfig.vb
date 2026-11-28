Imports System.IO
Imports System.Linq
Imports System.Net.Mail
Imports System.Net.NetworkInformation
Imports System.Text
Imports Microsoft.Win32

Public Class Configuration

    Public Event PasswordProtectionChanged(enabled As Boolean)

    Private configurationInitialized As Boolean = False


    Public ZipCount As Integer
    Public CopyCount As Integer
    Public WatchCount As Integer

    Public ZipErrorCount As Integer
    Public CopyErrorCount As Integer
    Public WatchErrorCount As Integer


    ' NTP-Einstellungen werden auf einer eigenen Registerkarte erzeugt.
    Private ntpTab As TabPage
    Private ntpServerBox As TextBox
    Private ntpModeBox As ComboBox
    Private ntpTestButton As Button
    Private ntpResultLabel As Label

    Private Sub InitNtpTab()
        ntpTab = New TabPage("Time / NTP")
        Dim info As New Label With {.Text = "NTP-Zeitserver (UDP Port 123):", .Location = New Point(12, 16), .AutoSize = True}
        ntpServerBox = New TextBox With {.Location = New Point(12, 39), .Size = New Size(267, 22), .Text = "time.windows.com"}
        Dim modeLabel As New Label With {.Text = "Betriebsart:", .Location = New Point(12, 70), .AutoSize = True}
        ntpModeBox = New ComboBox With {.Location = New Point(12, 91), .Size = New Size(267, 22), .DropDownStyle = ComboBoxStyle.DropDownList}
        ntpModeBox.Items.AddRange(New Object() {"Nur prüfen (Standard)", "Automatisch korrigieren"})
        ntpModeBox.SelectedIndex = 0
        ntpTestButton = New Button With {.Text = "Jetzt prüfen", .Location = New Point(12, 122), .Size = New Size(125, 29)}
        AddHandler ntpTestButton.Click, AddressOf NtpTestClick
        ntpResultLabel = New Label With {.Text = "Prüfung gegen deutsche Zeit (Berlin), inkl. Sommerzeit.", .Location = New Point(12, 157), .Size = New Size(273, 50)}
        ntpTab.Controls.AddRange(New Control() {info, ntpServerBox, modeLabel, ntpModeBox, ntpTestButton, ntpResultLabel})
        TabControlConfig.TabPages.Add(ntpTab)
    End Sub

    Private Async Sub NtpTestClick(sender As Object, e As EventArgs)
        ntpTestButton.Enabled = False
        ntpResultLabel.Text = "NTP-Abfrage läuft ..."
        Try
            Dim server As String = ntpServerBox.Text.Trim()
            Dim correct As Boolean = (ntpModeBox.SelectedIndex = 1)
            Dim result = Await System.Threading.Tasks.Task.Run(Function() NtpClockService.Check(server, correct))
            ntpResultLabel.Text = result
            WriteLog("NTP manuell: " & result.Replace(Environment.NewLine, " "))
        Catch ex As Exception
            ntpResultLabel.Text = "NTP-Fehler: " & ex.Message
            WriteLog("NTP-Fehler: " & ex.Message)
        Finally
            ntpTestButton.Enabled = True
        End Try
    End Sub

    ' Unabhaengige Einstellungen fuer die zukuenftige TwinCAT-2-Kameraueberwachung.
    ' Die ADS-Ueberwachung laeuft im Hauptprogramm nach Aktivierung im Hintergrund.
    Private cameraTab As TabPage
    Private cameraEnabled As CheckBox
    Private cameraAms As TextBox
    Private cameraPort As NumericUpDown
    Private cameraIdentGrace As NumericUpDown
    Private cameraSymbols As TextBox()
    Private cameraSmtp As TextBox
    Private cameraSmtpPort As NumericUpDown
    Private cameraSender As TextBox
    Private cameraRecipients As TextBox
    Private cameraRecipientTip As ToolTip
    Private dailyMailRecipientsBox As TextBox
    Private dailyMailRecipientsLabel As Label
    Private cameraTabAdvancedAccess As Boolean = False
    Private cameraTest As Button
    Private cameraAdsTest As Button
    Private cameraAdsResults As TextBox
    Private cameraStatus As Label
    Private cameraAdsPanel As Panel
    Private cameraSymbolsPanel As Panel
    Private cameraMailPanel As Panel
    Private cameraAdsHeader As Label
    Private cameraSymbolsHeader As Label
    Private cameraMailHeader As Label

    Private Sub InitDailyMailRecipientEditor()
        If dailyMailRecipientsBox IsNot Nothing Then Return

        ' Die alten fuenf Felder bleiben fuer Rueckwaertskompatibilitaet im Formular,
        ' werden aber durch ein gemeinsames Semikolon-Feld ersetzt.
        For Each legacyControl As Control In New Control() {TextBoxMail1, TextBoxMail2, TextBoxMail3, TextBoxMail4, TextBoxMail5,
                                                           LabelMail1, LabelMail2, LabelMail3, LabelMail4, LabelMail5}
            legacyControl.Visible = False
        Next

        dailyMailRecipientsLabel = New Label With {
            .Name = "LabelMailRecipients",
            .Text = "Mail-Verteiler (mit ; trennen):",
            .AutoSize = False,
            .TextAlign = ContentAlignment.MiddleLeft
        }
        dailyMailRecipientsBox = New TextBox With {
            .Name = "TextBoxMailRecipients",
            .Multiline = False,
            .ScrollBars = ScrollBars.None,
            .MaxLength = 4000,
            .BorderStyle = BorderStyle.FixedSingle
        }
        TabPageEmail.Controls.Add(dailyMailRecipientsLabel)
        TabPageEmail.Controls.Add(dailyMailRecipientsBox)
    End Sub

    Public Sub SetCameraTabAdvancedAccess(enabled As Boolean)
        cameraTabAdvancedAccess = enabled
        ApplyCameraTabVisibility()
    End Sub

    Private Sub ApplyCameraTabVisibility()
        If cameraTab Is Nothing OrElse TabControlConfig Is Nothing Then Return

        Dim isPresent As Boolean = TabControlConfig.TabPages.Contains(cameraTab)
        If cameraTabAdvancedAccess Then
            If Not isPresent Then TabControlConfig.TabPages.Add(cameraTab)
            StyleConfigurationControls(cameraTab)
        ElseIf isPresent Then
            If TabControlConfig.SelectedTab Is cameraTab Then TabControlConfig.SelectedTab = TabPageProgram
            TabControlConfig.TabPages.Remove(cameraTab)
        End If
        TabControlConfig.PerformLayout()
    End Sub

    Private Sub InitCameraTab()
        cameraTab = New TabPage("TwinCAT / Kamera") With {.AutoScroll = False}
        Dim y As Integer = 12
        cameraEnabled = New CheckBox With {.Text = "Kamera-Alarm aktivieren"}
        cameraEnabled.SetBounds(12, y, 380, 24)
        cameraTab.Controls.Add(cameraEnabled)
        y += 34
        AddCameraLabel("AMS Net ID:", 12, y)
        cameraAms = New TextBox()
        cameraAms.SetBounds(132, y - 3, 220, 23)
        cameraTab.Controls.Add(cameraAms)
        y += 30
        AddCameraLabel("ADS Port:", 12, y)
        cameraPort = New NumericUpDown With {.Minimum = 1, .Maximum = 65535, .Value = 801}
        cameraPort.SetBounds(132, y - 3, 100, 23)
        cameraTab.Controls.Add(cameraPort)
        y += 34
        AddCameraLabel("SPS-Symbole (BOOL / STRING[256]):", 12, y)
        y += 24
        ReDim cameraSymbols(3)
        Dim symbolNames As String() = {
            ".TP_WS_Kamera_Federlageerkennung_SimonIBV",
            ".TP_WS_Kamer_SimonIBV_Zwangsverkettung_Aus",
            ".TP_IW_Federidentbezeichnung_vom_PC_String",
            ""
        }
        Dim symbolLabels As String() = {
            "Federlage (BOOL):",
            "Zwangsverk. (BOOL):",
            "Federident (STRING):",
            "Reserve:"
        }
        Dim symbolHelp As New ToolTip()
        For i As Integer = 0 To 3
            AddCameraLabel(symbolLabels(i), 12, y + 4)
            cameraSymbols(i) = New TextBox With {.Text = symbolNames(i)}
            cameraSymbols(i).SetBounds(142, y, 218, 23)
            cameraTab.Controls.Add(cameraSymbols(i))
            If i < 3 Then symbolHelp.SetToolTip(cameraSymbols(i), "SPS-Symbol: " & symbolNames(i) & vbCrLf & "Bei Bedarf mit dem vollständigen TwinCAT-Symbolpfad ergänzen.")
            y += 30
        Next
        cameraAdsTest = New Button With {.Text = "ADS testen"}
        cameraAdsTest.SetBounds(12, y + 3, 278, 30)
        cameraAdsTest.AccessibleDescription = "ADS-Verbindung und alle drei SPS-Variablen testen"
        AddHandler cameraAdsTest.Click, AddressOf CameraAdsTestClick
        cameraTab.Controls.Add(cameraAdsTest)
        y += 38
        cameraAdsResults = New TextBox With {.Multiline = False, .ReadOnly = True, .ScrollBars = ScrollBars.None, .WordWrap = False}
        cameraAdsResults.SetBounds(12, y, 350, 24)
        cameraAdsResults.Text = "Nicht getestet"
        Dim cameraAdsResultTip As New ToolTip()
        cameraAdsResults.Tag = cameraAdsResultTip
        cameraAdsResultTip.SetToolTip(cameraAdsResults, "ADS-Verbindungstest wurde noch nicht ausgeführt.")
        cameraTab.Controls.Add(cameraAdsResults)
        y += 124
        AddCameraLabel("Einschaltfrist nach Identwechsel (Sek.):", 12, y)
        y += 24
        cameraIdentGrace = New NumericUpDown With {.Minimum = 0, .Maximum = 300, .Value = 15}
        cameraIdentGrace.SetBounds(132, y, 100, 23)
        cameraTab.Controls.Add(cameraIdentGrace)
        y += 32
        AddCameraLabel("Alarm nur bei Abschaltung der Federlageerkennung.", 12, y)
        y += 24
        y += 6
        AddCameraLabel("Eigene Alarm-E-Mail-Konfiguration", 12, y)
        y += 29
        AddCameraLabel("SMTP-Server:", 12, y)
        cameraSmtp = New TextBox()
        cameraSmtp.SetBounds(132, y - 3, 220, 23)
        cameraTab.Controls.Add(cameraSmtp)
        y += 30
        AddCameraLabel("SMTP-Port:", 12, y)
        cameraSmtpPort = New NumericUpDown With {.Minimum = 1, .Maximum = 65535, .Value = 25}
        cameraSmtpPort.SetBounds(132, y - 3, 100, 23)
        cameraTab.Controls.Add(cameraSmtpPort)
        y += 30
        AddCameraLabel("Absender:", 12, y)
        cameraSender = New TextBox With {.Text = "noreply@beispiel.de"}
        cameraSender.SetBounds(132, y - 3, 220, 23)
        cameraTab.Controls.Add(cameraSender)
        y += 30
        AddCameraLabel("Mail-Verteiler:", 12, y)
        cameraRecipients = New TextBox With {.Multiline = False, .ScrollBars = ScrollBars.None, .MaxLength = 2000}
        cameraRecipients.SetBounds(132, y - 3, 220, 23)
        cameraTab.Controls.Add(cameraRecipients)
        cameraRecipientTip = New ToolTip()
        cameraRecipientTip.SetToolTip(cameraRecipients, "Mehrere Empfänger bitte mit Semikolon trennen, z. B. name1@firma.de;name2@firma.de")
        y += 30
        AddCameraLabel("Mehrere Empfänger mit ; trennen", 132, y)
        y += 24
        cameraTest = New Button With {.Text = "Alarm-Testmail senden"}
        cameraTest.SetBounds(132, y, 180, 27)
        AddHandler cameraTest.Click, AddressOf CameraTestClick
        cameraTab.Controls.Add(cameraTest)
        y += 33
        cameraStatus = New Label With {.Text = "Alarm nach Aktivierung und Speichern im Hintergrund aktiv.", .AutoSize = False}
        cameraStatus.SetBounds(12, y, 360, 48)
        cameraTab.Controls.Add(cameraStatus)

        ' Drei ruhige, klar getrennte Bereiche statt dicht gedrängter Einzelfelder.
        cameraAdsPanel = New Panel With {.Name = "CameraAdsPanel", .BackColor = Color.White, .BorderStyle = BorderStyle.FixedSingle}
        cameraSymbolsPanel = New Panel With {.Name = "CameraSymbolsPanel", .BackColor = Color.White, .BorderStyle = BorderStyle.FixedSingle}
        cameraMailPanel = New Panel With {.Name = "CameraMailPanel", .BackColor = Color.White, .BorderStyle = BorderStyle.FixedSingle}
        cameraTab.Controls.Add(cameraAdsPanel)
        cameraTab.Controls.Add(cameraSymbolsPanel)
        cameraTab.Controls.Add(cameraMailPanel)
        cameraAdsPanel.SendToBack()
        cameraSymbolsPanel.SendToBack()
        cameraMailPanel.SendToBack()

        cameraAdsHeader = New Label With {.Name = "CameraAdsHeader", .Text = "ADS-VERBINDUNG", .TextAlign = ContentAlignment.MiddleLeft, .AutoSize = False}
        cameraSymbolsHeader = New Label With {.Name = "CameraSymbolsHeader", .Text = "SPS-SYMBOLE", .TextAlign = ContentAlignment.MiddleLeft, .AutoSize = False}
        cameraMailHeader = New Label With {.Name = "CameraMailHeader", .Text = "ALARM-E-MAIL", .TextAlign = ContentAlignment.MiddleLeft, .AutoSize = False}
        cameraTab.Controls.Add(cameraAdsHeader)
        cameraTab.Controls.Add(cameraSymbolsHeader)
        cameraTab.Controls.Add(cameraMailHeader)
        TabControlConfig.TabPages.Add(cameraTab)
    End Sub

    Private Async Sub CameraAdsTestClick(sender As Object, e As EventArgs)
        cameraAdsTest.Enabled = False
        cameraAdsResults.Text = "ADS-Verbindung wird geprüft ..."
        Try
            Dim ams As String = cameraAms.Text.Trim()
            Dim port As Integer = CInt(cameraPort.Value)
            Dim symbols(2) As String
            For i As Integer = 0 To 2
                symbols(i) = cameraSymbols(i).Text.Trim()
            Next
            Dim report As String = Await System.Threading.Tasks.Task.Run(Function() CameraAdsConnection.TestConnection(ams, port, symbols))
            Dim reportLines As String() = report.Split(New String() {vbCrLf, vbLf}, StringSplitOptions.RemoveEmptyEntries)
            Dim resultLine As String = reportLines.LastOrDefault(Function(line) line.Trim().StartsWith("Ergebnis:", StringComparison.OrdinalIgnoreCase))
            If String.IsNullOrWhiteSpace(resultLine) Then
                resultLine = If(report.IndexOf("ADS-Verbindung: OK", StringComparison.OrdinalIgnoreCase) >= 0,
                                "ADS verbunden - Variablenprüfung fehlerhaft (Details im Tooltip)",
                                "ADS-Test fehlgeschlagen (Details im Tooltip)")
            End If
            If report.IndexOf("3/3 Variablen gelesen (OK)", StringComparison.OrdinalIgnoreCase) >= 0 Then
                cameraAdsResults.Text = "3/3 Variablen OK"
            ElseIf report.IndexOf("ADS-Verbindung: OK", StringComparison.OrdinalIgnoreCase) >= 0 Then
                cameraAdsResults.Text = "ADS OK · Variablen prüfen"
            Else
                cameraAdsResults.Text = "Prüfung fehlgeschlagen"
            End If
            Dim resultTip As ToolTip = TryCast(cameraAdsResults.Tag, ToolTip)
            If resultTip IsNot Nothing Then resultTip.SetToolTip(cameraAdsResults, report)
            WriteLog("ADS-Kameratest: " & report.Replace(vbCrLf, " | "))
        Catch ex As Exception
            cameraAdsResults.Text = "ADS-Testfehler (Details im Tooltip)"
            Dim resultTip As ToolTip = TryCast(cameraAdsResults.Tag, ToolTip)
            If resultTip IsNot Nothing Then resultTip.SetToolTip(cameraAdsResults, ex.Message)
        Finally
            cameraAdsTest.Enabled = True
        End Try
    End Sub

    Private Sub AddCameraLabel(caption As String, x As Integer, y As Integer)
        Dim lbl As New Label With {.Text = caption, .AutoSize = True, .Location = New Point(x, y)}
        cameraTab.Controls.Add(lbl)
    End Sub

    Private Function CameraSettingsPath() As String
        Return Path.Combine(Application.StartupPath, "camera_alarm.config")
    End Function

    Private Sub LoadCameraSettings()
        Dim path As String = CameraSettingsPath()
        If Not File.Exists(path) Then Return
        Try
            Dim settings As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)
            For Each line As String In File.ReadAllLines(path)
                Dim pos As Integer = line.IndexOf("="c)
                If pos > 0 Then settings(line.Substring(0, pos).Trim()) = line.Substring(pos + 1)
            Next
            Dim value As String = Nothing
            If settings.TryGetValue("Enabled", value) Then cameraEnabled.Checked = String.Equals(value, "True", StringComparison.OrdinalIgnoreCase)
            If settings.TryGetValue("AmsNetId", value) Then cameraAms.Text = value
            Dim port As Integer
            If settings.TryGetValue("AdsPort", value) AndAlso Integer.TryParse(value, port) AndAlso port >= 1 AndAlso port <= 65535 Then cameraPort.Value = port
            Dim grace As Integer
            If settings.TryGetValue("IdentGraceSeconds", value) AndAlso Integer.TryParse(value, grace) AndAlso grace >= 0 AndAlso grace <= 300 Then cameraIdentGrace.Value = grace
            For i As Integer = 0 To 3
                If settings.TryGetValue("Symbol" & (i + 1).ToString(), value) Then
                    ' Aeltere Konfigurationen enthalten fuer bisher nicht genutzte Felder
                    ' ggf. leere Eintraege. Die neuen Standard-Symbole erhalten.
                    If Not String.IsNullOrWhiteSpace(value) Then cameraSymbols(i).Text = value
                End If
            Next
            If settings.TryGetValue("SmtpServer", value) Then cameraSmtp.Text = value
            If settings.TryGetValue("SmtpPort", value) AndAlso Integer.TryParse(value, port) AndAlso port >= 1 AndAlso port <= 65535 Then cameraSmtpPort.Value = port
            If settings.TryGetValue("Sender", value) Then cameraSender.Text = value
            If settings.TryGetValue("Recipients", value) Then cameraRecipients.Text = value.Replace(vbCr, "").Replace(vbLf, ";")
        Catch ex As Exception
            cameraStatus.Text = "Konfiguration konnte nicht gelesen werden: " & ex.Message
        End Try
    End Sub

    Private Sub SaveCameraSettings()
        Dim recipients As String = String.Join(";", CameraRecipientList())
        Dim lines As New List(Of String) From {
            "Enabled=" & cameraEnabled.Checked.ToString(),
            "AmsNetId=" & cameraAms.Text.Trim(),
            "AdsPort=" & CInt(cameraPort.Value).ToString(),
            "IdentGraceSeconds=" & CInt(cameraIdentGrace.Value).ToString()
        }
        For i As Integer = 0 To 3
            lines.Add("Symbol" & (i + 1).ToString() & "=" & cameraSymbols(i).Text.Trim())
        Next
        lines.Add("SmtpServer=" & cameraSmtp.Text.Trim())
        lines.Add("SmtpPort=" & CInt(cameraSmtpPort.Value).ToString())
        lines.Add("Sender=" & cameraSender.Text.Trim())
        lines.Add("Recipients=" & recipients)
        File.WriteAllLines(CameraSettingsPath(), lines)
    End Sub

    Private Function CameraRecipientList() As List(Of String)
        Dim result As New List(Of String)
        For Each address As String In cameraRecipients.Text.Split(New String() {";", ",", vbCr, vbLf}, StringSplitOptions.RemoveEmptyEntries)
            Dim cleaned As String = address.Trim()
            If cleaned <> "" AndAlso Not result.Contains(cleaned) Then result.Add(cleaned)
        Next
        Return result
    End Function

    Private Async Sub CameraTestClick(sender As Object, e As EventArgs)
        cameraTest.Enabled = False
        cameraStatus.Text = "Sende Testmail ..."
        Try
            Dim server As String = cameraSmtp.Text.Trim()
            Dim port As Integer = CInt(cameraSmtpPort.Value)
            Dim senderAddress As String = cameraSender.Text.Trim()
            Dim recipients As List(Of String) = CameraRecipientList()
            If server = "" OrElse recipients.Count = 0 Then Throw New InvalidOperationException("SMTP-Server und mindestens einen Empfänger eintragen.")
            Dim fromAddress As New MailAddress(senderAddress)
            Await System.Threading.Tasks.Task.Run(Sub()
                Using mail As New MailMessage()
                    mail.From = fromAddress
                    For Each recipient As String In recipients
                        mail.To.Add(New MailAddress(recipient))
                    Next
                    Dim testTime As DateTime = DateTime.Now
                    mail.Subject = "Kamera-Alarm TEST | Funktionsprüfung"
                    mail.IsBodyHtml = True
                    mail.BodyEncoding = Encoding.UTF8
                    mail.SubjectEncoding = Encoding.UTF8
                    mail.Body = BuildCameraTestMailHtml(testTime)
                    Using smtp As New SmtpClient(server, port)
                        smtp.EnableSsl = False
                        smtp.UseDefaultCredentials = False
                        smtp.Timeout = 15000
                        smtp.Send(mail)
                    End Using
                End Using
            End Sub)
            cameraStatus.Text = "Testmail an " & recipients.Count.ToString() & " Empfänger an SMTP übergeben."
        Catch ex As Exception
            cameraStatus.Text = "Testmail-Fehler: " & ex.Message
        Finally
            cameraTest.Enabled = True
        End Try
    End Sub

    Private Function BuildCameraTestMailHtml(testTime As DateTime) As String
        Dim zeit As String = testTime.ToString("dd.MM.yyyy '·' HH:mm:ss")
        Return "<html><body style='margin:0;padding:0;background:#f4f6f8;font-family:Segoe UI,Arial,sans-serif;color:#1f2937;'>" &
               "<div style='max-width:760px;margin:0 auto;padding:24px;'>" &
               "<div style='background:#1f2937;color:#ffffff;border-radius:14px 14px 0 0;padding:20px 28px;'>" &
               "<div style='font-size:12px;letter-spacing:1.4px;text-transform:uppercase;opacity:0.85;'>Kameraüberwachung</div>" &
               "<div style='font-size:30px;font-weight:700;margin-top:6px;'>Funktionsprüfung</div>" &
               "</div>" &
               "<div style='background:#ffffff;border:1px solid #d9e0e7;border-top:none;border-radius:0 0 14px 14px;padding:28px;'>" &
               "<div style='display:inline-block;background:#eff6ff;color:#1d4ed8;border:1px solid #93c5fd;border-radius:999px;padding:6px 12px;font-size:12px;font-weight:700;letter-spacing:0.5px;text-transform:uppercase;'>Testnachricht</div>" &
               "<h1 style='margin:18px 0 10px 0;font-size:28px;line-height:1.2;color:#111827;'>Kamera-Alarm Test erfolgreich ausgelöst</h1>" &
               "<p style='margin:0 0 22px 0;font-size:15px;line-height:1.6;color:#475467;'>Dies ist eine Testnachricht für die Kameraüberwachung. Es wurde kein realer Kamera-Alarm ausgelöst.</p>" &
               "<div style='background:#f8fafc;border:1px solid #e2e8f0;border-radius:12px;padding:18px 20px;margin-bottom:18px;'>" &
               "<div style='font-size:18px;font-weight:700;color:#111827;margin-bottom:12px;'>Ereignisdetails</div>" &
               "<table role='presentation' style='width:100%;border-collapse:collapse;'>" &
               "<tr><td style='padding:8px 0;font-size:14px;color:#6b7280;width:220px;'>Ereignis</td><td style='padding:8px 0;font-size:15px;font-weight:600;color:#111827;'>Alarm-Testmail</td></tr>" &
               "<tr><td style='padding:8px 0;font-size:14px;color:#6b7280;'>Zeitpunkt</td><td style='padding:8px 0;font-size:15px;font-weight:600;color:#111827;'>" & zeit & "</td></tr>" &
               "<tr><td style='padding:8px 0;font-size:14px;color:#6b7280;'>Status</td><td style='padding:8px 0;font-size:15px;font-weight:600;color:#166534;'>Kein aktiver Alarm</td></tr>" &
               "</table>" &
               "</div>" &
               "<div style='background:#f8fafc;border-left:4px solid #1d4ed8;border-radius:10px;padding:16px 18px;'>" &
               "<div style='font-size:14px;font-weight:700;color:#1e3a8a;margin-bottom:6px;'>Hinweis</div>" &
               "<div style='font-size:14px;line-height:1.6;color:#475467;'>Diese Nachricht dient ausschließlich zur Prüfung des E-Mail-Versands der Kameraüberwachung.</div>" &
               "</div>" &
               "<div style='margin-top:22px;font-size:12px;letter-spacing:1px;text-transform:uppercase;color:#98a2b3;'>Automatische Systemmeldung</div>" &
               "<div style='margin-top:4px;font-size:13px;color:#6b7280;'>Kameraüberwachung · Diese Nachricht wurde automatisch erstellt.</div>" &
               "</div></div></body></html>"
    End Function

    Private Function BuildCameraTestMailText(testTime As DateTime) As String
        Dim sb As New StringBuilder()
        sb.AppendLine("Kameraüberwachung – Funktionsprüfung")
        sb.AppendLine()
        sb.AppendLine("Dies ist eine Testnachricht für die Kameraüberwachung.")
        sb.AppendLine("Es wurde kein realer Kamera-Alarm ausgelöst.")
        sb.AppendLine()
        sb.AppendLine("Ereignisdetails")
        sb.AppendLine("- Ereignis: Alarm-Testmail")
        sb.AppendLine("- Zeitpunkt: " & testTime.ToString("dd.MM.yyyy HH:mm:ss"))
        sb.AppendLine("- Status: Kein aktiver Alarm")
        sb.AppendLine()
        sb.AppendLine("Diese Nachricht dient ausschließlich zur Prüfung des E-Mail-Versands der Kameraüberwachung.")
        sb.AppendLine()
        sb.AppendLine("Kameraüberwachung · Diese Nachricht wurde automatisch erstellt.")
        Return sb.ToString()
    End Function

    Private Sub Configuration_Load(sender As Object, e As EventArgs) Handles MyBase.Load
        PrepareForFirstDisplay()
    End Sub

    ' Die komplette Konfigurationsoberflaeche wird beim Programmstart einmalig
    ' vorbereitet, solange das Hauptprogramm noch im Infobereich verborgen ist.
    ' Beim ersten Klick auf Config muessen dann keine Registerkarten, Controls,
    ' Styles und Layouts mehr aufgebaut werden.
    Public Sub PrepareForFirstDisplay()
        If configurationInitialized Then Return

        Me.SuspendLayout()
        Try
            Me.Text = "Configuration - Automatic Backup Maker v" &
              System.Reflection.Assembly.GetExecutingAssembly().
              GetName().Version.ToString()

            NumericUpDownCheckInterval.Minimum = 1
            NumericUpDownCheckInterval.Maximum = 1440
            TextBoxMachineName.Text = Environment.MachineName
            CheckBoxPasswordEnabled.Checked = False
            CheckBoxAutostart.Checked = True
            NumericUpDownCheckInterval.Value = 1
            NumericUpDownSMTPPort.Minimum = 1
            NumericUpDownSMTPPort.Maximum = 65535

            TextBoxUpdatePath.Text =
        "X:\WEI\FW_Elektro\elo_data\000_ELODATA_seit_12.04.2022\005_Software\Automatic Backup Maker\AutomaticBackupMaker.exe"

            InitNtpTab()
            InitCameraTab()
            InitDailyMailRecipientEditor()
            ApplyCameraTabVisibility()
            IndustrialTheme.ApplyConfiguration(Me)
            ApplyCompactConfiguration()
            ApplyConfigurationVisualTheme()
            LoadSettings()
            LoadCameraSettings()
            UpdateStatisticsLabels()
            Me.PerformLayout()

            ' Handle und Control-Hierarchie jetzt erzeugen, ohne das Fenster
            ' sichtbar zu machen. Das eigentliche Anzeigen wird dadurch leicht.
            Dim preparedHandle As IntPtr = Me.Handle
            Me.CreateControl()
            TabControlConfig.CreateControl()
            Dim originalTabIndex As Integer = TabControlConfig.SelectedIndex
            For i As Integer = 0 To TabControlConfig.TabPages.Count - 1
                TabControlConfig.SelectedIndex = i
                Dim page As TabPage = TabControlConfig.TabPages(i)
                page.CreateControl()
                CreateControlTree(page)
                page.PerformLayout()
            Next
            TabControlConfig.SelectedIndex = originalTabIndex
            TabControlConfig.PerformLayout()
            Me.PerformLayout()
            configurationInitialized = True
        Finally
            Me.ResumeLayout(False)
            Me.PerformLayout()
        End Try
    End Sub

    Private Sub CreateControlTree(parent As Control)
        If parent Is Nothing Then Return
        For Each child As Control In parent.Controls
            child.CreateControl()
            If child.HasChildren Then CreateControlTree(child)
        Next
    End Sub

    Public Sub RefreshResponsiveLayout()
        If Not configurationInitialized Then
            PrepareForFirstDisplay()
            Return
        End If
        If Me.IsDisposed OrElse Not Me.IsHandleCreated Then Return
        ApplyCompactConfiguration()
        Me.PerformLayout()
        TabControlConfig.PerformLayout()
        If cameraTab IsNot Nothing Then cameraTab.PerformLayout()
    End Sub

    Public Sub ReloadConfigurationFromDisk()
        ' Werte neu laden, aber niemals die bereits vorbereiteten Controls neu erzeugen.
        PrepareForFirstDisplay()
        ApplyCameraTabVisibility()
        LoadSettings()
        LoadCameraSettings()
        UpdateStatisticsLabels()
        If LabelInfoBar IsNot Nothing Then LabelInfoBar.Text = String.Empty
    End Sub

    ' Einheitliches Industrial-Design fuer saemtliche Konfigurationsregister.
    Private Sub ApplyConfigurationVisualTheme()
        Me.BackColor = IndustrialTheme.Canvas
        Me.ForeColor = IndustrialTheme.Ink
        Me.Font = New Font("Segoe UI", 9.0F, FontStyle.Regular)

        IndustrialTheme.EnableDoubleBuffering(TabControlConfig)
        TabControlConfig.DrawMode = TabDrawMode.OwnerDrawFixed
        TabControlConfig.SizeMode = TabSizeMode.Fixed
        TabControlConfig.ItemSize = New Size(132, 34)
        TabControlConfig.Padding = New Point(14, 6)
        TabControlConfig.BackColor = IndustrialTheme.Canvas
        TabControlConfig.Font = New Font("Segoe UI", 9.0F, FontStyle.Bold)
        RemoveHandler TabControlConfig.DrawItem, AddressOf TabControlConfig_DrawItem
        AddHandler TabControlConfig.DrawItem, AddressOf TabControlConfig_DrawItem
        RemoveHandler TabControlConfig.SelectedIndexChanged, AddressOf TabControlConfig_SelectedIndexChanged
        AddHandler TabControlConfig.SelectedIndexChanged, AddressOf TabControlConfig_SelectedIndexChanged

        For Each page As TabPage In TabControlConfig.TabPages
            page.BackColor = IndustrialTheme.Canvas
            page.UseVisualStyleBackColor = False
            page.ForeColor = IndustrialTheme.Ink
            page.Padding = New Padding(10, 8, 10, 8)
            page.AutoScroll = False
        Next

        StyleConfigurationControls(TabControlConfig)
        If cameraTab IsNot Nothing Then StyleConfigurationControls(cameraTab)
        If dailyMailRecipientsLabel IsNot Nothing Then
            dailyMailRecipientsLabel.ForeColor = IndustrialTheme.Ink
            dailyMailRecipientsLabel.Font = New Font("Segoe UI", 9.0F, FontStyle.Bold)
        End If

        For Each panel As Panel In New Panel() {cameraAdsPanel, cameraSymbolsPanel, cameraMailPanel}
            If panel IsNot Nothing Then
                panel.BackColor = Color.White
                panel.BorderStyle = BorderStyle.FixedSingle
                IndustrialTheme.EnableDoubleBuffering(panel)
            End If
        Next
        For Each header As Label In New Label() {cameraAdsHeader, cameraSymbolsHeader, cameraMailHeader}
            If header IsNot Nothing Then
                header.BackColor = IndustrialTheme.Navy
                header.ForeColor = Color.White
                header.Font = New Font("Segoe UI", 8.5F, FontStyle.Bold)
                header.Padding = New Padding(8, 0, 0, 0)
            End If
        Next

        ButtonSaveSettings.BackColor = IndustrialTheme.Success
        ButtonSaveSettings.ForeColor = Color.White
        ButtonSaveSettings.FlatStyle = FlatStyle.Flat
        ButtonSaveSettings.FlatAppearance.BorderSize = 0
        ButtonSaveSettings.FlatAppearance.MouseOverBackColor = Color.FromArgb(27, 112, 73)
        ButtonSaveSettings.Font = New Font("Segoe UI", 9.0F, FontStyle.Bold)
        ButtonSaveSettings.Cursor = Cursors.Hand
        ButtonSaveSettings.UseVisualStyleBackColor = False

        LabelInfoBar.BackColor = IndustrialTheme.Canvas
        LabelInfoBar.ForeColor = IndustrialTheme.Muted
        LabelInfoBar.Font = New Font("Segoe UI", 8.5F, FontStyle.Bold)
    End Sub

    Private Sub TabControlConfig_SelectedIndexChanged(sender As Object, e As EventArgs)
        TabControlConfig.Invalidate()
    End Sub

    Private Sub TabControlConfig_DrawItem(sender As Object, e As DrawItemEventArgs)
        If e.Index < 0 OrElse e.Index >= TabControlConfig.TabPages.Count Then Return
        Dim selected As Boolean = (e.Index = TabControlConfig.SelectedIndex)
        Dim tabBounds As Rectangle = e.Bounds
        tabBounds.Inflate(-1, -1)
        Dim fillColor As Color = If(selected, IndustrialTheme.Navy, IndustrialTheme.Blue)
        Using backBrush As New SolidBrush(fillColor)
            e.Graphics.FillRectangle(backBrush, tabBounds)
        End Using
        Using borderPen As New Pen(IndustrialTheme.Border)
            e.Graphics.DrawRectangle(borderPen, tabBounds)
        End Using
        Using tabFont As New Font("Segoe UI", 9.0F, FontStyle.Bold)
            TextRenderer.DrawText(e.Graphics,
                                  TabControlConfig.TabPages(e.Index).Text,
                                  tabFont,
                                  tabBounds,
                                  Color.White,
                                  TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter Or TextFormatFlags.EndEllipsis)
        End Using
    End Sub

    Private Sub StyleConfigurationControls(parent As Control)
        For Each control As Control In parent.Controls
            If TypeOf control Is Button Then
                Dim button As Button = DirectCast(control, Button)
                button.FlatStyle = FlatStyle.Flat
                button.FlatAppearance.BorderSize = 1
                button.FlatAppearance.BorderColor = IndustrialTheme.Border
                button.BackColor = IndustrialTheme.Blue
                button.ForeColor = Color.White
                button.FlatAppearance.MouseOverBackColor = IndustrialTheme.BlueHover
                button.FlatAppearance.MouseDownBackColor = IndustrialTheme.Navy
                button.Font = New Font("Segoe UI", 9.0F, FontStyle.Bold)
                button.Cursor = Cursors.Hand
                button.UseVisualStyleBackColor = False
            ElseIf TypeOf control Is TextBox Then
                Dim textBox As TextBox = DirectCast(control, TextBox)
                textBox.BackColor = Color.White
                textBox.ForeColor = IndustrialTheme.Ink
                textBox.BorderStyle = BorderStyle.FixedSingle
                textBox.Font = New Font("Segoe UI", 9.0F, FontStyle.Regular)
            ElseIf TypeOf control Is ComboBox Then
                control.BackColor = Color.White
                control.ForeColor = IndustrialTheme.Ink
                control.Font = New Font("Segoe UI", 9.0F, FontStyle.Regular)
            ElseIf TypeOf control Is NumericUpDown Then
                control.BackColor = Color.White
                control.ForeColor = IndustrialTheme.Ink
                control.Font = New Font("Segoe UI", 9.0F, FontStyle.Regular)
            ElseIf TypeOf control Is DateTimePicker Then
                control.BackColor = Color.White
                control.ForeColor = IndustrialTheme.Ink
                control.Font = New Font("Segoe UI", 9.0F, FontStyle.Regular)
            ElseIf TypeOf control Is CheckBox OrElse TypeOf control Is RadioButton Then
                control.ForeColor = IndustrialTheme.Navy
                control.Font = New Font("Segoe UI", 9.0F, FontStyle.Bold)
                control.BackColor = IndustrialTheme.Canvas
            ElseIf TypeOf control Is Label Then
                control.ForeColor = IndustrialTheme.Navy
                control.Font = New Font("Segoe UI", 9.0F, FontStyle.Bold)
                control.BackColor = Color.Transparent
                If control.Name = "cameraStatus" OrElse control.Name = "ntpResultLabel" OrElse control.Name = "LabelInfoBar" Then
                    control.ForeColor = IndustrialTheme.Muted
                    control.Font = New Font("Segoe UI", 8.5F, FontStyle.Regular)
                End If
            ElseIf TypeOf control Is GroupBox Then
                control.ForeColor = IndustrialTheme.Navy
                control.BackColor = IndustrialTheme.Canvas
                control.Font = New Font("Segoe UI", 9.0F, FontStyle.Bold)
            ElseIf TypeOf control Is Panel Then
                control.BackColor = IndustrialTheme.Canvas
            End If

            If control.HasChildren Then StyleConfigurationControls(control)
        Next
    End Sub

    ' Layout wird nach IndustrialTheme gesetzt, damit die Schaltflaechen
    ' auch bei 800x460 und unter Windows Embedded sichtbar bleiben.
    Private Function FindConfigLabel(parent As Control, caption As String) As Label
        For Each control As Control In parent.Controls
            Dim label As Label = TryCast(control, Label)
            If label IsNot Nothing AndAlso String.Equals(label.Text, caption, StringComparison.Ordinal) Then
                label.AutoSize = False
                label.TextAlign = ContentAlignment.MiddleLeft
                Return label
            End If
            If control.HasChildren Then
                Dim nested As Label = FindConfigLabel(control, caption)
                If nested IsNot Nothing Then Return nested
            End If
        Next
        Return Nothing
    End Function

    ' Alle Konfigurationsreiter werden auf die feste Hauptmaskengroesse optimiert.
    ' Keine Registerkarte benoetigt einen Seiten-Scrollbalken.
    Private Sub ApplyCompactConfiguration()
        Me.SuspendLayout()
        Try
            Me.AutoSize = False
            Me.MinimumSize = New Size(836, 450)
            Me.MaximumSize = Size.Empty
            Dim cw As Integer = Me.ClientSize.Width
            Dim ch As Integer = Me.ClientSize.Height
            Dim footerY As Integer = ch - 42
            Dim tabHeight As Integer = Math.Max(190, footerY - 204)

            TabControlConfig.SetBounds(14, 198, cw - 28, tabHeight)
            TabControlConfig.Anchor = AnchorStyles.Top Or AnchorStyles.Left Or AnchorStyles.Right Or AnchorStyles.Bottom
            ' TabControl-Groesse vor dem Positionieren der dynamischen Inhalte
            ' synchronisieren. Die Kamera-Karten verwenden zusaetzlich cw als
            ' stabile Referenz, da TabPage.ClientSize beim Preload veraltet sein kann.
            TabControlConfig.PerformLayout()
            For Each page As TabPage In TabControlConfig.TabPages
                page.AutoScroll = False
                page.Padding = New Padding(10, 8, 10, 8)
            Next

            ' ------------------------------------------------------------
            ' PROGRAM SETTINGS - alle Felder innerhalb der sichtbaren Tabhoehe.
            ' ------------------------------------------------------------
            LabelMachineName.SetBounds(18, 4, 160, 22)
            Dim standardFieldWidth As Integer = Math.Max(300, Math.Min(700, cw - 420))
            TextBoxMachineName.SetBounds(190, 2, standardFieldWidth, 24)
            CheckBoxPasswordEnabled.SetBounds(18, 29, 300, 21)
            LabelPassword.SetBounds(18, 54, 160, 21)
            TextBoxPassword.SetBounds(190, 51, standardFieldWidth, 24)
            LabelCheckInterval.SetBounds(18, 80, 160, 21)
            NumericUpDownCheckInterval.SetBounds(190, 77, 110, 24)
            CheckBoxAutostart.SetBounds(18, 105, 300, 21)
            TextBoxUpdatePath.SetBounds(18, 132, Math.Max(300, Math.Min(650, cw - 540)), 24)
            ButtonBrowseUpdate.SetBounds(TextBoxUpdatePath.Right + 10, 130, 120, 26)
            ButtonCheckUpdate.SetBounds(ButtonBrowseUpdate.Right + 10, 130, 135, 26)

            ' ------------------------------------------------------------
            ' MAIL SETTINGS - ein gemeinsames Empfaengerfeld mit Semikolon-Trennung.
            ' ------------------------------------------------------------
            Dim mailTimeLabel As Label = TryCast(TabPageEmail.Controls("LabelDailyMailTime"), Label)
            If mailTimeLabel Is Nothing Then
                mailTimeLabel = New Label With {.Name = "LabelDailyMailTime", .Text = "DailyMail Versandzeit:", .AutoSize = True}
                TabPageEmail.Controls.Add(mailTimeLabel)
            End If
            CheckBoxMailEnabled.SetBounds(18, 3, 300, 21)
            mailTimeLabel.SetBounds(360, 3, 145, 21)
            DateTimePickerDailyMail.SetBounds(510, 1, 100, 24)
            DateTimePickerDailyMail.Format = DateTimePickerFormat.Custom
            DateTimePickerDailyMail.CustomFormat = "HH:mm"
            DateTimePickerDailyMail.ShowUpDown = True

            LabelSMTPServer.SetBounds(18, 29, 100, 21)
            Dim smtpWidth As Integer = Math.Min(350, Math.Max(220, cw - 650))
            TextBoxSMTPServer.SetBounds(130, 26, smtpWidth, 24)
            ButtonPing.SetBounds(TextBoxSMTPServer.Right + 10, 25, 92, 26)
            LabelSMTPPort.SetBounds(18, 54, 100, 21)
            NumericUpDownSMTPPort.SetBounds(130, 51, 95, 24)
            ButtonTestMail.SetBounds(242, 50, 145, 26)

            If dailyMailRecipientsLabel IsNot Nothing AndAlso dailyMailRecipientsBox IsNot Nothing Then
                dailyMailRecipientsLabel.SetBounds(18, 82, 180, 22)
                dailyMailRecipientsBox.SetBounds(205, 80, Math.Max(250, cw - 230), 25)
                dailyMailRecipientsBox.Anchor = AnchorStyles.Top Or AnchorStyles.Left Or AnchorStyles.Right
                dailyMailRecipientsBox.Visible = True
                dailyMailRecipientsLabel.Visible = True
            End If

            ' ------------------------------------------------------------
            ' SAVE SETTINGS - Pfad und Verzoegerung links, Statistik rechts.
            ' ------------------------------------------------------------
            LabelBackupFolder.SetBounds(18, 25, 125, 24)
            LabelWatchDelay.SetBounds(18, 69, 125, 24)
            NumericUpDownWatchDelay.SetBounds(150, 65, 100, 27)
            Dim statsWidth As Integer = If(cw >= 1100, 420, 360)
            Dim statsX As Integer = cw - statsWidth - 28
            GroupBoxStatistics.SetBounds(statsX, 14, statsWidth, 142)
            TextBoxBackupFolder.SetBounds(150, 21, Math.Max(220, statsX - 170 - 18), 28)
            LabelZipCount.SetBounds(12, 24, 170, 22)
            LabelCopyCount.SetBounds(12, 55, 170, 22)
            LabelWatchCount.SetBounds(12, 86, 170, 22)
            LabelZipErrorCount.SetBounds(CInt(statsWidth * 0.52), 24, CInt(statsWidth * 0.45), 22)
            LabelCopyErrorCount.SetBounds(CInt(statsWidth * 0.52), 55, CInt(statsWidth * 0.45), 22)
            LabelWatchErrorCount.SetBounds(CInt(statsWidth * 0.52), 86, CInt(statsWidth * 0.45), 22)

            ' ------------------------------------------------------------
            ' TWINCAT / KAMERA - feste, kompakte Dreikarten-Aufteilung gemaess Referenzlayout.
            ' ADS links, SPS-Symbole mittig, Alarm-E-Mail rechts.
            ' Die Karten bleiben linksbuendig; alle Eingaben sind ohne Scrollen sichtbar.
            If cameraTab IsNot Nothing Then
                ' Kartenlayout ohne globale Skalierung: Die alte Skalierung hat
                ' auch vertikale Abstaende verkleinert und dadurch Labels/Felder
                ' ueberlappen lassen. Breiten werden passend zur realen Formbreite
                ' verteilt; Hoehen und Zeilenabstaende bleiben konstant lesbar.
                Dim sideMargin As Integer = 10
                Dim gap As Integer = 12
                ' Die Kartenbreiten muessen sich an der tatsaechlich angezeigten
                ' TabPage orientieren. Beim Hintergrund-Preload ist die Form oft
                ' noch auf Mindestgroesse; deshalb wird die Breite beim Anzeigen
                ' erneut berechnet (RefreshResponsiveLayout).
                Dim cameraPageWidth As Integer = cameraTab.ClientSize.Width
                If cameraPageWidth < 500 Then cameraPageWidth = TabControlConfig.DisplayRectangle.Width
                If cameraPageWidth < 500 Then cameraPageWidth = cw - 28
                Dim usableCardWidth As Integer = Math.Max(0, cameraPageWidth - (sideMargin * 2) - (gap * 2))
                Dim adsWidth As Integer = CInt(Math.Round(usableCardWidth * 0.23R))
                Dim symbolsWidth As Integer = CInt(Math.Round(usableCardWidth * 0.40R))
                Dim mailWidth As Integer = usableCardWidth - adsWidth - symbolsWidth
                adsWidth = Math.Max(205, adsWidth)
                symbolsWidth = Math.Max(330, symbolsWidth)
                mailWidth = Math.Max(260, usableCardWidth - adsWidth - symbolsWidth)
                ' Falls ein schmales Fenster verwendet wird, bleiben die Karten
                ' innerhalb des sichtbaren Bereichs; bei Normalgroesse wird die
                ' komplette Breite bis zum rechten Rand ausgenutzt.
                If adsWidth + symbolsWidth + mailWidth > usableCardWidth Then
                    mailWidth = Math.Max(220, usableCardWidth - adsWidth - symbolsWidth)
                End If
                Dim cardY As Integer = 7
                Dim cardHeight As Integer = Math.Min(Math.Max(150, tabHeight - 36), 154)
                Dim adsX As Integer = sideMargin
                Dim symbolsX As Integer = adsX + adsWidth + gap
                Dim mailX As Integer = symbolsX + symbolsWidth + gap

                cameraAdsPanel.SetBounds(adsX, cardY, adsWidth, cardHeight)
                cameraSymbolsPanel.SetBounds(symbolsX, cardY, symbolsWidth, cardHeight)
                cameraMailPanel.SetBounds(mailX, cardY, mailWidth, cardHeight)

                cameraAdsHeader.Visible = False
                cameraSymbolsHeader.Visible = False
                cameraMailHeader.Visible = False

                ' Karte 1: ADS-Verbindung. Einheitliche Zeilenhoehen und
                ' ausreichend breite Felder fuer AMS Net ID und ADS-Port.
                Dim lblAms As Label = FindConfigLabel(cameraTab, "AMS Net ID:")
                Dim lblPort As Label = FindConfigLabel(cameraTab, "ADS Port:")
                Dim lblGrace As Label = FindConfigLabel(cameraTab, "Einschaltfrist nach Identwechsel (Sek.):")
                cameraEnabled.SetBounds(adsX + 10, cardY + 13, adsWidth - 20, 21)
                If lblAms IsNot Nothing Then lblAms.SetBounds(adsX + 10, cardY + 42, 68, 19)
                cameraAms.SetBounds(adsX + 82, cardY + 39, adsWidth - 92, 22)
                If lblPort IsNot Nothing Then lblPort.SetBounds(adsX + 10, cardY + 68, 68, 19)
                cameraPort.SetBounds(adsX + 82, cardY + 65, Math.Min(100, adsWidth - 92), 22)
                If lblGrace IsNot Nothing Then
                    lblGrace.Text = "Ident-Frist:"
                    lblGrace.SetBounds(adsX + 10, cardY + 94, 68, 19)
                    cameraRecipientTip.SetToolTip(lblGrace, "Einschaltfrist nach einem Wechsel der Federidentbezeichnung.")
                End If
                cameraIdentGrace.SetBounds(adsX + 82, cardY + 91, Math.Min(100, adsWidth - 92), 22)
                cameraAdsTest.SetBounds(adsX + 8, cardY + 121, 98, 23)
                cameraAdsResults.SetBounds(adsX + 112, cardY + 122, Math.Max(58, adsWidth - 120), 21)
                cameraAdsResults.Multiline = False
                cameraAdsResults.ScrollBars = ScrollBars.None
                cameraAdsResults.AutoSize = False
                cameraAdsResults.TextAlign = HorizontalAlignment.Left

                ' Karte 2: Symbolpfade. Beschriftung und Eingabefeld erhalten
                ' feste vertikale Abstaende; die Textfelder nutzen die Kartenbreite.
                Dim symbolLabels As String() = {"Federlage (BOOL):", "Zwangsverk. (BOOL):", "Federident (STRING):", "Reserve:"}
                Dim symbolCaptions As String() = {"Federlageerkennung · BOOL", "Zwangsverkettung AUS · BOOL", "Federidentbezeichnung · STRING[256]"}
                Dim symbolInputX As Integer = symbolsX + 10
                Dim symbolInputWidth As Integer = symbolsWidth - 20
                Dim symbolCaptionY As Integer() = {16, 58, 100}
                For i As Integer = 0 To cameraSymbols.Length - 1
                    Dim symbolLabel As Label = FindConfigLabel(cameraTab, symbolLabels(i))
                    If i = 3 Then
                        cameraSymbols(i).Visible = False
                        If symbolLabel IsNot Nothing Then symbolLabel.Visible = False
                    Else
                        If symbolLabel IsNot Nothing Then
                            symbolLabel.Visible = True
                            symbolLabel.Text = symbolCaptions(i)
                            symbolLabel.SetBounds(symbolInputX, cardY + symbolCaptionY(i), symbolInputWidth, 18)
                        End If
                        cameraSymbols(i).Visible = True
                        cameraSymbols(i).SetBounds(symbolInputX, cardY + symbolCaptionY(i) + 18, symbolInputWidth, 22)
                        cameraSymbols(i).BorderStyle = BorderStyle.FixedSingle
                        cameraSymbols(i).ScrollBars = ScrollBars.None
                        cameraSymbols(i).AutoSize = False
                        cameraRecipientTip.SetToolTip(cameraSymbols(i), cameraSymbols(i).Text)
                    End If
                Next
                Dim lblSymbols As Label = FindConfigLabel(cameraTab, "SPS-Symbole (BOOL / STRING[256]):")
                If lblSymbols IsNot Nothing Then lblSymbols.Visible = False

                ' Karte 3: Mail-Konfiguration. Die Beschriftungsspalte bleibt
                ' konstant, die Eingabefelder wachsen mit der verfuegbaren Breite.
                Dim mailLabelWidth As Integer = 78
                Dim mailFieldX As Integer = mailX + 88
                Dim mailFieldWidth As Integer = Math.Max(125, mailWidth - 100)
                Dim lblMailHeader As Label = FindConfigLabel(cameraTab, "Eigene Alarm-E-Mail-Konfiguration")
                Dim lblAlarmInfo As Label = FindConfigLabel(cameraTab, "Alarm nur bei Abschaltung der Federlageerkennung.")
                Dim lblCameraSmtp As Label = FindConfigLabel(cameraTab, "SMTP-Server:")
                Dim lblCameraPort As Label = FindConfigLabel(cameraTab, "SMTP-Port:")
                Dim lblCameraSender As Label = FindConfigLabel(cameraTab, "Absender:")
                Dim lblCameraRecipients As Label = FindConfigLabel(cameraTab, "Mail-Verteiler:")
                Dim lblRecipientHelp As Label = FindConfigLabel(cameraTab, "Mehrere Empfänger mit ; trennen")
                If lblMailHeader IsNot Nothing Then lblMailHeader.Visible = False
                If lblAlarmInfo IsNot Nothing Then lblAlarmInfo.Visible = False
                If lblRecipientHelp IsNot Nothing Then lblRecipientHelp.Visible = False
                If lblCameraSmtp IsNot Nothing Then lblCameraSmtp.SetBounds(mailX + 10, cardY + 18, mailLabelWidth, 19)
                cameraSmtp.SetBounds(mailFieldX, cardY + 15, mailFieldWidth, 22)
                If lblCameraPort IsNot Nothing Then lblCameraPort.SetBounds(mailX + 10, cardY + 44, mailLabelWidth, 19)
                cameraSmtpPort.SetBounds(mailFieldX, cardY + 41, 82, 22)
                If lblCameraSender IsNot Nothing Then lblCameraSender.SetBounds(mailX + 10, cardY + 70, mailLabelWidth, 19)
                cameraSender.SetBounds(mailFieldX, cardY + 67, mailFieldWidth, 22)
                If lblCameraRecipients IsNot Nothing Then lblCameraRecipients.SetBounds(mailX + 10, cardY + 96, mailLabelWidth, 19)
                cameraRecipients.Multiline = False
                cameraRecipients.ScrollBars = ScrollBars.None
                cameraRecipients.SetBounds(mailFieldX, cardY + 93, mailFieldWidth, 22)
                cameraRecipientTip.SetToolTip(cameraRecipients, "Mehrere Empfaenger mit Semikolon trennen: name1@firma.de;name2@firma.de")
                cameraTest.SetBounds(mailX + 8, cardY + 121, 132, 23)
                cameraStatus.AutoSize = False
                cameraStatus.AutoEllipsis = True
                cameraStatus.TextAlign = ContentAlignment.MiddleLeft
                cameraStatus.SetBounds(mailX + 146, cardY + 122, Math.Max(70, mailWidth - 154), 21)
                cameraRecipientTip.SetToolTip(cameraStatus, "Alarm wird ausschliesslich bei Abschaltung der Federlageerkennung versendet.")
                cameraRecipientTip.SetToolTip(cameraMailPanel, "Alarm wird ausschliesslich bei Abschaltung der Federlageerkennung versendet.")
            End If

            ' ------------------------------------------------------------
            ' TIME / NTP - alle Bedienelemente innerhalb der Tabhoehe.
            ' ------------------------------------------------------------
            If ntpTab IsNot Nothing Then
                Dim serverLabel As Label = FindConfigLabel(ntpTab, "NTP-Zeitserver (UDP Port 123):")
                Dim modeLabel As Label = FindConfigLabel(ntpTab, "Betriebsart:")
                If serverLabel IsNot Nothing Then serverLabel.SetBounds(18, 14, 155, 20)
                If ntpServerBox IsNot Nothing Then ntpServerBox.SetBounds(180, 10, Math.Min(360, Math.Max(220, cw \ 3)), 24)
                If modeLabel IsNot Nothing Then modeLabel.SetBounds(18, 45, 155, 20)
                If ntpModeBox IsNot Nothing Then ntpModeBox.SetBounds(180, 41, Math.Min(360, Math.Max(220, cw \ 3)), 24)
                If ntpTestButton IsNot Nothing Then ntpTestButton.SetBounds(18, 76, 150, 26)
                If ntpResultLabel IsNot Nothing Then
                    ntpResultLabel.SetBounds(180, 74, Math.Max(250, cw - 230), 62)
                    ntpResultLabel.AutoSize = False
                    ntpResultLabel.TextAlign = ContentAlignment.MiddleLeft
                End If
            End If

            ButtonSaveSettings.Anchor = AnchorStyles.Right Or AnchorStyles.Bottom
            ButtonSaveSettings.SetBounds(cw - 178, footerY + 4, 154, 32)
            ButtonCancel.Visible = False
            LabelInfoBar.AutoSize = False
            LabelInfoBar.SetBounds(24, footerY + 7, Math.Max(100, cw - 220), 26)
            LabelInfoBar.Anchor = AnchorStyles.Left Or AnchorStyles.Right Or AnchorStyles.Bottom
            Me.StartPosition = FormStartPosition.Manual
        Finally
            Me.ResumeLayout(True)
        End Try
    End Sub

    Private Sub UpdateAutostart()

        ' Im Testmodus Windows-Autostart nicht verändern
        If String.Equals(
    System.IO.Path.GetFullPath(Application.StartupPath).TrimEnd("\"c),
    "C:\Daten\BackupMaker_Test",
    StringComparison.OrdinalIgnoreCase) Then

            Exit Sub
        End If

        Dim key As RegistryKey =
            Registry.CurrentUser.OpenSubKey(
                "Software\Microsoft\Windows\CurrentVersion\Run",
                True
            )

        Dim autostartEnabled As Boolean =
             CheckBoxAutostart.Checked

        Dim appName As String = "Automatic Backup"

        If autostartEnabled Then

            ' EINTRAG SETZEN
            key.SetValue(appName, Application.ExecutablePath)

        Else

            ' EINTRAG LÖSCHEN
            If key.GetValue(appName) IsNot Nothing Then
                key.DeleteValue(appName)
            End If

        End If

        key.Close()

    End Sub

    Private Function SettingsPath() As String
        Return Path.Combine(Application.StartupPath, "settings.csv")
    End Function
    Private Sub LoadSettings()

        Dim path As String = SettingsPath()

        If Not File.Exists(path) Then Exit Sub

        Dim lines() As String = File.ReadAllLines(path)

        If lines.Length > 0 Then TextBoxMachineName.Text = lines(0)
        If lines.Length > 1 Then TextBoxPassword.Text = lines(1)
        If lines.Length > 2 Then CheckBoxPasswordEnabled.Checked = Convert.ToBoolean(lines(2))
        If lines.Length > 3 Then NumericUpDownCheckInterval.Value = Convert.ToDecimal(lines(3))
        If lines.Length > 4 Then CheckBoxAutostart.Checked = Convert.ToBoolean(lines(4))

        If lines.Length > 5 Then CheckBoxMailEnabled.Checked = Convert.ToBoolean(lines(5))
        If lines.Length > 6 Then TextBoxSMTPServer.Text = lines(6)
        If lines.Length > 7 Then NumericUpDownSMTPPort.Value = Convert.ToDecimal(lines(7))

        If lines.Length > 8 Then TextBoxMail1.Text = lines(8)
        If lines.Length > 9 Then TextBoxMail2.Text = lines(9)
        If lines.Length > 10 Then TextBoxMail3.Text = lines(10)
        If lines.Length > 11 Then TextBoxMail4.Text = lines(11)
        If lines.Length > 12 Then TextBoxMail5.Text = lines(12)
        If dailyMailRecipientsBox IsNot Nothing Then
            If lines.Length > 19 AndAlso Not String.IsNullOrWhiteSpace(lines(19)) Then
                dailyMailRecipientsBox.Text = lines(19)
            Else
                Dim legacyAddresses As New List(Of String)
                For Each legacyAddress As String In New String() {TextBoxMail1.Text, TextBoxMail2.Text, TextBoxMail3.Text, TextBoxMail4.Text, TextBoxMail5.Text}
                    If Not String.IsNullOrWhiteSpace(legacyAddress) Then legacyAddresses.Add(legacyAddress.Trim())
                Next
                dailyMailRecipientsBox.Text = String.Join(";", legacyAddresses)
            End If
        End If

        If lines.Length > 13 Then TextBoxBackupFolder.Text = lines(13)
        If lines.Length > 14 Then NumericUpDownWatchDelay.Value = Convert.ToDecimal(lines(14))

        If lines.Length > 15 Then TextBoxUpdatePath.Text = lines((15))

        ' DailyMail Versandzeit laden (Index 16)
        Dim mailZeit As DateTime

        If lines.Length > 16 AndAlso
           DateTime.TryParseExact(
               lines(16).Trim(),
               "HH:mm",
               System.Globalization.CultureInfo.InvariantCulture,
               System.Globalization.DateTimeStyles.None,
               mailZeit) Then

            DateTimePickerDailyMail.Value = Date.Today.Add(mailZeit.TimeOfDay)
        Else
            DateTimePickerDailyMail.Value = Date.Today.AddHours(6)
        End If

        If lines.Length > 17 AndAlso lines(17).Trim() <> "" Then ntpServerBox.Text = lines(17).Trim()
        Dim ntpMode As Integer
        If lines.Length > 18 AndAlso Integer.TryParse(lines(18), ntpMode) Then
            ntpModeBox.SelectedIndex = If(ntpMode = 1, 1, 0)
        End If

    End Sub

    Private Sub SaveSettings()

        Dim lines As New List(Of String)

        lines.Add(TextBoxMachineName.Text)                           ' 0
        lines.Add(TextBoxPassword.Text)                              ' 1
        lines.Add(CheckBoxPasswordEnabled.Checked.ToString())        ' 2
        lines.Add(CInt(NumericUpDownCheckInterval.Value).ToString()) ' 3
        lines.Add(CheckBoxAutostart.Checked.ToString())              ' 4

        lines.Add(CheckBoxMailEnabled.Checked.ToString())            ' 5
        lines.Add(TextBoxSMTPServer.Text)                            ' 6
        lines.Add(CInt(NumericUpDownSMTPPort.Value).ToString())      ' 7

        Dim currentRecipients As List(Of String) = GetMailRecipients()
        For i As Integer = 0 To 4
            lines.Add(If(i < currentRecipients.Count, currentRecipients(i), String.Empty)) ' 8-12 legacy slots
        Next

        lines.Add(TextBoxBackupFolder.Text)                          '13
        lines.Add(CInt(NumericUpDownWatchDelay.Value).ToString())   '14

        ' Updatepfad speichern (Zeile 15)
        lines.Add(TextBoxUpdatePath.Text.Trim())

        ' DailyMail Versandzeit (Index 16)
        lines.Add(DateTimePickerDailyMail.Value.ToString("HH:mm"))

        ' Neue Felder hinten anhängen; Indizes 0-16 bleiben unverändert.
        lines.Add(ntpServerBox.Text.Trim())                  ' 17 NTP-Server
        lines.Add(ntpModeBox.SelectedIndex.ToString())       ' 18 0=prüfen, 1=korrigieren
        lines.Add(String.Join(";", currentRecipients))       ' 19 gemeinsamer Mail-Verteiler
        IO.File.WriteAllLines(SettingsPath(), lines)

    End Sub

    Private Sub TextBoxBackupFolder_DoubleClick(sender As Object, e As EventArgs) Handles TextBoxBackupFolder.DoubleClick

        Using dlg As New FolderBrowserDialog()

            If dlg.ShowDialog() = DialogResult.OK Then

                TextBoxBackupFolder.Text = dlg.SelectedPath

            End If

        End Using

    End Sub

    Private Async Sub ButtonSaveSettings_Click(sender As Object, e As EventArgs) Handles ButtonSaveSettings.Click

        If CheckBoxPasswordEnabled.Checked AndAlso String.IsNullOrWhiteSpace(TextBoxPassword.Text) Then
            ShowInfo("Please enter a password or disable password protection.", Color.Red)
            TabControlConfig.SelectedTab = TabPageProgram
            TextBoxPassword.Focus()
            Return
        End If

        SaveSettings()
        SaveCameraSettings()
        UpdateAutostart()

        RaiseEvent PasswordProtectionChanged(CheckBoxPasswordEnabled.Checked)
        ShowInfo(" Config saved successfully", Color.Green)

        Await Task.Delay(1200)

        Me.DialogResult = DialogResult.OK

    End Sub

    Private Sub ShowInfo(message As String, Optional textColor As Color = Nothing)

        WriteLog(message)

        LabelInfoBar.Text = message

        If textColor = Nothing Then
            LabelInfoBar.ForeColor = Color.Black
        Else
            LabelInfoBar.ForeColor = textColor
        End If

        LabelInfoBar.Visible = True

        TimerInfoBar.Stop()
        TimerInfoBar.Start()

    End Sub

    Private Sub TimerInfoBar_Tick(sender As Object, e As EventArgs) Handles TimerInfoBar.Tick

        TimerInfoBar.Stop()

        LabelInfoBar.Text = ""
        LabelInfoBar.Visible = False

    End Sub

    Private Sub WriteLog(message As String)

        Try

            Dim logFolder As String =
                IO.Path.Combine(Application.StartupPath, "Logs")

            If Not IO.Directory.Exists(logFolder) Then
                IO.Directory.CreateDirectory(logFolder)
            End If

            Dim logFile As String =
                IO.Path.Combine(
                    logFolder,
                    "log_" & DateTime.Now.ToString("yyyyMMdd") & ".txt"
                )

            IO.File.AppendAllText(
                logFile,
                DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") &
                " | " &
                message &
                Environment.NewLine)

        Catch
            ' Logging-Fehler ignorieren
        End Try

    End Sub

    Private Function GetMailRecipients() As List(Of String)
        Dim recipients As New List(Of String)
        Dim raw As String = If(dailyMailRecipientsBox IsNot Nothing,
                               dailyMailRecipientsBox.Text,
                               String.Join(";", New String() {TextBoxMail1.Text, TextBoxMail2.Text, TextBoxMail3.Text, TextBoxMail4.Text, TextBoxMail5.Text}))
        For Each address As String In raw.Split(New Char() {";"c, ","c, ControlChars.Cr, ControlChars.Lf}, StringSplitOptions.RemoveEmptyEntries)
            Dim cleaned As String = address.Trim()
            If cleaned <> "" AndAlso Not recipients.Contains(cleaned, StringComparer.OrdinalIgnoreCase) Then
                recipients.Add(cleaned)
            End If
        Next
        Return recipients
    End Function

    Private Sub ButtonTestMail_Click(sender As Object, e As EventArgs) Handles ButtonTestMail.Click

        Try

            Dim smtpServer As String =
           TextBoxSMTPServer.Text

            Dim smtpPort As Integer =
            NumericUpDownSMTPPort.Value

            Dim smtp As New SmtpClient(smtpServer, smtpPort)

            smtp.EnableSsl = False
            smtp.UseDefaultCredentials = False

            Dim mail As New MailMessage()

            Dim machineName As String =
            If(TextBoxMachineName.Text, Environment.MachineName).ToString()

            mail.From = New MailAddress($"noreply-{machineName.ToLower()}@mubea.com")

            ' Empfänger
            For Each recipient As String In GetMailRecipients()
                mail.To.Add(recipient)
            Next



            mail.Subject = "Backupüberwachung | TESTMAIL | " & machineName
            mail.IsBodyHtml = True
            mail.BodyEncoding = System.Text.Encoding.UTF8
            mail.SubjectEncoding = System.Text.Encoding.UTF8
            mail.Body = DailyMailLayout.RenderTest(machineName,
                                                    ZipCount, CopyCount, WatchCount,
                                                    ZipErrorCount, CopyErrorCount, WatchErrorCount,
                                                    DateTime.Now)

            ' Logs Ordner
            Dim logFolder As String = Path.Combine(Application.StartupPath, "Logs")

            ' Heutige Datei
            Dim todayLog As String = Path.Combine(logFolder, "log_" & DateTime.Now.ToString("yyyyMMdd") & ".txt")

            ' Heutiges Log anhängen
            If File.Exists(todayLog) Then
                mail.Attachments.Add(New Attachment(todayLog))
            End If

            smtp.Send(mail)
            ShowInfo(" Test mail sent", Color.FromArgb(52, 72, 94))


        Catch ex As Exception

            ShowInfo(" Test mail error: " & ex.Message, Color.Red)

        End Try


    End Sub

    Private Sub ButtonPing_Click(sender As Object, e As EventArgs) Handles ButtonPing.Click


        Try

            Dim server As String =
           TextBoxSMTPServer.Text

            Dim ping As New Ping()

            Dim reply = ping.Send(server)

            If reply.Status = IPStatus.Success Then

                ShowInfo(" Server reachable", Color.Green)

            Else

                ShowInfo(" Server not reachable", Color.Red)

            End If

        Catch ex As Exception

            ShowInfo(ex.Message, Color.Red)

        End Try


    End Sub

    Private Sub ButtonCancel_Click(sender As Object, e As EventArgs) Handles ButtonCancel.Click
        Me.DialogResult = DialogResult.Cancel
    End Sub





    Public Sub UpdateStatisticsLabels()

        LabelZipCount.Text = "ZIP: " & ZipCount
        LabelCopyCount.Text = "COPY: " & CopyCount
        LabelWatchCount.Text = "WATCH: " & WatchCount

        LabelZipErrorCount.Text = "ZIP ERR: " & ZipErrorCount
        LabelCopyErrorCount.Text = "COPY ERR: " & CopyErrorCount
        LabelWatchErrorCount.Text = "WATCH ERR: " & WatchErrorCount

    End Sub

    Private Sub ButtonBrowseUpdate_Click(sender As Object, e As EventArgs) Handles ButtonBrowseUpdate.Click
        Using dlg As New OpenFileDialog()

            dlg.Title = "Update-Datei auf dem Firmenserver auswählen"
            dlg.Filter = "AutomaticBackupMaker.exe|AutomaticBackupMaker.exe|Alle EXE-Dateien (*.exe)|*.exe"
            dlg.CheckFileExists = True
            dlg.Multiselect = False

            If Not String.IsNullOrWhiteSpace(TextBoxUpdatePath.Text) Then
                Dim ordner As String =
                System.IO.Path.GetDirectoryName(TextBoxUpdatePath.Text)

                If System.IO.Directory.Exists(ordner) Then
                    dlg.InitialDirectory = ordner
                End If
            End If

            If dlg.ShowDialog() = DialogResult.OK Then
                TextBoxUpdatePath.Text = dlg.FileName
            End If

        End Using

    End Sub

    Private Async Sub ButtonCheckUpdate_Click(sender As Object, e As EventArgs) Handles ButtonCheckUpdate.Click

        ' Mehrfaches Starten der Updateprüfung verhindern
        If Not ButtonCheckUpdate.Enabled Then Exit Sub

        ButtonCheckUpdate.Enabled = False

        Dim updateGestartet As Boolean = False

        Try


            Dim updatePfad As String = TextBoxUpdatePath.Text.Trim()


            If Not System.IO.File.Exists(updatePfad) Then

                MessageBox.Show(
            "Update-Datei nicht gefunden!" & vbCrLf & vbCrLf &
            "Pfad: " & updatePfad,
            "Updateprüfung",
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning)

                Exit Sub

            End If

            ' Lokale Assembly-Version auslesen
            Dim lokaleVersion As Version =
                   System.Reflection.AssemblyName.GetAssemblyName(
                     Application.ExecutablePath).Version

            ' Assembly-Version der Serverdatei auslesen
            Dim serverVersion As Version =
                  System.Reflection.AssemblyName.GetAssemblyName(
                   updatePfad).Version

            MessageBox.Show(
    "Lokale Version: " & lokaleVersion.ToString() & vbCrLf &
    "Server-Version: " & serverVersion.ToString(),
    "Versionsvergleich",
    MessageBoxButtons.OK,
    MessageBoxIcon.Information)

            Dim neueVersion As Version =
            UpdateManager.CheckForUpdate(TextBoxUpdatePath.Text)

            If neueVersion IsNot Nothing Then

                Dim ergebnis As DialogResult = MessageBox.Show(
                    "Eine neue Version ist verfügbar!" & vbCrLf &
                    "Neue Version: " & neueVersion.ToString() & vbCrLf & vbCrLf &
                    "Möchten Sie das Update installieren?",
                    "Automatic Backup Maker - Update",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question)

                If ergebnis = DialogResult.Yes Then

                    ' Hauptformular ermitteln
                    Dim hauptForm As Form1 = TryCast(Me.Owner, Form1)


                    If hauptForm Is Nothing Then
                        MessageBox.Show(
                        "Das Hauptprogramm wurde nicht gefunden.",
                        "Updatefehler",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error)
                        Exit Sub
                    End If
                    ' Neue Backups sperren und Überwachung anhalten
                    updateGestartet = True
                    hauptForm.UpdateVorbereiten()

                    ' Warten, bis laufende Sicherungen abgeschlossen sind
                    Dim backupsFertig As Boolean =
                     Await hauptForm.WarteAufBackupsAsync()

                    If Not backupsFertig Then
                        ' Update abbrechen und Überwachung wieder starten
                        hauptForm.UpdateAbbrechen()
                        updateGestartet = False

                        MessageBox.Show(
                         "Das Update wurde abgebrochen." & vbCrLf &
                         "Laufende Sicherungen konnten nicht innerhalb von 60 Sekunden abgeschlossen werden.",
                         "Update",
                         MessageBoxButtons.OK,
                        MessageBoxIcon.Warning)

                        Exit Sub
                    End If

                    Dim quellDatei As String = TextBoxUpdatePath.Text.Trim()
                    Dim zielDatei As String = Application.ExecutablePath
                    Dim prozessId As Integer = System.Diagnostics.Process.GetCurrentProcess().Id

                    Try
                        ' Der Update-Helfer ist eine temporäre Kopie dieser Anwendung.
                        ' Eine separate AutomaticBackupUpdater.exe wird nicht mehr benötigt.
                        UpdateManager.StartIntegratedUpdate(quellDatei, zielDatei, prozessId)
                    Catch updateStartEx As Exception
                        hauptForm.UpdateAbbrechen()
                        updateGestartet = False

                        MessageBox.Show(
                            "Das integrierte Update konnte nicht vorbereitet werden." & vbCrLf & vbCrLf & updateStartEx.Message,
                            "Updatefehler",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Error)
                        Exit Sub
                    End Try

                    MessageBox.Show(
                        "Das Update wird jetzt installiert. Die Anwendung schließt sich und startet nach erfolgreicher Aktualisierung automatisch neu.",
                        "Automatic Backup Maker – Update",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information)

                    Application.Exit()

                End If



            Else

                MessageBox.Show(
                    "Keine neuere Version gefunden oder Updatequelle nicht erreichbar.",
                    "Automatic Backup Maker - Update",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information)

            End If

        Catch ex As Exception

            ' Bei einem unerwarteten Fehler die Überwachung wieder aktivieren
            Dim hauptFormFehler As Form1 =
                Application.OpenForms.OfType(Of Form1)().FirstOrDefault()

            ' Backupüberwachung nur zurücksetzen,
            ' wenn die Updatevorbereitung begonnen hat
            If updateGestartet AndAlso hauptFormFehler IsNot Nothing Then
                hauptFormFehler.UpdateAbbrechen()
            End If

            MessageBox.Show(
                "Fehler bei der Updateprüfung:" & vbCrLf &
                ex.Message,
                "Updatefehler",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error)

        Finally
            ' Update-Button bei Abbruch oder Fehler wieder freigeben
            If Not Me.IsDisposed AndAlso Not Me.Disposing Then
                ButtonCheckUpdate.Enabled = True
            End If
        End Try

    End Sub
End Class