Imports System.IO
Imports System.IO.Compression
Imports System.Net.Mail
Imports System.Net.NetworkInformation
Imports System.Runtime.InteropServices
Imports Microsoft.Win32
Imports System.Diagnostics
Imports System.Configuration

Public Class Form1

    Private ReadOnly Property IstTestmodus As Boolean
        Get
            Return String.Equals(
            System.IO.Path.GetFullPath(Application.StartupPath).TrimEnd("\"c),
            "C:\Daten\BackupMaker_Test",
            StringComparison.OrdinalIgnoreCase)
        End Get
    End Property

    <DllImport("user32.dll", CharSet:=CharSet.Auto, SetLastError:=False)>
    Private Shared Function SendMessage(hWnd As IntPtr, msg As Integer, wParam As IntPtr, lParam As IntPtr) As IntPtr
    End Function

    <DllImport("user32.dll", SetLastError:=False)>
    Private Shared Function ReleaseCapture() As Boolean
    End Function

    Private Const WM_NCLBUTTONDOWN As Integer = &HA1
    Private Const HTCAPTION As Integer = 2

    Private Const PBM_SETSTATE As Integer = &H410
    Private Const PBST_NORMAL As Integer = 1
    Private Const PBST_ERROR As Integer = 2
    Private Const PBST_PAUSED As Integer = 3
    Private WatchDelaySeconds As Integer = 5
    Private WithEvents ButtonConfiguration As New Button()
    Private ButtonPlcChanges As Button = Nothing
    Private plcChangeToolTip As ToolTip = Nothing
    Private changeIntelligenceForm As FrmPlcChangeIntelligence = Nothing
    Private openingPlcChangeIntelligence As Boolean
    Private plcHistoryIndexed As Boolean = False
    Private configForm As Configuration
    Private helpForm As FrmHelp
    Private logbookForm As FrmLogbook
    Private restoreForm As FormRestore
    ' Kameraueberwachung laeuft weiter, wenn das Hauptfenster im Tray verborgen ist.
    Private cameraMonitorTimer As New System.Windows.Forms.Timer With {.Interval = 2000}
    Private cameraPollRunning As Boolean = False
    Private projectRowsLoading As Boolean = False
    Private applyingMainLayout As Boolean = False
    Private resizingMainForm As Boolean = False
    Private maskPreloadTimer As New System.Windows.Forms.Timer With {.Interval = 180}
    Private maskPreloadIndex As Integer = 0

    Private Async Sub CameraMonitorTick(sender As Object, e As EventArgs)
        If cameraPollRunning Then Return
        cameraPollRunning = True
        Try
            Dim message As String = Await System.Threading.Tasks.Task.Run(Function() CameraAlarmMonitor.Poll())
            If Not String.IsNullOrWhiteSpace(message) Then WriteLog(message)
        Catch ex As Exception
            WriteLog("Kamera-Monitor Fehler: " & ex.Message)
        Finally
            cameraPollRunning = False
        End Try
    End Sub

    Private _restoreAktiv As Boolean = False

    ' Alle aktuellen Meldungen sammeln
    Private infoLog As New List(Of String)
    Private Const MAX_LINES As Integer = 3 ' Anzahl Zeilen, die sichtbar bleiben

    Private Sub Button1_Click(sender As Object, e As EventArgs) Handles Button1.Click
        ' Keep the access countdown running while the window is hidden.

        ' Buttons sperren
        'Button1.Enabled = False
        Button2.Enabled = False
        HideProjectAdministration(False)
        RestoreMainWindowSize()

        Me.Hide()  ' Form komplett ausblenden
        NotifyIcon1.Visible = True
        NotifyIcon1.Text = "Automatic Backup Maker"
    End Sub

    ' Variable auf Form-Ebene (oben in Form1)
    Private originalSize As Size
    Private toggled As Boolean = False
    Private Const MAX_ZEILEN As Integer = 10
    Private layoutActive As Boolean = False
    Private logoPicture As PictureBox = Nothing
    Private dashboardHeader As Panel = Nothing
    Private dashboardNavigation As Panel = Nothing
    Private dashboardZipCard As Panel = Nothing
    Private dashboardCopyCard As Panel = Nothing
    Private dashboardWatchCard As Panel = Nothing
    Private dashboardTitle As Label = Nothing
    Private dashboardSubtitle As Label = Nothing
    Private dashboardSectionTitle As Label = Nothing
    Private dashboardZipValue As Label = Nothing
    Private dashboardCopyValue As Label = Nothing
    Private dashboardWatchValue As Label = Nothing
    Private dashboardCountRefreshRunning As Boolean
    Private dashboardCountRefreshPending As Boolean
    Private ButtonLogout As Button = Nothing
    Private ButtonMinimize As Button = Nothing
    Private ButtonGerman As Button
    Private ButtonEnglish As Button
    Private dashboardEnglish As Boolean
    Private accessStatusGerman As String
    Private accessStatusEnglish As String
    Private dailyTimer As New Timer()
    Private ReadOnly dailyMailSchedule As New DailyMailSchedule()
    Private dailyMailReportRunning As Boolean
    Private nextPlcHistoryProbeUtc As DateTime
    Private outputString As String
    Private stunde, minute, sekunde As Integer
    Private ReadOnly zipProjects As New List(Of DailyMailZipBackup)
    Private copyProjects As New List(Of String)
    Private watchProjects As New List(Of String)
    Private zipErrors As New List(Of String)
    Private copyErrors As New List(Of String)
    Private watchErrors As New List(Of String)
    Private failedProjectsToday As New List(Of String)
    Private test As Boolean = False
    Private activeWatchers As New List(Of FileSystemWatcher)

    ' Kontrolliert regelmäßig die WATCH-Überwachung
    Private WithEvents watchKontrollTimer As New Timer With {
    .Interval = 60000
}

    ' Überwachung laufender Sicherungen
    Private aktiveBackups As Integer = 0

    ' Verhindert neue Sicherungen während eines Updates
    Private updateVorbereitet As Integer = 0

    ' Gemeinsame Sperre für Backupstart und Updatefreigabe
    Private ReadOnly backupUpdateLock As New Object()

    ' Zeitpunkt der letzten Update-Unterbrechung
    Private updateUnterbrechungSeit As DateTime = DateTime.MinValue

    ' Prüfen, ob Sicherungen laufen
    Public ReadOnly Property BackupLaeuft As Boolean
        Get
            Return System.Threading.Interlocked.CompareExchange(
            aktiveBackups, 0, 0) > 0
        End Get
    End Property



    Private WithEvents ntpCheckTimer As New System.Windows.Forms.Timer With {.Interval = 3600000}
    Private ntpCheckRunning As Integer = 0

    Private Async Sub NtpCheckAsync()
        If System.Threading.Interlocked.Exchange(ntpCheckRunning, 1) <> 0 Then Return
        Try
            Dim server As String = ReadSetting(17).Trim()
            If String.IsNullOrWhiteSpace(server) Then server = "time.windows.com"
            Dim correct As Boolean = (ReadSetting(18).Trim() = "1")
            Dim result As String = Await System.Threading.Tasks.Task.Run(Function() NtpClockService.Check(server, correct))
            WriteLog("NTP: " & result.Replace(Environment.NewLine, " "))
        Catch ex As Exception
            WriteLog("NTP-Prüfung fehlgeschlagen: " & ex.Message)
        Finally
            System.Threading.Interlocked.Exchange(ntpCheckRunning, 0)
        End Try
    End Sub

    Private Sub ntpCheckTimer_Tick(sender As Object, e As EventArgs) Handles ntpCheckTimer.Tick
        NtpCheckAsync()
    End Sub

    ' Das VB-Application-Framework zeigt die MainForm beim Start automatisch an.
    ' Bereits vor dem Load-Ereignis transparent/minimiert schalten, damit kein
    ' Zwischenstand des mehrstufigen UI-Aufbaus sichtbar wird.
    Protected Overrides Sub OnLoad(e As EventArgs)
        Me.Opacity = 0
        Me.ShowInTaskbar = False
        Me.WindowState = FormWindowState.Minimized
        MyBase.OnLoad(e)
    End Sub

    Private Sub Form1_Load(sender As Object, e As EventArgs) Handles MyBase.Load
        IndustrialTheme.ApplyMain(Me)



        Dim bildPfad As String = System.IO.Path.Combine(
    Application.StartupPath, "Resources\Unbenannt.png")

        If System.IO.File.Exists(bildPfad) Then
            Try
                logoPicture = New PictureBox()
                logoPicture.Name = "MubeaLogoPicture"
                logoPicture.SizeMode = PictureBoxSizeMode.Zoom
                logoPicture.BackColor = Color.White
                logoPicture.SetBounds(24, 20, 310, 125)
                logoPicture.Image = CreateCroppedLogo(bildPfad)
                AddHandler logoPicture.MouseDown, AddressOf DashboardHeader_MouseDown
                Me.Controls.Add(logoPicture)
                logoPicture.BringToFront()
            Catch ex As Exception
                WriteLog("Mubea logo could not be loaded: " & ex.Message)
            End Try
        End If
        InitializeDashboardChrome()
        UpdateAutostart()

        ' Neue Hauptfenstergröße im Industrial-Design.
        originalSize = New Size(1040, 450)
        Me.ClientSize = originalSize
        Me.FormBorderStyle = FormBorderStyle.None
        Me.ControlBox = False
        Me.HelpButton = False
        Me.AutoSize = False
        Me.MaximumSize = Size.Empty
        Me.MinimumSize = New Size(836, 450)
        Me.MaximizeBox = False
        Me.MinimizeBox = False

        Me.Text = "Automatic Backup Maker v" &
          ErmittleProgrammVersion().ToString()

        ' Form unsichtbar starten
        Me.ShowInTaskbar = False
        Me.WindowState = FormWindowState.Minimized

        Me.Hide()  ' Form komplett ausblenden
        NotifyIcon1.Visible = True
        NotifyIcon1.Text = "Automatic Backup Maker"

        SetAccessStatus("ZUGRIFF ABGELAUFEN", "ACCESS EXPIRED")
            LabelTime.Visible = True
        LabelTime.ForeColor = Color.FromArgb(255, 138, 128)
        'Button1.Enabled = False
        Button2.Enabled = False

        ButtonOKDelete.Visible = False
        ButtonOKDelete.BackColor = Color.Yellow
        ButtonOKDelete.ForeColor = Color.Black
        ButtonOKDelete.Width = 50
        ButtonOKDelete.Height = Button4.Height
        ButtonOKDelete.Left = Button4.Right + 10
        ButtonOKDelete.Top = Button4.Top

        LabelSaveStatus.AutoSize = True
        LabelSaveStatus.Text = "" ' Anfangs leer
        LabelSaveStatus.Top = Button5.Top
        LabelSaveStatus.Left = Button5.Right + 10

        DataGridView1.AllowUserToAddRows = False
        ' Keep row/column dimensions fixed for the operator.
        DataGridView1.AllowUserToResizeColumns = False
        DataGridView1.AllowUserToResizeRows = False
        DataGridView1.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing
        DataGridView1.RowHeadersWidthSizeMode = DataGridViewRowHeadersWidthSizeMode.DisableResizing

        ' Grid intern vorbereiten: sichtbar kurz True, damit Styles greifen
        DataGridView1.Visible = False

        ToolStripMenuISettings.Enabled = False


        ' Spalten erstellen
        DataGridView1.ColumnCount = 5

        DataGridView1.Columns(0).Name = "Nr"
        DataGridView1.Columns(1).Name = "project"
        DataGridView1.Columns(2).Name = "project path"
        DataGridView1.Columns(3).Name = "path for save"
        DataGridView1.Columns(4).Name = "change time"
        'DataGridView1.Columns(5).Name = "Mode"

        DataGridView1.Columns(0).Width = 25
        DataGridView1.Columns(1).Width = 75
        DataGridView1.Columns(2).Width = 110
        DataGridView1.Columns(3).Width = 110
        DataGridView1.Columns(4).Width = 110


        Dim modeColumn As New DataGridViewComboBoxColumn With {
            .Name = "Mode",
            .Width = 88
            }

        modeColumn.Items.AddRange(
        New Object() {"ZIP", "ZIP_FOLDER", "COPY", "WATCH"})

        DataGridView1.Columns.Add(modeColumn)

        DataGridView1.RowHeadersVisible = True
        DataGridView1.RowHeadersWidth = 25
        DataGridView1.SelectionMode = DataGridViewSelectionMode.FullRowSelect
        DataGridView1.AutoSizeColumnsMode =
        DataGridViewAutoSizeColumnsMode.Fill

        DataGridView1.Columns(0).MinimumWidth = 25
        DataGridView1.Columns(0).FillWeight = 6

        DataGridView1.ScrollBars = ScrollBars.Vertical

        ' DataGridView aus CSV laden (wird später nach EnsureCSVExists erneut geladen)

        ' Die Tabelle bleibt waehrend des Starts verborgen. Kein Refresh/DoEvents:
        ' DoEvents konnte waehrend des Form-Aufbaus Ereignisse reentrant ausloesen.

        ' Timer konfigurieren
        infoTimer.Interval = 10000  ' 10 Sekunden
        AddHandler infoTimer.Tick, AddressOf InfoTimer_Tick

        ' CSV prüfen / erstellen
        EnsureCSVExists()
        ' DataGridView aus CSV laden
        LoadDataGridViewFromCSV()
        EnsureHelpFileExists()
        ' Timer starten
        SetupDailyTimer()
        If Not IstTestmodus Then
            Try
                dailyMailSchedule.LoadCheckpoint(DailyMailCheckpointPath())
            Catch ex As Exception
                WriteLog("Daily mail checkpoint could not be read: " & ex.Message)
            End Try
            Dim mailTimer As New Timer(components) With {.Interval = 30000}
            AddHandler mailTimer.Tick, AddressOf DailyMailTimer_Tick
            mailTimer.Start()
        End If
        ntpCheckTimer.Start()
        NtpCheckAsync()

        LoadWatchSettings()
        LadeUpdateUnterbrechung()
        StartWatchers()
        watchKontrollTimer.Start()

        ' Eine eventuell notwendige WATCH-Nachsicherung nach einem Update wird
        ' erst nach dem Start im Hintergrund ausgefuehrt. So blockiert sie nicht
        ' den Start der Bedienoberflaeche.
        StartWatchRecoveryInBackground()

        If PasswordProtectionEnabled() Then
            LockForPasswordEntry(False)
        Else
            GrantAccessWithoutPassword()
            ShowInfo(" password not active ", Color.Red)
        End If

        ShowInfo(" program was restarted ", Color.Green)
        IndustrialTheme.ApplyMain(Me)
        IndustrialTheme.Primary(ButtonPlcChanges)
        ApplyDashboardLanguage()
        ' Einheitliches Anwendungssymbol in der Benachrichtigungsleiste.
        ApplyBackupMakerIcon()

        ' Configuration button is part of the main window, not the tray menu.
        ButtonConfiguration.Name = "ButtonConfiguration"
        ButtonConfiguration.FlatStyle = FlatStyle.Flat
        ButtonConfiguration.FlatAppearance.BorderColor = Color.FromArgb(215, 223, 231)
        ButtonConfiguration.BackColor = IndustrialTheme.Blue
        ButtonConfiguration.ForeColor = Color.White
        ButtonConfiguration.FlatAppearance.BorderColor = IndustrialTheme.Blue
        ButtonConfiguration.FlatAppearance.MouseOverBackColor = IndustrialTheme.BlueHover
        ButtonConfiguration.Font = New Font("Segoe UI", 9.0F, FontStyle.Bold)
        ButtonConfiguration.Enabled = accessGranted
        Me.Controls.Add(ButtonConfiguration)

        ' Only Show and Exit remain in the notification-area menu.
        Dim trayMenu As ContextMenuStrip = NotifyIcon1.ContextMenuStrip
        If trayMenu IsNot Nothing Then
            trayMenu.Items.Clear()
            ToolStripMenuItemOpen.Text = "Show"
            ToolStripMenuItemClose.Text = "Exit"
            trayMenu.Items.Add(ToolStripMenuItemOpen)
            trayMenu.Items.Add(ToolStripMenuItemClose)
        End If
        HideProjectAdministration()
        RestoreMainWindowSize()
        AddHandler cameraMonitorTimer.Tick, AddressOf CameraMonitorTick
        cameraMonitorTimer.Start()

        ' Die Anwendung startet grundsaetzlich verborgen im Infobereich.
        ' Die Masken werden danach schrittweise vorbereitet, damit der Start
        ' und die Hintergrunddienste nicht durch einen langen UI-Aufbau blockieren.
        Me.Hide()
        NotifyIcon1.Visible = True
        StartMaskPreload()
    End Sub



    ' Embedded icon: no external file required for the Form1 title bar or tray.
    Private Sub ApplyBackupMakerIcon()
        Try
            Dim iconBase64 As String = _
            "AAABAAcAEBAAAAAAIAA6AwAAdgAAABgYAAAAACAAFAYAALADAAAgIAAAAAAgAJcJAADECQAAMDAAAAAAIAAzEwAAWxMAAEBAAAAAACAA+B8AAI" & _
            "4mAACAgAAAAAAgAFdsAACGRgAAAAAAAAAAIABkbAEA3bIAAIlQTkcNChoKAAAADUlIRFIAAAAQAAAAEAgGAAAAH/P/YQAAAwFJREFUeJylk99r" & _
            "m3UYxT/f933ze0ldtyVNunSNzHZlP9Q5mUPtWCljbEwvVNwsqBf+uhD0HxgDvfHCOxW8VVAQlCHipE6E2SluropzWZLVZhgX7ZI0TZM0SfPm+3" & _
            "28yEB37bk5cHg4PM/DOUpEhP/AiCAi2JbFHfptvlMFBwQEUAqtDbZtgVLcrDRIFxp07BBj8SATUQdQaCPYqj/fdzZGjNbiuq6IiOSLFTnxyhvi" & _
            "jM8IO08L0xfFPiVy7LwrH+VbIiKitRZjjBhjpL+RsnAchx/nM5x86U3ydR+PHH+M5PA6wVvvoeffZzbh8CF+LswXsSwLbfqXK2OM/L20xFtvv4" & _
            "vjC/FXscjWiRjp63XSi4s0unXaborowQdJDg2T/yrDlTOvMRj2oBCUiMi1TJajj59gx+695DO/Ip4mk9MzTB46yuwP13FicTq5OaZ3b+en32vs" & _
            "P3A/Lzx5ALfX6z+16xoUiuVSiWAgQKu1ETs4zNjOeyjUynz73VWmHj3IE8+d5MXnj3C5UOdsroNj232D6soq9XYLvA7lSpXl6hLN1SrZikspEK" & _
            "f00HG+3nIv3+dKiHIYRJNfrKKUwkKEyGCC8cMvE3nnM9pTz+JW/6AnPjpWAN1cR1eEM+kIr18KcToX5mx2jT0xBRgcbQyjI3FSew7x8Rd/QupV" & _
            "1JRLdlURy6xRLgnm509hYBs3nAA3IlHujibYnvBjDDhKKXxeeDjRIZaeY+u+ado7nqLVrRLyZDk1M0a76KPTWGZTIsWlzAI6uImBsBcRsCzLYv" & _
            "abOZR0efqZI0xEivSWLpPyd6HRxKzcIjC4kWgySXzoLiYf2EakeY0PPvkc27ZwelpTLpe5UtB8eaFEbMsAPUmQq/txwpu5b9cQ585lCKserYsL" & _
            "rNVWcNs1RmP+fhdsy2J0ZIRffjtPoN3j5oJizQRpRcbx7UpSKAitTof68gJBqROy19k87GH/vr0gt4MkQG21Sb3ZYt3VGFGIZeGKFzHgtV1sNJ" & _
            "YCn8chsiFEZEPg3yTyP/APy/Jv4fiNI+8AAAAASUVORK5CYIKJUE5HDQoaCgAAAA1JSERSAAAAGAAAABgIBgAAAOB3PfgAAAXbSURBVHicpZZd" & _
            "bFxHGYafOefs2XPWu+u/Xa9/NtnEiRvbxHVo0vwQmkZNSmoaccEFIEFuAAkhhEQFXEAl4BJaARcVhd4UlapNS0tQFAlIqUoiMEmdYJO6iZvYaf" & _
            "z/s95d73p3vefs2TnDhWNkFEpBzOV8M9877zvfvN8IpZTiQ4avFEop1lcKEAJNgCY+bCcY/ymo7ibWNA3EvdkUoNR66IOwhO/7/5aB9H0MXQdg" & _
            "PlPkyq00tzNVHC1Ma1sT+zttdjcKNlJ/kBD3MNg4taHrLGRLPP3z05w+f43FVRuCWyF6P7TY6CmTk8cMnuitoinBQx0G0r9XNmNzYikluq6j6z" & _
            "ovnBviW9/9EZmJSYhvg1AjwlegWWjxZmQixtk1n/Pz8FlV5VATaJaBUgqxSc5/SrQx6fs+Tz37Gs/84hU6e/voG3gcEYkxOniFmZujFDI3KUyn" & _
            "MXsewfjZD9i9C3ZezxE/P8JPvn0MKX20TTSMDcTFpSVefPl1AlaYQnaZz3xyN4lkJ27pBhNjc1QmZhGVcaz6ZVaiO3BWpwi/eobI0X00tMR45u" & _
            "WrHP1YJ586vB2vJjF0bZ2B53nKMAyuXh3moUcGOHT4CLt6url44S94apn4ljKV/HZEXQ+eHcBxA3hGMy1bYhTf+TP5+WWSO7sYGVmi/+jDXDr9" & _
            "VZA1DF1DCIGxQUbTdWLxGHaojus3bpFfydDZWk92oYW+/Uf53ne+yXxujUujU0wv5kl2dTLZDvuTzTz28QeYnEnz7K/e4vLfbnHkwfvwvBqGoW" & _
            "NsFHC54uI4LoXVIkro1NkWmtIouzA2Pk2zBbn8FJde+invqRShq+9yKGXw6ZOPkS+s0p5KceLYHn74+/eptHZxvF2gFGgbdVworuE4FSYnxpFO" & _
            "ER/JnRIUc4vYhskr1zTOm9tZOfF1Mg98jkli1HceJF2oMbOimFqukmhNsKde56nX5tB1Hd/30ZRS+AoqFZdKuUxb/z7KviA7O4t0yrilHOVyno" & _
            "Eul13FNMEbl2DtFuapL/Cbbb2cS7tIWaMhbNFgKhYWsxyMe4DEV2AIoeG6Lolt3cRTR9j7jSeZjDSy+MuXcM4+h6yWEYEoZ8csZr0wc2aK6qLG" & _
            "2jsuhTqbpy2D3miQVJNGY85j8N083/9EHbWqg6bZGEIIZE3SuiXJvhNf4a/Tkjv3N+EfOIV+4XfUMgs4EvZuBW/Bpq09zsLcKGLiJsoKUdINLm" & _
            "sBLpsmRqiFhBampyOAWwPbAkMIEJqOrRwePNDJxZEMpZkAlFNw/Hm0Pee4fW2U588MMVOIMvj2+zA2BPEs6DaYJtTHoCFGLRxlZ2cH8YiPQl83" & _
            "Qd/3VU36OFXJ8JzH1778JF29O2g79iXqnTWsxjBlVUKQoy1qEg1HyCysUh7/O567hqtFKTg+6Wyec8MOT3zxOD8+tRVXCoKGdhegJrlweZR0Wd" & _
            "JgKT7anSLgV3jx1V/T3tJCvuiCblKteayWHOojIaSUBAI6quYyMHCSO7NL/PYPb1MXjXC4L8nA8SPr70AIQXo5wx//NEh3Tw8zXgvBBQ/XU5Qb" & _
            "9nJttUZHMknI1pmYzrGjzaBY9REIQpbGSibDG8NpMitlApEEK9k5Xjh9hb39vSQ72tbdtFxxsS0TdIvnzrzHfe0h0gXJwb42hidWGF9YojEcZO" & _
            "R2hf7P9/PGWzeZT5dojSicioNbuk7E9JmayfGRHTZNjfVUnOpdu77r/ZlMlpX8EN0BSYNsJN5gMjeWIWHWURUJZt0oBx9PUUrGCMfzJD0HYy1N" & _
            "UBYxQ1Vy2SwJq0xh0cWMhagL2evW7Uup1hyXC4MjvHlxiPnlPJmCQ9FVOH6AqlGPV9eOiu+CrdvwPIm+nMbITRAoTBGsFQgKh0gQYlGLrW3NPP" & _
            "rwAQ4f6MMKmuuXrJSiJn1KZYfVUoWq51H1atTkesOVSiDRqPkGmhAYwkMXPgKFroEuBLquY1sm4ZCNbQUwAzqapiH+m1/F/zP+pSdvxvpfUTe3" & _
            "4s0t8x8uz7qShfnF1gAAAABJRU5ErkJggolQTkcNChoKAAAADUlIRFIAAAAgAAAAIAgGAAAAc3p69AAACV5JREFUeJzFl2lsXNUVx3/3bbN6PF" & _
            "7HzsRLTPaEJE5IE5ZAEaElZQe1RVR0+UJRK2iFaOlKW9ECH7oJoSJaRFEpVWnpQktoEagECKEEAjFxnDjGceJ9bM+MZ3sz85Z7+2FiUCBsHyqO" & _
            "3qf77tH73f8579xzhFJK8RGa8WEdlFLIE8hiYQ1QCDQBmng3z1Ob+KAKKKVQSqFp2nvukyeIhACl3h9ISCnfE0ABUkoMXQcglS2x9/A0faN5xv" & _
            "OKql5HrKmJFd11bOs2OL3+7eDvDfCeIaiJozB0nYmZHPc9vJNHnnqNI5MV8ENgtECoC2JLoKkDa1kLF54puHMztArJeEXRm9DfDM+HApBSoes1" & _
            "uR9+so8f3Xk3QweOQCAG8cXosQQikkTFeqBlLTQGcUzYOaZ4LeTTrVW4JB5gU7uGKyUapyY4KQRKKXxfogDLNMgWPW68/Xc8fN/9IBTRxd1Y8Q" & _
            "TVsqSaGcPzJKgwhBKI1edjXLIDtdLEi0lWJnTOOJTh5sYKvesW4fsS7RQynAQgxFsbpmfS3HDrPezds4e1vRtp23Aup21dhxZu4HDfCMcPH2Rm" & _
            "fJp8eoDM6Bu402kCifXov72b+u46zo/7GIeyvHrHX3n6getojYeQUr0Dwlg4uRCCdCbDnpdeYy6dIVuo0hot8bmrzyKxeAnxesgMvsJULk1p9B" & _
            "j5oUmU9wbx5hT50mpcqxNj/SrC6TRLG6IkkwZLNrfw0LES37/3WX79nR0oJEqdfFAhpVS+72MYBs8+t5sLd1zOhk1bOHfbOXR0dfHcc89ypP8A" & _
            "HSuayZSPkJ2KUJgPoYJRZKhA2YZKOY5oSuLPTeGPDGG09GB2LSHatoTZV45iJOI8/+gP2Lo0gOtJDE3U/tO3J6FhmEQjIZSU9O3v44UXX2ZsfI" & _
            "xCNk2020P3NZKLl7Pi8kspehqeHqFQFVQcD2nGWH3WShqZ4Fff/TG3XLmMkZEJ+rc0cGDfMPf9/hm2/HAHni/RNf3NlDwJQEqJVBAKR2hqacWb" & _
            "mcMKhFjSYBItn8bgaIpFyxv40qc/SUd7A8em53l1cJL+w0cx6wKEUmMMH97NxRecy1XXXosVDGAX8kyNT/KNu/5Mfv4c6uNRXM/H0HQQcFJZsy" & _
            "sO0peUSjapVIr5fAGFhiEdAha4OBwbm2B6fJj2mGRk/15e+eeD/OPBX/DScIaX9+5hdHyMO799Pbqu4VVKFMsu7YvbWbysk1seG2HAFghAUct9" & _
            "rZaEtYpXtCtUHQfbLpGdz9NYH6Eh5DNctjieLWMXC4QNeOF4K3874DKstXLM7GG2YSsD2RjP/neU8KKr8T2NQymfvBckFI3zlxcm+OrlZzC27z" & _
            "jbf54m7+loJ0q1sSC94yqKpTJS+mRmUyilYeodzGayWFaQaqlItTCH3t5JV9xlvGqQXrmG+sRKYmsKhGIR6jt1jGaD4QoYCMbSFWJBwbb1HRSy" & _
            "k1y2wWK0f5Ko1YTn+2iaXlNAKoUvFY7r4VUKNPWsZv1lVzCTLVCYSVMuFrCLWTRZZS6TJxbIcuNah+7du9Aeupfqb64nbTvMbdzGMyvO5NYRyL" & _
            "sOlq4hPY2QEKRn5/n7C1P0dkawhEPV9RHihAJCaJQrZTqXrSPSupnFG8/kvF9+E7VzmMHHH8V+8Smc7CSe65CIhdgz0c3Ei4o+cxEHrApFMUNk" & _
            "OE15PgZhjf2RCLeFNVY2SrqiilA1gz81y+tHK3zriigVuwwiAKgFAIHvebR1dbFxx03M5DLsGnJ5KXga8rO3Yhw8SqZvF5j1lGSEzkiK5oYVxE" & _
            "8/jeUdPeQae8hnC4jyDESDOJrOoKcYFApMn0BbG92FJKXKEU7vDmBXJeGwBogFABCaTshU9G7eyJMHDnGoZFIqSIx0GXPVp4irHKXhQQq2i6eZ" & _
            "bG212PPgAeaPvUFu158QyV70tgtg1gHTQgQCEAijNB234jOUVqxINtHRpOEr3izJQkqpPF9StKtkyz7P981xx64UE2UPp3kpbrkN5iHcnMJN78" & _
            "b99+Mkuldy9lnn8PJkkLG5POx/HqqjEE6CbtS6kGAE4k0QrkNPtKKqVT7TE+BnN63CMizidUF0Xa8poGkC09AJaj7rV7aw4bnDjNzzdc758vdw" & _
            "Vl1BosEmqIO15CICF1+NbhXAnuH6kIZlJUmlu6lOTCNSR3DdChVRR8ExyBTL2O48/UePYdev42O9i4hYOmj6m/dBLQRAOBQgWyhTLLlsOb2OLf" & _
            "feweWfOJt4DAaHjlOtVmmsi9F/cBBH6bS2J0BAWNMJdkUotxjMZdrxnCrxWASERs/SVRwdnWDnE8/z5MAATcEmCnaURYl6lPJrIfA8T+m6zoGD" & _
            "gzyyczet7e2s6m6jO9mC60N7S5zbfvJTPLdCtC5O26IkUkE+nyObzXN0Yo5kayPlYo6ORQmaGuP0vd7H1s0bOe/j2xkenWYqlSI9O8nEdJZcZo" & _
            "6bv/J5NvWuw/d9jIWe9PDQMZxqlWRTlH1jLv2z82xc2sjhQ1m2X/VF9o8UqLM8AuF6WprryebzmCWNq5fVU6xUSNtQtW0aQjrta7YxM5PmP32z" & _
            "jE/nqdg+c3MB2uoaGBsd5eChITb1rkMphbEQC03XEULDNEz+tXeOvO3wWmeMl4eLbOiJs25FK3f9cYQz19i0tRRJZau8OJCncFEHsViI2+/fzx" & _
            "lrmgn6RUKmxpGjKZa3m+Tmi0QteLV/kmsuWkxdXRTdsBa6gRMNCWDbZfL5HJlcjh6Roqr7NDge25PgFiZIH5zi0m6fsKaRHcsRFXDNpjBfuKqH" & _
            "p58Y4MrlHiF/FOk7KMfhrARYmo2lcpieZE2rQzU/Q75QYEF1IUD4vq98X7J3Xz8P/OEx8kUbT+roVhgzEEboFqUKlDwLLdJEOdCKE+vATCZpW2" & _
            "tiajA14EM2izc1RLA0hapkMfwSyitRLuaRXpmA5mBoimRbE1+74TrWrlqKpokTdcDzyBVsXh8Y5qV9BxkZmyY1lyNbrFCs+LhKw8XCN+rwA3Fk" & _
            "pA0/1oHf0I7QBHp+DlGYwCylEKUZAsrGwiGgS2IhncZYmOZ4lCWd7WzuXc3qZV3URUOYpvFWU+p5PhXHpWRXKdkVqo6H4/m4rofrSxS1NspXAh" & _
            "8NJQw8WbvbdU1i1FYRSDRAF7X6ommCgGkQClqEgxbBgEkoaNU+LsQHH83+X3bKwaSG9G5c7zd9nspPLDzvfPNRK/A/lRF+GS3GwQUAAAAASUVO" & _
            "RK5CYIKJUE5HDQoaCgAAAA1JSERSAAAAMAAAADAIBgAAAFcC+YcAABL6SURBVHic1Zp5kFxXdcZ/976l9+7pmZ5Ns2lGu6zBRrawLIwwYJlAcC" & _
            "BUGZzFJkBBAkUKCodAAkUgKRKzZHcqiZMUi+0QAwYMBpzICMsijjdJSNYymtE6+0xP79tb780fM9ps45CCLJw/enm9vPO9c75zvnvPE1przc+x" & _
            "yf9rB35aM/8n/lSvPFwaWiFA/A+c62cGQGuNBgQCIQAB4nIIaA0hy2GXPyM04sdzYNmdF/vsotMgxMXvhkDdh4YPAWAbkLYgfknCqpUIGeL8e3" & _
            "0R/H/DzBfnsPqxILRWAEi5fLkXy00Oncrz9ESeozNVpks+5ZYksJKYyQ4yXR0MDqS4etBkV59gS0aDEIRqOXqmIQCN/vGnfEETSqn/XhXSoNHL" & _
            "OS0kU4tVHtz9BA8+8jT7J/KUKh5oG8wUmG0QyUGkE2JdkO6ErnaS6xK8ajP8zkbY2StACMYXAnIpSTYmXjT2PxWA89GSUtBwNd/+wQHu+of7eP" & _
            "LgGIGOQLwDaacQVgqsDFg5tN2FjvVCrAOibYh4ApUQ0COIrIU7hhWvp84fV6N8pFtx/dooodIYF0hy3r0XhvQTkPhivgshEGgOnaly1z3f4557" & _
            "78VtOZiJDKawUCpEhwpt22AlIZqDWBe6rQ8SXRAFnVCIrMZoF3gG3OXBl/MhmbUW0zUfIQT6OeT/cT79lwDOX3GlFYaUaK355z3jfPqu+3j2h3" & _
            "vAAAJNUGmAHYN0O4YKCcuTEIagIyBsiHdBbhQx+gpYux5WQWBrRA6qSUm8o50r0pq9R+rsaK8ytLqTMFQr/Hohu3j8BVNIa43WGqWWn03TRKP5" & _
            "o7u/z5/e9SXqpw8TzbaTyK2ie+Nm+ke3kFo1yPy5OqWJI1RmjtIqz+GEGt/18ct5qBfBjyIHbyT+q+9G/+JaGhlJxoANtubKQYP5b8xSfmg33/" & _
            "rrt5BJRlFKvwiIFwEAl5dFrTV//o8Pcvc/fZOkLNO3ZgO5wY10rN9Ksr+fbM7AcVwW8h75fI1i2aVarlMtlaktTVDJH6Ow4IBTQc+NI+sx0n9/" & _
            "L60bNzESKIZTks1dEu+Ix1+9+Q/5wAd28bn37oSVlBWX1dbLKf4CKaQJQ0XLDRgfn2BsfIK5xTKP7n2M4VyVRKaDl1w5THsuDeEY0cU5pNOBME" & _
            "3S5Twzp8dZHDtF/uxJGsEM0a4KHX1xCtMvQ7QPYCa66Xjfe6jftIWRCIykDPpt6DI87PUWVns3n//S97lu6wbe8vJe/EBhSFb6g+C5nFiJwDKq" & _
            "MAgwLYuHvvMwH/n4pxgYGGBwaIRt23fQ1dmO57SYmTrLgWeewjAjbNp8JWdOn+bk2ZMsLCxQKpQR0kRYFtpM03XVBPOzUUInxtxEG3T3IoSBKe" & _
            "NEpUF6zRW0b97Kmqu3sOGqGJEAPveOb9H80RfYcftv8sAfvIbujEEYauRlIC7aSgTEheAANJotjh74D+rVCoVCkTMnx9j5ylcyPbvI1Mwsx44c" & _
            "xKk3OXbmaRbLZ+jdoInptQhrLYFU1F1Fy1eMPdmH1wBEjEjSQhsG2mviTx7Ar+apPXMfMyR5FgsyQxBbD34Fo6eXg4/t5atPXctv35RBaRD6fG" & _
            "rzQgCec9CyiCVTJBJJLDtKtdbgiSf3c2ZymjAMqDca0PJoH4CuTT2E8wEzZYWVTJPr6odIEiIphB1DSxtPG2hlYMTbaBtaz5p1ksTSBN/9ync4" & _
            "/MwzvP9XbmTu1DgHDh/ijNOHU3VoHT/E/Q/u4PadbyAd0QShviCdL+XEZQDOqwqtNEGgEIZBNBYjlm2jq6uH2YU8YWgipQlxzfxYinojguE1cO" & _
            "0If3bnR4hEU9RaLkIaLNU8pvM1loo16rUqjlMn0pgjxnquevn1VHyL00eP83sf/iCmHWFmdpGZ6XnGJ6bY/+R+vvLIt9l3aBu/eG03QRhgGc/X" & _
            "SuZF5y8Wo1AptA7Q4bIwCcMQx3FwXA/TkBjCYGO8QSrXzkJKsLSYpxEoHvnhQT74lh0MDg2yWKwzs9SgNx5wsLlIwXHIDvQQSJPW049w5ye/ho" & _
            "gmefctuzj47AmiEYuIbdHRkeCGVS/hpl1beebY7/OdBx7kDde+Cx1qlBSIFT/PR+GSCFwUvy3XxbQTaAStZgvPAI2B7/v4niYMNW2Gg4WPG9hU" & _
            "ywV0NEG52mRqdomhwVWMnTjD0bFTnDl9iod3P0Kxpem99hbah0fpnj5OvjbDx99zB29/yxuZXSjgeT71pkOz5dFs1hnp72RgdBN7qpppBN1xA0" & _
            "tD+Jyqf4nA1YRhiAY8L8CpF2k267Qch3qtTrlSxbZtenq6MCzBvmKUMxUft1HD9QOcapGlpSLpdARDCpKmRqgQ1/NxPIVLhHwQY65YZf/4GK0d" & _
            "HyM3vI2pxSpnCorQiNGRy3HF+iGOzLg8MzbDHbfeyPz+GTa8/zCv+lrAo/PLje1SDBcioJQmCBWur2m0XMxoijBUOK0m6BBpx7hy0zCnThzBko" & _
            "ImJk6g8DyXIFTEbMj1jvKJr6d4TdlBtdIsmEPkYyaVbJWmilOOXcHcsWeR85JQSnpxqAZtFGp1SnUPiebadRlCI8ED+47z4Vtfwt/esY1DZwt8" & _
            "5r5JdueGuKHXQGmQK9rMPM9epZeJq0WA47iEXgPXdTBaTaTQxDScOH6MkyeOkugYwDRtVKhwW020W6OponTGyrzmJYLjNcl4bhB77WoKL7uGzP" & _
            "Y30joLq9MNZG+TxqpdWIUzePHNqKZCCYOIqTGE5uDpMtvXp9nQeyU/Gpums7+XLX4J6cywLTcCKLQSF5Z05nLyLEdAaQ1K4Xk+UhporSgVizjN" & _
            "Jo2mz8iaYQY3b+fc2dNEIxEa1SL1wiyhWyURj3Pi1AxvfEWet1+3ir1PTHDqpGKm1qL15GGqzQqVm34L87rryPzCdcRDh48bJq+r1rg2YlAKFI" & _
            "HnE4Sa7lyMduDwUpX2tMm39p6G9Fau7FZ4bsByQTWfS2INWhMq8IOAMNTUa02ufdM72LJrG4/d/wA/enwfYbOEiCcxrQhB4AMa04riuR4NpwWm" & _
            "RQiMTS1yZGKOyelFDu/Zg1edI7rmzZTsXvJRBbEopGDJlojWPKODHbha4DkaQsl8oUkzgFKhzOMTLTbu6KQz4lFrKWIR84K8v6SMAkLSajbZuG" & _
            "UrHWtfSeHkk1x5882svuVazJ1vZOSJJzj21S8xt/s7eNU8sfgw0rQJ3ICEdDBzo3zl6SxtfQpfxRGyDWEFkFmFapax5s4iOvsQgYJQox2YS6e5" & _
            "N2Ex0tKsSUDGdvFdWFwosrRYxF9qMVuM8LrhOEK7eIEkahvPJ/GFHhCG9A4Os+UNH2Dvn/0GhWZIaS5kbEZRHN6O86HtdL1tDvfv/oTC3nvw/Z" & _
            "DQayDpY023hWlKPvZISKXnCrxOTX7ewc9sh5MFAtrRxfLySj4ehajJ4kLIYmBw0AiIxjTptEV7VpJOrSG32cT54r9A5GquGRS0/AC0jXghNSqE" & _
            "QEqBMC2S8Rij23fwePIVVLw4Tt1g0dFMN31CQxD513/H/+H3UU6IiGVBpJCpXvYfPsbH3tHDJ1/RzdcPFCikIuTbDQ5icMho0igVMdwRQgmiGQ" & _
            "PDQEixwkKJU9I4M4pFIcCwGBndSGWqRaSng02rBE4AtnV5N74sAssgJJYlWd2XoXvDNipVj7my5lxNgJIYniDSP4p19c3Un/0uWtmQtlDJDEF6" & _
            "kJmyzVwl5OC+ceZLHsVSmcef2Ys7eQyrtwe95Teh2ULHogjDRAsDYRpgR5CGCaYEy0S5LpWFgELNYPRlbXSnNYEyiBkSIcXzO7EQy4t1Q4BlCI" & _
            "YyId2rByi5HvN1QZvQlBsCVdTUzQ2033InfW/9NRqP38PCU8fw86c5u+9hqjfuxE4bqLYhXL9OoylRdhajbQTlB4jqIrJWhYYFxoojVhQdiaPt" & _
            "KFg2mDZoCc0MRPq4aiRGzFJoYWJc4vzzU0gITCkw0PTGfUZH29kXG0B98VGsxWnab/91irMK3QhYKteptA2x6oaPYm8ao7F3L9Wj+/njT3yah7" & _
            "8+ylLYSyXZRyHoxNejINpg6SloPQKRHjCNldQJwY5ALAHRBNgxRCyOMCycYgjtA1w9bCMAuZIhUsjLAZx3XkqJYQhsS2LUG7z6VVfwgzsfofm9" & _
            "z9KkRK6rh+ia6zHzVSy7glH2aO3WdA+sxnjtNsSbIZEq0ihNYuRn2JhYwLRilNemaTXW4+Z7ENNHoHKOQPl4Mo4ns/gaQuWh3BrKN2hUDDCTNO" & _
            "OC+MhqNnQrFJK4JTEN+cIcEFJgGBLLNGhLxvCDFkPdbdxyYxtfOJrlU5/+HD093YhslWzMoD+3GiGWd+i074NqIGwTGe0gnshhs5X0yn8HQA0I" & _
            "FeDdQui6+L6HUgFa2lQbDo2mx8JSiVK1zuTUPH/zD4+yeDbOuuvXMdihicYTWAZIKS9LoQuL+mU5LVBaMDG5yFzFpeJJjo+foificcN1V6HCgK" & _
            "gh6O/v5pOf/gu2X/NS8ksF+voG2Lvvh5w6N8dgXw+pZIqlco2h/l6kaREzIZPNspRfIAxDjo2fAR2yad0wpmEwduQIv3b7bcRTHZw8O021VuP4" & _
            "0WN8Y88kO1/9cm6+vp/B3hwb1w4i0YBGLm8NrgBY2aQNgoDP/8tDnJ2vks22saq3i1TMoqu9DdOQWLZFti1DIT/HL936bq7ZuoVcZ47eXA5l2A" & _
            "ghSSXjnDxzltFNG/j8Vx/GDwLq1Spvev2reeyxfYwMDbBh3QjduXae2r+fudlZ3vPO20hnO8lkO5mcWWAhX6BRr9FolKk1PaqlMo1ahas2j/DB" & _
            "970T0zQv8FYopbRSCsMwGDsxwZ/ffT/r1q4lmUyQzaQY7u8klYgjLRuA1b3t7Hl8P0Gjiut7tHzFgf2HuP3tb+Pc5AzDa4Y58KNnmZqa4rU7t5" & _
            "MvlHCUpJjPk8lmqDdayMBl1cAQfn2JuWKdE4cPcMutv0os2cZCvkC+VKVSq1MqlqhVKxQLBVqNOvPzc/zlnR9l08b1hGGIlPLyPtB0PAzDREiD" & _
            "RCKBFUvzme8tYAmTX7+hH2FIPv71w/zjb13DZ787zdGpBjvXJhncdR0PPVul0Oyknonidl6NEX8pdx8NWd/dzYdf180nH5pDtsdpX6X4/rES7+" & _
            "xr43MPaj56yw7mzE3sGXOYmTnCXNEhYYPXaLA4X2VVT4SBrh7mpiaJx2I4jnepy5cDOB8JpZb3Yjxt8vS5kBQeh6Zb1FqKbxxyuenRc3zziSV+" & _
            "962bePTAPF948Di33TxMLJnkqYk6lZbP0xNNulIm39i9yC9fleCxE00OTUyTlS7xzhyj7UW+vGeJXaMd3POvJymXqnzibVfy5b/Zx7tuXs/u8S" & _
            "WiWnLwRIV1g11Iw0Aa5rJi5uIS2ITl4QKhwvdDhBDU63Vq9TimKxAnD5LpSPDMnmkm8w65yRL33d9D0g0RZz2C8Smi5yZZOlSku7uDYtPBdUNS" & _
            "Cw0qgcEdt16DnUySmfw3xPF5CkozvL6N+895dE2f4YGvzGLPF/DnKkwfNzGLZ3FKaWR5ivFTS2zdNkDgVPFdFymXFzPLvl/aiTWEWuH7AbVqlb" & _
            "ZsFsdxSRgRNnaZtCUEw/0ZVndnWPeGLZw4NYcWgrvvP8zLtvbx3tu2UGlqEqkoJ842WTXQwY41/WQ6Urz1rZuZX9D092W5rb+NqKmYPjtLGIS8" & _
            "7l3X8dTBk+wczdH96hGOjU3y0nUdTJ2eoScj2bhrhNmZApWKQGmF53tIKVeioC+W0TBUtByXhcUid919L7OLJZLJOEKaZNraSSRTRCIRDNPGMG" & _
            "0cTyGkhRsa+JjUgghhtI0wkkGnOjAyNlYWMj1giZD6vEG9BEFNIesFRH0Jy6sQER5uo4YIXeKWotlq4Laa1BoNfLeB7zRA+YSBh+e5XLVlPR96" & _
            "/7tIJmJEbOsiiYUAQwri8Shvuvm17P7BfzBx6hwzC0UWi89Srjk0PU0rEOgAwABtgoiAlYJ4FiJtkOqBdA9k+6Cnh+hQHBkRNM+1IF+C8jxUFq" & _
            "AyA7UFcKsQ1kG7oBykERCRIYmISTJmkowadGSTDK7qZOP6EV77mh0rM4qLG4wX+kAQhjRbDsVyncWlClOzCywulanU6tQaLVotl5YX4HgBgQYv" & _
            "0PhKoAyLQNiEIkJoxAitFMpK41tZWiKJQBDRDSKqgvSrGEEdM2gigiY2HpbQmEJhSo1tCGxTEotYJONREvEYmVSCrlyWnq4OunMZspkkiXgU0z" & _
            "Qv9oHzrA7D5W2QZsuj3mhRb7q0HA/XDwgCheeHBGFIECqCUKPEsrDSQqIQhBhoaaCliRaSkBWNpRVSh0gdYqAQKAgDpNDLIg29ojL1spw3JRHL" & _
            "JBa1iUZsYlGLWDRCIhYhGrEwTQMplwXdZWPW5cHGChilLhtyXKhWlwywnz9YOL85Ji6WOrG8YLl8Y/ySX+rnD8GFECtDxJVF1gWxKS6k0HlF9y" & _
            "Jz4p8P+4km9fp5L/4X7Ce8NeEnAiCe9+L/j/3c363ynw5ESa+VkWm1AAAAAElFTkSuQmCCiVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACq" & _
            "aXHeAAAfv0lEQVR4nO2bd5idV33nP+ect90+fUa9y1Z1kS1LGIfimNgUGxJCDQuEJJtgSEIIpCzshk2AbELYhWxIoziFuGAMtgGLZsvGVZYsWb" & _
            "KsXkYzo+kzt7/3Leec/eOOii0bstkQ9nmS8zzvzNx733nf9/c9v/79XWGttfw7XvIn/QA/6fUfAPykH+AnvZx/y5tZa2k7HHHuveedIwEh+Ddb" & _
            "4sftBM8ILV9Qquff+tw5qW2DIX/MYAhjzI8FAGstUp6zMKM1tZZmOjRMhIKZFlQSSYxCOZKsBwNZWJqD+YEF1f4/bcFaUOL51//X0ZTzTMBy/g" & _
            "4873Yv8tnc+2c+PrPbUiCEIElTJsshh0bK7Dsxy97BGY5P1Bgvt6g1Na1UYZ0sTrYTWegh6O2iYyDPsn6PrfME1/dZ1nULkG0gsG2NsFikFPxw" & _
            "3f1h8pxb/2oaYK1FCIHA0oo1p6frPLbnKA88tpfH9g1ycrRCsxGBVaCy4BTah1sEpwRuCYJOZK4D2VWChUVKyzx+ap7l5mVw7eI2EKmxOEIwPG" & _
            "tY0Pn/7sNfBIDz0fsRSNpzOxLHCTMNzeN7jnDbXffxwCNPMVFugpMDr4D08gg3B24eVB4ri23B/U6s1wleHuvmQGYRXgAFhV0EmWWWn++H31kO" & _
            "a/skX3s25t5xzWcucyl0OBhjEP9Ce3iRKCBe5O/nC39O5cu1kBOTEX9/x33cettXGJ+aRQYFVJDHqixID2sFNjFgEnBSrCtAStAekAGRA7eEyP" & _
            "tQtNgAlIFkRnB7Ho4c0Vx373HuW7OIRZ2S48MhG0t5zAv4iHMO9ocD8wIAvNCOnzXycxe1FotACsvR4TKPHprmc397G088+D1k4OHmSmgjsakG" & _
            "0wJhwXUg8CAoQdANfj/C68AW+iDbA04GhMD6GjIC0SnQRRB50FiO9SjGl/ciel0WJpaTVcElQvDCgex8GV5co3+ED2iffP4NzodCCctDe0a465" & _
            "Fj/OOXbmH69EncXI401W3BYw1pCm4AuW5wM+3XJgU8BB7ggdeB7VgK8zcgLl4HSwrYLCA05AWiW0AJrAPFrGCVNawpCLq/NcUfvT4gXypgtEac" & _
            "jTo/bPf/LwE4H1w798Nai+NIvrb9ALd8ay/fuv0W0to0KAeiCJA4xV6KvX1klyxHuF3IZpWkOkZz8gRxbYpWK8TopA2INpACqQe5VYi1r8N59Y" & _
            "14r+ijkQGkhRzkJCxxLH2+5dJ5ij2fOUnXqR/w5U++ES8IYM4R/yihz18/JBM8J7y1YK05+9p1HW699zE++fkH2PeD+1BE9PTOI5vN03Px5czb" & _
            "sImlm1bTuWA+xZxg8ETEyb0nmR46Tm36NFFtkiRJiIRPkibUJ06TVkfQjWmoH8Y++QekO+/Af+g9DNz8cmY39JGklm4FXQF0uZBV0LMkz71/f4" & _
            "I/vv1pPvq2y8FxXwSEF/cDLwqAtaIttLE4rsP5ZcOjO/bxhTvuJ185xNWX9LNgyVK8Uh/zV2wg17+QTM9CdFIlXz7JxIka2VAzr8vSneuikc6n" & _
            "2nRImxXqlRmqo0cpZi1TwwXqXhGKC7HddezkQeoPfBh36y3Yy3rpSg19nqTkQacnyKFZuLKbeKzM7d94iqUDXbzr+lWkGuSZhPsCIC7UBOfFTh" & _
            "DCIqUCBWEr4tChQ4xPlTl6Yohvf+d7RJOnCTyHQkcPF61ZSXdPD9CkMbqD6PQTZEvzcXp7WdzXgycCpqqTHDs+yeSzzzJ69CDV00eYbY5hhGX9" & _
            "60YZO7UVK+cjszmsE5Dv/2k6/+BDjG9dTrECC7OSDiel4EBegactPf0KsWQjxx/5Dn+3ah2XL+9g4+o+0lTPJUp2Llv8Z2nAOeGN0UipuH/7Q9" & _
            "z33R+QyRc5fuQQmXyRNesu5VXXv4Y4jihPj3F6eJjho/sYO+WxeMlyVq6+CD/wKdcaDA0e4vj37+HYkcMMHRukWh5HowiCDDab5fIbq+zb0Uc2" & _
            "txDTSBBJBYI+hE2xvSuoPDhM7qET9KxeQXbFfEoLPfp7YUEWetCoAcitWk/twDb2PfwQf7tqPn+2pAPlus9x3EKcke1CIF7QBIyxKCV44omdfO" & _
            "oTH2PhspWsWbuBdf3z8RxYMK+frs4SYWs15UqFo4cP8vW77uT02DSDgyPs2fUUk9OjlOsj+G4H2VwPbibDxauupVKtki30cHpqkLg8S2NEs+fr" & _
            "GaKJCrgJ1nVAODSe2gb3fAaBxywlRH4ZweLL6Fx/FX2XrGLRZQOEJxSN/ceR3VmmTzzL/U8c5fuX9nPD5S5xAkpy1m+dA+FFAbjww1w+T5ANMD" & _
            "rhxMmTDA6eRKcJW7duZf7CxTy+YxfTM7PUqmXGTx9neGiY+csWEyw+gKf6ePNvdbHvez0U5FZODR+iVqsxNT2FrjQJGw0mv7sUaZs0G0UyBQGe" & _
            "j81kwaSYfIF4YAm2VgFbxZodhAe2Ez5b5fQdLnu8i0HNR4kKcvVWqE4z/OT3uWvLJq5dn8VxFMbac9HfvjAIz9WAubT2nPYItE6x1lAqdZLN5Q" & _
            "ibdWZmqwyP7WZ6ZhYpJX4Q4PkBOc9DFhKue0snd/65S3IioDZmGWkeJsi4lAaWUxhYjdPZi8BF5LOkkUS7PtZ6CCERboDfMY+ueT30lqZJTh3i" & _
            "yW0Psm/PM8guw+tfsYmoPMnTTz7G8NRetLccPVsBoHriaZ545El2veQ6tl6kSBOQ4pxDfKEK0jkrOeK5yR7teO9ligSZPMpx8DwPyDJ/wSLGJy" & _
            "eZrVQxWmO0wVpBnEboise2z/VTG61z4n7F0HCZd7337Vxy1asYmaphjUUbQ2ogsYZWbKjVW1RrDYzR4Fj8vEv/QAfrL53Hxa9fzwd//ed43wc+" & _
            "y1PbtvEXn/5vBJmA0dNjnBiaYO+BEXbu3M/Tzw5xdKzGwQfv5r6XrWXrRcvam3lGPM4Lj+cpgnO++l+YUQoa5SmauSxKOUilkELieS5xHJOmab" & _
            "tpoRRCSvxsEUf6JC2XbBYm/QLGGyTTt4JNq3rZdFE/Rjo4jkMzgZPjdU6NVZgsN8nkGjRrVcJGnXRsL5P1EZ481c9uM02jNsX+Z07S4aREcUoz" & _
            "rOC4Pgvm9bBiST9vfM2VpIlmbHSCX3jPx/nmfd/nd3/+nfi+i0712b29QPoLTOB5HZokTfGzeRwlMcZiDWhjiKKIOE7Q2mCFQAI+gq25WWodq2" & _
            "jm+hk7dYJYC9KoyRP7jqFqM3zgl26iu7NAvRkxOlnG69DM910OpHWOzU4QeJLuJYvpWrSU4wePkp3ZxSPbv8ue/Yd4z3t+mZK/miMnR0iiiP6e" & _
            "DpSSNEJNHMeEUUyxu4uXbl3Jnd+5l0OHr+PSDUsIU4PjyDNbDIjnmMEFUcDatpAAURzjeDn8bIk4ahF5HlEUUa5UCVuts+0uYUEg6VINoqRBOd" & _
            "aEYZMwtbTCJsVCgWozZrYa0tVZpFxt8oPH9lCr15mcmOC73/seo5OztAgoLLuCpa98B82DB1hfmGFs7DTLF3Xyxx/5FRID5XKFci2k0WhSqzdJ" & _
            "U43rOixZ0I9SEq+7G7NkAbsnJ7lMLCHvCRCC9IKMvw3Gc30AYKwl1QYLaG1olE9T8RXZQidh2CSJI2ZmZ4nihDAM2/+jE1rG8FijAz9jsW5MK4" & _
            "poJQZr2gWRtAajLdqAFRKkxKCItSA2Eutk0CJLS+WIWjG1VsyhoWeIt76WpSvX0aw3GZqN8F3FQE8H7kAXiba0WjEz1ZDb79vB+97+Ct5x06v4" & _
            "x+238dHtmvtEk03LfV7VAZcVBdo+pwx6ng+wbe9vtCFNNYmGOElw/RwCiKMIKRVpktBoNEAIVixbTGcxR7la5+HTgxwtZ+jLxOTdJnEcY3EgTT" & _
            "ny9OM4V1xPJqdwZDufd22KpwRKOVgUGoWRGWpON6MmT2XsNOVGmenkRl5amcLP+swMh4yXm/gO5HxFV86ht+SBCtg3FXDr3Q9x43Wb+cA1Hdx+" & _
            "9ze5c3fMnYvWc8+1WW6/zmFhSaK1RZ7nEM+agAWMNW0PrQ1hlBK2Yox0kV6GqBUipcSkCc1mSGdXF5vWr+SO2/6BnnkrEFKSy2ZQShFHEdYatE" & _
            "lBW2644ZXsHrmcGz4W8fKfrrFmQDJjFxM7lnLQRaunSj1oEqoSaWkDtWmBPDRMfvkyWifGmbesTIwi1Zas7yCEpRZqKo2Egc6AVqtBkC3y+LFh" & _
            "rtnc5Ia3XM9rfr7F/uOC37z9JENDazCRRiAv6KY+xwdY01Z7rTVxnJIkKaZVJWpmUE4AYRNrUlAucZJy111f5dSpUwSleQghsch2OEyStjbFTR" & _
            "CaZ54d4p03rSZ0VvPdcYcHPY/qinX0BzAVwuSqa4hGQY9oFvWWka2ImSXLCbO9sPsB+m66gqgJ9diSpOApge8plFDsOV4m41h+47VLODnWyYHj" & _
            "o7SaVRYuHMANT2JqkpUda1lchDg1FzBBzhnPZ21bA4y1GGMR2hAnKY4XIIVEpymJsOi4hfKytKKYDZdcSanUhXZyxEmCEBJjDNOnD5JaSVKdQJ" & _
            "ASthK++8BjfPxDS/jP80qMTNR5thwRl7JMactT1Nmd1jiUj3CWrCWrYODVH8HXCWLoOHsHOrllJmKj5yCEJk40cWpRwqJTi7aCpR05sJaHnzhO" & _
            "1oPAc/jO9kPgXc7WPo3wHKKWxndEO+ECEOI8E7AWM9eDNxasMcRJTJomaGsRaUw9lBglmDk1SGcjpFavUm+mNBuncRwHbS2tVkjaqmHdHFK5CK" & _
            "nJFooYFKPTKQP9cHKswuM/2EsjDZiebfDwow9z9ORJPL9B9bdvoxVmIbBQdCmULuKZGjwaWF4+XObN3QYvF1CutYg1WCMIpEILh9NTdcLEErgw" & _
            "PTXLU0crsLKPK3vNnG8zOFK1K0UhEDyPG2wngu1woecYCaslKIdmI+HNH/5T/mT7/dz44d9Hdfdz4vBBKsOHkCYE5ZDEUTueSIWlzQ1YYzh14h" & _
            "jKUwS+BAFxatGkJGmVVlrG2hrCA12ZoVSdQFqBSiyiYamNa6ZHNENDgketz91Pn2Z2ukGn6+BqiEKNsYLYKmYaLeqRwSA5dHCIU5UMhd4Sa7pT" & _
            "ai2NNaadz5yX8ckzDvDMb2tBSEm90WDzlp+iY+kWGqFGBR2svf5lhMsXsPF97+Xdt97F9R//LN0bt5I2E+LZKZI4QmuD42VQysV6BbCGgfkd7J" & _
            "hcw5FJD09YCo5AaYG1LpaAxAZoGaDDCDl+HNMAU9HYGoimRKaS5oQlUiV2rFnLl/0S33SzHOssUO8sMNq0nJ6MGDsxRnl8lmYr5ul9g1jVw7pe" & _
            "l568od5KMdacx0++kBOcQ+aMP+ibt5A1N/w6j/3NbxElLWajlNkZy/GxhKrOIK97M8te/mZqjz5O+Z6/pHF0N2G9TBKnhLVxTJJgdYsFS1azpm" & _
            "8tH/5izCcfjxhYUCQKNiCVQyWsc7rXwfizGLOMdFojggQbhYjYgOdgA4VVloN7LQ4eQaDIFgwdJUVHyaUrG9AnFLUlAyRRC04O88yhCchfzKV9" & _
            "FqlSkhh8dWH177RVv638QsyliUKgXI9SqcCql17HM/deRfP0CRoyw0QoaKYOs6Hh1KShmQjcS7aw7MothL/zASa3/y/ABRyECgDFrj3HuO6q73" & _
            "HLh17D4brHE9rnVHcB7UJYgd5NFxENQ/l4TJyvo2rTpJGBJAHfx8YuwlowhtQY6mVLfUQzYS1Ii5cRBAVFV+8qFly9np3/+HkGB2tw0XyuWGyI" & _
            "tDpX7z2nLnhONcjZ9pGUEqkcgkyWZf15Flx+LUfG7qGeekzUYLIJo4kgTAVOIAke38Xhj7wfot2IzDwQDtbx2xds1fE6e9m9f5zrXlHjF68qsm" & _
            "5vmaMn6tjeInVj2dkc5ZipsYejJEM1HP+VpPUWxAF4PkIKkAor2s8qpJxrgbftOW4K4kZC9UiNZriAUugxNZuQn9/Fqn5DmApcJRBzfkm8YB4w" & _
            "954QbSpbSonj+/TlYGD9lQzdfz/lpmYidjhds9SsQKQCHVn0ojX0vOt3mLnv85jJp6HYjwgy7R2UkiTfA406jVgxVIfHT9Z56NF9aL9Erdpk98" & _
            "6HqUyNwvggbkEjrt8A5QgCD+s4ICVCOiBEGwzXwyqnzZRKiVAKoSTWTUiMYWamhqXIxfMz9BVTUiPwXdEmbV/IBBACYe15CLWpJqUUA7kWnd0L" & _
            "yPV0MVtuMJr3aboKqga0wNah2cwiN9/E4i2vpbX7C0x96yuktRhR6oYkYmzvowTrbsRmilhhiGIHoTIo5aFUhJfxkbkctmc+aXMYyqehYqAlQL" & _
            "mgFFbK9u44Lrg+uF6bh5g7rONgY42pN8HkINvHZYsEgS+ILSg5F//nNEBcoAFzZaIUAikESoAjDJ1+ysr5KTv6+qk0I6rKsHj/McJNq5g8oBGJ" & _
            "hKalflITu4JlW36FlW98NeP33cXJbz2CrgdMP34nrUnBU5tWsHb1EkTXAFExIVE+lahKVZ3CkiD8DDaKEdUKJA5EIULJ88ZG5nbfDdrkqeu3AV" & _
            "FOG5DUYGpFpMxB5wCXLjKkViDlGa1+rvoDCKONRYA1lkQbklQTJSnNSFMLU6abMNRU/Mkffhn17l/l0H0Haf31R1n2J/9EeZHPzM454j5MMGET" & _
            "Gg06Fwd0bikxXRmj+vgOeHYXduQotHzm9S2mOLCaZm4xtm8hNeFTGZ2CmVGojsH0DkhHoXcTONm2gFojbNy+j+O0hff8NuXm+gjXwzoexoC/eC" & _
            "F2bAR/WvD1T17C/G5F4HnkApdM4OK7CnXWh5wPgLVoY0nSdqoZxin1UDNdj6mT5d5vP8kX7xin9fStpI17QL6G0vs/TaV7GTwbgalAXAObQrMF" & _
            "GsTCPsSCfkTexwYt5vc0CWrDDO7eTaBbFIMupBMQhnXiRkgcp6TNGDs5BGNHsM0ZrBJYtwBeFzhFME7bLFwXpGoDJF3IlxC5HKq3h1R0cmXO8s" & _
            "XfWIgbBOQzLhnfJfAcXEehlDyvGhTPMwEpUcriSImjNIErKJervOylG3lk2yfY1XiYZWtfxeveej0hx+DSEqX1gk4HuvK9uEriuYpsoJDG4Doa" & _
            "N68hGyCCANwuOm/eiATmAQEwRJsarDUhngVRT3CiWdAxUVgnDKvUo5RQ+1iVY2a2QiuJCcOIejMkTjUPbD/A8ZFphIpg5Tou6plCiQQhMjhKXi" & _
            "D4mbDonBO/bWZKCrQQ+J6D63koJyHWTQjh3e99J/WZMT71yd/kkg3r0UmdjJR4gUM+10ESNfGDDI1mi1argVAuteoMjWYLJ5YI6bJk8SKO7T3M" & _
            "RatXYIwmiiIuKXVQmZlGegGmYLE5TStRhA2D6cwRBD10FAsEvsuJE8cYmLeRSiNiulxjplyjWqtz5Xz45Ge2MXjK4ve22HKlJZsvks3m2iFQzF" & _
            "Fl4jyBOZ8dnkOkTYpIqo2Yw6cmmK7HlCMIU3hq55NsWdXLpesuphk28X0f3/PIZgIKWZcrrn0Dv33ze+jv7eT+H+zgTW94Hf/j03/O/AXz2bZt" & _
            "O299y43UGiGHnjnC0otXsnbVcr589/e4/58+zUVX/xz3ffXzbN/+MP905718+H3v5r9+7M9YunIZ83tLrF69kpODp9i/ZzebX3I173vf+zk1PM" & _
            "5MpcbE1AxpmjI7McxXvvEY85dfyitesoLlC/tY0FtkzcrFlArZNmU2t9MXNETawhuUUhw4dIxbvno/wvHJ5jLMG+inv7vAazavpqOYp95oEgQe" & _
            "Skqs0fT1lLjjq3dDmrLtuw/wsqs3Y6XCdRXNVPB7H/oARwZHeefb38JN73gvhx+5mzf80u/y4BN7GZ9t8I6b/ysRPhPjk9z/0ONMTs4wf+FCfu" & _
            "a117P58o3Ua1Vu/cpd5DIZvn//Nnbs3Euj0WznKo4iCAJmZmZxs5286Q3XEhnLqVODPLNnF0mrha8sH7z5naxbt6ZN+52XDZyrBudoZa1T/u7W" & _
            "uxA2oa/k05N3cZIGUb2GUorUGISUWNPuIUjlEMcxt911L9e/8qeo1BuMjI5z+OhxPvJf/jubN11GsxWjE02pq5sN69bz1re/H88P2Hz5Rq67ej" & _
            "PCz/KWm36G2+76Dlr6vHzLZv7htq+TxjFRK6beaLBh3VoK+Sxve/PbuPPOr6Fcn1RrUt0ubhzXI05SKrUm06Pj6HqFQEHGk0zNzPLZv/oSxuh2" & _
            "hfqcMDhnAmfm+irVKh/9xP+m1NVPLpelo6NIPpejp7NIRz6D77p0duRoaYGnBI4E5XqUyzOsu2gFhw8PkskFDI5MMjk5y1VbNjE526BZr7Jk+R" & _
            "LiqMWuJ/dw5aa1eAiUgq7uIiPTTUaHR1kwfwCvVOTg0/uR0iFbKCCiGr7vkyB5eueTXHL5JlzXZWq2TpKkTJdrRElKFCdUK1VSnVIul5memqRZ" & _
            "rxA2G2R9h7/41McoFAvPGao6ryHS7gjr1KBTg7UGz3VQymFebwePH67xhQcHyRezrOhSfOHXN3PrD07xp3ee4p6PbSHwO9jwvm8zHXq86+oORh" & _
            "qwcvFi7vjiPnKu5GDF4XdvLPPtfdNYsYAvfXmcw1OGPj/lL9+1lLVLSrzlr09SygzxxXcu4eav1lm/tMTnfqGTGz52gCXzivzle9bwG/s6ucmv" & _
            "cuf3D3Dp4gIP7puARLN6YYah4WmmZ1p4MuH1r1pBsZSQxBFRq4UUglSf6wecAeCsCVgsWhuSJMHzPeRc2mgtBJ5iJs1RVZ28cn0f3zyoiRLNff" & _
            "saDJaLPHKwwj9sH6EsuvizX7mE/ZOS4zMOn73zJE8OCW5+00Z2DEqiVHC66nFoNGX3iOKXr13AiQnDlx6aRmE5OOOz7YjiS9sGeeaow2yS5ehw" & _
            "lSeOW75zIOH0TIuRsuGPb9mHX+zmlVtXsf9kg9e+dDnXbV3F/pGEN7zuCmZDxd7DFTpKeYRUSOUglUOqNcaY5zREzvUEjUEbiFONUooojgnDFs" & _
            "pxaUYJTn0SfewY+/wB1lLm+NAUzz51gGsXF7j32xNctKiDefVp3nrVZVzR18sH/3wnU48dZ9nWfgZyG5FHdpF1BshVhwnHKvRULH/zqSdwhMNL" & _
            "3/XTTIaWvrFn8ULLH32pTpdUlGYa3P2gw2WZMeoTIdt3ePQ2hji64zCvXu+Ssb045WEe3B5x3TUr6FUVvvzFbyI8h8suXsrs7CRWp+g0QWVzGG" & _
            "MwxiDPG0B2zkTAdrltiKIYIQRpkhK1WjhK0myGlMdGSUYOs+HqPJ+5Zxd/1Ws4sXMfalEXI1NVstes5viu47z9l8fZvusUPd2dXLE2w9E9+/mf" & _
            "nyvQa6b5+7/9Djv3jrHx0iWM7zvKW97xMt72n67ENR4nJkLqR/axddNyHhkd49KVnRzbuZNjwjIyOEWj2uQbhQbjxyd4+TU9fOUr2ymIKro8wf" & _
            "rFC2lVppgdGuTqLRfz8GOHac5Okupmuz2vDa7rt6fXznl9zmOG2ivV7d0vz8xQ6u7D2HZqPFups6A/y+a1C3j6mXE+8eEbaLUSfv9Xr+UX3/ES" & _
            "PvLxu7nh2ovp6iyy/+kx/vD3fpY9e4foG+hGC8WBY1V+7ddu4LavHWbBxst50y9eRkN1su7KFYjAY3LaoITDlddczlVXLmP1xYvIeILD+08ShU" & _
            "0++KuvYHh4il07j7J54yKue+U6LlrWSaXS4NUvX8ue3cMsWJTnqksXcfGqIvVKH8PD0/T2KuI4RkhJkrRwXRetNVI65xokxhhrrSVNdTuDixJu" & _
            "v/MbbLv/EZatWIbveziOQ7FQoLe3m85iAakUIAkCjyjWcyFI4/keYSpoNGNaRtHULtrJkjp5hBtAvoTMtAefVSdksuBaTdIQRFWB1oKkbpBJiA" & _
            "greLaJTBtIHSN0hMAgbYqDJvAk5UqdJIlIdEq5UiUKQxr1OgJNqxUStSIAxsbG+KV3vJE3/exrwRr8wMOZK6/PpcICHEeimynXXLOFepiwa/cz" & _
            "VGp1Zso1KvWYWlMTJpZYS1JcMAKEC0aCcMC64ATtKs4vQqYEXr49JJnvho4uKHVBf4mehYqBlRIvI5k4AZWThtpUC6pVqM1CdRrKE1CfhrgBUR" & _
            "10E3TYnjw1EcgUbIwSBt8RBMrgO5qMr+go+HR35unsKPG2N76Bl11zNc0wJJcNzo5BiLN5wBwZEiUJzWaLqZkKYxOznDh1msGhUSanZ5mt1KjW" & _
            "GzSaLcJWRJwaotQSp5rYgLbtiBEbRYqLVQHWCTAqg3EK4Hdg/A6M34XN9qKDHowfgBSIOEaFFWQyi4hmEK0yIi4jojIyrqJMC2kiXBIcaVEYPG" & _
            "lwpG2zRI4kG/hkA4/Ad8llM3R3lpjX38vihQMsX7KAns4CnR0FMhm/Hd6fowFCICS4jiLwPbo6iyilyGR8+nq7mC3XqIcRzWaLMEqI4oQo0URx" & _
            "SpJqDAJjINIGbSVIByOdOcLTQwsHcwYQ18c4Makqk0gXhUCZGKlDXJMiEg9pSjgmQOguSOcEx6AESAwSgyMFSgocJfAcReA5ZAKPwPfIBC7FfJ" & _
            "ZiIUexkKOjlCOfz+K6Dkq2Gz5n+EFhzBxpbNsJQqoNSZoSRQlhlNAMWzTDiLDVFjxOUlJt5s7TbS7RWLS2JMbOFRqyTZO1rbZ9CIkVCpSLFQoz" & _
            "N84ohGiztVYjzxxoJGYuNKVILFKAwCKwZzs8wrbH9B1H4SqJ6zoEvovvtY9M4J39HfgurqNwHIWU58riC2aF7Zw5aNMOH0mqSVON1prU2LlEol" & _
            "01nsmqzvCJnMmzLWdz7jNzWla0H/9Ma8sYexaAM2cJwVxvsn2cCVfC2rPzSwIQZ5ubbUtWst3ukkKglMRREqXUWXAcJVFStrvdz+uL/9i/NPX/" & _
            "+/oXf23OvuiLH7JefGL1wms9b2LtR13nn3PpF7zUv3cN+Hf/zdH/AOAn/QA/6fV/AP02/mlPgof+AAAAAElFTkSuQmCCiVBORw0KGgoAAAANSU" & _
            "hEUgAAAIAAAACACAYAAADDPmHLAABsHklEQVR4nO39d7xlWV3gDX/XWjucfPO9lXN1zk3nYDc0NjQYiCIIiIyCoiiCM4qizhhAZICZURFQQRRE" & _
            "coYmNdBN6Nxd1aFyvFU3pxN3Wms9f6x9zj0VGnU+z/PM+z6w6rPrnnN2OPvsX87CWmv58fqRXfL/9A38eP2fXT9GgB/x9WME+BFfP0aAH/H1Yw" & _
            "T4EV8/RoAf8fVjBPgRXz9GgB/x9WME+BFf3v/pG/h/e3X9nqe7P0X+n/h/+X7+T6//zyKAtWCxWAtCCGQOWdH9+0PO1YA17rUU7pz/ryKGMMb8" & _
            "u2MBgjMp5/+XlnFQR6mzSDaT0Y417UjTSSHKILUCIQS+FJQDRTUQVEIBfhfcq2DXNkcm6CHT//8vcRYEsKxC+vQfevpnNv9I9L2BVTKDVZ4rzn" & _
            "xq1tr84z7U6l2w77YsWCHAWoQQvfuw1uJiWeIUoGdpyvRCnanFNlNLMbMtS90ENGyBSHhE+HTwifGJjCVF0jYSYwzSQIhhc9Fy/qDkslHB+aOC" & _
            "2sDq/RsL2jhEkP33KU57ON2HZe3qu+5/Z3u+/c8s/52W/DefedAPuUDfNc6+s3fuaQjwb1z0rNftP+csGPLvYp4/5Bpn+SE2p8Z+oC8s1dl/bJ" & _
            "bJuSZzTU1LljCFGpkX0tFQjxOa7Zh2q027FRMnBq0N1gtRgU+xUECUalAs0AoKtAOPBQutFMLIsNNanjEGt28RXLRegHLfmxl3j+psbOEpf/6/" & _
            "97n8333umStHgNPI/qzf8cMAffox/xb7eIrjzoo/FqzoUTyAlA7wjUaTxw6e5NDJZRqphwkqZKrA1FydQ8dnOXh8msmpGRbnl0jbCWTSCXg8kA" & _
            "EID1QIMgRVhKACYZlyeYDBkQGG1taorq/BmhL1AZ+5FJIGnG8szx+zvOh8weY17oa1cffncFL0ccNTf5c2NtdJ+g445Xf/EAD/UKr+31tPoQP8" & _
            "e/j/v+ecH3bMvwMh8n1dKdIF/NHJGXYfnGKxpSkUy7SihMcPnODBx4+y58BxpqdmII5BehCE4BeQfoiQoQO4CED4q8CXIcgAKwOsCLEiABECAd" & _
            "gCBCWGRsuMbinh7yzSnFDMxYLynOVZgeW1lwpuONfdd2ZAYJFnE3mQf776m1bFWZ8o7X8u9nQN9D/CAU6R0We9xL+tBJ6OdWd8/w8D3r/jhvvk" & _
            "HWJVa++eayyoHPD7j0zx5OFprAoRXsiBg0f5znfv5/sPPcHsfB2UjwoKyKCAVSEWD4vCSt8BXAZuw8fiEECoAqgCVoYIVcTKEFSA8AoILwAVYK" & _
            "QH1ofMAxFQHi0xeFFAuhPqgJqy3Cws//lqwS3nuHtPNXhi9dm53yH4wqMpE8OCqzaqXI/4D3DWs+HDKazmP77+fRygy4pXTzvjBizCffqUbOrs" & _
            "+sFZdQorsNYicxl/fGqB3QemCEtlgsDnnu89wL9+5qs8vucgxgoKpSrCL5LgkyFxLN53LF54oHLAS89RtuhSfB/7VwWHAKrgjvUK7jzPB+kjVA" & _
            "Cee2+FB0ZAKChts1QvFaQFiI9anlOAP7kezhkXGAvWWKwVeJ7gU3e1+UflceFSyu/dElIZULmSfHZucSZanC5X+k94Klv1hxPgf8AMPBum/UfE" & _
            "Qj+n6H19/taecpjJFbxWK+J7u44SFIsMD5b58tfv4YMf/jR7DxwhCAr4hRIaRWIVWgRY4SGE5wDdQ4Auq/fzz0MQjuoRAVYWHAJ4BZAl8IqrwF" & _
            "c+eLnYUL5DBl9Bjlf4YCWgoLLDsu5SQadp6Ryw/NZ2we9fJ3u+1r1PdHjJD1KufmWN4ieX+U8X+Vx0QRmtDVKeTmx9b3qAPe35nfH5vwckZ8Kj" & _
            "DwH+vSz8f0cL7Vd4nlqRsdYihQQBj+49wdHZBufv2MD9j+7jL//H37Nr126KxRAvKJIYQWYlWnirLL4LcJkjgeiy/u4W5PI+Z/siBJkD3CuBKo" & _
            "Ffdkigcs7hFRwC+J7zDwS4TeV/HR65XxjAhostW9fC3idg42LC3129ws7xAe54T4Pll4xw7pBk5L4GTyfhRc8eIcsMSuX0fVY94PT3pxHivymi" & _
            "f/jq8wSerih0ZfPprOXfklf9u7ov+s7p2vinXddog/IUcZzwxe/tZ834EDu2bOAP/vKf+finPkNBJgwOVIkzSyc1GKGcx85aBNaJKMkqkRgL0u" & _
            "TfZdzvsRZwn1lkjiTKbdJzLF75OfDDnAsE7r0vIGR18/OnVwCb64sigMlJwXzH8szLDXE95Op3HOec4/cQ/8XPUgHaCWwe9Xns3iVexAiWU2GY" & _
            "0+Vpz/eHQLSrVHZF8FNZb09BeGe6grsHdgF1VuDz1Bc949f0mZY9Z/upwNfa4HmK4yfn+eIPDnPztefzyP5FfvvX/4yZA/czUAlJTYFmYtAITF" & _
            "chwiIwWDRCSIdUllVEQIDIHDIIA0I7ylWeQwqTI42Rjpd3N6FAqZzt58D3cRSfA7u39SGFzY2HSAo+f0Ty05cKfv2V5/FPe8YYmFCYRU27YCiP" & _
            "B+xfDLDGUb/I9YA+3ffMx30GME+Fizj9mNPfCs4KrzMR4Kx30aXYvoufkU1+psnRPcUKd8PCnsnWtHHA/96D+/ne/iWe/YwreOfffYO/f/8HKH" & _
            "l1KuUijSTrefxs/v0ODWT+vTq/tyxn9RZsCkJhvSKiUIPSEJSGoTCA9SvgVxF+LuuDAFsoQFgGU4BUQaIgEpAAvs0RYBURRIEe0PHdawpgC109" & _
            "U/C5w5arzi8zsbPC0oJhpCDINARDgnkxyPyyZWSoT4HuQuuspNxvu52N/T+VNdH39yyM5IcEg06j9tNv6pT3tgf/7otT0KiHK32s39ID/ie+9A" & _
            "MeX5DccM3FvPL1f8WD3/kqA1XoZIIkTcHaVSrBYrvmotUgpEMEIXPq1w4gpRGojINfwlqB0Cl28TgkhxFaYY2HtRKB52R/OAC1IcTwEHZsGMYH" & _
            "YagGfhHaOHvPGKcAhqeJg5wbiKJDAOs7xJAS7p8BX2h2BBKlnKNIlCAtSvZOGm4c9kkzg+f1yPQsz78L09OALE6FUU8Q9C7x1CK3iyPeGZ+cdZ" & _
            "1tXz+bF6cA373KZVP+XgiBFbZnKmpj8TzF+z/ydY50Slx84XZe+so3M3fkEcrVIo1IY6xGGPLrdBFAIJA5/omclRsn4oOaU9r8CsQtmH8AkhYi" & _
            "bUPWAaMdVxAeXfPLWgFWgfbAFrFiBPwNUNoG41sQF2yAK4fhkgGEV8IsgM0MIhA94IvcX0QhRwbf4SMCqj4MCkHRt4Qe+BISaVi3weP1f/pl/v" & _
            "kPt3DBRReSZRlKqaeGwenxkX49IUcO0QVy79DTCbYPll1m8m9bAaed2P/JKeTdxbQ+Iu/b1WXcAktmLL6neMfffpqjepTzd2zhDa/7HZL2FH6h" & _
            "QJqkjq3bLnMUuQfN+Q1MpiHNcke8gbAKgxMEoaKoLEFYQdcnSVvLdJanyeJmrsgVnVkn8gedB5gwOt8yMKmjdBuAHQN1IVSvQ2w4H3njOOr2UR" & _
            "iqkcwA2iAqwimBBScWbABId+mKgAFpqXkw6DlkCAVcNGZJvqP457/bTW3+H/nE21/DxZfsJEs1ynuqHJ3T5f/p7P408dx1rvFUx5+BAKxe/Cmd" & _
            "Cqff0FlUgbPfUv7ALToz+L7Hu97zcR5YKLN9+3b+9E1vAltHej46S1ycxVqMtVhtIMmcay2z4Bcpja1ldOMmCsM15NrNbL38UhJdYH7PPqrVQe" & _
            "onD9JpLCMLZaLlGZL6PFlnhfbyLHG7QYZwst9a0BkIp4hZbdz7LIUshqwNup1bBOeDfwdyzU8Q3lZh5KVraNYqLM+YHPiiZxlYCaGwDEvBgLJU" & _
            "fagqhwAFCRtrhpEjHn/51iOszb5MurjIF97xC+w8bzNZpk8LZ/9wLf50eJwqlsVZ4P7DEOCHXrxfs+wx/DOP7HGYM5XJTGsC3+P9H/w0H71vls" & _
            "svv5Z3veV3EdQRXkAWx5AmkKSgLQQBQbXGxMQEI2s3s+3CnaTrzmHbRecxsH6YlUixZSccOwgnDrVpTM+yfHKKgBhtLMuzkxhjUJ6HSDtknTpJ" & _
            "p0HcWmFlcYZ2u4UVEh21QKerSqzRkMaQppBlDhnSBogYwktBPp/ijpvY9Lp1JLePcKQONrYI3z1zJaEmYVBaBnyo+VD1oKKgKGGwaLgo9fiVXz" & _
            "3E0Pffwk/86n9hctd3+fzbf46xNcMYrXtxj34Y9NzkZ1DYU5kNT2lOrEqCf5cIOKu5B5aznNp73ceuhEBrje95fOXOe/gv7/8G1117C+/9r38A" & _
            "6bJ7akbjV6vUhobZuHEjazesR/gB2cSFXHLzDczbIrHyufRcDyPh5DwMJBGFdoOBEY+6Dai3AxZmWyxNLbAyN48io11fYHn2BK3lGXRnGS8IoL" & _
            "QGVRlBVkfRIqA5d5jW4gmyqA7NeaLGChiNzVJIOpDEDhHSBJJlhMiw5Zsg+Hkm7tjMxt/cxsHaIMttJ13K0jKgoKYc8Gs+1DyoeFCSEPpwpQ9v" & _
            "fqvg2J89n8tueBrnv+zlzNz1Wb7yvl9B+H4vE6kn4+nPKTi7hXAmkZ9OouL0U063As7CRvqVvVOO6vugJ2P67VP32liDzgxBELBnzwFe+ycf5M" & _
            "LLb+Yf/+QtDPltShNrufDC89iwcS0LcydIggrnXvkTRCkceHI3m0d8kpU2G4c84mado3fNsmNnhevX11Ajg5hsjEMHl7HRCp3ZOiINyGwTm03R" & _
            "WJimU5+nVB6ivP4qVHUD0ivRSTU6aWE7i/hZi+HNW+iMjVKfOYmoS06kGam2iMBCUMZmMSSR24ICNo4QzbtBfJeZDz6TwR2/TvGXnsZS01DwJV" & _
            "UBFQklD4oeBMpthZwDCAGhMqyd8Di+7QYe+cY/MHbRFRQuvZnX/7dP8J4/fxlpqvE8Z+b2dDvb1fS7j7hLmGIVDKdbB/3m+yp7Pl0JPJ36z8I6" & _
            "+q/Rt7ebsWJzBdDkWTpCCJSUvcie1ZqffsUfEK7dwjovo7MyRbO9zJ7HH2ZkfIxzL76GycnjCGs55+KrGRxdR6ozLJrAD6kNDVMeWU9QrDA7s4" & _
            "gUhrSzxMlOm8hIqp5heWGJdruDMJoNOzbQqG7Gq25moQP1qRXi+hxeYxJlM+rtmPkTh2hMHyKa2UfLM3iFI8TRNlK7jjSNENJ3VkaWYXUKaQRR" & _
            "E5l1MPPTBNVNDL/tXaz85OV06gYvFAxJGMrlftmHsue2quc4QiVPJLk0NHzsUx6feNtnCPb/DUla4dXveDsP793Pm24c4udfcO0p+oDtAbwLzx" & _
            "/GBU63Fs4GVnekd7rzZhVrTjurl5KVX8E66u7el5QCIcUpeebWWu6+57scOzHHsZMLLE0/SXrwbsyWHazbtI3p2WUuvPRpjI6vYXh0jMGBATKt" & _
            "8UVMaOusWbORNes3sjgzyaEjh5g7tpeZhTrK81i7ZhzhS4paIJqCNaNrueK2c/G3j1PvwOTeNqK5TLTvLvx6h2qqmH/yEeYPPkiyMksHQzOeRJ" & _
            "tBMjPAi39jF01vkbs+uom4Yd3vVhIXTApAaxceDkLM7BRDlz+Libe/lSPbB4iWNH4oqUmoSkvRc9RekFCQgqK0FCSEEgrSmWsa2LgWGN6GDSaQ" & _
            "QcpH3vpOfvV//il/9tmvc9NV21m3ccylqck+yrN9yNAPuhxmq7zgDJbNqX4E99c7A9CnsX9rV33MXUu8e5iSqvcdWhsWl5Y4dnyS/QcOcmJmBe" & _
            "GFHD12jGNHj5BGLXTSpN5sI44fYffD95Flmu3nXEC5UqFY2MDmbTsZGhwkjiOmTh5nz4N38d2vLVCrlCmWK5Rqw1ywfQ02tajaIAPnbmXnRZvp" & _
            "eLB8wmCWlzj00W9wcmmSSHsc2neA43seY2nqCEYGtJdOIL2AcGgjSXqIdrxM0UqCwGP3oQHizCeOJETLCE/lJiMgnd9ByBCTpOx48YsY/W+v48" & _
            "FEkS4a/EBS0YYKECrh/ELCAbwoLaHM3wsIhEABMYI1a4DxNRh/GESLTn2Or33oM1zzkufyxnffxb++80Vktsu5cyQ4iz4uTgduvx52yr4zdbzT" & _
            "dIB+c0OcimHd1/l+ay37DhxC43P4+CwHDh3myOEDPPCD7/HIg99ncKDGNTfcytOuvYntWzejlKDdjkjSlE67yYG9j9OsL7MwP8937voq3/jKZ1" & _
            "m/fj3bdp7LyMgoE+OjbN+2hU1btpDEEYMDAwyMreWCiy5ElWo8vmc/oTZ8970fY7YxC7LAk088zuTRE8yfOILwPBYm90FQoLZmB/H8EZLmIuHQ" & _
            "eoyJGN7us/PcUfb9YID2imbLuR5+EnDgHiBagbAEfsFpdf3uVi9AXfdKjj2mGLBtwnGPSjmgUlIEPoQqtwYteNZiseTeCrdZt79jBWPDFjlaQw" & _
            "cjkMSowSF2f/1LXH7jFRwbPIdPf/Exnveci8kyfWrI+BTAnw7XpwL22S2Cp9AB+i906ntrLVJK2u02l199E5kWbN6ymS1bd7DznJ0UC0WSJMYP" & _
            "C2gDSimCMKRULFMqlygUCnieT6kYYJI2+/fv5+DB/UweOcDI8DB79jzB9PQsP/GMZ3PO+Rdxy9OfjucHTE0eRaG5886vsLxSp1Ae4ck9T3Lk8E" & _
            "F01CbRsDBzHOn7jKzdSqc+x8rSPMXaCAOj68Fa/EKZoFTl4MnDPP81J6iNx3zg3ZsxM5JnvnqJQiXms/9wJWJpGlOoQHXUOY+QOfUZyNpYbyfM" & _
            "FpDRCqI2SDg6QmXzRqpb1zKwdYTBLQOMrg0ZH5MMD0KpAiUEQQ4YYwWhgPVa8Ly3Qedj70Ms7AJPI5IlykObeOVf/DH33fkDvv226/GLhR4Ahe" & _
            "VUCX86gfZ5Bs/kCGcu71SsOIvT4QzFwS1jLEopZmamaTWWeOjBBygXfM678BIuv/Jq1m/cwsaN6wkLRYQQZGlClkQ0lxtkaYwQIJXP5m3bueba" & _
            "a6iUChw/foJvfv1ODh4+SqbhoXu/y6P3f4+R8bUsLq9w8OABZmbnaC4voe0iSdzAJBXWbt5OY24OYzJKxSGkgKE1W9h60fWkRjB15Am2X3Qtxk" & _
            "J9ZRHTTMiiED9JEPUQbIdDj9bI2haTWmSagEqc2SfysLHFIYAVyLlvYpePYxILywHtI2XaD1SZZQ0Ud8Dg+TC+k8KGzQxu3MDoZtiwBTZthA3j" & _
            "MDGcMRIaPvLxiM7jNVSo0VYDFlks05g+zJNf/zrBBTfw3k8f4Td/4XySzOCdJfP4lKx7uwoja0UfCPvcxKctxwFOs/NPRZjT3uUcoNFsct1Nz2" & _
            "R2dpZCISRODZgMPygChoHaAJs3beKCiy5h8+b1DNQqVAeGKJVKjI0OEyWGxaUVFhfmOXLkCHv27OXgwYNMHj/K3MwJdpxzAeeeez5xHHH0+DEa" & _
            "S9M0V45SrKxhfO1Ojh3fzUqnxejAWsZG1lIZWosQEukXmJ8+xpZzLyfNNIv1JtNHn2Rs/Q6sELQ6HSaPHmL7lYqsoznwqEKJFtoMu9hiQSFWFr" & _
            "HFMqIyDEEpDx/nCKBTbGMWW1/MnUcZwjoXsjCJcyOLAOsPYYsboLQDhs+H0XNhzXYYX4dYVyRsQPRpC+md0PyoS0SRGUIahO7g2Sq/+N/fzg/u" & _
            "2s89/+1cyoOlPPfhFDivAjL/73Sl8N9a3hl2I6e4FE5d/YqlsUjl0W4uszC9TGVgjKGRCYrlCp6nsMaw78AB9uzbj8kiNm3ewa/+6msYGhjk81" & _
            "/4Kk88uYfjk5MsLq0QJwlKCnTaIU3aoFMWF+e47746l195NQOVGjMnD6PLI/ilMu20zQ2/MMGVVy7xmS8osid8JtZvpLFSp95qkyQxcRzR6UQk" & _
            "cQxIOnFGHHdopRlp1GDPPUMo60PrGFpCUPGgs0wSV7GNOqQxVkjHBWQe3RHCVYMERWRtELIEshSbZVitsVnmkMKkEC9C5yRi8W7kpAYkolDBVj" & _
            "eih84nKm9GzafoxW8hahMQhljfA2ERJiNZmuHAXd9k6IJb+fsvzfJbL9tKoq3jAmfxv/dC72dArs9teJY0Mq9PvT/1hN6ffsPi1OgeQLU2QLVc" & _
            "IklTtM6QUuEpH+ELwkIRAJPFHDx4gM9/8Uu0Wm2eeOIJakOjGGMoFouEYYjOEjJPsbK8iPQDsrgDKubIwX0E4wEv/YMaQ+Md/vUffOqHm4xtzx" & _
            "hep6jPKIIspdVs0Y4ikiQhTTULi4t0opil5SUaCzOsmAICSOMWofIIhsfxSDDmIoTnY4SPCAcoBwVUp45RIYQljAQpLegEE0eknRaxFmTGd4kk" & _
            "KoRQoKTFJjEmifLAkosrCGPz+IaBJIG5fYj5SbAGjQZvDdhR8CRicB22vYxp1RFlxXc//3l+8daf4F8e9nhdlOCFfq82woXJ7CrMesDNnUXdJN" & _
            "6+z88WC/B60D195UjTzVFbRbqujLEoqUjiBIHGC5yiopRCeh5KKZSUeH5AcyVmdHSEgcEh4jhlYGgIz/dJkhitNdoYMm167y2CYqHA+rXjTM/X" & _
            "GT1nnNL6DlnHojs+yjPIZsqY8vCigMwY2lFCs9VhYWmJxdkp0nCQQqnGwNgGhsbWUd10AWG5itBgjUSODoGUZE1BmkTIWg0hPBcbcrafewiej/" & _
            "QCZKFEUChS9jyUihDRNO3p40wfOMjhA4eJ5mfALyEHqpg0QViNTRJMq4EqldH1BaADKLAgh3agOg2sDDDlGhQKWJ3loe0MJSTxzFGOf/dbmImb" & _
            "+cLd8zzvmetItUXKM5XBfiXxLMbcU65TzMBT7Hy6F7Kn7O9fUioshqW5abywyIbN5yCVQkmF7/kopfCCgCAI8cMSYRAilYfnF9A6W72Qsdg8pt" & _
            "+9Y6lcfmCxWMSmIYUoY7Qo0bGioHwOfUdw4usdGlMhig6Ly3XmZmdYs26cSy55IWNbL8Xzi2SZodVqEQzV0BaySJNEESpQZMaS+hqtPCDG6Bhj" & _
            "BEIoV4uIAJsiAE+W8QsVCmPrGFzrs3bdpUwMwbACPT3Nkbvv52Mf/TJ79uxHVqp5VLHO7//hb/HTt9/Eo7ue4MH7HuKhh3ax98nHWVmawhTW9S" & _
            "qSZNxEdZahNIqxBpPFEFju+8pXuOF11/CR7y7xvGeu6xHyKj3aU2i6LzuQ03ac5gjqR4DTc9LOBvLTzxWCTGcMDE0wODRMq74CQjig+x6e5yGV" & _
            "JPB9Yt8jKJQYGBjg+PFJtHYy0d2QWQ0qidV7kFLRarWItcdaUeFbn9pCYxZsPaUVpZQaPtuLde6LMgI/Y2Z2hpe97Oc578IrmWsasIZOp0MSx9" & _
            "QqIVYqrBXYAmS27JzzQmIygTEWbaETpcRxihASoSRSKITy8UtVgkqVcKDKwLhi7RrLuiHNUNlSCSWV4TU8/YKf4iUveya/+Yfv52uf+gpgGRkb" & _
            "5NUvex6VapXt27fzcz/3PDrtDtNTUzz5+JPcv2+Z+x4+xBN7j7IwOYWJU6hFkLYQ0uAXAuYPPkbr6BMcX64xebLJhnUVMm16ALHYs4Coz+ffFQ" & _
            "+coev3IcAPlf921f3Yd7A17qCVlSUqlSoDYxtJOk2kVCjlOU6Qb1IqgiCkVq2ijXZc5QxkEz3MFULQbrcpBQq/WCJezlheLFAoBggWsUYzvRSR" & _
            "tgxWWBaXGzznebfzp2/+VT78hQcpB4YgCBkdLCOkwub+C5dCKtB5RlKSGTJtSVJNFKe02h067Q5ZlqG1xpgUa1NMxxCbDKFjGkkTEQ2StMo0Rx" & _
            "QDFUsYwAkPBooFfu2tv8Gj9z3I7ONPsG7buXieT6PZwhqX36CUZGxiDRs3beaO51iSOGFufpl9+4/z8K4D/OChA+zatZ+Tx0+SdtogMw7f9x3M" & _
            "ztv44ncO8JqXXIY2rhjV9uBxGhfoAroXCHoqAj/DD3C6j3EVn85YAhACk8acPDJJWKoxvnZzT2QIkQeChIsOeEri+z5ZqjHGOG9izvZFfnNSCK" & _
            "R0MrI2MEIxgBQfhMXKlKWVOmmSUS75LOgRptuK4RFYWZxBjm6j2c74mVsu4/jsCkuNGI0rG/eURCnZi7HHqaERZSw3IurNiGY7xljIjEFISRon" & _
            "JFFElmnSNCKJO+hWndbiLFaGyGM1ZGWY8sgYA6M11g+mFOMlljplFtrzrmqoVWfTxBDFUpHOch2lFMJamu2IE9Pz+EpRLIaUSwUGhga4+eYxnv" & _
            "6Mq8iSlMWFFQ4fOcl99+/mrX/xPk7u/h7bdl7L174/yWtectmpkO5fp7mAnf3PqWR/msLvPZVs6Pc9r+7pkz4WjNYUShWypEWaRKfs6x4vhGOx" & _
            "xrjAUWYyjDH55yanTEf1QgqkUoAl0gqtKwxUJMJqKpUaoxPrieOExdmTjK/bTKfVYKW+jM0iJpebvO0jD3Hl8ArP/cnrqW4doBEbYt1t7uBKte" & _
            "pRxnw9IWulaAOZFcSZJU4tiYbUCLRQGKmIDaRJSpykZMbxp2K5SNUaBmVKqTGNnl7ksUN7ODY5y0K9gSmvpb1ch3SFrevHQShXhm4FvicYrBZp" & _
            "t9vMLywRRQnWQhB4VCtlalW3lcslLrvifG699Wk88tghPvZP/0oyc4jdaYfF+RWGRgdIU9PH4vvAZ8ktgFOEwVN4gkV/MOiUz3tnrPoTRK8hgw" & _
            "AyrZ2fW6dYo3OcEQghMf3olnsttLFkOkNnTuuXQmKsxVjHBYy1gMSXAmsV1xSmuHq7zydP7GTNug2kNiBOUpJsEW00rcYy7XabdqeNiTp4JFgp" & _
            "+eJXvslyo81zb7ueHZtGe4hsrasM19YjGS3SSaqstBMa7ZQksyw0YuaWWrSjhDRN0MYQhgG1cpFKNWBiQKH8kEYacnj/UaL5IwQ25sF9j/Pko/" & _
            "cxPX2SdqS54JYXUZmo8eiTDaRUPL7vGFGnRaVcZO34EGEQsHPLBnZuXU8UpSzXG8wtLLGwuMyRYydIMk21UmbLhgkGalUuftoFfOlTReYO7kIP" & _
            "b+TR3Qe59dYr0Nai+oHcJ727/4meHtAP01M9vaeJAFZ32lP32FzOGGtBW7QxGK3xfJ81a9ezuLjkTBPjkMSxeXJZasiyjDhOHOIYi1HOnWxzCw" & _
            "DrajZCXOg0SQVDOmGQiDSKaOqMuNMhSWLSNAVcomin3Qaboox2lcFKEkdt6q0OUWoIfcf2O6lmem6ZlZU6nU4HawyDtTKDhZCT87NE88u0F+pM" & _
            "Ti8wv9wEFVKqDUBpkMGJDZTXbGYu8Tixdw/Tu+5hTdBm6/phZucXiaMOaZqxYf06PvBHr2B8dJC9e16L9Iu0oxZTM3MsLjcYHqgyMlihVqswNF" & _
            "ChWikzMjzIujVjCAGdTszC0jKzc0s0222OHp+ik8Tc+uyb+fLXH8KUBrj30QPccusV7rmprp13uobWI79T1Dvb1QP6RMKZaeGiH2W6Nr8zB43N" & _
            "gUbeXcMYMuvhlQYZKwwSddpoazA6Q0tH4UKkuSxNaLfbJGlKpjWe6Cpmtoe10prejSYm5LFjbeqeoogkTWL8oIBuNdDakMQRaZaR6gzQSCHR0i" & _
            "V6JklKmmr6H48xlnYn4fCxWY5OTtFstSgUCoDg3vvu5/ixoywuLVJvNF3ZmfDJRIGgOkJ17XmMXfkshoYHiI5P0q6vMD6iSJMEYzKQgnqzxTMv" & _
            "2MGF525mdrHBFVddjbUGYzJ0dg71Rovl5ToLSyvMLyxy6MhxMm0pFEKGB2uMjQwxOlxjYmyMdWvGCQOfHzywmy9+4/sMjRYxyw9h57bx8P27Eb" & _
            "wYpEDn1CyFcGz/NEm+qir0t+I5FTW81Q+6B/Yf1MWcPNPHOMqXCDJtsALidoOFLCYsVhHWYrQhyzRCOHMKBFpnJEnC0nKdLNXYnHvYVezCYsly" & _
            "UZBZwbpSi+df1eDgfQ103KRUGiGOY5IkxRhDnLt7sywFXO29UD6ptsRJRp9LwT2MHLc9JQh9hQ59CmFAkmaUiwHlUoFOp4CxTg/IhIcNyvjlCs" & _
            "VKmWo5wDPOoyeVj9EZSZqSJCnx3AJmeZKRWhGdc79Gs5E/Z6c7VColBger7Ni2EW0MURSztNJgbn6JuYVl9h44xJPasGZilO1bN+F5kluuv5zH" & _
            "du3ivXfPI37rH6E9x+PNOVqpoex1Udtx68T2vm5VBRR9flwLp2QKiTM4wJk2YhcNuj15dJcDWOM8eNpiTEZ9fgY/rDAyvoE0SxFSAilSSoSUZF" & _
            "pDHNFsOQ5hsb3UMWzXCWTRRhMh0FbzaHOAjx/wmNOSmhakUYTOMrI0xVhDkiYkaYLr52YpKokiFzkWssz0o3HPtydz8ylNM8KCM6cch0odh0Oi" & _
            "cyQ0RmGMwrMBkfExSUaSajpRTFMlHD++wsz0FOa2GxEnLmPN9gtQuQj1lYfvCZLUOIdTqknTVeeXlIqxkWEmxkeRQmC0phMn/M2HvkSnE3H5pR" & _
            "eQZpqXv/Rn+ZfP/Sl6MWTo2bfAuet5/uMZF4wFXF6F7Z5lmw9rlQAJme7zqXQJTPSx/9PWqg7Q/6RWdbeePHeavNsQxrlvs5QwLCJ1iU7UQZsu" & _
            "YmiwEikN0gsw2hCbhCiKcgSyPX+1QyxDHEcoKUm1BjRTdoBPTY4xPFBEtzp4gaRQLBEnMVmaoqwzGW2e1NxutfE8z+kXSNJMr5Y55D/MCkmmbZ" & _
            "5mJRFCoa1FSIVQHkiFwSmxVgYYr4gVITEBUSaRJuPkSoeV5RZefY75I09y3q+9lq2XvZz5XUusu6lAFicoz6OdaGbmUjaNFKgWFdY6v0OS5Uqv" & _
            "McRa956H7ymUX2BebeD7Dz3J2NgIw4MVhgYHedvv/izPuPXlrHzre3Quvp4D513CfTs28oltw4xtLrFho2JtJHhtxXL5JvcbRS8mcCbQTxUBXa" & _
            "VP0DP7Vg+zPeo3OSJkWgOCNNUgBFGnSdxuI1XgZH+WYZTX/Xp07lSxQLsT5deXaG3AOGQJA4+h0SEWVhqOCnVC3JilVKnSbmUoP0AFFRr1ZbIs" & _
            "c23adOocVUaDX+b+r3yGgYlzKA8NEhhnXqXaEnhd/M7FjDZo48rDrfRAgfRczyCNhxEarRRGFV1ASBWJVZWO9cjaKe1OhEg7zM+foFnyWR57Ad" & _
            "946wHMvs+z+cJnEXvnQRwRZ5av7VogSjSjVY8da4rsWFNmrOajpCTThjgzudkGQgqWVpp0KLPSqXHvfQ9TKRUJA4+bb7mRd//1W/mN172N6PAg" & _
            "+CPEdY/lvRknKwPsLRW5+adL/K5O+VAxYGxUYrU9TeHrinTBqUrgmSklPaB3AW/75L+z3QVppjHaEIRFhgaqLC0tOUAbpwSC55IfjXYiw0CSph" & _
            "gpKBR8JkaH2bRhA7VqgVKxyJqJCT7w4Y8zOz2FEB7SCxAIl77NKDpLSdPUYXZe729yUxQRkDYW6GQd9iYXMzFUoDZSpFrMGZyxZJlF65wVKg/h" & _
            "OQS1SDI8tPAdwD0B1nM9hrwSbVVCyBIlUcKmS0TtJkFcp7U0j3fFRRw5FmD0PH7VMDpSJcssmYbBcsDr79jM9FLMkyeaPHG8zt1PLFEKFFvGi+" & _
            "xYW2L9cAElQWvnBFtqpiRRh2BkG3uOP8CGfYcYGBriyPEZrrnpKt74ey/nicdXOJbM88R8CyvOg4Ea7aWM/d+L2f7sgLsOaV4ypkiweKebBGfh" & _
            "AmfpD7D60nSp39hcubFobZyipJ2/PUNhvAoDoyWidgttNLrrFzDCUVPuCLLGkCYp1dDnv/zW6zh67Bh/8se/RxSn3PbM59ButbDGIZEKSoTVYT" & _
            "xpXKmehSAsYIx23MVCmsYoLyBLWjznZb/E81/7i7z0+r/g8T2v4tH5jBfeNMsN51U5d02BgYrHyKBHraRYDotoW0CpkMxYjKyS2hKZTsm0QBtF" & _
            "akskfoXMDiPDTSzUJshigVY1VFAkNpry5quJZiNozzPoZwwOlejEGWGgePhwnUeP1LlqxwBXbB3gtktGaHQ0+082eeJ4gy/cP42v4OW3bMJXAi" & _
            "kFU4sdWp2EcrlMq7SFYyemePHVl6GNoVwqsvP8bew4X/Ci59zKo7uO88o/uZcTK6MQjrBgA9hnqG5KcRWqp8YGeupgDynOsAJWD+2afT3Wn3MA" & _
            "k4dttbFEUYq2lri1jI6aBOUBBDhFTQiMMj3XrtaazAiyzOUMrDQyHt29mw9/6P0cO34cgLvvvouBia2OY3Rx0WRooZBAliakWZZ/bsEadKZzJ1" & _
            "TCXFtw3qDHf//7X+Ctf7qXb318C9+6V8OGZbZP+Jw/LNm6tkDN34wsxNiSpVD0ndOqVUCUNqAbLTqpoW0FmSxig2FkeS1qzRAxR7DTx7FTR1k+" & _
            "sYBdaWAHLyTdexJacwxXNcVykTSzGG3ZOlFipa25d98KX314nmpRsG2ixIUbq7zohnVYCzNLHQLficMkzfCUYGIwJIlaJN4Q39s/ydaHdnPjdU" & _
            "9joFriwMHDjI1O0EktT7/lQn7qC4/wnnv3IbdeRzSoyI60uerGEHAKrzXkln2fQ+i0daYjqJ8N9AHe5AEUYwxaW7I0Xc0JaC+TRE1qw2udAihA" & _
            "WZP3+0nQWYZFkiQZWZJSK4fsfnwPjzzyCJ7nk2UpVgUIKXrubSmlswzSBM8vkGUZ7U4La03uNlbO2shRen6lzXvefycvfsZWvvaZa/jKt5b4yo" & _
            "Eq961IDvoeB0MLmQJdhlgTZBBKH5tagmwNckwQVyBqpWRxAkmCaDYwh5qYXdOwEMFUCCeryGwZWR4mqa9BTD2BqE8xvsFAENJpJgSeoN4xXL1z" & _
            "kGddPkqjk7HvZJO9k3U++f0psJYNIyE71lYYNT61osugOn9dkU13bGGlrVmJDPuPh9z76COce84OBqoF5pY6bNlaRQrB/Eqb/Y89Ac2dSJkRlR" & _
            "UXNhPG11VJtF01+XrK/dkx4BQO0B9b6DlpemLA9L12XEFrg1CKgaFR4iRB68yxaL3qfLBAlmVY4eXiwTmRusvoFKU8KqWQ/jpVYyxKei6Smbs0" & _
            "g6BAHEV5ICkla8zg2nRZCgHM11v85Tvexyte+gJ+5Weexq8XFJOTGU9OSx6yHo+UDHsKKbOjivGS4CqjubdjOdQRsAhMZbAoYakAcwHMVFj3Cz" & _
            "63PB0OteHEEZi9p0n85CLUB2DfChz6AUztY/vVV+EJRSvK8KoB9x6ss+9ki7Gqz/bxAhdtqnDpjRux1jK9FLH/ZJ0HDixRbyaUAlgzGLJhtMDE" & _
            "UJG1IwFbfI+bL93EH7z9EfYfPMqm9WNoYxkZGkBIydzMPA8/dhzWX4rwEmhrbhwDPI+0k+H1stl7jny66fyiDyG8VelwagBh1f5fRYKcKeTA1x" & _
            "hryOIOnSjFqhAViDzQI8GaXAvVPbaeJmnP0FCez4aNm1laXGTzlu08/Sefy5e/8Z08epgbbn35b0anLE8fIUMiVUh7/ghJfQ5VHAbAl4pKZYDI" & _
            "Uzywax/VgRFuunIb520MOW8jPC/TJC1DZH3aoWTZg4a0tAPDbEUxU4bpQcVcCsc07M4UHQtb0RzZB2MDlot2QPGqpxN5T2clgsWpOiuHXsGR+5" & _
            "/g6NoxPnY0ZiLWnG8zbr9sjBvOG+TQVJtD0y0ePLiCFLBxJOD8DRUu2zrET1w0TivKODzd4JGDS0wuJGzfMEySOpE5s9Tm5PQ8iPNptNokccJo" & _
            "jgBPPHaAhcUEubWEKRu8esp1F8lVzm1XvfoSeg6+fuADeP0ZQALn7qVPB7B9uoFTCh0nyDKN0ZqwVGO4VmF2bqbHJbrh3q7ykWUZBksUx7kXrM" & _
            "O6Ddu443kvZ2H2BEsrDb7y1a+x0OigPA+dx+wzrZECok6buck9NJdmGJjYgvDLGCTFcg3CCp3OIr6nMAiM0ShhEdI5nFJtacaWqaWYyelFVhoR" & _
            "HR2gwhJByVkKrdlFFpdXqOuEuUaTqflFWoeOMXDxOh7b9lxWjhpX5mNBhhljA5b1Q5KNIzXOveZCbnvmhRyL4asrMXVRYk1kecn+ZYYHAy7YUO" & _
            "aanQNk2jA5H/HEsRW+uWueOx+aoVZQbB4vcd7GKi+6eQtpZmhFKViB9CTtVkK7E1EqV1ipt5BS4vsBFsu99z4BsoZSAelAgc1JxoU7CsRZ1+py" & _
            "ngApBVbknVAEq0hwigjIw0k95asnAlaDQNbpXT2FMMtcf55WY4W4tUyhPNgzGY3RWCGRGNIsdSJACpp5PX69vsw3v/kVjk+epNlp04lSEIIgLK" & _
            "xqLnn0UWvXEk4IxfjEeoKBERaXlhA5VzBpAgiElEjPJ9OWVBt3rzmyK2kJpSHttJk+OcOJ+SatVBFWhoi04okn9zJ55DBzC4ssN1sQteH4Qfzr" & _
            "t1L4vefSwPX7sQK0UcyswEwDHpo0riGVsoyXBJuHfH5qh+DDCbTnPX4prvPEpKSgYLgasGEk5PYrJgh9yWIjYd+JBnsn6zxyeJk4zbjjaes4b0" & _
            "ONdpwRSMXiSp0k1VSrVWZmF5BS4fse7XaH++/fB7U1EPhQLHJZ1mF0osxylKGwoJ0S3qX4U3IDcnivmoFn6IBnGI091HFxAZM7bDIEBiUsneYy" & _
            "YXkIbQxCKkzWYqWl8IZHYOkAWZQRlgYICmUiLbj34d0Evk+hUKQ2UHFcRWucpS9yO984roShXB2gtXCCGB8hPBACKT2E55PiICSU67+bZobMrm" & _
            "YYQTcnwbWCCUVKZtoUMoGykhqLDPl1dNhEZhF1EnRVkk4fZzhpMpNVIDZYKZyE8rqxBedU0QZmGzC7Ag/PWJ57vuBbtsLtzSV2rq9QDAPq7Yz7" & _
            "9y8zu5LiScv2NUXO21DjqnNGSDLNwakGoSeJM+uoV3rMLdQxCPximcljhymXikgpOXZsisf2zsDguVApQkNy7cYEESh0O3HZdliEFBgrEdaieq" & _
            "GDPlevOKNR5KofuRc3zsVBDzdMd2CCIUtjZFgiLFWg00TrDCUUOusgShfwC2/4Y857zg7273mYuz7wj0w/cC/hSh1ZCBmd2IBOI5J2g6xTx+qE" & _
            "oLamx3VMroQ6n7ak1VjC832XMp5YgtIAWdYhzlLA0mp1cshIUivRdrWlXNd/0fVvZ1nmgjlJQoYkTRIXY8hSdJKgkwgrBNH0AoXmFIid2NiCEl" & _
            "gFwrlAHLPy6PUEUh5kbcH+ZcPw2oC/+mbEzxw+ztim9Zy7YYArzxkmSQ1HZlrsO9ngnieX8JVgw0jIeRuqjNSKRKkl0xYrFXOLywgpsdJnZn6J" & _
            "SqWMEYLHdh9kflki14+iB2uIVsbVOz2irCuCnQIuDLm7PRfnfRzhVBFwCtWfGTFaPcYZF1q71CmlFGmS0VEZyCISDVLQWNL82pv+iFf/zjUc68" & _
            "DNF9zGs2+/jbvv3cOdH/kXjn3rq3SOPEapGFKsDtGO2kTNZYLaBFiDNXlwxrgcOmMNYbGKTRqui7dOaC5NI9IWoliAYIjHv/dlqusvpViuQmrI" & _
            "bDcXELQVpEYQp5Y4zR1ZGYhQkmiByfsLGxS622A6LBAvdSjNH0V6OzEd6/oDq76nZnFZJgrXaCx/ZIeOCW68yPCd0c1MLa9QnF1kX71FsGOc8d" & _
            "EKl2wZ4OKtgzQjzcxSh32Tdb69e47nXBMS+spxMCOZW3AIoDUsLjcIggJJZnj04b2gaqigRFobYENSZ+fWKs12hjUGnct+qegF3E7N+eA0EdDF" & _
            "it6BZxcBXS0hSVN8P+TXfuNN/NX/ei+NqIOnrGveZjKQZdZsH+fBzHBw2bHxESm59brz+Ilr/iv37XkdX/jnD7Lnc/8CRx6hIBWl2kBOsU5paa" & _
            "9M4wtNWB5w+ftpjG6vIEQB5ZcJywNIMUAqC5DM46UN/NFBjsyX2TQWMFAN8uCSJTOgEWRWoK0kNRIjfVKj0CiQIZkIyGSRVFmsMsigiMnATh2k" & _
            "uOU2Wu0MQpe2hi/AOKDTt1lAKug0BPMnDS+/vcL3p5/Go1GH4SjjwUXN1uWIzYFlIrQMFhRrCz7rLxgntoZ2Yoh0BtbSTi0zs/MEQYF2YlhcXK" & _
            "ZcG6bVarN790GoToAfgCxzaW2WwRGflShzCjBdylc9eJ8i1ftwwTslCtjHDVYVwT4lMJchTrNP2bptBxPn3Eh7cops6lGsn+EVy+AFJARYK1FY" & _
            "2kbySAfuWdKMSMs568d545/8Zx74hV/n7i9+hkN3fp7k4C7MyhxSSaRfpDI0RlAogZDoNEMIwfCabSSyQH1pEa8yTqe1iG4tQLzI01/0Wm59/k" & _
            "/zhp/5a+ZvfQXFDR0uODdjuOzj+Za5RbBGkRlFajwSawnwSK0kFQFGFkhlRCZShExdv0FRojF5nMJ2aHVc3oFVEpfOJFzcQOQcwWWZu1aEEh4+" & _
            "IMmWNJvXevhjA5iSZU7C0cQSNTJkM6W6krA2ydhgYtYIzZhnqYUC3xdkpZjZ6Rms9JhfadFotqkNTXBscoYDR1agehGUQ2gJnrbJYH1J1koRnn" & _
            "Mr27zl/ukk7GT6akDI61L22f1Eos8psBpWFUKgPB9P+Yxvu4x0YAtHDn+PLIZ2Mg9ijKAU0tbQMhC7CC9WC/Z3JPctukjguZUSz/2Vl7L4wpfy" & _
            "6Gfu4cAX/4Wl+z8Feg49MIIXVhDWpZQVRzbRbLdo15dI6rOY5SlsFuVNKixTDcnW4YBX/MatfOg9j/Pufefy4btWeMYlkhsuKLN+2CMrlQmHhy" & _
            "iIIkkbZFDExppYrdARLVomc+Fh4UNpAgZiGjPLBJ6FxCC8FJsJ51HMFMKToASkDhmsB8g8/z6D3fskux83YFMqBcP4kGXtWsmGcUllrIislFj2" & _
            "BN+NNO2GRtVTaq2EdVHGZTLm0Owig16ZxtQ0y402a6zkwP5jLK5oxFiJrFpDtGMu2yppJzpXzqVLzcvF9aoIWHX29SqJRd4hZNVF0I8x+UniVP" & _
            "aPAE8p/LDIQK3C0LnXELV95r/xIZqdBsQuO1j4Hs0MOpkb0dbOBJ3MYrUltIJ65vH1GcOXpjSDJcnmF97ILc+7kfi+13Lo4x/m0N0fYm55Eq8w" & _
            "gNWaNI1J2ys4467biMbD4AGaqcWIz33qAV76nO3cfCP88ycW+NZklY8+UOWjhwUMKsbDYUaDYYZDQVB091QsWpY3jLFcOZ94WwcVR9jUyVLGpo" & _
            "iyGQZVxzWlTFwIXEiNzZRrIeMrZyNqidASKwWkBqtBCoPwDUYbmh1Ds2E5dMgprYSCoYpgYgAmxhXb1igqawpEpTILwvJZY+n819ezcHKF7zdi" & _
            "Vmbm6OxIObj3KMgy0gvRhRHWmjZbNwe0O7rnuu+2ZO4pfL0aMUe8dpWUz1YX8BQmYC+aJFC+T1gokKZl1o4VmLM7GNlwJc3933UKlBhH+wHNFB" & _
            "oZxBm0UksnE3RSSzO1dDIXArXCY6oBU8sZKMP4ZRdzxfPfxkWP/gGf+NnriBcf692XyJv0W5fbwyr/jahUyhw6Nslf/PEnec1rXs4H//RcDk0m" & _
            "fPuIz7fnLY96htnxkNlCnkNgJNWOoLFiIVwHgYUmsNyBdhsWWrCwmXYaMZi40ncba/cAlXTdxKXK+wcrrFYuZcpaRNch5tymPQoUyiKVy2AyFp" & _
            "aWLUtzhj17cUpZUTI0oFgz7DExKrho7TjX3LaGd+5JKa+7lO0Ls+zbNw3FMaRfQBdqXFqYZmRsmGas8T2BAVQv+2eVtM/s9OLI2ut3AfdFDtw/" & _
            "0d3opXwL4crC/cAigjKbBwyPW9h8+U0c3f8wQlpQIyA9Gim0UkGcQjuFdmppaUHbWJpG0NSQaccusR6qBs0G3PdPS3Q+dx+i1QSR9161+e3Kbn" & _
            "9/55kRUmGTOvgh5eoAM60m//Lxu2h2Qn72tu3cutMSa2g0PI7Egies4QkfTpYtI0pzfwqTSxo9q2hPGbIZD9sewWSjdJrLJHEbXTWIJMGK1FG9" & _
            "ks7mk7k+oH1QBlIQeeMs0XOf95nQ1mL63G1CuOaSInDy1WjD0rxhaTblSQ1kEQ/+wOPFP1vj79bfwPz+jzI93YDCBmylBkiu3pggAh8TZfRVBe" & _
            "Zg7K/tPp2eezrA2XaSx196xVruZmWOBBKU5wYsbBgUqBOw6drr4GMfxYpl8AewKJqRpRNDkgk6KbQzaGXQ1IKGcaPWHPAtpWIC376f7JPfZHHX" & _
            "t4H7QGgQJWdwKw/80CGAzDmAMa6GPwmwQYhWRaT0KBYD6u2YE/MZelTRiQVLTU3Szrg8lNzq+XiJIPUVgYLmABwrwcG1kqXUMmkN98cxD842SR" & _
            "9YQtU9Ar9A3OwgPIXNnU5WKUTmYT1Nz2kuZU91yqGeO9+6Fk7Oz6yL2FnJah1F9xlLnJM+0Bw5ZHhwn6VWGGFyboX6ch0mAnRtFKkzLtnuE6Vd" & _
            "Ue3g02X5XSJe3dcPYLoI0MXSp0CEHkKscgKEdL2TpMfQgKJ6JKO0cwdD4+eyNPcQqBCNoBm5CRlRCs3MIUDTQMNxVIS2kIEoCMYGI+Y+8CHiIz" & _
            "9AeruxWQkbDuecPme3yjl6XLNn8j6/ACHaD0i8Ctp6xBqEkEgFnoIotRyejti1b4rJ+RZ17WFLZYqDNTzf4+TxWaamTrCwvER7pUG8ski0MIeZ" & _
            "m4LD99J68QsIzvkN4pkTUCqsPmTlYz0PkXSfk3QIILsyd9XjhnAJst19oufoojegWAhcpXQflQprWOwYTCFg6vhJjFZI5WEGRtkgWmxaX6CTWD" & _
            "yxSv2rHPt0gu/3BTht8CnyAfJP+u+/hwd5HZ9U+J4llZKttYxZW+Diqy/mO194xGWnGmgm0Emgk1pamaBuHAKYnPKtEY67dyzHZgdY++F3E771" & _
            "Cyw+9H3kyoexcYIYGHMPRCqE9BzFd/3ZJs1/SIjxPbKgiBEhmfWcja8FxuBKvoGAjCCpI+sdzEqArg8SZYLFgwdYnjnBysoCjXYd4jZkEcLruB" & _
            "j//HHEuU3otEBlzr6W0k0TSaSjaimxQjo/gZA9w1v0pk/nU0hkrrvkH1sBmJxy5Wm9WaTAagupQRZ85mdXwBtxPopCjYvKM9SGq3RSgxfkz6XL" & _
            "ufsUwbOPnnWrzw+wKqv6D+8HuuMsNg+wQBBIlluSc9cLHnoItlx7GXzhn8CkpNpRfydxbL+uc+BrnCs1RzA0CC0wDcPJlRLnvPmFDH7mSg49+C" & _
            "yY/AvssQNQG0MGYT4VLJ/Way3oFIHB+kWsH6C9AlqEJDog0j6pFWicIyjVkjgVJKl1+YwyQ2qHQEqkBDIhlCltYdFKIbQHGSA9oqlJfBVBnILK" & _
            "AOkQUjlgW6mc9i9E3ldArlJdTvVCeg5h8mJZusksuZ7lBhGrHrCc21ZAZshigwE6bYOQAbYyAFnAFesSROAh2n1wYhVW3VjFWcHf7wdYLQ49zQ" & _
            "LoqY+r5mD350kBSgmkhTVrFLVGg/bQhQwOjrPcXCHNLO1M0EotdS1oZtax/dw+xeIecAo2s86Wrhv2zgp23r6Fq87fzq5D12Ieexvy7i8SpyGi" & _
            "WszxVDiTR/lYk0EYMrfrPkbOfRHWKhJCIuO5Qk8ssRY0E0k7UyTWJxMh2npI7aGtJTUemfVIjIfO5wbZroURVsjmljFZ3VkCUZwjQE6xsvtarg" & _
            "I3Dw5Y2QVuV19wosxxCuUQQ0inU0iJFVnv3K4uQaLJ2glK+iCHEJnBDE2gTMKlWxSZkUhp+yXJKiL0gf4MJtATAb0deS55X+8Rd1FnWnRxwSGr" & _
            "m32rBBSUoWMEl25t8/VHymy56lIe+dpdJJlxsj+FhrZY0+15m18/zhEgARLhECEViMSy/y7JuvMybrypxuGnvZXWNc9AfPrvmDlyElOtoIIAuh" & _
            "nKaYwoVmk++BUObryF8ZELQSQk1ncVPtpVHGkryWxAbAISYzEqQIkCmTEkFElskYgQSPL2K9ZheqGGXZ7D1OcdoUStPh1A9Vi8FSqHQPfJ5RCR" & _
            "kt7Mwtx6EF1dJucCoqvYCscBrFxFIDJN2uogwxHwK4g4w4xvZKO3xMa1PnFi8LuKXg825NddteJOlf+rL/ta+3blRxdjurM6+kRAj/od8BWW0D" & _
            "fYZodLLh0km92F2noZUkGrFRNn0EksWgtqqsNzt7eQZZAdnOIUAxFuJk/kNhsLhLacvF9xz32GLV7GJc+6jcG/+Tsu+o1Xs7Y6gGl20EYg/QIi" & _
            "LGL9IiIYYunTb+HIwUmm1fXI2ijDwxbf12hryKwktQGpKJHIMpGs0KFExxSJKRGLMpkoAUUs+egPWYLSKGQCMXsC4VmI2ti4g407TlfobU23RU" & _
            "2IGtBpQKcJnSY2akLcwkZtbNTCds+J2tgkwib59ZI2pBEijfJ5BTHoCN3uoDwFMnCjbksTXDTQpDoYoNPV9LruiCAhnDu4x8D7YNmj7HydWhkk" & _
            "Tt1v+9i/yE1BKXHWmTUoLIECX0d4xQpXXGD45n0Zg5s30GrWSYardBIoj1tW3vQ3HNp2OTe9+xa+fSfIlsBqIM25gO5yA4tNXS+P+IThm5OWc8" & _
            "8znHNTBf37r2TLLzyXff9wJ7Nf+xrNmROOVfsFGNqIyFLie36fJ5/4NtGJ36Ksr+f5t/hUh8Gfs+AXciVREqeu8kdbS2SrNEwJY8sIm7nJIVkK" & _
            "VoKXm5xz01BaB1ETERTc89G5Z02Ing4letGTnF2qfIil8nLT0eUwWOlmFQrl/Bo2p1jr+QgpV7lM6jiAP47jErURkEWuWJsiQh8RrXLlfjNvlX" & _
            "BXez2v6gNdf3C/GdgnJLqdRdyJuSwReRUqjv13FUEloRDAykqLG265jG/e+R289VeSpYpGBhNrBY13PQYP7eaJwxNc9I+S61+Y8b3PKmTkHGWk" & _
            "5PqA87mTaSfbjUbYjL33W/Y9Lrn40pDqzSPI176Uys0/RfyN75E+fDfixBOQzUA4hKjdBkv7Ofypn+OPPncl7zr/Jzn3qmsYO/cSgsEhoqEhWg" & _
            "VNIi3VmkdqYSUKiW0ZUVrGtpsQtdyEEC9EhENYfwJ7ZAa2aQgGsMRgMoTWffzUOn+FwCmm5E4qkTuNlOf0gPx1FylQXcvGPUyRejlyOF8DmSFq" & _
            "tvJMf9Dj2/FMmws3uMhmV+r0i+hTNnpsoMva6V9ez9Tr+1x0HRaCngNIWtDYPj0gt4QkBJ7Aa3cYHhzllpsu5J8+ci+qVOL8LZYj72rQ/sZjCP" & _
            "UlZPYDHvvorVxeWM/Vz9Lc968SOtZdLLXOdsxS14BRu8FRVqdIm2BWMnZ9Dbg7ZPTcEvKiIbyn34534e3o/TOw/0E48Rh0lmBkB570kSuTLB/+" & _
            "APfufg+wAUZ24k9sxxvfQXH9NsKBKmng0VZl5PB2GMwQ7Ri73IDGMiwegKN3wdwubP07iBOfRaz7SSith8KQGzcLkLYRWQQ6Z2Wi65Bx9YcIie" & _
            "0B3rmRu7WItq8usefr6HIGT0FqiOoSaUDKEDO+mc2qzqb1ITqzrv2NFK46Om/LI3KO3bMyOMvqBYNyVrEaJloVAyJHBoHN5YpEWuMoXwinBwiL" & _
            "Jy1F31JfXuQZz76ZL37kCzzxwCLBA5bZj38Hkf0hVkeYxn7UyRfw8D9+kvM7g1z6gjKPf0xgFgxWdYc1paBjt9kEdIbNMoRJnOc1rjN/P/DwDG" & _
            "qsiF1TheFhuPYObOcORDOGeBFfxVw87FGUhn2PP8bcrrvJpg6QntxPekTRsSVQg25moMmcTE5WgAZOOek4925VQLUIa56N1RJW9sLsE254RKig" & _
            "PALlDdhgDCFDlyRgMrD55LMuInSVPylzQOdU3gW66loInptL4PmgPYQ26JYgyUBWRjEjE1w80KY2VCLSliBwgzmUFKhcAeyZgpwF+D3HzhkJIf" & _
            "3U73b23L92lfXLLiJIg5RuEKInLIG0KBNTLA/z8696Nn/1zr8Bfx1i6R1Y00GIKtYG6IV7IbqdJ9/zTsb3DjL06kuYuzOEI9pphlkMaSdHgJyt" & _
            "GgvGQ5ObSZ57eHrBuuBNWcNQGbGmCJsCxOBakjIsjrqpHYXrNzHaehZZp4MvUwo2oawMZc9DIGjHbdqtBkms0ZlHZgokmUe7UyBrFbHzDez0UZ" & _
            "h8GLwnoT4J7XmIl6GxG+y9Ll0srEJhHaIwivWHQVbyoKrT+G2XbYq+TeXIIHJroRAiCgVsVnCIYAy0tesJNLYVCiUuHl8mE2U3LlmKfJO9v92G" & _
            "WD3fTf86rR9Unxm4qgGudhl1Lku6tqUUSGsRRvTYjicFnhJ40hJ6gpWVRW5+1jP47le/ysN7H0YGHiauYK0mLJVYf+mtVIaqZP4PmF84n8o9ku" & _
            "Cy8xgL5qmGKYV8uFLge4S+T8H38QMPJRXFUBD6kiCQBL5C+QoVyN4ztMIiVYbwBfjCKfI+FDwIA0kYlimFbp7fCDCBm/W4wAhzuGBgx0KcO7Di" & _
            "BqRLFtv0IFKQTqB4FtgMozWp1qRxShy1SZMmcdKiE7XRVhIZj8hWiLVP1HGNLVJtMNb1CUiSLG9rm9JJUufoaSZMn6gTRxGiVFodWNGMsHEHs2" & _
            "4LIYadE4Y4swTeKuBFjghKyj7zL+fhZxMDeVDi1OLQ08VALk+UkKAs5G5cJQ0mB34mBV6fKPDQCG345d98LW98zZuJxi+B4w9QHZ3gRa/7DZ71" & _
            "3OcQWEPSWiKuDOClHjbU+BcPUZUG31OUfEngS3zhZNyqOHImqJ87oEzejsbFuGXP3rU5xxI5tVkB1mhEDCoTiJwTZ8LSAUIEExrGDM71qvPfXx" & _
            "ZQtS4KyTCCEaS1TjexFm1cBzLXOsd9r8E1aTA2Q2sH9DRzldXd0rok072mFEmakqSuo4mxlrvufoTPf/o+luYHkNUK1vNAK0Snidh+HuunTzA6" & _
            "LEkzSyEQOUcWPc7cRYTVeMBZNYAevZ+KALnZJ7rmX8+uBIkzd1SebmSURFnwtEUpxwV8CaEnaLcbbDx3O6/8Tz/L3777XyhuvpgXP+8m3vCKOy" & _
            "hK12PAmxjBlxLPl3hSo4QLciglUZ7Lf/d9D60tnU5EmhnXQk4o2p2INNMIBIHyyLIMz/NyJQiEFL1hS5lOUJ6iWvEJcPMn0Rrfk73++9qCEc58" & _
            "U0qhBHS06xyapm5wU5j3NsZogiBg1XHqvHBaZ70hWUnsokPFYolCIcQYqDeaxHFCnGiiBJLUEsWCVscSo4mimDiOefEtFzJqF3jvhx+h1dyMqI" & _
            "TYOEFKD61G2C4epDSwznVrF+ScuMv2c2SgH/Bdk/TUt911lvLw3i9btSUlSGOxQmJzZqCtdeaglM4aUK5GoaBBKEnabvPCV72UB+57gIk1Vd74" & _
            "uleRJgnzSYbnSbzMnesnCj/w8JRAaYvnWYrKI4sTTk6dZGhwCC8sIsho1FfodFpUB0YIQ58oilhYmKc2MEin1SRNY6xxhaXSk/h+gcHRMYqh4P" & _
            "jBQ8Rxytatm6kUC6TGMDM7TxxHrFm7znnfELQ7Hebm56jVhgiKZQSCNO4wszDDxPg4yICF2RnA1S0ACCUoFivEUQejNQNDI1SqZbI04cknnwQh" & _
            "2bx1O1YFrLQXiTNNO8loRymdOKUTJbQ7Ma1mi6m5JW687mnMzs7zkc8/gRLnwMTFpI9l1E5+i2f+DKR4hL2JbKsKulIS2W3QeboCmAPeniYO5K" & _
            "lH9MWV+zyDzr3YNTWE62w1UGRsuMLEaI2x4SoDtTLFQoC2lkazw9TMHO/6H+9leKLGH73xV4iilE4UE/iO8qRwJqSSFmktEqdQYi0D5ZA/+fO/" & _
            "4LwLr+OXf+NNFHzJQKXA297+l1x+xQ3MTE8xPlThrm98jeuvuoZv3vkl7vipF3DhxTdz3TN+hqfd8lOct+0y3vzmt0B7kec998Wce+ltXHLt87" & _
            "jkmufymc9/CV9KXv36P+T8i27jQ//0rwRS4AvLq3/l9Vx80U187BOfphZKqiXFr7/+jVxy0TX8zXveRxa32XHx9Ww9/0Yuu+k5XHjt7WzbfAHv" & _
            "fe97+dVf/21u/6kXMlgr88C9P+CqK67mgouu54KLruGO25/N0UP7KZfL3ey83JISuFR4N0ldCDhwZJqffs4zuf3qMhz/MNv1t7nk0Lt5/nkPsn" & _
            "5rlWJYZHR0hLGxEcZGhxgeqlIsBHkIQa7qBaeJgJ7y37dOLQzpZw9iVQTgnMyuj1+gmF9us+/oNNMLDRYbMY1Ys9TOSK1iaMDNDrj3/ocpZC3e" & _
            "9GsvAxUQxQlh6AN9yknuXLY9/4KkXC4yNzfHP37s82SDW/jkl7/DY489ziWXXEwzsbR0JU/cdG7mVsuHoMzv/u7vcOj4PH/+1x/g4vO28fL/8t" & _
            "tceMEOXvemP+bOrzzAm/70d9mxeT1/8Pa/5ede/XscfeRydFimLYd41wc+yX961c/zwIOP8PGv3g/BelraPZrHdj3OJ+/8LhQm+Nt/+iSvfsXP" & _
            "8d/f8TZOTM3xl//r77n2mmt5wTNv5orLz+NTd96DLg3TWF7kRS97DUv1Du/4n+9kZm6Bv/zTP+GjH/80v/3GN+XV0XmKef58VS8u4IJAR07M87" & _
            "JfeDnDazbw7Uf2smHnKEulEh/76gNUC5L1Y4OsHx9gfKjGmrFhzt+5mfHRQZLM5ES7Stg9Z9BZ1IFT+wSKLhLkIqDrHui5g+FvPvBZvnbfPoSn" & _
            "yNKEwcEaE2vWsHZilPXrRtgwVqMceDz9vGFqxYBmOyZJEsLAAd/JKbWaHCFcbkG3H0C16PMv//Jl5mZW+Ke/ewuvet2b+fsPf5z/ccnFCOm78i" & _
            "/tmlS5e1RIL+QXf+65zC41ePtfvY/ztqzld17/KqbnF/mpl36Dp7/oOfzl7/0K4Ob5/eIvvIm7vvsAhbCANzLIE3uO8c1vfY+PffYreH4ZLVWP" & _
            "vb/vgx+hXB3gL//oDbz2Nb/Ld+99hN/85Zdy9MQM73jnX3P5Bdt502/+Eu0oJep0GBoc5sGHHuHk4QP88dv/gje+7lXMLTZ48fOey/DICItLyy" & _
            "ilyLLV9vjdhtoCF4VUyiOOYw4dn+bmG67nxuuvR5VqWOUzMzvHyclJDh4+zIMPLNBuNlzDTjKef8etvP51v9Sj4jOCQKdwe3EWDtD7I3oHCUGv" & _
            "Quc/v+Xt3Pf4UV74M7dTKRUQAgph0BMPtjHH8eUZfM+jXC7SXFEUwoDA99FaIwRo7UqVpFUOIYTCWoOxgsDzSZKU93zwXxhcu4Yta0fYtGUj//" & _
            "gvn+Zdf/6HrsN72qZWKaGkm/cnbEKcJKzEmrmFJUyaEkcxqc6Ym1/C4FMpBr1fOTJQQlpNrKHdarFz8ziD1e285k1/xsxynZe+8Cf50Oe+02vd" & _
            "9s+f+SY7dm7nnI1jeLUaf/uPH+U5z76NhcVlbJbRbndYrMeYLMqRGFqdCEHGcLUMuFrFjRvWY5BEcR2jDWmauaLZ/np9IfCUh5Y6R5KMA4ePY7" & _
            "KULI1dNXboM1oImdg8jt08TpZmSClZqTd4/4c+zsGD+/hf73573ptZ5DTtnHmrcF9Fij4d4HQMcUtrpwV//otf5evf+QGveOGzqC8vc+jwMY5N" & _
            "TnPo6EmOnZxlcmaRpUYHg0AoiTbg+54LcODGx3VZv80VTQG9zBlrDLVqmfseeIBdDz9Oo9nipuf/CsdPTLFycpEvf+VrbNu6GdNp8JkvfIX9e/" & _
            "fwuc9/EQNMjI2SGena1OOcVTEe6zZs4OKLL+TLn/0SX77zGzzx2G7+4t1/hykUufaKi+i0O9SqNX7rlT/NgV2HGBiZ4BdfeAdycYmRwQG++vVv" & _
            "0JhZ5rE9h3jGi38d7fl8+1vfZfLENKVyBZk3zXQNrp0wizptduzYiaxM8L73/wOPPLqLB+7/Pj9xw7X8w/vfR6Xi+v2bnvloeqZkN3JnxWrqdq" & _
            "FQcF3MVEBqJUv1Fiem5jhy7AT7Dxzi4KFD7N27j+WlRZ75zFv5zJfu4mMf/yRKqXwuQ0+mn8Ur9JQIIHIrcNUv8KnPfZkbrnsaU/PLrDRbhGFI" & _
            "oRBSKhYIg4Aw8Al8D0+5eQG+r+hmEivVdVQ4BcX5r/uSF3MtNvAEf/2+D2I6mk//w7vY+8A3+NJH3weBx5+/67288udfxAU33MrvvuEPOeeim/" & _
            "ncp77FC1/1Cq644kpW6h3XkDqFREtSDZny+Yu3vIGRNZu542d+jQuf9nzuue8wv/9f38B552xloZ4yVzf8zLNvZXDbZl7607exef0Yph7Tamv+" & _
            "8q/+icJAlW9/9h94+L47+eu3/i6d+SU+8M8fR0qJ6XTyTPB8/kCSsFJvsG3bNv7kv/0ejz++n8svv5mfee4LmF6I2bJ9J3GauQZbeTxFa4vWFj" & _
            "B5w2yBp5RzEQunDyjlxESxEFKuVCgUCvhBQKFQJAwL+IFPq9Vmbm6Oy698Gl/8yl0OuLlYPaNdTD+kn2pwZK8riHCS6aW/9Hq2nXMh0gtQShJ4" & _
            "HoVigSAMHfADH08pwtAhRSEMCcIAz3O2vcT9EL/rpuwig6ec7S8Fgad4+NHdIBU3XnMlfuC62H37+w+xstzguquvYKne4sEHHmGp2WHDurVcec" & _
            "XFxKkrVrVW8+DuA0yMDXH+OZvpRCm1asjCUpPv3fsIcTvikkvP5ZoLNpJZePixI2Qy4Orz1nLg0DEmJkbwPY97HjjMuvWjzMzOEIRFLrt4u/MO" & _
            "tlp87/sPUauV2L5tC/ff/wjr146zadM6TJax/8BBEJLzdm6jWinx5J79PLLrcQphgeuuu5LR0TFm5hbzDquuMVQnToiTjHbkvIVZlrn2s2lGmm" & _
            "bEsZt8ZrQmS1x31CxJXKFMkpBlCWkSkeVdVH0/gKzDh97/boIwdIW8uRdt1QBchbcwptdbtLdztR1MXjRmDS/9pd9kYsN2KuUiQRBQKBQICwWK" & _
            "BQfoQhAQBAGlcpE1I4OUigFhEOArlyBZLBVoRQnNVuSGOHgetVKAJywISYZrPjlQKxMGHr6E1kqDeitibGQIL/Q4MtPAkzAyWMFTgpXIyVs/d9" & _
            "1Z6TE8EKK1pRmlaBSesBQDQS1QztsGxHFMKCXK909B+hiXql6SLkLt46LU882MduSaXw3VQrIoI01iZFCg3mgTRR2qBZ+hSgEpYKHRIYpTgjCk" & _
            "Vi5S8CWNVoelRofQV1ij0QjaUYYnLUmiacfOI5hmmjRz3U2STBNHEVmakeWtZOdm5og7TaIoIuq0SeKILIlIk5gszZwTzMR84H3vJiwUsPlsBu" & _
            "iTAH3h3zPrAnpFhXa1uqX7um8ugJSiN4lDSQfQIPAZrpV529/eyd6pBL/gO/kvFTtHivzmy69n4+YxGs2IsaEyf/g/vsy3Hl/GU4L3vOk2zts5" & _
            "RrsTk7ZbvP19d/HZXQ0WtWJApDz7whpve+MdfOZbe/mzv/8+qlzgo3/2s7TrDV771q/RMgVedcs6Hjq6wu6DHZ553Rre/vqf4Ct37+HN730Iii" & _
            "Hv/dUreOcnnmD/okD5EqM1RWG4/cJB3viKK1GlApmGlrD88h9/id3TGbTbvO5FF/Gyn7mUZjvj137/X3l8XiDimNc8/2Kec8u5VApVPvTJe/nw" & _
            "l3Yhg4C3/+ZtnL99DJ1l/M6f/ysP7p7jqsvX8b/+6EX813d9nq9+ex8jwwHPvWEnH/zCblTgo3WGANJmh5c+7yru/v5uJqfariTdWKRJOWfHWn" & _
            "7i1ktYXJhFa02aeCjlYaSHUq5Nr4CcG9peO37ZFfTCBfb61xmewG5jmF5r+G5ETgh8z33hKZkmuFrBIC8XK/o+j8Vr2aOqefWOAm144FCDB/77" & _
            "9/nGO+6gWiuxOL/CPz4uWRm8BhYbfPnRFa68aC0F3+O33voN3vNdYPsV4EtmtGHf948y9s8PsnbLWh4LroRygBTw1o/u5f7oAsY3lnnRczfyN+" & _
            "86yuHqANuUxhOwpMvsLl8B1ZCIIg/L7RysDoGXV6ZkGd//9gnm4l381W9fQ2QgxLDb385jQzWopHxgV53XPB8OnFzioycmYP12WKgz6w1QKQVE" & _
            "jQ4ffqDFYwM3QhTx5cdbXHXJBpJIcNCs4zGzjs3lGnseP8Y7v3gSzUbe8NxtVCcK7Jo6BkMll3FsMmh4zNZh1wmYWqi44VadFmjY9eQB2p2EZz" & _
            "/nChqNFkpFTtnzPITOnCs8J+JMG5R2I6uFzb2D/ZI+j/uc5gnsx4Ruj0CXRu17Hn7gWGY3+NAVLiYvJ5dS4gU+lUoFaTxu2FFl8j038Zs/uRZV" & _
            "GeSAGePIdIuRWoH7npxnJauhJIiCz5ceW8Zoy+JCnU/vFah12/nJLXDwzVv4yfEIRI2//0GdVjNBegEjlZB//tzjfOpJAWHA//y5tWxYV0VlIN" & _
            "OMMP89vuchrUBqg/IVNd9D1hN+dptl1xvGuWO7jxpay5eP+jQ6CUo5Lbzs+chU4xd8Hj5mmFloc89j8wgxQMlqpBX4QlIuKPYdXWTvPIhAIgKP" & _
            "u/a0aUcaFQQUlESiKWL403+4F20GOP/cGv/5pZfSihKkZyn6go/92U/y9b99IZ9670t45k07UYUaUkhe8uzz+dIHX8W1V29D1sZ47HiGNW4op+" & _
            "cHSOXlKWS5kp2P7XMNu/qmsZzSA/AUEXAa0HOtttsRzBiLzjSe5+F7ygVytDpNNBjXCi7v82c6HUyjTTLfZO7gAeqH96LnUnZuLTI6XERh+fqD" & _
            "09DM2Da+yKTWPLy3wYHJFQbLHnECemmay26YYNtEkV+5cZCt1YBtG9YQJxFmaZ6W8XjXvgVMVuUl1ymee80IJ1diZKuBmW9hWy5bx8QxZm4OER" & _
            "cRuoRdWcZMCcYZ5uJ1Plvjo9jJFLG5QGxcgoQBTKOJWZKIUKKXIz797WN85cEZbFQkXVjALHbQnZCCgLsfOUG6FLNpaJGFVPP4nhZ7Di9x9cVr" & _
            "SJtNTNzmG/dMU292KAQhb3nhDjwPolYD026Q+ppje/fTGfBIrGLr1rVkcRvTaTNYyNi+ocyQF2PaTaQYyv1nJn/+ro+ukLnvRjjdptvZ3Tnx1O" & _
            "oAsW5Y9QwR0MsGPxUJdO60kMo1Fk/TFKUkSZri5R4sz/PQ2pDpzLWPqy9AJ+P+RzWXv+hhqJTxyiG/dPVFrBmrcGxygbvuPwgrFX752gk+/K0T" & _
            "PHrkBN+49wg//6xzMcszsOKRNQtoY3nWzdt5wdPdbf7Vxx6B6SOkcYlMSsTCYa4ZH0QKSBIDK9Mwb6E56hAg6cDcCegE2HQEvTQHTcvnv3iIx7" & _
            "9zDw+cFJg6rN08TljyaUQW4QlYnoIZw/iaEtNZxtv+6TBLbUupNEywrFmebSGSASJt+eo9B2BZ8/KnbeQbDxzjB7tnufu+g1x32TqyxiIsr7AS" & _
            "C6wRFEyLTSMeC8ttl/rWWcEEmje95TOwvExhyxo+/f5XoVuLICz//LG7+cwnv8V0IwOhuOScEazuuOksqZvXZIx2XdqNIfSdY67bsu+UJSyn1o" & _
            "73/ACr9n6vMWSOQdoY0kw7V6XI08PyDl5xkhLFMWmakKUJSRwTxRGitQgzJ9lcM7zxt27j1ms2kK0s8Wfv+jx79p5k/+FZDu6ZxEvnuen8GtvD" & _
            "JZg/wde+8yRxlCIai7BwAtupkxnDI4/s418/9W2+9YMnaS8twvIJqM+RTR7Gxiu84z1f58R002Xd1udg/jh0Vsi0m2nA4gnE4gmMydz+xSNMTS" & _
            "7x3Yda6KUOF28q8QevvYKVBJqRpZWAWJmFyaPcMtFmPD7BsRNNGtMr3LQ2Yq1ZhKmjqKzD3sPzPPjoUUQ8zXXnljh3KIGFSb51zx7arQjbXob6" & _
            "HGZ5Hrs8y/Kh43zgw98iUJBGEUQNZKfOs557MS/45WfywudcTKtVR8Qt6NQRVjDbtNBOuP6KMe64dRtTU3OYNHZt8nod2t2klq7TzU0qW2306Y" & _
            "B7KvD7OMCp7USsdfM8jTW5vZrieQop3aQNpZwvvxvEST1F4nv4nk8cx5BEsDjPecPDvON11/CFOxV33fl9mp2UXY8f4/iJeWh00Gqe21/6TiIb" & _
            "QrHId7//BEePX03BRIjmEkszs4Se4kMf+Rbve9eX2Xndebz6JTdCZwXqMS9/9kV8+uv7ObFnlg986Dv8xuvvQLcbiNYynaUBPCXptGNEfQ4okm" & _
            "iLTFowNcVzX3Ap/+VNt7PS1KzdNEgpgMUV10BKYBFJG6Yn2bn+PBr1Ml88sAerBHdccwXv+chxWJrCJ+N79+0nml6AsSFe8it/TWoUlKs8+NAT" & _
            "HD42RyhSWJjj8hu2smm0xme/OMcnv/gAr/i569xQ6k4Lr2D47VdeQ3WwyOJKm/pSA6kTmF/k5b9wJbPTy3zio/dxcrLAytKiG7SdJvn4XaekW0" & _
            "DnwzyDMMiHdfUNmLQuY+r0JFHZr/t1m0N2ZbvtuirzKSCm68LMq3LyMsfVBtJak6QaGzcRtHnkkX0876Vv441v+ZADWrvO8ECZb35nN1K3GPQN" & _
            "A6ObGB4cQtkOi8emOXJ8nnPXl7CtFT7/tV285JV/zue+sQeq69iyaYKwGCJaK4h2g9e8/DpuumQMYQ1/98FvsDBXZ/1YFZvEfPt7h/i5V/8N7/" & _
            "qfd2K1pWgthdFhknYLEXUYKEs2b68ysW2AJDPMLxuaiaUdG+IMbNpBtJZIgBuu2gjzs6wZCbjo4k00lxYQSR2bRnznnseRUZuqbjI0sYmhkTGU" & _
            "btCaXeGBB/ZSDASyWWfLRIlffdWNKJmwPFXnXz/xHXxfILIOWZrx5rf8A7/zxvfyJ7//D+x+aA+B1Aidsry8xKWXbkCWPI48cYgndx8mCCRJkv" & _
            "S4dNfFjrWEYYDnB+i+mYw5/Fepux8B7Cm7+7Aj1wOyTBOGIXOzsxid4nlePjXEaZdp13MVx7Tbkeu5H3WwnYyZE20+87FH2fdkAxFrfv7nryFQ" & _
            "Kd//7mHMYos3//L13P/51/PFv385Y0GCXcr44p0P819+4zaGR4osHG/yrx/ez/ShBqMj8IZfu4MkamPrEVkjZqkR89KfuxYrDLOHY/7n/7qT//" & _
            "SaZzM2PkCzUeRjn5xn/yGPYnGc1/36T1NbM0R7RWM7PlETFhPLUl3TcL2W3WYErUyQdVJsbGmtxFx7wwXYOOayHaNUhyu0FxvYSDN9dJoffG8v" & _
            "ZqXOK376Yj73wV/iQ+96ERsHQ1huc9ddu0laDYzOmJ6us27DENc/bSM0Yz7x6fuYOjqDTSxZI+aB753knm8f5wd37+P45CLKgs1iWssNRkYLbF" & _
            "lfgDjge98/hskDSUmakGYpSZZhre5F9JuNFQI/yOc2rI7oOXXlEV/nCXQaZH8X8DTVpFlKq9UhCELe/s6/5sFHn+A5z30Oe/YfplarEAYhvqec" & _
            "JzAMCcOQIPQ4eniFNAsoFAMq5SKehPGRMpddtpGDh07w2BOLFEtlrr9qHSOjA2RZynd/cJClJSiXNLf/5MXsPzDNA4/MspxUKakWV1w6yoZNY+" & _
            "x54hiP7VlBS4/rr9uCV/C474EpmlmFkp/ytBt3cmSywYHDGU2viIdl29Yyl15YJGpnfP/+eeqRz7YtPpdeUiVNrGv4qAUYN70Da3nwgZMsL1i2" & _
            "bi6wdVuNe772OOdsG2V8IuT+e/agtc+6cViYXcFqyYUXjDAxUUVYw/0PHGJ5MWV8vESadWg3PYaGFJdftpEjR2bYt28R5UEhSFlpdiOvrgF3li" & _
            "aMjATMTC/TaWcMDAUI39CuxzQbYHSHkfGAdrtFlmakWe4lbDVZv349e/ft58arLuL3fucNtDstioUwn+Eseylr/WHiHgJ0lYVuV800c2PROp2Y" & _
            "KEo4OTXHq37lt7juhmu44srLOTk9jxASTykKhQLFYoGwEBAGIZVKkaHBGpVyiUqpQCEMEFJitCUMAkrlgNBTZHlbea0Nnu/yA4yBOMrwfYnvSz" & _
            "pxRpxZOp2UVidxjRMFJEbSSQQGiQgLpEJhZECWGWToY32ByZs6CkCm2jmmSgI/gEBAWRuCPOdBW1eXorUgziDCjZrVEZBopJRkUYTKUsJA4JEh" & _
            "shTPZliToaxF4gZquFbtTjGz2hIGLptaCpfNrI2mE6WsNNponaK1IU4SOlFMFKU0Gk3XWl9ndNoRcZxibUaaRqRJ6uYupE4BNPkw7tGxUY4ePc" & _
            "6R/U/ykQ+9l3Vr16CkIAx8lKd6eYNnZAkZNwmS7myArubvghIuWNFoNGm3Yx7atYc/+fN3Mzw8wHU3XEulktvaRqMzp3QEgattw4Lne710MoTI" & _
            "89VcINjaPNcgf9AC0csVEFK63kq4Xrdx5jyTSvmuDSweRngY4WNwpd1WFvC8EOUFaAogQvACjFdAhSVk4GOURYdAEWRJIKu4FkQRiCbYNq7Wrg" & _
            "MmNlidIUyM0Qkmi1A6RugOOmkhbYQgQWcRVqf4yqW0mTQCk2KtcdVTub0eKPCVAAw6Z98216XIW+GluSZvjO6liXWJtTtv2fUANFhjUZ7C81xH" & _
            "1Icf3sXizBT//S/+mBuuuxqsplQsEPjeWRCgB/6+aGCu+dseB3D563GS0GpFLC6v0GhFHDkyycc/9RX2HzqKkq4KLo5j0iQlM5Iky0Ox1sNY1a" & _
            "u3R/ggA1xLzf7iCB/n8O7W1+dNoITnyFcFoPLyar8AQckl+wdF8PPceeVBoQxBCEEBSiUoF1zRYqHgqkNqQM0yOmQZHIbqsGWsBmVfsNCB+QVL" & _
            "exGiRcFCXZC2gBZ5j7sE4hjSxHUQa7eg03bWTuSqfLHG2fVxO+9cosEkq1VOJnOlYzYFaYAsryDSbhM299Q44EuRIk2MEhkKx1U8ZfGU4yi+cp" & _
            "nPhTDAGsumDev4T7/085yzYwu+ElSrZcLAx/c9F3GVeVi+lzTazwG6aYo9EaDJtMtdT9KMdjui2eowv7jM4nKDVqvD5MkZTpycYaXepN2OaEcx" & _
            "rSih00mI4pREWzf4QBuSLB8wgXCzgywY66i8S+kuCOXyAi0Kut2+u717hXLIoooO4F7gWqUK3yFGWEX4JaxXgEIJCmVEWIKggCiUoFjCLxUpD3" & _
            "gUBi2FYUFxwGUydyJLe1GQLUC2Ymm1M+IkxUSRK9+OWq50O4kh6SDiFjbJi0iTjmsnkwPYmtRxgPyvA7DBxRe7XjvjElfIkGhXbo918wCU2zzp" & _
            "ppwqafGkJPQVYeBRLPqUSwUq5SLVcolatcyG9WvYsW0TA9UK5VKBocEKxWJI6DsE8POQu5T9IiDPPThNNcwzSwWyO/hRSqfoBR6Vcpk4yWi1Og" & _
            "zUqggpqTaaNBot2u2IThQRxTFxnBDFkZv2nYc4s0z0Bk5pC9pkaG1JjUsHM1aQGksXHZ3FItBWubz9Xos4D4sPxoPUxwofsgDSIsgQVAheEVTZ" & _
            "IYtXAr8KhSqpqtD2Km6/77tWrzJ/FplxJUFZC3Qn31rufdaCLHKfpRFk3f15LyETg83AZriJvhme0CjPuPI6kfdUwJXUqxzonhR4UqKke+aeFH" & _
            "ieIvQda/c8hackge/h+27UbalYoFwqUS6XGKhVqFUrDFTLaK2Ruczvit3+ouBTDQDb+9zrDwx0c9OEWK00UdLi+R6hDiiXDNbWkNKlhgehywEo" & _
            "Fgq02xFRnBAnKXGSuPKnXEtNMyfb0nzcrEMAg9asvs7jFd38FQMOMXCt37V1vXiMdBzB5oWURvoY4bnXKkB6BYwKMDJwf5WH8QyoCOOD9TRWxW" & _
            "jh5RVEuZKIK0AVWYQ0CdIkoBOkttjM9QySOnC9ETIQRiF0gNQJ0mYIqx1gbYYwBoXBz2snBRaMQQnwZJ4BTV7YIbrFHQLfU64Lq6fwfadge0r2" & _
            "PgsDnzAMqJRLlEtFKuUilVKRarXM4GAtz9VwLF924Qhnlob1iYDV2kDbRQHbUzaUlVjPgvUgzO3GPIunEIbUqhWa7Q6tdkSnE9GJkh7Q4zjNp3" & _
            "ubPFtFk+UOIzcOxukZzmftlMFulqwrrzL5CBgw+RBqIZVT/pAuby7XFYxwI1+RvmvdpgLXAt5zf61yBS14AiMNmYxJReammgicBm80wqSuasga" & _
            "VwOpBWiB1RJh/TyqqBDWR5jUsX2TIWzmqqYxOQc4FcAin28syDlBTu3dEi4lRJ4tpVzRTA5wTylXJaUkvucR+C4trFgMCYOAQuhTLBZykVCiUA" & _
            "gIwwDf83qZVqJbJNpl/6cxg76RMTlydNPAulVA/fuFQObpYEHgUylnVOMS7XaUU36X3eseB8h07kk0zlNojAN+97XJRUK3LNHiautcVozrTG7z" & _
            "fHkpVa/zqs7pFulhhJOoDjFkjhgyH0XnEiYc8oBBo4XTQxFOUxfWIK1xgDIWYQXSKpS1uX6mEDnrJge2wGC1cQ4Y4xQ1lfd16jVrct40BIY88Q" & _
            "nVA4KL4KluXZ9wSp2nXKKN77nSOL+LBJ6Xfy4d981L54LApxD4hKHvOETg58B3il9X7p9K/auOv9O6hOUHWOvKwXJcFvkMsm7M2VNOPqWhdnKp" & _
            "EJJkOnceOQToRgYzvTosOeubO9h1Oq1GHXOPVR7JyozN05lXs1ml7Pa/d4jh0h1cCxfnSnGcwSDc0+4CPn9v81YsFpcx0/3dUjglVFjlaiCtQl" & _
            "qLEhphXVzdoZjNzTubt4LN+97lZXLdYgyBczms9ti3vc+6tfu9PoKCXk6kFK6iRwlWgZ7rAau5k5LA9x2rzx08vu8R5PWUTneQeFLl11qtEBI9" & _
            "Yu4XAb3VMwZyHMgfjBQIsWqDdmvQlFL4WuP7HmHBd1SdI4AbL5uz+77Gyb2hU/n73kjZXA/oBi10jhynajEivzeRWwrdduhdP1o3nbpbKZyPjM" & _
            "mPzfng6jl915dSgDU91k2XYvNAS3efk6c2f1b5t+bx+C4wRe9Zus9kt7/yaUR4SumdXNW7uhzBIYbqS7lTTldQq89f5RnWXYrvpuh1S8O6pXw9" & _
            "DnCWtPBTO4Wezilw7MzmwxnJH76QEiUN2iiUp8kyV6ljfKfkGbtaCq27wyDzZ+ImkDpHRjdY0Z1R3AtD5zfTFQm9+IUQPQrqJax2EaGfgwnnfs" & _
            "Hm4iOHTPf7jekSwqpMFN32s9b2WDi2J4TyO7I9tt7Vl9w5qw6bLsp2f5vs3tJpaXS9h8Lqvl79Za4buPcyJ7r8dbcKWPQRo1Sr+/vaxfTqA+nd" & _
            "1BlIkPsB/u3Viyx1AdXLGnJ1+tb0TRnpO8b2Hha9kHMXEP3652rAQnRxrc8c7Lvhrgzrmou9PIb+3yZyBKAH/O4XrX4Xq6Gv/mdi7aq3rI+y+8" & _
            "JpvVPsKaf+8Me4imh9X9a9jz7vXP+Ax1M7tdPT7FezfHNkoQ/B8uPo/r6zmYF99yTsmXNFfrx+hNaZ/QH+b1xnYNaPUe0/ts7CoP7vXv+PIsAZ" & _
            "N/7/5C/58frfWk9RG/jj9aOyfowAP+LrxwjwI75+jAA/4uvHCPAjvn6MAD/i68cI8CO+fowAP+LrxwjwI77+L5JdqZ7+HEU5AAAAAElFTkSuQm" & _
            "CCiVBORw0KGgoAAAANSUhEUgAAAQAAAAEACAYAAABccqhmAAEAAElEQVR4nOz9d5xtS1nnj7+rVtqxc5+c7wn33By4xEuOiiggiggOMoqOOYwB" & _
            "dVBw1ME4gzrjmDAhAg6CoiDhkm/O6eScuk/n7t07rL3Wqvr+UbXS7j5X5vv9zWterx+nzqtP7167Vq1aVU/4PE899ZTQWmuulqvlavmGLPL/dg" & _
            "eulqvlavm/V64KgKvlavkGLlcFwNVytXwDl6sC4Gq5Wr6By1UBcLVcLd/A5aoAuFqulm/gclUAXC1XyzdwuSoArpar5Ru4XBUAV8vV8g1crgqA" & _
            "q+Vq+QYuVwXA1XK1fAOXqwLgarlavoHLVQFwtVwt38DlqgC4Wq6Wb+ByVQBcLVfLN3C5KgCulqvlG7hcFQBXy9XyDVyuCoCr5Wr5Bi5XBcDVcr" & _
            "V8A5erAuBquVq+gctVAXC1XC3fwOWqALharpZv4OL+3+7A1fJ/vujsv+zXFYsofBDPVPFq+f+L4oIGvf5sazTi/xAZpIQo7Of/E08pEvv/bvv/" & _
            "b/r0jPf8f3nJf+NerTVam/kCgdYgBEghEOnU2vv/d7qgAaUhPTlCpD/pB/ucr6utdequpa9/60Wf+ev/X5T/LzRfvDf//L/b6SJn/J8vQqlEay" & _
            "0Q681mYdYEAl2khK/jvdJq5TbX3mfJ1n4wd603DVprRNrHQYq6Ardnj1tTX6OFKBGxBoS94UrTkDVjGU4MjJnW2ry3MGM2+L7me1F4VdOPZxzK" & _
            "gc4opfNLQuDIK92tifox3X5Cu6/o9BS9KKGTCGIlswmSQuBJQdVzGKpIar6g6gsqHuBkbD/QsiZJ8tcrduHfEgrZ7Gp7txiYW1KhY6/ZQc/qFO" & _
            "dy8PMAdBls998qz1g/fVb60oNEkvGHKOjVQYL/ehjc3pxWKzSR9k+Qv+4z9n+AAYs0KwCRJIl+RqYq9f3rFPmlenkjV2RGey0FItoSRzbZ66qb" & _
            "osD4N/pXEmTFMbGMpEWBhsxzB4WByG9Zl/EHiVTba2m9YhvrC7L1kZgGtNKZdnedtW6bdrvLpfkW52danF/oML0cM9NKmO+6rEaSdqToO1X6eI" & _
            "SJoO9USKRLrAWxFigNEomULtJxcNA0HRitwLgPG6oOW+uKnaOCa8Ydto4KJocleGlfTKeV1iQqFxdSrh3xr7ekgpRBhr/yHTk9ZHOR3pYiI/N7" & _
            "TVPrCelnUIaZTZXN7YC6Sp+fNlue/DIkW6/9Z+rHFer+vysCkSil1xBmkShLHKDtV1eQvkXpmLZX0nasGWgEiPVMkKI0vUIp9Xegbj54zwTqis" & _
            "KpDNnKxMMAc+ZCqTweRZm0VvKnddeM88CEaq1RBtPjuk6px/0w5MzUAscuLnH84hJnZtrMtWEldsCtUG0O49YaeEFAo1YhCBykK3A9iZQSLe1v" & _
            "IYi1ppdAqDR9BCuRZjaE+RCWQ+j0BashRF2gpyEBUGz0FLtqkhsnBDdPwI0bBQc3SjaMCetWNmOTqPzVZEHLp0hy3bFYF1quVbnmPtbUTQXl2v" & _
            "lOabmsnLL5Wwch2k6W7i8yZfF9nhFlFNo2imWdZ11JCa9pqqCgBq59PfeXAYhAKKV0qZGBicgGuqhtC4RrLheuU66n15O4A3A//bxWkuZvWR7k" & _
            "9SZznRdNcdLXOzkZUaVfiQFhbcfEauuU0XPkWRyfgTH7N56vNWit0ANaPooiTpyd5tEjF3j89Czn5jq0lU+9McL4+CgbJ0aYHBtmaKhOoxngVS" & _
            "F2QQkQEvoJ9CLoR5p+lNCLFCrRJEqhtEa6DsKVKEfQ9BwqrkA6hte7QFvBYh/OduBCWzPVhgsL0FuxFUINsWLShxubmmdPwgu3S56zUzA+mmIB" & _
            "TaJBKWNRrKcAywpkPWw7eH1Qm6zT5jN/sW6tonBat39fTxlEC2thwEDfCwjp66SXr/e7ZxI4IhMAqR26RhKRdzTj05IIWefh67xcUeKuZ9uXbE" & _
            "LIoXTx+YPCZED7spaBS0JisNvrzUfRqCpq/1J76S8zIML2t/yAZxqD0oujtAIEToHp5xdXeOjp0zz49DnOXG7TVQ61RpPNGybYtnmCickRGs06" & _
            "yvfoAcuh5vJKj6mFFaYX28zNLDM7u8pKq8fqUofOyiq9bkQSa4gxnJiY5+JVwfFAOgjfo1qpUa9WaA6P0WzWmBwN2DpZZXi0wsikx+SkQ68Ksw" & _
            "5MRXBqRXN8HmZmgHlgWUEfNlc1z5uAV+6CV+6VXLMlfX9hkYFGCo0UArXGVCpofC3QItfqhiyfAS2UtK0uoEtLwEZSW/QpWEPOJVoYbP7KSiej" & _
            "gDXfP4MAGhRqX4cJe6XyjGJujfmSV84QwHpEm2v3jOoLHS7XvyIM0XYiChrxypZDAcCteRbl52GdbZlA0WsfrQfRx+AwlQktl0G21TWaqDhZ6a" & _
            "2ptrft/Ftow/5SaFwnh/dz80vc98RJ7n/6PCenW2i3wvatm7l29xa2bR6j3qgR4TDXVhyfWeXEpSVOnJvh/PkpLl+apTM3B60WRLHpmBRG3Upp" & _
            "+uQ4COkipAtCIoQE4YBw7Ug6KOECEoQPwgN80B5QAVkHv4o7NMTEWJ3tWyrs2FVl6y6PyhaHbh0uxJrDS3B+CtozwKKGDtQ9zZ0T8O27Na/eL9" & _
            "mxMR+jODHDJ0VBwBcBHgU6KJGBpZg1OqssHFJ3aXlWLMUMQPc1VmxKg1dCciUlso72LfoxSgorp7cSDX5diKb0gK8fMWRan4zLYD0BkA3+FbRp" & _
            "9kLlDhQ19lpni86rpoxWxAJrXvYKkj1lyissW669vzx5Rb8Aa+a1IGi0uPIjikgnE2iD75sXofMBH9T2vW6Xex49xlcePs6pqRW8aoM9O7dxcN" & _
            "92tmyawK1UmO8qjl1Y5OGnz/Hk4bOcPnWOxelpaK+CCkEo8Dyk6yAdBxwfLV3ARSNBSDQSjQM4COGYORLmc/ob6WUCwQgIFxzXfGe/18JBaQcj" & _
            "GOyPV8drNNi6qca+/RW2Xe9Q3ylYrcLhZcGJi5r5Sxh00NYMS80rJzVvu17y6usElZoZtFhphLarCZlgHaQPK/bXs//XpSEGJ3lg7nMBYdBcPu" & _
            "n5I9dhskHNvU69MtZdj56L7wSZ/+kZFYle59o6wmPwkc8gKOwqAKxpAI22XLDmXa3OMN3OJyVHDFcqa6VcLgg15fEaVAVXeNGB98trrFe3jCjS" & _
            "3q/b5uDVTBuIEoGmemZdAWlvVEojpczG5uSZS3zu3id5/PgUWlbYv3cHNx7YxdZNYyRacGamxUOHLnLfE6d4+uh5Ll+8QLwyD7qP40hczwPHI7" & _
            "YMbISuNH0QjnW/W8ZNf3DQQiIK13Mh4BqGl665hmnDXPfQ9juki0jNBcdBCGmFgguJB7EPbpXaWMCunT47bgwYPegwPwIXVzUXLsDyOYww6GkO" & _
            "1hRv2a15662SPduMUEw0oAqCIBvqovovSO/SRA0ixQI1XNFRN0Axa8EmJYQIJVO5ZKqWujhYp6Bg1lMt65Lh2ovFVsr9o0x3V3IsDgivAgIw35" & _
            "Zgc5EpS5LGPrAgMdd0OoW7FCXrwCRmfRvseFpnnZdhnaq2elFq53CyDIHWopjspryvGbMzQGRXgmll9JSWRKkc5uuEex85yufvP8LZ2Q5bN2/g" & _
            "9hv2cmD3ZoLA4/ylOb768BHuuvsJHnv6JAvzC6BiKp6D53loxyXWEoUk0RIlhNUxqZZ3LKxPf1J4b7W5MEJB29/GFHCNIJBWAGTCwAoWKxi0TJ" & _
            "GBQQVIxwiEgoAxAsEIIKU9iB1QAbIZsGW3y87bXEZukCzX4cJlmDkBncvAoqapFd+9S/PO2yW377eCQJlhk2INzQ4QweAclGlFKdNFpTRyAKXl" & _
            "ju+87bXLwFea88F+pKqgiE4GGH4NP63T/2J7JT7I0ema94UrM/9gH7Prpn+5APg3BrLcwNpRWG95JO/3etKohFEY4OA17ZfqlaDDQFeLSr4gyE" & _
            "roJBVOwvw3oMfzPtgFUi1yxLPuYA5Ie63JYH4/DPnc3U/whQeOkMiAGw/u5aaDu9kw1mR5tcPDTxzjXz5/H3c/8DiXZ+ZxBFQqPo7no7BMr0Fp" & _
            "gRISJSTGTnfsM83fGZTPmL8A74Vj6mC0u06ZNhUC0gHhZdfNNc8IAqz2F9IyvmfvNQjBIA4374/9DikRUqK0hNj4E4JRn20HJaPPAbVT0G7B4n" & _
            "GYOS9gRSG7ijdsgp9+geD515rxi21cQSnQKCWrNeRRiMHARDE6UhhY4Zi7lCrMdKbL1llhsp/X+JHWo9ECnw+QXZnU1yXU4udBx/Z6dcrPK777" & _
            "moCyQeVXHLvUJ1BGAMV7i2uc6duVhULGNoPwI3+dwi3rM7QZ4PUHY31BVIBsg06c/JuC9h7U+PnfRsCvJ0HXEbTpu14R6lOA+hCGIZ/60mPc8+" & _
            "RZmkNNnnPrAQ7u3Y6UDsdOX+TTn7+Xz9x1D8dPnSaJIqq1Kq4XkGhJrEFpx2h7IdEIVMr0FLW8hf1Y5kwZ0mp5cy2F/w5omQsAWdTwqXPQsUzt" & _
            "IaSXM3jmB3AyUyBt29wv835JByEdNFYgSIlwXITjoHAhccEHfxtUb4Dh62EyEMyfgrOnQC+CiBLetFXzc891eNY1ZozjxAiBHNVRoLt8XtIIzC" & _
            "QB1xV85nNtfv645LpxzR+8xGN0g4l+L62ki7UBYevS4jqUVubGtZKg1NW0WrG/qSa2ymg9BZ+BlPUQeZH31vXRZQ9dt5QFwJpluHVU7KBGL36f" & _
            "SeDyoJSk2uCYFmFWEboPlLJTcqCtdUth5NY2Zt8xbW096Vn4nE1EGXkU+wYCKQVJFPHZu5/kK4+epjEyyouedYCb9m9FafjaQ4f5yD/exV1fvp" & _
            "+Zy5ep+C6VagWEQ6IECQKFYXyNQ0xR4xc0vXTIGD/9vgjLEaTOvEyj64Ltn5kAKcOnTG21u/CsP8DLGTwTAraelAYhyLQ/qQAoCATpFH6kqecK" & _
            "cARaWc08oqneDJueLWgG0DoKZ86Cbmu8vuL7d8IvvMBh+6QZ61hlyjzTqkLmcwmQJBrXldz3tQ4v+mCf//y+IZ74cp+xox3+4OfGiGKFK20jlk" & _
            "GuCG5LykAXFMf6tLeeUhzUYVdafchNzxR5FhWaoOwAz+uVbPqMHlPaXYdP069YJxCoBOVZZ7NG2pFBLZ09TJeqryP+yD36lOsXKq/vtHlGjv+6" & _
            "q5QqFiFgad6uJP3LDyna+V954BCfu/8kQyPDvOiO/dy4bxO9vubL9z3NX3/0X/jy1+6jvdqmWg1wXZdYaRIlMF56ibKwXeEYuG+vi1TTpwwnHD" & _
            "TmmhBF5kyZvGAmSNdC/9Tmd40foGjjpzDf8SiiAoRnfiwDIwxSME7BnMGFkNZPUOxHQShJadS3tHMuteFiz1TTsYYq1G6Fa54HNSGYOgznLgEt" & _
            "2BArfu4g/NjzJX5ghIDM5qlMPcpO4OLliJt/YpFn//Y4b9gsGbsseO+vT3Hf70+C6wwasAMMNkjfkPmEYEBB6mIr5NGk9lpR+V2BhtZX9+sS7R" & _
            "XKOjesEWRF5i8IjDQQaK3aHXj5K9m/V/jbaNR1sPQ6L5y534qQZR37pdQ7XYgDyL62Az+4lHIle520WmFy0wkcFFii3F+tcjv/6MmLfPyLTyGr" & _
            "DV58x35u2DOJBr5472H+/G8/wVe/dj+9bptatYIWDnGijU2PyOC9sgJAZVraMD/CMnkG/VMbXiCwtr20Gl2mtr4VGqlZQPrbKzvvcAt2vIdw3B" & _
            "wRCM9qeq+g+Qv3yiKDO9mzMyFkVwq0lHn4X7rOZ8ELnjaIwLPDGwNDmtHbNQdukQx34NBTmvOXgLbmjobmvzxH8vLUP5BoSlsjtBEOnqP5ph+Y" & _
            "4eTrRnjlKwLOzGp+fFTyoz94nLt+fQs79tRRSg/QTbaeVaaD9czNK0HrNXxYQML2Hm15al2ZUCRKqyBzcl3L5Fl/S0Kr3NbafStFdJ7mAxj0kg" & _
            "uRdxqxtuESfFnnARaaFc2GDBqJgXZK968DmdYMuqmXjn+hJ9l3a5w6BaRh5Jl5QHnMxMBrFu9PoVYasmuYv9Pu8OFPPczRy11e8vzrefHN26g5" & _
            "cM/TF3j/n36Mz3zmC0Rhm0a9Qr1WoR9rlE7QwjC/QqC1EQKJELlnXwsjQO08aApCIMNkdqyyuQIUIIWtIcC2nTkLRfE7mc9zwZcgMsFT1Ogp86" & _
            "e2f2GlwQofnZocBdivHWG67GjrqywIAkeAJ7AyDC2BitGWiw8J7jul2fYsze0vEFx/Dr52VPDgouRVn9f86OmE99wpGW0KYqWR1gyIFXiu4N3v" & _
            "neLzG3ze/M0Vjp5UUAG/Dn2vwiNHepkAcByrySlo/+LUFzhQFD6XoD358KeMmmv9gmlRcMKtDXAbQA8F2l0bujNIoSLvRNaYLvQpf65moB7FhC" & _
            "CZwCtUSG+2XvT1HH159wv3F5lapELC/LFms4ZIQzzXhyi5NBxAA2skbQrLChtO7MQVhZRY13gbDPwpTE5hrhKdwn3BV+4/wj/fd4LrrtvLT37T" & _
            "PjY3HI5eWuUP//Kf+PDff5LW4gxD9QC/ViGKlYmF1wXGt00b7765JrSgLEzTpT5hpfzg34Zhy5NPqV7G8LatMhGk30n7fZHxi59tDEBmPlh7Xh" & _
            "ofgs4EgxUWjrSMjw1HMIxuQhUsCnCsELDBhxhAYlwVHuiu4MJX4eJZuPN58N3bBPc8onjqguD3pwSf/XvF7xzo89oXVAFBP4zxA5ePfWSWX/tq" & _
            "wqs+NsG50wrPNWOiHRjfVuGex5d5/TePm/HPmN+MRRERrPH+WxowvKUL9VNDuUBXRQYWhZtLjRV/k0sTka9iFAOTiqZ4Ts8io8+SIs5o3bS7Hu" & _
            "+mpZARKGUCXeA/K+mu0EDGtCUvRnkAzIYaUfiq4LBJlftA+1deTiy2W7wlFTppnaJNr/NnivJADjpP1q6T5r9S5l9aavEn/+t+WrLCd7/ppdyy" & _
            "tU6s4b9//BF++w8/yMWTTzFcdxluVIkShdIJKtXymcbHQn+7wW6dIor9zaTT+pOYL3Nmfw6MG/aJplIaC5BzXrrCIPLPmRDIYb8uaH+drQQUlw" & _
            "ldG35smdsKAG1/Z49M0YA30A0rDLTU4AuEL9BL8NUvaU5dq3ndswW3bYWPHBIc6Whe99WIf//Jx/ild2xg94FrePjhOd76ngVu/eg+el1Nqw8T" & _
            "VYiAloa9ewPu+9IMYPYgrB3SVJEUzdecvnMlIQrjWkRkA8ota7Ko6Yuh6zkDD24bL0zbgJlbmFty8bOWD8v8dKVAqFJKsDKkeIZShEK68LB1Hp" & _
            "DGZhdtGXGFumtvLqCAAXEsCoNapP6SzZTCfNuPlPHySK5yH4r7+NP2lFJIx8F1HL5y/2E++uWTvOD5N/Ftd+6gBjx4ZIZ3vf/jfOmuL9CQLUab" & _
            "AUmS0E/ibP3eaHosxLdZdjB+EuOx1aWe5POYaoX0XQdhqs4qi/Qz2vo07GYfoTAclkfFG7RbjCVIUcDAEmMqBOTAtXRVIAsmSv8WVrtT+NE51M" & _
            "8EgEY4wggGt/A5+7GIwTGCQLqCi8fgT+c1b7lF85svEvzxY4rDY3X+/Iv7+fgb/pyf+O6Av/38ixn+sb1M7JOcOaIYqZnxR2sWI80Neyp89q87" & _
            "dFohtWbF+AHsuJbAZYGsRWGsSxl+CqSZT97gCkGBle0SX37TYMnnp9xk0c7Ppz5DMJbhr7SLNkcD6/Nb7kLR63WKAa24ps9Zh4tt5C2JTCKVHB" & _
            "lFtHCFx0JJcJLuvis+N31LnQrkglTW6cXCQIiM+QttFjox2PtEKRzHQUURv/2Bz/P391/k+972Ct5y5w68BH7tbx7j5f/u1/nq5z/FWCVESkEY" & _
            "xcSJIrEb7pSGdBNeorGmgDHXtdbpTBqBoLWFpZaZ7d/FbprvlP3RgBqoq0z4mxqolwkaA/WLCCHTYSlay1YQnAHmlwXmdwb+Tj395NrcxTC/O/" & _
            "C3J9DZNYH2QPiADwQYZOCZ75B2a3MFkh588FH4WEfzvhe6vG27hjvHWdj7nfzKu5/m9M4R9r2jwcnjCsc3Y6wwxD8TafZv91luSU6caJlXL0HR" & _
            "lGZSIWqVRkqmumA+ZfNRJt5s80+RqEVKh2sFffZo236BogttlJFoBukzlGtRS6ZoU/outmHuE4XPaXEzJlkPVlC+nt1cssMLkrH09zpvSTkZRO" & _
            "mr9YoY2EE1gK0yIJK+7zpPLnB74aMZuNzUyJFKKt2TROG6DmfOTvMbf/FVdl53gF9+201M+vD4pYQf+927+OqnP86Ic5lGRRL2I7RWKf0YyK9N" & _
            "HxM7vqlWSXlapMwOoJRdOSlKcoFA2RFVtmFZmJOUZBSltxfCSsVUvpuxy9CQsDBXmLYMKpK5Q7GICIp7Cigs7xXNhEHmL9w6CO8zLS8w3n8HtG" & _
            "t+ysjB1reCQrsgPIMGvnpecS7SfPiA5Fnjmp+8y4FtL+XAL2zj8mVFpKEihR0ZjRQwG8Fzx4HmCI883eGmW8v8m/uGiqo9HerBxfBBFGvuHbTB" & _
            "c6ITBRobpMV0XvKLRZM5D0lnQBmLHCGi8xXMokARpRcs6Mf8bdwUzRRlmRzQ6qVcAQVDM4XMmTOlpKrW5+xcapWATn5fCT7lba4HvzKbX+uC/y" & _
            "IdxME28yvlySvDI63N9Lquw7/e9SB/9q/H+JZvfQlvfuFWKsD7P3WBX/6jz9I+cy8TlRWiUBMnEUolhQSahl2VNlF8Zn5zeJhP+oAER5Ev6Rio" & _
            "oIW0E5lqYftZY5hOFyZQ2GvorIoQAqS0TA5aadAJCGnNADOnWha4s7iEJ9fR/qkgECL/beWBTmF/6gNImdwy82CdNYyfIoOiCeEKcDXaFSSOWY" & _
            "E5uwQvRfGJnYK//p4N/MIdLyfe6LJ6TtEIrDYVhkEcAXMxNEfA3z3Mvcf6fC+UaD6li9zfXmRCrDJK2y3SVq408jIQ/Fb62vKGJYLU0TfgGSC1" & _
            "I8rtlMVQufNFv8V60bsDytQ+z12nqfLfmbOk2BhWohSlZNpuLiDKD05HMmu4eJP9mKtzbaVayVwoTVHhejqAWrMGNeh1MMkVzJrU3pfAf/2Tf+" & _
            "bLp3v8wPe9nldfW2dqGf7D793Dv3zsIzTlDEMyJuxFaBWTKEWsjEPPwPB84lOBkPUie92U8THC1WoILROTxMJqfgOvLdNLJ5ceQoMSudZOBaBK" & _
            "QCsQCiG1tcl9cDy0UwGvDk4VnMBcF0WOs+txykVHFpMLF1wXfMfECTiFNf8MAdhbizZ8Ch7SJb60+TQsIfMBsMZpWBQCwhFoV5tgRitAEqmRUt" & _
            "DrCl5zTvGhm3xed2ADf35GscU3Y+xYl4QGfGnylPiuZvvOJved6qK1spmXctpKBXXBA1ui62zPSHGFoKjJC7SdqdCC1M+decXag3cWkchgOH7h" & _
            "gSWkmIdAF3MnGEQg8v6X5IfhgSueCzCon3N2G2ToQk1BgXHzVkSpr7okhfLBzAVGEUCkrIOFyynz66xDA37VlPlTfLee9F2npBF93XaHH//Vv2" & _
            "WhtpOf/dHX8oKtgi8dDXn7e/+Fcw99ktFqiyTRRFGE0gmx1ihtbPvMpkztrcxBapfZUvMn8zApO1F2uRKNSGQ2mfmE2rFNhFnnTwWlSIw215iA" & _
            "Ha8C1SbUR6E+Bs0xCBrg18CvIFwf7QRmSU8KhGvbcSUEDngO2nPAs7v+ItAdYBlYVuiWgr7pM640SUEHYX+61OcIcDQ6dQqm4EFabb6O0y+F/G" & _
            "nsEi4mH4k0SCHLV+IIlACpBLoj+O5TGl8pKsIYTI6wFonMBUFXQxvYu8Pjyw+GzC4oNoxLszlofULP9VlGn7aKpTuKwn1Qy2aMl7ZVpFIKRFlm" & _
            "5FSxCp23UV4VS+ult5oPpbbt5dIjBpWeKCCA9TTiIJvowk1ZTHzpgbleLqc5KgxgkTmztgY6rvPfuY4sPLs0+NigmfxGbd9nbeaVwbfJL6b2/v" & _
            "nzl/jhX/kwjYN38KNvfgHP2Sr43Y+f4V2/+/fIhUcYrfTp92NQCUppYm1+tNKQCr6s84X3syZPKshynWOFnxKkTkpMRACpbW5kQGI85yUN76L9" & _
            "BtRHoDkJzQmoNsALIEkg7MLSJXSnhej1IIqgH0EiEIlAK4XWErQwO/sc36CCahUaDcRoE8absHEYsXkEff0wotJAJy60gClgGugq44JInX0pk6" & _
            "eMXWBmY8vrNAgxs/9LNr81EdLAxbTe4JKiENbzoYFI0BeCKiZA2rEuCWEFgSMhkbCE5rqd8JnI58yMZHKMLCCoVFJaK18s0ZjIJ7dQU6xPz6JI" & _
            "53m8SjnnZN5OykM5oBY5TWcKI71HFzoqioCm9PyyFs61ax4JWOyAtftLL2IbEwXCXIsRTKUS5C7ZMmQvovXA7SlssZdT+ZIpy2ytW2QCUCPQKd" & _
            "el0rPwnFzwiBwiDQi7OE7wPJeHHznED733w9z8mm/lB99wG/vGJN//Ow/zV3/8F1S9S3hC0Q8TtFIobQJ7YpV6ibXV6vZZpGHK6SuqHF4Wxzeb" & _
            "LEEatWci/jAeaeEgUGitELGx26kOQ3MLenSr0fRJAr1VmD2Nbs1Ce8X8HUUYdemiRYBwamgRgPDRwizAC8tRxj+g0LpvVw9CdLIEiUIohXYlNH" & _
            "z0hhrsnoTrNyOu2wx3DoOScAn0GWBJGWGWevKLjjzL7MKzTF90CKZ2vkUJ2i4darM1ITMhRAFpZHQCSKFxgUCAJwSe1LhS4EidIQBHwKyGPRs1" & _
            "OJIHDrV49sFhu5Go6BDOGa1IvwOUWriW/6V0qgSFue8KPJL+n4OENFinWLuIINLdikWFQoGOyzxQujaIeEvrm6yzHXg9+3jg2pXTWuc6W5TuGx" & _
            "zEMsbSYL2YueYsi7K8vhm0fLKyl0zhdfYfaxweg++SMv/nvvAAP/6bH+eFb/gO/sPrb2RT3eO73v05vvqJv6FeXbaraRFam+w+CWZfudYp49vO" & _
            "FbR7jgDWWT5K3yX7I+2wddZZ3Gl6Lo1Wb4zB2A6ojkB3Fd2ag5VZ6CwZZleZVEQIIzQKSxLWDLUmg1KFfghSLjVJQSpoWUe4Q2hvHNzN4IyBbk" & _
            "IcQDeBXhv8CLbVEM/eAS/fjrxxDI1EnwR9RsOqBt8KA3fgJ90ElCKBgpBIv0+1fyY8bMCjkAUSwTB2AFSAhtQ0JdSsdRI44DtQs8jhZSOw7TK8" & _
            "8ac0L584xos338e73/0OlB2PZ06tXaSjATV7xfqU7ik59Io1NWT7UbLqhWeVtHfxWipwLC9k/Yc17Lb2saZ3628HTm8q31UOnVyv2CdlHE3G4F" & _
            "mzxUekXtDCbakWzTV4/s5GsAqLiIpaNndI5k7LYttrRyBl/r//h8/zS3/8Jb7pu76L733NfmQC3/6Tf8fJ+z9Jrd5DRaB1jNIahREAOl1Xt8gk" & _
            "67am2JPcVk9j8gtDiy7hpALcB7PTKICGhfZBBWKFXp6HhbPQb5ODwMRobxWBDhE6Mj0QkK/fu4V5GRBEtu8GaVjhoFLfgsLkD6ginHGo7ERX94" & _
            "G/D+QmROiiW0tAF7GtAi/ZBq/agbhpDKcFySFQM8oIggoIGwJctv9z7Y+rEVbz45rr2aqB9S0Y+9q8nosmEIJAQICmKqHhmCXAQJpNQb6EqtRI" & _
            "R3BtHV4bCZ77EwnPrUWc/cp/4DXPu54P/PHPkShlkXJRaayjhAawXTaEBRSRKcJ1nXfZDRl/ZaQu0nvTOs/Ea+Vnrhfpd6WzE4plHQRg/xt4mb" & _
            "UCbT2pl9cvbysuMEoBMZSCe9KOZjAqhz2lEMzC9fTGIoRKzZT0UXn/8+enzP+Bv/oEv/ynX+RN7/xBvu81+1hYiXnj9/8hC8fvotZwiaMErRUJ" & _
            "CpWu8WlVMEcge4V0EjNUlD/SUGxB36fvVDBNzL0KHB/d2IBuTJoTOeZPwfI8aIegMURQl6zOnEJ1OqAjEA64jvW854k+EWlijlR1lsdsDSpKf+" & _
            "v0d/oCCpIYVGSSkOoEZIDwt6IbN0PzORBcC6EPi3OgW4gbRvC+cw/im7aTBC76ECSXzEZ+UbHavBgfkNr1aTyAhf6ZI7Co/e2tXqr5BXhCEwio" & _
            "SKi65ncgBb40AiCQELgw7sE7q4IX/WLM8LTkmokP8/m//Ad+5K0v5g/f/+PEibK+g1wp5RT3TNq+eL1Ab+uZ0eupZktAqdktSnST1ysfhJN2rv" & _
            "B5bacoTnz+FgVaTFSiiy6Fkp2xxpNZJvI1YzH40sWEBYPSzC5dlPpa0NjZBot1mlorPPLJEYVBywOUcimZJArPc/nTD/wDP/8/7uJ13/t9/MDr" & _
            "rufyQsy/++H/Svv8l6lUPJIoJtHKntCTBuGA0NZznwH7AsJJQQ+iEOqQMpsRAiL7MTUTpaAfG8qvjUJ9BOEKvO4MfrRIfXiC2uYDBONbSaIeSW" & _
            "eRqLNEHGt68xfozV+k314kicN8J57jgxuY1Fxp/4r9KBLMIMOXmH/wmhHkOo5MWJ7uABJR3Y4eeyGMfTOInTCzBPMXYEcN999fR+Mt26HqsPoU" & _
            "xLMGEUgPVMEXIFyNdkTmI0gdhdoGDaXMDxpXCMv8moowQsB3zO/AMQLAdwzwSAVA1RW4juanG4I3/37MsXtcvuP2+/nCww9z4e57+JE33s4fvv" & _
            "+niZMER+YBsmtKWV0PfJcSQvpHUXEWsl8Vtcc67ZS9aGUhsUaoDCpQey17REEIrBuiVxQAz/iCa64PQIIrOCbKKb/K8EaX9uGX32m9FARYbZnW" & _
            "Sr3qaTfySLi80eK7pZr/rz74SX769z7JN73t7XzPt9zGmYtdfvwn3kd//mG8wEfFCQqFVklG/ILc21+CIBn0yAffynFEmn9fmtCqRGvjNIukjQ" & _
            "3u4zR9mjv30dx7HY0tWwkqDUTYR/QjHL+G51dwiegtzXLxya8QhT2aG3fR2LwPjSJcmaM1e57VmbPErTlUv0u/10bF9nwA1yT6EDYxh8kTaMYt" & _
            "dWCWwoWtX0NrjXV0kIUXa2seKLsUqAEVQ9xF0AJZg6HbYOJ16MZLoOXBzEXkZETwth3Uv/caqjWX6cOKqA0EwvoCdL5yYKF/luwos/91Rv8VAV" & _
            "Xr9Q8cawI4mkBapncM0/upL0BCVUIkNT/RFPzaPyV87G89XnXwMRZnDtNPejz+j5/iP779ZfzOb/5QLgTWONXKSLJM80UlN6g1i0SeogOyOnke" & _
            "gkGUUeSxAW2uy0ilyCdrZUtJIpSKm2qrLBRWFEBP8QVF0aYZ2C6ZNq71QPOi9KL50AxCo+KgFG4pCj9RbiWTZqXK+RPylzYf4zjB810++tFP8y" & _
            "O/+iFe/ta38+ZX3czJ8z1+7Id/BbXyOI5fIQpD+yopY6ic4YsQeaBIYdRUqmiVMppSKw2RC84ojGxi45ZNXHPtDg4enOSiksTbDzC+aRt7tlQJ" & _
            "fJhvw5MPXuLCYw+jlpYYHZvA8V1iDZMHnofjVeh2WqzMXUKrGK1i/KFJNoxtwXFMppu4s0RvaZr20gzd1iL9sGP8fhYdaCkzJCcArcoCQGfvav" & _
            "cUqKTw4yBUYgVEYlS1rKN1w5gJSw8jlu6Fxh7Epreh978JtRLT/c1HCf/uONt/9g6e9+aNXF7SHD1t59GzS7lp4E/q6Rc5ihOWDtM0Ah7gSYEn" & _
            "NJ60wYLChCeYzwJH5DEBQhistgIc3ArU4YuPnmV86ms899u+G+87h/jdv/gE4yND/MIvvJUoTkygUMZRdnWnSM8lhhKwnnZfT5lmZnB6Z4pQIY" & _
            "1eLAua/FkpSWerYes0nSOFIksM/m0+uoN1TQXL3APSr7SBJJN0lAVU3kX71QAUMs3nzWYNrtO/NaChCLgL17W2UV8pSCyHJseJYf5P/csXece7" & _
            "/gd3vO67+faX38Lxs33e9TO/hl5+HOH5JP0wu38QDmeyxArLNNhDWwGqogT6PYg0UIHaECOjo/RHtnDzS57Fq158A9ddvw13tMmJjuTiDGxPYP" & _
            "MOmJnSnDzep9vpUA/gul2TXLv7dcxOzdOeX2Blfp7EqZL0Qryqg1+p0eu0EELh+DXcSh3H9dFJH6I+Tm0Yr9akvmEXKuoR9Vbph116vS5hr0c/" & _
            "6hMnMfS76CTKzQWlzeoBVvunv3VilhtVYpYFVfq3ygWDViYYyR01QmN1Ck78MqL2l7DlB9DXvQ41v8DZn/oq8/9yDc9/z43sfJ7LA0cSllYEoo" & _
            "oJ+El1kPX2Z+Em1rkbWKJ1RJZe0HyWOfN7Elyps78dwBUaLWEB2LdRGgni72T6wU9xZMONvOZt34xTbfCLv/8xNmyc4Pv+/auJowTHzc2BEiwv" & _
            "MlVROZeYt7DWn0FDkbPHANQtxu6b5osaXtsmc5RRdjAWEMr6UiFznOf3UHYCroUP6zSqC29bkG5X9I2gi8OWxcAXw2GK0nDg5vxXUVrqVDsUQV" & _
            "L+l9m7YAbUBPm4PPjA47z8zb/Arhe8mne+9Vvp9au8+2f/M+Hcw8hqFRXFpJtqzKsZ7ZdOhBTSdFVh4HU3hDgG3yVojDE2uZGNm7ex/7q97L31" & _
            "RnZev439127gLBU+9KCBptft0Aw34PCxLiursGXM5bYDkuG64OKs4NDphNOHlliemmLT9nGO3fsIY5Mj1IeGGB0dBuHQWV2l323TW12mu7pM1O" & _
            "8RRT2SsItWESLuI3VsQJtrov6k6wOCJArpLs/Qmr9Aa2kehcSpjdBfXUTHfTMPjmuTfKZzkO4uNAFQhvnNZ5IYkZjYiHz1QNu6lkniLrAC9esQ" & _
            "234Eai9Bz06D12LbD1/P9T+0iUurmicvaXBEtr0BUUDUVigEpR9NTQoCqQkcY/unJkDgWPgvDOP7UlCRoBy4OdDs7ghe8W6BnFmCz70WNad4/S" & _
            "//d1712hv5o498kSc/+gk+9afv5JtefRtxnCCd8iatAb5dh/gN4yOK4ewpeea0nh28U255HUYofLfOs9YVRmvuZd22rQB4pgev01SZ97NOXSmR" & _
            "Z3EPfimJyDrv98yljEhK8KBkP5iibITfqZNnecFrfxS56xZ+8O1voFab5D0/+19oX7oPWauhktjemiOddCuoThJ0GEHcN0EurkdjZJj9+/cxvn" & _
            "Ur843d3P68Ozh43RZ27R3lxCx86u7LLHQUW7Y1uGVXhZ0jCiUEj17QTC25bBgW3LxLo0PwXYcOxnFFAp0ophML4q5keaHLxdPTtGenidorCB2j" & _
            "vSr4QziuCyom7HaIww5JHBEnCp1ool6LztIU8co0vifptpaI+iFxopFBHW9oA8HEDvyRLTiVIXor83RnTtKZP0d3eZa4s2JGVqbudzt/KgEVW4" & _
            "a3giD7sUggMYhBqASdxLkaj1cRrML4y2HXz0N/FH3+CdwX7+b5v3ErzQMOXz6pWO1jlgsHpt0TULXMHFjnX8r0lVQApMwvILDBQHb3MYFjwoIn" & _
            "Xc2rENz5voj2ER/x0DsRR+6H0Tv54d97L/tvHuG33v9xlr/2Jb72Dz/LTTftIY6T0uGtJdouoBNzKQ3y0pa5U4W1lrzXLP8VoO8VF9kKz84/Dt" & _
            "B+SSYMPHyAga9wPPjaTmROuDXir9ChQfsne2I5Qm8QxOd+vOKLpPelX6ZLZQUoZesK9BqomCZ9bLfavPCbfojjyShve/Nr2bFtD//1V/+Q+aNf" & _
            "QjZrqMRIeDACw4TRRhCHpsFKnR27d3LNrh3sP3gdew7sY2jLTrRf4ejxIywwRlTZzGpP4NYcYt9Dq4T6aIBbq1F3XfZvhGY1YakDyyuCfgye1J" & _
            "w/1GK4O8/wiGLHgSHGtw6hG1WWOrC4AK02dHoQ92B5YZnLZ06zMnUW0WtRaTZojIwh/Dq9fsLC1AVWpk7RnTtNrzVLPwzxPI/q8Bj4TerXPA9n" & _
            "eCdetYbrB0RKEbWX0f12RhT9qEsv7NJuL9NeniNuzeN250lWl0jiGGHnw0QN2ijBJEIkkWH2xAiIXBikfgNlzONEQzKD8ALY8U6ofBt6+hSMRl" & _
            "z3n1/Fi16/gS/NKo62cjynLQNXgEq6rCfMMl+m/WXq+LPX7G/X3utL8CwqcITmez3BN/9FzNGv+Dgnfwf11Q+j/YBg60v5+f/+i3jNhN/4xT9h" & _
            "y8pp7v/cbzA20bRnPqyn3Ap0mzGXyNghLWXv/4Aiz6FxWjsH2gV2yE5JXstets3UV0KpQuYwHOwjIFSi9NoWiyVn6Dx1eFE6FbRxKWc5mabPtw" & _
            "2kpoNgzQgNvEzpWrEfg15ZioOXR0UlSuG5Lm9684/zsQcv8e1vezPPuvFG/uR3P8Dp+/8Rp1En6faMlzzCOLACj8nxEXbv2sKBg9eyecsGoqFd" & _
            "DG/aSLU5yvjkFmbm5vj7D/whT9/zedzaJLuuuYaJrTvZe8fLGN1zPe0wRumEoSpcPrWEqvQ5ePNGxnYPsWkURh2DqluxQghoLSbMnVrhwtkFFi" & _
            "9cJooThjeO40+OEIyPUa/XaPdhbskkFul3IVpcZP7sIc499lUWnvocrhuh3Rrju69DjOxEjuylObmd2vA4Cod+t0trYYqku4RSMdKeQKBlgJYB" & _
            "Snj0tWS1vUQ98KjVqiacNmpTiZaQKxf42t33k7hebpYVTAORxBg/QYyObcxAkhSQQWxO9khNg7iHYA7deB5i9LuQy1MkK/O88G9/hi1v2slHji" & _
            "RI12yKkoJsqS8QxtOf/viOYXTD4PazSOMAdMb8rhB4dnmwi+ZHPMkP/UvMpz7m4S39C9E/vQ9Rr6DDHmM3vZnf+JMf5fD5y7z/5/6A190yxD/+" & _
            "7c+QaI1MnbxkuDYdjJxUBXY3Z0685nrZiCgxZTaoZZiw5txBq0BzvsqR9JoVgUFeuoLiXhsJKKC0Qy9jvsLD13xO+19YzigiFNJVfV1qLrNpKP" & _
            "xd6nHxeqEvA9I0rZ7KlUQluK7L+37rj/iFX/sAz3n9m3jBc57Hpz/yWQ5/9W9te4LRsSE63S63P/t2Xvbyl7B9x2ZqjSbtfp8vffFfOfb0E2jp" & _
            "UxveROLWGBrdxI5rbkQJiec67Lv+eobHR1hcXmF+uYtWMFTzGar6CMdnYSlk/tI5Vi5fwqkqtu7axu5rtzG6eyPeiIcQxo3Q0zA9HbPSUVRVj2" & _
            "R2mfPnZ5mfmcev1KmOTrIQJRz+yl20Lp1Edxeo1HxqY5uob74Ov95E+k3qzSGU1yDyRlAiIOonxKsr6KhLrBKUkHS7bdorLZLOArI/T9ODulRU" & _
            "xzcyOjHJxVNH6S5dZnlphuXFWZYW5pmc3MZSOyIMw7ImMTaS8QsohUjMqoRIEuNcTGJIIvMTxwWkEIMCoWYBhZY/zc6ffDljP/48Hm/ZU42t9e" & _
            "EJqFn4n0L8lPl9iQn2cYwA8AXZkmBF5MuAnrAbHqVmVQve7gn+9IGI//Y/fJz4aZJ//FkQ4HgJSc/j5jf9HL/8Gy/irz95lH987x/w6z/zCn7x" & _
            "P76eKEpw3UFTwCi+dE+KKKXott+RmpfYYB/yzFSD8Hwd2F+MOckqpSZ1sS37fXmlUqzv17Ml2w5ckjZrOpHi/4KJUNTiJQdEyvxWmFhvTgYAbO" & _
            "dF6cWKLyqyfhQkUz6g9pmDSTxShJIG+nz+s1/hF37tw2y+81Vcs2cPD33xSyyf+CyveOVLOHj9Abbv3MHYeJN77ruP2ZkLHDvxIFPzmxka24wf" & _
            "NNE6QCFZnp3CdwR7r3sW45PjjE0EnDp1ktn5Syyce4R6vcrGHfvZtG0327ZsxA8qrHZD2mHElk0Bu3bdSK1yG3EYcvSJU9z7yccI+xHVkSG2X7" & _
            "uJbTdupbp9hPaSg19zGR/36YoIph3OHD3OxcMX6c1dRjDHy197B9e96Q3Ud9/AkhxluQVh2/BXpwuXpxfozk/jrj5Gd3WOyKlRq4/RHJ0k9sfo" & _
            "tLtMNB28jXWi/hhxa4ikPcfc6UOc+PR/p3ndCzlz/iyuVyFKQIU9EAlRCknT5CAZLWDmMo0PcFTBURhBbJk/6YPom63BdnFf0kMpHzH5I+z8Lz" & _
            "+BeNM4j57Tpj0nJ2BPGJs+1eYpU5vfhSVAjMPPlcIsAVoToPjjaLMisIBm/4Rjcp8wiWpMQGcJpR2cmuLxf/4QHzqwme/+ngOcOP4d/NLvfZQX" & _
            "PGsPL37xTSRJgiwFChm6zBK8WKbLFNYaRFyg7JKwKDJoTv+pQhVr+KBQawBRF5FFuqRd3iJfaDlJlC4q0rWat3i5hP3zDmUOvgGlbGFH5gkd1P" & _
            "YW0qw5lmtNV3SpftGOymCW1uYgSCGZuniRV37z97MgN/Fdb3kRz7rheuYuXaRa83Edyde+8gUOH3qa+bkZLpw+hhCSoBIwsWETu3YfoFIfYmh8" & _
            "Ezt376XRGKZar9PthQSBh++5+EEV6dfQWrO0MMPMpXMsLiwhXYexyQ1MbNvL+JZdjAwNsbLaod2LOPTEExy49Q627Rhn4ygkS6s88fBp7nn4FO" & _
            "cuneXADZuZOXOZC2emUHHA9h0b2HPzBLtuu4ENO7Zz9vQyKzMRTmeFSpCwOlSHoc0EXoNeH+aXYX41prXSoxY4RLGgv3qZ4XiK4cVDzM5c4Lo7" & _
            "XsZThw4zNzPF/NRpVlorrCZ1hOMTn/wSlZ03E3YW6HstqkPLDA3PMHtygrFtb2BlaYF+FFE+gTgVAiaOQCdp3IRBASnz6zg0TtS4D4lCRiuoVk" & _
            "j9Be/jmt97M5d2w9zZGBE42fKfIw3krwtBVVjY7+QaP9PuRaEgCuaByH+70oQLe0LQBZ7tgrMkeM0va9x2QnLvr6AvHjc5CVE4riBxr+Xd/+3H" & _
            "2XTjJO9610eYvPgUj3z6XTRH6paxBlCppcVMw6NzQVD4BaKM9DNIv5btUvpeYyoUWKL0/GxnrIDB7pWs5xwiWB9AkbF0uYESv+u1LzBoJuQsWW" & _
            "L8K2VDKa3s69SMWBcHodElp+BgyGarHXJp+jJf/sqDHDl5Ds+Fxx/8KkorJjbvYnR8C5MbN7C8MMWhxx9mcW6GKE7YvfcA/X6IkA7XXnczfuBx" & _
            "7NDjzM7N0WyOsGX7bnbuPcjWHTtp1hv0o5heGCEch6Bap1avEUjNwvwcR48c4uK5U0QJbNiyi637rmNi6x7oryCEZH5uidnzZ5k9d5pLly6xsh" & _
            "ojgwqnD53muc9+Fa970y0899U3EjiSU8BsAp1l6PWh21Z0VzpcOD3NpZMnobdKtRKwecsG1IZrkZUhqv02orfM7MVLTJ87xtL0GZYvX+TY1z7G" & _
            "zptfxInpFXAdgookjiRxuEptdCPh2Udxdt/O1m1f4Pv/3RSPLEqedbPi535oN0P+G2itDAiANCloqpu0RqRxBNmyYbpC0Ic4ROgE0VtGrQi2vO" & _
            "03Ofiel/Jo0mdhxkVULB3IlPmhKlL7P3f2pc68Irz3pcB3zAqBn9YljQo0jJ+igEjDdgk3JYLn/EZE75yPOPxH6ENfM5GJOgbPgzhmeMsd/NHf" & _
            "/jj3Xe7y/p/9C97+vGH+8g/eTpwoo2wGeYWiv+sKRVD291laXsNj2eVUyaZDvdbQf0aHYnHz3DrLCm6xobyHxYYKE5xJt6x1BiQEZYhftE+Kg5" & _
            "X2uLAsmA1O3mGdDYi5TTrpLpK8PPDQI/ynX/wl9l1/Cz2qVGrDXDhzjAe/+q/MTl+iUq0BCSMjY4xPTLJx83aGxyZ5/oteydLyCpMbNxIEFbQy" & _
            "J/a4jku9XufA9bfR60esLM2xMHORI4/ezSP3fJ6R0XF2XbOfjVt3Mzy+ET/wIY5YWF3myccfYWh0gu/9sV+AqM3D993LfZ/+KKdOn2FkfJxuq8" & _
            "dwo8nwho3s2L+bm179fLYd3MfGrcP0Q3j68SUef+wST/7Oo4xv9GkcGGJi7wYqjSotBbPzPeYvXKaxZQvPumMvtS5Ely5x6ZGvcfcHfoMXvuZb" & _
            "efDYFBfPnmRh/jKdXkgSx1RqDdz6KKuJR83tkrTO0LrUprE7IZ5rk3gvRaseURyy6wbBnS+HT/65y2N/EREtxKiNEaofWpifWo2yQLxWjMtCJp" & _
            "v0B5O2THg+orOAcndy26/9Z7a+8yBfnI5YXfUQgZ1maYJ6KgKqgI/ONLgjTGRfBudTaF8IAEoj/7JcJIUIQQeN1OAjWFLQ8GDDZjh3HuTQDhJZ" & _
            "BWmTmyiBDHyWzjzA777vS/zib72CR9/xLfzVb36Ab3vFI7zh20x8gJOedFSy8tNSgOVi7aV07HJoD3l+wcJNWeBQ0dxOeSmXNqXkIgVzpGRdrF" & _
            "MGdgMO2hi5WCk7BteRQKWnlN7yioKEgeqpH0KA3chSLlGiOX9hmuOnznJpeo52t8u5Cxc5/PTTzEydZWl+lmqtzsj4RprD4/TaS5w/dZRavUat" & _
            "3qBarTIyMsZ993yZ1soKjhew79rrueO5L+b6G29iZGwS13Hp93usrraJlSYIAsZGh3Ech8XFJaamzjMzdY7F+Tm0lmzfs5/b7ngu27Zs5MhTj3" & _
            "Hk0NMcP36E6UuX6XVW2bhtF9defxNPPfIIu/feyite9SK23nE9/liFPtBJoNuK6WvQvosTxuhOyJlzK1x88iLOyiL+mKCxfYKbbr6ZdrvD9Nmz" & _
            "XD51iktnznL65HFm5pY5f+h+qsObEM0txJ1FhIpI4h69pYsMTWynuzhFY/ez6c3czXX7zvPYCahsH2f5RIQfHCScO0N93x0ko0/gb5ll/nIVNe" & _
            "/htTZRHb2Vzuw8MSA830T8OelBoTkKKEdPFqIEhUa3WzCxnzf8559FvXgDnzwRoWLXbP6xOsCRRnPXhIH/vjTe+xTee9bjX4zxLyKB1BwIRL4J" & _
            "yCQJyZMSCwF9DW9xBd/+L4r7P+ngLDxK8qUPgBuD7ppKUuA6PeL+dn7i13+aZ792Iz/585/Ge+IenvjXn2J0YtQougISMHxXpP1/o2Tyo8BzRa" & _
            "Zeg4Xz6xJzvmS6zyaNUF1rotv21126p3g4KGsq5OuK6QTD4JKh+avojRS5v6D0loU+CZOAU2uQUgw4VUxZWe0wPbPA9OU5Tp85y5Ejh3j8scdo" & _
            "jGxiw5adNIaGGGrU0Ekf6bj4lRoqClmcm+LE0aeZvnSebi+kOTzG4vxldu2+huWlRS5eOEcc9VldbdFsNgiCCpenp/GCOjt37+XAweu44aab2b" & _
            "FrH5V6EykEcdwnSRTV+hCNoSHGhhuE7WUeffBePvbhv+TI4SM0h4YYGx3hwMHrGZ3cyvZrDrD7wLVs3LyFZnOYWlUyPbXAk0+f5tTJC3T7bbbv" & _
            "2c6Bm/YzvGsjyx5cnE6Ye3qWm26cZNMmh6qG/plZ7vvyA/zh+3+L5z33Ds7M9zh+7DhhpMxhojrG9Tw6MyeZ2LafXhiycPoxkqjL2ORGeu0VvN" & _
            "HdxN0lhnbfytTUUyRyGhdJuFyFXpvRbQfozpyjfs0Bwso0Y/tiduyKOXtuhKVTHkl7H/25JWKtEV4FPB/heGjp5f6ADPnZTVPpPgoBotemsu8m" & _
            "3v5bP8PxHQGfPxVj0psDElwp8BFW42uq1onnS4HrGA1edPp5FuqnwsAfFACZD8DsFfAtKkhzpLY0vNUV/MLDCR/6Cxd39Tzx598Pqgv0QZh+S5" & _
            "kgdESw6RV84C+/h8dW+7zvh/+CH3xRjf/5X9+RmQJpLv7SSldK68+A4NOPhufzTFLrrbQVWbSsnosPWCcBrzWdi9eKSriQEmyAQ0v9KCfyLFYt" & _
            "LQulnU0f+AyS0HHycNNON2S51WZqZp4L04s89thjzM7OMHt5ivu+ehcXL5wjSWI816UfdqnWmuy99npuuuUOrr/5WbiuQ7i6gCM0GybGmJx8Id" & _
            "12m/nFJfpRzPzsFPVaHdd1WW0tsTA/z/5rb0BpRdhps3nrDhzX5cK5k5w8+iSf+sePMja+gV2793Lz7XfwvBe8kNFmgyceu4+jh5/kwtkTLM7P" & _
            "43gem7du5+0/8COcPn2KDWPDPOuO57J593WMbtyGG1RQcY/W8hLLS5rVbgi+Zuct+xnZNM7iyQucvuco7c/eTWVLg1e86iV09imOPPQVvvrEEY" & _
            "4fO83ZSzN0I8XcygpfvPdhnKFNhHFE1Fsm6a0SthdpTO40G5n6XVZmLrB7xxZWVrus9vp0Y5dKpUHcWyYOV1HtDonnkQyPUL+2QUADQg89FcF4" & _
            "SG1fxId+7SKbmh1e964tLB1poOPEOPKMxAZH2pwDSUljpc6mknMKjUokk6/7ThrXBhxZitm90yVJTDS1jkD0IYkVIjbtRGizKcjqDtf6BTyZ2/" & _
            "KOzPcBSCGQKfwXZAcUyZShKHURhV0JGAcqGtkbM8lU232DbkhAKBSGwTvnvsxv//ZOfuW3XsZzvvdb+OPf/wjf8+1HeMGd15IkygYI6dy5Zt+7" & _
            "zKgpg6fOwQG9WlLSunijrWthPwVjQ4ssFqAUwzfQziDiLv5d8AGkT8y/TF10pSQEpfr5w4pOiKybwm4tLUAZpTWOlHzmc1+gG8bs3L2Xp46e5e" & _
            "jJ83R7XTrtFaSO8RyHzZu38C1veDPzc3McPfQYs5enGR8fY2JinOHRcQJfsro0i+NIXM9DBlWEXyXwqzRHN7FtT4DrubiuR9jr0m4ts7K8yNzM" & _
            "NGGvzYWzp+n2erjBEIsL89Sa43iuy/LiZaqBT9hd4bOf/Aj/8OG/ZGR4mImJUW6+5XZuf+N3sXHLdiY3bqHWGMZxPaTjsLq8wNlTR/nq5/6J2d" & _
            "lZNm3Zyg033cw1116PPzTO3OmL+EnMxobH7l0bUBsbzJ4+wV13HeL3f/Lneew1r+Ppc0tMXTqH0gl+rYmUAldKkn6Hen0L7d4qbusEOgxBaZyk" & _
            "g0r6OH4FhMSvVDh85JgJGQ57gMDzXXrSRYkWI9fV2XWL5lnPXebep0Pmzi6y/ORWpOcjgiZx2OIj/zrMkZOTnH5kC+FiQLUi0GHXbtl1IfFAJg" & _
            "gcq/0KsDc1Aaz6M7Z9wtknevz+b0F1uY0YiahugtomB2fSozFWoTri0qgaZkeZ+IioD4k9TkkpTagEkYDYEpwnDeE7QmeJQLOjDIA0L1/KcBnR" & _
            "C0EbzZ5hCU2FWq5BfQLaCyB9TGRYAigSJXGrIQ9/9pPc+6qb+L7X7+TRe+/kx37jS9z/D3uQvpeZrnn8j84s6VQ+ptGqusj1KTRPtXcJLKeCdT" & _
            "2TQpSqpAgi19HF7MTPbI+45YeV4UHx/yzooNSPQahSsGMKHUiFkcaEU0ZRxM/83Lt46olDHLzxZm659RZuuvEGlpYvc9211yIdl3anj+u69Lod" & _
            "Jia3sG3rNgJfMDI2ge8HxDhEicZzXSpBBem45gw/KXP/k45RsaYfx7iOw+SGTWzZtoPKbc9CxSG9boeZy1OcP3+eOEnQCo4deoyqN87Wrduo1u" & _
            "rMzc1w+vRpZmZm2LVnHzv3XMeea/azddceYmUCa1R3lTjRXLp4kV5f8dyXvIaJ0WEunj/NiWNHuPfLn8OvDfHm734b7qrL4Ufu5UMf+BOOHjvF" & _
            "pcuzVJtNtCt46sRxQlEj6S+T9Lt0li7RW5mlObEN6fqE/T5hP0EIFyU0nUTTjXrUHHsErnRJlDGrGhNbaI5upFKrUhndxNL0GWI/Jtja54/fdY" & _
            "nbNkS85Nc3cnJmyGgSrQnnfTpzTT4yF7Hr2pB6U6HmPRLpmNBox8k3Amll9gTIAsPrAaJNw4YliIc/SHj5HYTHejB7nMXeikEQQQhNgTtRp75j" & _
            "jKE9m5jYNc7ojmHGNjeojwcMjUj8CsZcwFgWvUjTVybA0LCrJsYcyCK1MQccYfLep+eVCmH8AFU0bS24pgqMJySXHKiPmwdI14Q4i3wbuFIOkm" & _
            "n+5E8/z1++6Lv4trfezN+/6xh/9eGH+f7vfZ4xBbKMJbrEnzlD2tTvxci9AmenS4b5ooKtZ03oTLuvkQZWaQuKFkNBIaff5ebFWhOgwMNikNF1" & _
            "4YUymF9ACdlDc+bPcgdmklCXhEKcJFQqVZrDdc6eOcmpk8d48N4vMze/yP6DN3HDDTdw26230lqeYWRkmBUtcUYncP0KPSUQIsB1XfzAwXVyhn" & _
            "eEwHEdpJRIaZYJy/4Fs0U08D3qI8NUAp/JDZtojowzc/E0jz/yAOMTY0T9kEoQMD42ztTUNK2VFr1uly9+8Qvc+8AjbNmyjcCTvOwVr+R5L3g+" & _
            "B669ljDWLC4uMDpSZ2yowvhwDaG301rt8cThk/zt776H++9/lGNnphCupBIEJipOdRGRRxzFBL7P3IXTNESLs9MXGNuwlVhig08c4n4PFcVcPD" & _
            "8NlSaOHyC9KpVqjdbKMk0S9t/wLJJrb8EJajiuT6JiVruhyWcoa+i2x+/8bZNzHZfHH9pIf34CVzokSYxYWsYZXuSzv3+CzVsi7vghl+UTDbNX" & _
            "It0enEX4xWQHg6ToMEvlDNnJfFohhIOefRox9VMQOdDpIpIKWmyEaAxWfOIzkuUHzrGsfc47PlQDGKrDWI3atnGGd04ysnWEjTubbNtWYesmly" & _
            "3jDmNNh6qvcBCEQBcjENoKespEWUJ2SBGugNCmKey0FbQ1cgTU8Lh14gnKgEGgNDiBZP7o3fzN39zGG79vP5956bP45T+/n29/3XUMjw2ZvQKW" & _
            "NXTBHM4EoyjsawHywDsK9Yo8axrKFgEsH6XOeKuuybg1+1VUuEWBUMYWaclMgFL0ULFfAx7/krmgU9vEPsnCQZF+rXMJVizSBg0p7dBoNJCOJI" & _
            "rNKbbHjh7h0Ucf4pMf/3sECXe+9NXcdvuz2LvnGqq1BivtDssrqyRJguMKPM9Fum7G7Cb5g0RIged6BIGP7/u4rosjFHG/y+ylU5xYXGCl1aLd" & _
            "7eH6FTZt2cH3vPMn2bxxEtfzOHvuAktzl3n2Hc/i1Jlz1IdGWFhcZn5xFSEcPvBn/4Onfv8P+eJdd3HD9Qd58Utfxr59e3nooYf43KkzHD56lA" & _
            "tTsywtreD5PsMjoyy32riiT2t+gaW4i477JGGX/vAGEIIoClG4XJ7vUh8ap9Xp0VppMTm6DYAo7pPEiubYBBt3HaQ5OkG12iQWLnP3fBq5QeBW" & _
            "GtQ8I1B6YZdEKRSaKOzidyOi7jCnL67w/NtWCS+GnJtqsaqGTX5CGSDcKn/wia0cP1Lhwj1jqK6H62Ni+rXIdgRm23+FwCTydwBV0BeG+bVWZm" & _
            "1dOOioBavziH4HnUQmYhAXZAOcEYQ/hnDHwN0A7gZE4qPmBJ3ZLp1HLzMllzjseibx35AP4zWaW4bYuK3Olh0+O7c77NssuGaD4JomDAcma1Aq" & _
            "GEJgTsMOAc+V8B2f1/CIQO7R6IqLJsGICotiUkIWAoVEBkt87O8+xatevp1vfdO1fPCpWd7/l0/ynv94J7FW9gi21DGe80mWX6LIUim/pyb0AJ" & _
            "dly9/FuF5hd2Vm+rTMW2muynQpbYDtChXX+ACKsCAzJDINvgb6p51NJVWp8xmGWTfwwLybsekc1wUUjuNRrdVYbXfxghq+7xKFXbRSfPlLX+Rr" & _
            "X/kKGzdvYv/efVx/w43s23ctGzZtRDouq50e3W4PrRWe5xAEFTzfx5USnUSsriwye3Ge1vIinc4qQjrUGiPgVmhsvIabdu9heKjBUD2g4kk8V4" & _
            "JW7NyyARH3OHT4MB/6u7/jzOlTvOxV38zunTuo1xq891f+Ezdcdy1Lyyu8972/xhe//FUO3nALjz/+JLV6DXQIuHhSM9ysszQtAMXcpWNs3b7A" & _
            "XEvj6I041RH6dg1XK0G/H7I0N099fJRep0u1McyGzTtZmJ2i4gfsOngTQidU6kO4XsDKSptOuwNo+lFMFCf0wx5aCxKMDW2ErSJud2FE82c/P8" & _
            "f1kz1e+NAYvbZEk6CVRiUe0cUmf/7eCggX4SpwzXdma6/MGF8nMSI9XlyWZj+n7DRMWGtE3Ef3e4gEwEdLF3MykgI6EK+g49PWvAAtfIQ7AsEW" & _
            "RGUX1K5BVLdDbSuiNoZ2hlDdOq2TFVonAk5IwEtgSMEEeJOKDZsddm6GPZNGKOwZ12ysCJIQ3vr5Hv/8hy2E10BVPfT0OQx2cAp2szCJVYVGo5" & _
            "BSksw+ygf/5kF+5L0v4l9fciPv/8d7+IE3L7F56whKKXPiUmEvQDEfhkr5KOXp3Pwvo+xMfBSdmNqiE5HVyxVtai6UeS4XRFcUBQNHg5WxfwHO" & _
            "F3s+CCV0sTqZ9SLSnXmlL/M7RJocU+L7xoaP4wjHU2gkrucjgeHxDWiVsNpa5b777+fe++5jZHiEfXuv4cYbbmD/wevYun0HjWYDgeb82dOcOX" & _
            "6ObruFUglCugyNjLFt1z6GR8eQro/jBvieQ63iU6v4SGJay3Mcu3CJo8eOc+jwUU6dPsPU1GViLQjbC0xPXeQT//RJapUqo6PjbN+xg/sfeJS5" & _
            "hXlOnTnDxo0TOJ6H5wnmL59lZXGOei2k0+3hBC/B9Tyb+trl0owEJ2B1YYmw1WX7nhtI7OEhtVqVLdfsZXh8E/ValXpzmGBogoWZiwTVOpVqg3" & _
            "63Rdjt0u10CfsRSIF0PZQ2R5Yl/R6O45IISawS4kSjkWi/jkwi3vOBHZy4JHnsrgasOji+g0Ci2m300gzD4+O49WGW5pdIwjY67BQyBKWZgWJz" & _
            "3E46z4M0Zv0CWitjmasYoROjNKyjz9wozY/dAGDyRCqEitH9yxCeg5V7LN144I8gGlthaC9ieK/9fQA5tB0qE+A46ASiKbg4DRefgHu8GKoKhh" & _
            "JzaMAjCTzaQ4RL6Log0dNw7ivgVjHLEqqg/SVCmENblQIZ9PjSZ+7mLd/9PL79laP88ecn+Z0/e5Tfe89L0ViXSMoHImebNekCC769VAiUM1mJ" & _
            "gvIV2ZhmdjwWW2TxOfkqQ8qZaU6LK+hhwORdzR5hvPYiNTiwzyKTSCVYUbQ9LFrIMpwUhELeSO6+sC8ipQSdsLJwGT0yQpo9XzqOOX+SdINPgu" & _
            "8HBEGAlIJExTz+5JM89PDDVCoVNmzcwitf8VJOHX2M/QcO8uznvxDHr4PrMzI0xFCjju85VHxBHMesrKwyOzvLicMXOXz0BCdPnWFqepbF5WX6" & _
            "vY7pn4Sw28LxPJQy7iXfc2g06kgJly5e4NjxU7z8pS/kDW/8dj7zmU+jVcyls09z8MBWDrdCxrd6JJdAInAcB9cPcAKfpXmHaqNCdSxgaGPA2J" & _
            "ZNTJ86ieNIbn3Oi+n3++gkJooig3A6bZK4TxSFSCmIE4VSCVGiSLRGOEaACgRxHCGAOO4TIYnjhFALNA5xUiW8KPhf/20C6QR4IiHqrqJqDsR9" & _
            "RByDW6G10ka2eibjj1LouGcFgEEAWpmEH0hzfoBWqaFamuQSAkAIcF1E4hqlrxKLKFJ4bBnfUoFBCBJ0NWsLnUB/Fb3wNGLhUUxmVQft1kga4z" & _
            "C6BTG2Fz15EDl5LWJ0P9S3IryqEb59j6QNhMZRmtT2Q3gCnnw3ghbUt6LJ8zpq4aClzs9q0NqgntZxPvDBp3jXr93KR5+3gz/95D38xPcusGPn" & _
            "mEEBlmdSDFAK0y0xQsar1kzI0XNpZSWFCBmf5X8XEUIZcaf8mwuPUoyO5XFzOrC9WRQelqU0KtoAJQCQeRcKDZa/W5NEMZcLKG2kU1CpMDt1hq" & _
            "WFabygCkCtMWZSQ2mNdFy0SpCO3UiPCdf1Gh6CBlprZman+chHPsyl8yd54aoAb4jbbruFm27cRdV36fW6XLx4kSPHjnP02AlOnD7HufMXaLc7" & _
            "dsIMg0qhCXwvO+p7/vI5hscmiGKNVgmd1hKVICCOQ5ZmLrJ55/XMLyzSbDaRro9SMUkSc2lmjvpwnYuXHLqthC0iAq2RrmZszwaqN0Zs3pngVK" & _
            "okkYcz75KcUAjXIexH9Ltt4iQmjowNHccJiVKWBnXmFBJao5KEhCSDgSqBOOqjlCZSikRpesJHa4g6HZLWMhs2jBFUm8xcXrT7kVsmJZgCZIWJ" & _
            "8SGI2iwvLhFqJ6cBpQz0T2JwbB7A9HDSLHk/OZGRMw7SQXuBuZZENnNQMduwEQBZMlZltG52P5AfEhigqdvnKkSs0EtzsHQBffprmCU8F10Zhp" & _
            "ENMH49jO9HbNyFGNkLY1tQQQIXH4KFvwK9DLWNELfAb9h1RG1WPQSQKCujNIkSOH6H+7/wJeaP3cB3fesG/uiePfzPj5zhv/z8GEqDqwchfIHx" & _
            "ylJyrTAoWN+Zwk1lg84r5ipVUFw/LGcYHvQ7pHyam/wuFLP75gdeZE4Gq8ZLzrxBU2HdL3I7ar0i7Rl40nERQpAkCUlnlV5nFdf1aDSH6fdDpH" & _
            "RwgooVUJLsZBhthIiQDp4PjVqF0bFxzpw5w5NPPoEfBPz9h/6cY8fP8C+f+SILS8vMzs0RhiGua1YJqpWAWClUolBKoRLDSCahSMLmnfuRrsvS" & _
            "mRNZv/u9HrWJSTbt2I9x3Cn6YUjS7wEOXlCh1we/PkSz6dIYH8JpePTP9+iyDNcv8CNvGOHfP7fO/3r0If7uM3XC6XEQrl2B0XR6PeI4JknMEe" & _
            "HaZqdNlDIQP0lIEmVt/phIK+J+jziBTqQI2x0AIqVBOIQCiEN0r4VwXBaXOjgrEXHYQyQds64vpLHRESzNzxN1lkxEn1OBMLQOO6CQA1AohUgs" & _
            "lk+z5QwsBaqUiqQDbsUwcWLNgSypaLqLUOcJRtP0YunfhfgCYU2L3EclMaeJeBntaaWgFyGmT8H0GTRfA9poPGTQtOnZV0GOQDCKjtuIJEDoKg" & _
            "gH7TrZvgetEjKvvAH6sPQ4f/aBR3j3bz2HD754D3/2pcP89NtXmNg4lKMAy8iiEKhjdf06XGHxguW1jImzJUS9ludSxJ3Kl3SsM308YBAUWHjN" & _
            "MmB6V1mP57dnscYFsZQFG2QTIfJTczIAREGCp7+M/S+lpB+G7Ny9l1qtzsnjR+l22yRxBGgbLmy2+Uqb8jrtoxACB0F7dQXHD6hU6yRJgus5bN" & _
            "y4kW4YcteX7+WBhx5lcXmZqN/HdQReo2aO9k4UiU7yo76Kk4DRtArJ6sqqISag0hihWqsye+GU8SNUmywujZIkdfphG+UkbLt1E43dq4xvj1ht" & _
            "1ejMaKIpI+B6vRDUKtdvC+jR4PDlGuee2kqt5ZCoEK00cb+PlA6uJ0FHhP2QREmUMoKmvdoysQdK04+NQAgTs1QYxhHdbhdp8wMmwiVKIvr9EN" & _
            "1dRPsjkAR4zQqiv0q4PGXs++YGw1RhC91boi8ccOuGYaUH/TaO7htnYCTRNme+jkOzF0DYTVrZ+d3CaFHXtVGDAul4CMcF5aOTODMjdMrsFuIL" & _
            "Kwx0MbVYKiRSwzm9x/oLzI8gXXkwUEaDcNG4CGIIfLScQHSXUWFk6XjI9FV1MCeRanCMwBVegK6N2hRM/Yz5hVYkWiCdFe77/Odpn76NN75miL" & _
            "+6f4K/+Zdpfvr7hgwKSJf9UgBd1PRFZkiFJVDK7Zeq/rSOffWyvZ/yZspfltVFwUwooHNZaDEtuQC4oqegwPRpB21Pct4v3CswS0olLEPps7bP" & _
            "E1Li+T5LC9NE/T4jYxNsa+6h0+sTR1HmJzD0ZA7ZSJnfPFJSbzZshKrpg0oiZhcus3HrNfi+i9KK9uoyp448wZ4Dt9g09+bEnzQDdvFNDfMb7R" & _
            "JHfVSShruazMBRv0dnZYHh4VHaiyucPtFnx94DVIeGqBzosvnmM7zvHTdy6/gFfvYfprnrUz5JNI4W4HouSWcT7/vwNI3Jcyxe2EwQDoMw0WRR" & _
            "P6IfxUYRKk2cJERxgnISNJow6rPSbhP2OgjhkihNt9cjVJAkMautJXqhNDvqgoBOaw6SEMfxCUY24m3cBe4wTlDDdWDYvx3p1XCCIUTcRleaJG" & _
            "iEU0VWR5Guj9YKicJTRgAoHHsEmSARhlG1UAjZpxKHEPaI+m3idouw3aXT7tLttumHSTrxRrN6FYQncNCQxCjL6LlAKDK/PadQa3usuSqkKC+i" & _
            "iAJaSGMQSMwzewvQqKL9GiLsWFK2yWBTueK6CNe1/asjGpvRSxcN6rFmibZtC+HC0lP8zd89xve86w4+eGCMP/nCOX74LX38qhm3lJcN6acaXl" & _
            "hm1tn3mYBYb8NOCqZE8ZLObjJOQFGqnv2VIvcyPig9o7wKMNiKnbBU8pR286bPyNDA4FaIARukCGHsWqaJ4Rb4fgUtXcJOi3b7ErXmKK7rWZTg" & _
            "YMKRbVCPMALA5GcTOG6TJE6yRzQbQ1QrAVKYOADfC4ijmLGJjXhBlU6nnWn40r/Ua63sCcDKnAeo0oNBhEEhSRJSrTd55w//Rz720Q+ysNrGcV" & _
            "3caoDyEmQQ0RANPvdUwNNPSNoXJ2j6vume0kS9kG+9cZjvfdmNfPXpB/mtEw7xUt2gIpuFt9PpkChF2I8I+33jqlWaREE7jIj7MVpFtNstut1V" & _
            "hFfB8X2CSpXhDTuoD09SrQ/heB6+5+MGNfqdNpWxzahqg8RROEKhYw8dKaLuKtHqCrI+hPIrCMecZIR20ErkxGyX/TTSEJaURqs7LtLzzcqN70" & _
            "PFp+J7NKWipkK8/iqqt0RrcZrFS+eZuzzP3PwiC0sr5iwGx4GggiMBlaDiyAqD1BxQNhGpZewkZX7jpJQCkihGopBaoWzqMZ0kheV3Bd1FGN6F" & _
            "TvMUIozpIx2zwcnzzSYDv4J2AsTqvK0H6fHvJq5BmUUMr8O//uNneds7buUld9a5679rPvOVKb7tNTuJEpugxvKCsOG5uWZO0ab5OzvmPmPuHL" & _
            "oP8qYoXM7icBDZ6kPh5gIPrmV+SAXAwFpB5jhMH2I7LqxNki0SpMZHaocMPkvnQqMoDgqgByEkCwszVCp1KrW6CRUOu0YA2OAegTLMYc0GE/CT" & _
            "CgGzK0RKB9d1kVIQBFWkX0VrQb/fp94cpdYco9dtI4S0Nl2KsnQ2Ecb+V5kfQFnCT4vS4EkTdju/MM/CwhxBc5QgCEiiiP6K4uyJYX6o9SBCuc" & _
            "yf3kCgwPN8HNez0DbkwPYefm2OI5dc5hYbBB1JEifEGnpRTDcMieOY2Nr5WgnCsEunH9GWDQLPY2h4hC3jW2iOTFIfHiPsrlKpD1Od2A6BgyZG" & _
            "hQlKO+gkZjXq4iRdfCXQQRstIOlVULFEEyFckEIhZIh0BShBkkiUNdeM0I4xW2xS4hAI7YCS6MghkQHK8dFuhSio0a3U8CojBMPXUtvp0RiB7T" & _
            "WY9PsE3SXaFy8wc/QExw6f4ukjp1iYu2yeUfFxPU0S50Igs/m1MicMqxihPBNMtbwMFR/V6aJUCBj7XboOUiu0jtHaQSehyYI8ugmWpu1Zij74" & _
            "dag00H7VaH8VQ3cOhIfw68YXaRGImUNjsjgSoktP8q+fPMa3veE67hqq8EefnObbXr09U1aZtsws54Edg5mjoMyvg8uqxa+Lh+5m/Gr9C2UskL" & _
            "K2KLVSMOzX2Q2YwY0ChB/08Fsplq3xp/ClsEyRor1CrwtvZxg/PV3HcVy6qyusLC8AMDqxGSmlhfYyEz6OlAiZh/qmKEBIcFwXKSWVWh2VxEjX" & _
            "RUhhnXsxcZLYgVBlaWRttWwlSqfbWdM66eKkQCuFdAVhGLK0MEcQVEBrXM/D8QOSriBglV/+tlt58fWX+Y9/scBnPz6K6iscx8ERFYLWKO973y" & _
            "K/1O7Smb+GuAWybjbVtFttIrFCnJj1fBCsdnsst2aoSsU1+69l500vZ2xiE27QQAvHePvDLvOXL+B6Po4O0Zh7pTn4iUTHVKtVvGoV6bkoPWSQ" & _
            "jqNJNGgnIHGNFtepepEShSZJYaRw7LAViCjLDmQ0qXAdHM/FCVycwEP6Dk7gEAQKR0QQCrquYDbw8Cc2MLxzA7e/8jZepiGemuPS40e57wv388" & _
            "X7HmJlcR5qAY7jG5+QLqAAnRiFEEdUgoCfefeP8+pXvIDpyzPcffcDPPDQ4xw6fJSlmRkUEfY8YaSs4PRm0SPbUMMb0b0WeE0I7I90jTkR9SCJ" & _
            "jKe80kS4HrobWyFghZJFiMglPvXxL/CaN13H7psbfOHLlzlyYpVr9w2Z04ZlGglYhOZFbZkzapFl8likdCVOZBd1gSozlrfzZFaJBmAC5cxbBV" & _
            "U/mBRUlJovJxgQOaNbcWYEnCgzVJHZB2VH4f2tNW8dgT1qzRF0u2UdgCClY5b/pDSMJyUyY34HYfMIpGPpWZjt+hU810VrYwen8EQKSaLtck6K" & _
            "ZHSa5968qyIf4Hxc80QojuuidZ9arY5fqdLr9ah6FdACz6tQbwY0Kpptk9McOt/l9KkhwoUavm9gtGo7dJYajDcEr9mwwhdbbS5HgYWXkjDsob" & _
            "odc2yXhqnLM4yNj/C617yeiS37UMEE0nHptVfo9XqoJEQnxkav1+sE1ToycFFItHLBs9jG8Qh1Azfw0UKY93QEuiJQkUBphXJjtONm3nzjh7Dn" & _
            "K+g08UVB8wjD9GayBMJ1kJ6L43k4QYATuEjfx61VqTY9Kg2oVKFZh1pNUw00NVfjJZqeJ6nvm+D2GyZ43VtfQO/ENB/98F380d99mlZrAadeIY" & _
            "n6hpDtwaQSSbLa4rd/8+f5kXd+J5dmlrnplpt47be8hijsM3N5mkOHjvLAQ4/y8MOP89STh7lw7gJKzcOFp2HX8xByBsdvoP0htBeYTMYqzWhs" & _
            "fRJJD1yT9cksPaU+CYMSpae5/PS9PHLvG3jVc8b54399mv911wz/ad9QplRS8znf/WfHMlWkBes8Y6GSGV5EDHkT2WpBgbMFRW9/viSo00kVov" & _
            "SsTACUpFN2S0mF51IlSz5Y5v2s6Dz4IYs/KMIcOxZKKTwv4OANt9LttZm+2Kcd9QGTLyBWVmtb+1+kml8Kmx5M4DgGKbiOWxhATVCp4fs23YxK" & _
            "QzLzAc+EmDDMWfJeiFSwifx1UyilJROTk8RRn163Q1AfIuz00JGiopq0Tuzgnf+xyvT5UcIVHxWGhM2EqB8RRyG9vuaOgxEv3tzlc8dqJHFIFB" & _
            "l7VGtNFCdEScJyq83b3vwGvuONr+fkTMLpi7M4Emo1n0owQhj2SeKYuN8nDEMCz8H1fITrEdvgnOw9gMBzkK6H9F17Gi9oJdGRII7NUihCkCCI" & _
            "lQm+UnEuMLN4DuunME5Xs+NeOub4Men7CNfHCVzcio9TCQgaHvVhQb2hadRhuAbNGtQDQc0jO93X1wmir2kLaO7dxC/+p7fylm9/Cd//7v/Jw/" & _
            "c9iByqm2PJrf8oiWOaIzVe9sJnc356gagfGaGoNI7jUBse4yUvfxmv/uZXo+KYxYUFjh07xkMPPsLdX7ubR2ZHODftEc/Pgd+Fis52G6IT4/xV" & _
            "Cr26iHa9zDFptLmNW8D6h6KLfO6fv8Z3/vSbcTa7fOhL5/m5d+zG8+126aLgLHFyfrFknYtyJZMnM7enzWpErqwzoJ6iiLUSpMSbxSzA7pqeDS" & _
            "wpZJ0oIQQyIyW3ArT1puZgo5gUNQUQYNbvE6WRjqTdaeP7FVy/yb7rbiHstlhd7REniYGVdklJSmlNAGnjrVMEII0J4Dhm77zn4zoO9VqdShDY" & _
            "oB5lIG8a3GQTKRjGT+VkqvINYRtPb1HjYU4RQnPxwnm2bL2IkJIkjklihU4U0UyD9uENyMYQk80K83KeVtJHaGm9+hrfibn/sINcrDBcg0urGN" & _
            "QjTJRi0m0ztzDPr7zn3Xzvm9/IX3ziblqtNlXfRUsHHUdIIaj4HjrwoFYDrej3Q7PCoU0Ql9mkl89hojXaMQIUmW7GAqrC+tnM7BjHJ8SxotsL" & _
            "6YbmealJZsbezosWaCnNRivPQ/oeju/hBQFuNcANPCpVSb0iGKrCcB2GapqaL/BdnefsFwZxSmnyAPbjhMNKM3JwK//pr9/De3/id3jsM19B1n" & _
            "y0jXTUcczEhhETmYnAdZzSfPXDPrPdnl3CFfi+x4233M5znv8CfvQnfpTlpWVOnJvjwQcPcc8DR3j80ClOnr5IvNwC7UDFh8DF6bcQ1DOFhU5j" & _
            "ENLPGtyIp772ZV711tez/7pRDn/2KA88tcSdt48TK22zJxraM26logldZsxUoxe1eIYcMq+/uZ4flltE4ToHF5S39muxdmeAm31bLEVGz62SHN" & _
            "6nKKYgAfLIxQKgsR1f40ZI31ybz91uByEdepGmUR+hNhSxujyP63oWvgvL+IaAM+egMH8XHR2u4+A4DvVGjWq1YiLoMpNekzn9BqFVXqkA/9NX" & _
            "z+8DqFSq+H4VhMBxbW68RNHrdgh7q4yO1HFchzjWONKxwU4SHccsLoe8/tYV3nrdDHcf3UqsHZtdx0ELuHzpPG/7nu/mR3/gTTz42AW0UmzeME" & _
            "oYxmjsTko7mVJKtA2OkqKB0mYFIx1sZYlMKbMZSGEEr9KQZAefymzszIqaMhuKRB+tXBxh0AA6MavrqjjtRjhrrYx5pZQ5o7Dfx+v38IIKcbdK" & _
            "uFqh0whYbbgsNSW1uqYWQL0CFc9k+jW7OO15fsCqFiRhQoDDD773x3j3U0eZu3ge4VgGiGK2bN5Mc6jB8ko7WwYuUq2TZgfRmjiKWFzqs7CwiB" & _
            "ASP/A4uHczt9+4ix/6969ltdXh9NlLPPb4cR546CiPPHmSIyfO0p4+D24Dkh540pg5wgpN+87ScehPH+bJux/j4L4dHP7k/fyvzxznztvHDT9a" & _
            "Gi3yT9ZJnV7OTa8MbA+UXGCI8v+6uNefojojjRcY5OaUKQvLgANUX1jz0yLFwXmdPLWRLrWgU4ahCLbz0MisZhZVpVmYPk2tMUKtMcJK3Mdxfa" & _
            "QjM9Qh0mNihHnJ1Pkkss9kn6WN3vJcH0c6JImBbakXWWMYgEwY2M8FOVcM2hBZ0kuj8aQjWVpaxPV8ms0mruvh26wwcRyRRBHddhudJNTrdXq9" & _
            "LnHUJ1EJiZY0qppP3F/h7+7eTYQL9Oh02iRRHy09qsOTfM/bvgtfKZ61fyP9MOLc7Cojw246HXYMcuiX6hhpkZGCfH1Y2IC64rtbAdCPE5JEEy" & _
            "eKXj8m7FshozXSdfC1i+tIE3kYG1hslkdNJKLW2pz6JUIjwKSDlh7S8XDssqDjGbMgqNRo1Zt4jQZB3aPeEAzVoRpoPB8qAVQc07mulExUwQ1h" & _
            "ZjVk+5YaO67dxdyhJ5Cjw6mKZ8/2TXieT6Ja+YnGFo3mdG7gs7RIUTgOGk0cJywut832bsD3PXZfs40bbtzL9/6719Lrhly4OMPjT5zg3oeOc9" & _
            "99j3P46GlW5hZRiXUs1gOEK6w2bPPEPV/im275Ebwddf75S4/wvp+6naDiorL4lwJsL5jEA4h/XRRQOmOgwFdFiF0OAy60lUuZImEDGjdL3pE+" & _
            "tdCRtPFc0tiHi/ThOf8UhVMhfVmhXgnv2MkxNeKoz/L8FAszF/CCKuObduB7PvmKQm522BVogwoGXsiYBQKUwvM8hJDEUWyDR8ghm324LvQhfd" & _
            "F0m6UZk3THovmMEPiVgM1btjI3e4GVpQUmNg+BJbAgqAIOGzdtptNps9zqGm1rT5MJKhVarRVaYYLjQKNWx6uMgfRozZwkjhPc5gSXooCalFCR" & _
            "3HrtNoabC8wudelFxizxHIljobi2QUoGmqcaPdUoZpKFEMYE0UYYhFFCN4zQvQitE3SskGASXOIYp6od71jEVthKEikRcWxXBgwkFsqETWudGA" & _
            "EgYuIoREUusXQR0kN4HlG3Q6/bQays4FaqePUGlVoFvyLwK+AFglrVYbQJ41IxfTbia6s+m68JmDkWcnmmB642KzxoiLvs3bUZTbqvJIXVBebP" & _
            "GElkqzt51Fy6ScuMV6ISVlbaLC2tAuB6DqMTo3zzt9zJG9/4Uvphn6mpWQ4dOskDDx7iwYef4p4Hn2Z1cRkqNXAUU4ceoruwyN4DWzn8qS/y8O" & _
            "MXeMFzd6MSZZKq6JQxdNa3nNmK/FHmlJzKbT4AS5uZEMn27ZAzeUmKrNN+igDKp46ssQXy7wqBxEIXHqLL1YUu3DkQJ1B+YfNba0W13sDxAhZn" & _
            "p+iHXXrtFs7QqF1CgfJoCXtfUaDZ5T4bGSYEZmIl+cRjvPxGpugM8uvMHBhkesgCkVJvNxpw2bjtAI2RJtfedAcrKy3CnsnLJ4Sg1mhy4eI0nU" & _
            "7bxO3HIfVGAykcXNdhdMNWXNdDOi5KQZyYgB8hBGG3i+N1eXw64u/umeUVN46A67F94wS7NkasdEJmV/p0+wqExHUknisyxyjCCkhpzSaMxz/R" & _
            "mihSdPuKbj/O0ZKUSKlxXceErwLECiVBWB+NFK7J9y8lWlhURn46g9b2oFGsdDH6ljjuk6XY6nsk/T4yNB51x/WRyzUW/SraqzMyOsT2MUll+T" & _
            "Lzj57iiQurLFe2Ud+yjSP3P8KFs7MmuhdhMhHZKMFd27cSxcYjb0yfAnFriFVCL4xYXF6h3zdJZWsVH993zbKsI20iGUNT5uQzIxCU0rTbXVot" & _
            "EzjmuQ7NkSFe9srn802vfTFaKc6cusAbv+PHOHToNG6lRjx3itOPP8m27Zs53A/5zF2P8oLn7k71WK5AM2xcZqM1nFhiySIjpe2Yy0IUEIEu3J" & _
            "ba/IPaPwUhaHLXeQkBWOCQOv5K2QoLnDwgVDInYAGmyMx0MGTipDemgEIIPM8jqFZZtO2Y4B9yg6iQaUYX+qYR1iYW+TPs7j5T3/yt0/r25Bqt" & _
            "dNZG0bbPXik1KRCZ38EQmUInCUuLi/T7MfXmMGOTTRNxBnQ7HdqtJZpDQ4wMDxsN51eo1Me5cOwx6s0xHO0j0SRRSNhbpdPrGh8AkChF0g+Rvu" & _
            "QLj83y0Ne+zDffeZDrrz9As1Zh63iFfbGm1YtZ6iZ0IoVx3huh5ch0ngWOYwa4Hyt6kcl36EiNFALHoojYdTKBqOKExKIHKQyikULaaDYjXKUU" & _
            "aNcxGtNG9kqtAYVIM4ChIYmI7U5EpQVJuotPSITrU2kMMTKcMCLa1JKLxKemuXj3KR6fX6KrqzjVUZQ4yqHPn2Xq1BG2PftbkFqZmHxHGGHrwt" & _
            "atmwnDPkobgYXImUJpEyE4OdZEoDhzboqTl+cJe31q1YB6rcrwUJ2hZp1K4ON7Lq7r5EvMFk0KaYSq1tDt9ul2QxBmb8f+/Tv5/h94Cz/1Y+/D" & _
            "rLm2OfXo/dy25zsQIz6f+8pTvOddr8dxhAmoSmluoBRRSUrxRSFQZL9c8a3BBlkbZRN2zeNSiYAAioYlqa2RoQhRuCHjjLSjIoPRluYyaZT1hH" & _
            "zLQrr9N2fGPOLOcVx8L93JVX52StBprkIDaWWOLjA7C5WNERf2fQSGYWOVZJuKTDx3OqrY9y091b6cyGxtWRCMWmuzrdVx6cUx0cIs1UqN4bEx" & _
            "wjCiWfe57vqDeJUhas0RHDdgtd1htdVCWy9/2Otbv5Q2WfM0JCo2PoSoj+it0olipO9x8fI8f/LXH+f2m/bz4ufdwrV7tzPcqDDW8BhrmPGKEk" & _
            "0YayKlzfKdInPy9RMyp6lxoxgyNMJC4HtmmSpOpMnBoEz4qnIkkTLBNjJJzAoC1vsvHbsnQBFru2qQQD8ykYtJbHwKKkmQjtnuPdKo0Kj5NCsO" & _
            "w/WARkWQ9KbpLFym3+vSbfdYXmnT7XVZWb7EzOwMqytLCLdCMLQBr1JH9FcRYQvhClQ/YmSoysTEGKsds2KkVCGJByb0drhZRwjBrm0b2btzM5" & _
            "1eyNz8ElOX55meXeT02UuE/b5ZNqxWGBqqMzrUZKhRI6gEeJ5rMk47aQyKRYXa0NyF6QX8oWH2XrefE4fPIrwKcyefor34asY2jfDEkaOcP7/A" & _
            "zl0TNlw9TVReZHNd+ggD+tYQnvH4l2DvgLRAlxA36ZwV78k+560XIgF1NnBZhRROiJwjM0eD5Zzi87MJ0GSxzZkFr1PGT4VBGl9uIuyifr/4yv" & _
            "Y5xgFX3PWUiZfsnQyzp3xq6EAbj7i223x1GtpbaCNT/jrrYxqxVX6O0QYIE5w0IkKancuMezUuUCcYGsH1PMYmNnLwhtu4MHc3QkHYMyfiRmEf" & _
            "rc2GFBMemrC62jKMg/EPRHFkshclETJxcF0BnketVkclixw/fY5Wu8vxszNcv38nO7eOM9So4EiJ55jTc3KqsUlUlNkOHEaCbgTdSNCrCNqhZL" & _
            "UX0+7Bag+0kijlWE++WUKMlUFh2qbHCxyJ4wiEViZEOZIkykHKgECaU3mFdHF8j6FmjZGhKvV6hUq1SrVSRSvJ6kqL9tIcbtLDI0E3h+k2A2Zn" & _
            "51ntXGBp9iLnzp5icWGefhzjVRoEFbNFOlLCOFb7HZzqEDLWbBwbQ+NxeXYJzxE4roHzjmMIvBJ4JElCP07o9kwiFddx2DA5zvatm5ACut2Q+c" & _
            "VlLl2e4/zFy1y8dJkTp87hOg5BpcLocIOx0WEatRqVSkC9FuBboeC5LnEcs7Dc4rWveyF/eOQkGof+whnmpi4yumkz8/c/wMOPnmDnrgmULqPh" & _
            "LNNWRu/577RarkrLdn3qtxpU7nky3uL3ggEtV3rqOpuBCpZI0W5PUYqw9ss69j+FjqbAIrvdQnAlrL1mOdB1HTqdVVzXoVgKAYdkcfqmIbLQXY" & _
            "HR1oUICG03asRJYnf95UgjbaO4CqkoXMiek9q5BnX4dr01AEZEwkuHLvOrP7uJP/50hQ+dkDhJHxX16PV6oDVBtUK71bL+lwyXE4Y9on6M4zhU" & _
            "Ao/Vdpt+2CWyCSd0kiDj0Ig9i+f7UYTrGGu+3++ztNJmaKiG57k0qp4ReCWrzPTddcB1JFVPMrLONKd+gTjRWVxGP1asdPosr4a0OiHdXkTYj4" & _
            "ji2Hr/lSFkx8UPAmq1Go1GjVqtSqXuMzICG6Q53ksDy8BKCDPLcCGOmLscszw7g09ELZCEnTZnT53iyNEjLMzPopIYP6igRB+tFf1eh1ZXccdk" & _
            "hR23XcuXTjzI4vIyJGfx3I0stnrMLy5S8T0L341TDwTjow0Cz0El2iYyEiaHQj+iJUAgcV2HsdFRNm2a5I5bryMM+ywsrnBpepbT5y5x/tIMR0" & _
            "6cIYoVtWqVvTs3s2v7ZprNOsONut2BucKea3dxyx27efi+RwCHuXPHaV57I8KNufu+x3jjG55b0L6DzJhfKzvkB0oZ8ZcUdaqkTXwL+Vkc6TOL" & _
            "u/hKja2zDJgyXC6CBo2QjO/Kd2a35Dgmc7BlS1CG6dP1am3XUR0p2LXnGjrdHq3lRTORrkt6alnmuLODZH5yRELaloW+xkZVVghYcyPtYzaguv" & _
            "CDQSS2UrpsmeaH9TALba6QSJFwtl3j3MUeG7w2VSmoRKu4/S5JnJj9+aFdjisgEDAmQBz3CSo1Ar/C0tIScb9PbL3TWiUQmwMwI+laeJ4Q9vtE" & _
            "/RCJwnVEtsvM+DkKkhKIE003jGh3bIShVvYwH7Ns6rqSwPMIfBffdah4TkpRRMpEDFZciSc0iyohiWC112d+qUU3jHE8n0azxpDjofoxq8tdVF" & _
            "vT6CQ0ViTHtGApklxsa2ZXYhYW2syePsXi+eNEy1NUkxU2TwyxZcMoOjHLo4Hv47oenW6HJI6sI1cT9br82i/9MO9467dQ8R3mfuUdHDlyjPvu" & _
            "uxfp1ljtrDJ1eYYw7KMRuK5DtRKAEIT9DcRRghAQ+H6GEFxHZM7PKI7pRxG0jdnrug4jI0Ns2jDOHbddTxiGzC8scWFqhtPnppibX2B2fpGgEr" & _
            "B3x1ZqtQrdbp/FpRYveuVLePrxw/S6HVbPPsnQ7mvQQ0Pc89BRuwogC1lBB3na+FlSRVGG/2TasIzmjbGfOq5LxC0GtH+qnIvmgy0FAZAyWMrv" & _
            "Om2LVN3m/6fVC/BClNtINXy+/GauK5Uyv/mJ4oRtu/azML/A+Pg4JCZZhxASrWNj25UECZkNaqIEBShNkhgPdZLECLDMZu5PUuFBKkCKQiUVWV" & _
            "ZgIQzTZAOU0LdvLoF+IngqHOU3/jRkpNYhGY6NE8oxB3dEYc/Y1hjtr2wWH6WMDYhwTa4DrUzcgN16rLVGxwk4Al9K2m4FZXdMgDEV4jgiimKi" & _
            "KC5o/rXqQilNp9tncbnF0nKL5ZVVVtsdOp0u/X6EdBxq1YDhoQa1SkAYxRw7eYr5uQWifmj6lWhW2l2Wl1t0el3CKEHhkChhbH/hkgifRHokbg" & _
            "NveBO14c3Ut+5BDI8b/0HURa3MEk2fJWkt4umYajWgWg0QQtCPlVmmtRNitmKbvQ2Li/N8z5u/nR9755uZmW/RCyW1oRGe/8I7eclL7gQMhF++" & _
            "cQ8zs4tcnJ7j4uU5ZucXmZlfYXZ2gaF6hWa9ytjoEI16jVo1oOJ7+L5vz48QWYSplJIoTojjLqudLsIKlJHhYTZumOTZt95gEMLSCrMLS8zPL/" & _
            "PwE0dZWFzEcQQbNm/i2S98Dl/57KcJ547SX5nBHR3myInTTE/Ps2XrJGGaKWg9jVyw30vKvji9lsfKS/AZNLff5TUy3i/WFeUG3XT9NFsOFIUH" & _
            "rONvKK8/FkwBTcZAhq9S77vIvlPabCxJnXJSCpJEs9jqUatWGJ6YZGLjVpaWlmm32ziOa1JKWZ+BUlazSoFQ2nr7TSeVdkgTiAoBUT+k349yB1" & _
            "EqukowiIFrdi6yYVT2U7oFNmFF19kS9Og2axztN4h7fZKgiXJjy3zGn+G4Hp4fEHXa2fuaSDpF2A/xG02E4xpveRJjXOgGjTgClHTQwuRsNU5O" & _
            "IyzjJCGOddb/QbiYzpMU4FkHlrJpz6ydQRjGJoNQ35yY1O2FnDp1jqmpKdrtNq3WKt1ej06nQz8yB6NqIcxuOeGihIsWDo4b4FXrVOpDCJGgRY" & _
            "waHaXRqOI7DsiQkNhk30oSoqhP5EAUxSbPYRwT22QgSZLYsG0TU5D0utx43T4bmmz8PL1uSK/bM38LA+Hr9ToHRoe54eAelFKstrtMzywwv7DE" & _
            "9Mw8s/NLHDlxBq01gedRrQY06nWG6jUazTp+4FP1fSqVAN93rcNPIqVBkZ1uyGqnZ+IvXJfhYXMIrHetx5fvfYTl5WWGmjXiOKIx6oPsE3dm6a" & _
            "8uUhseYunIExw5eo4tWycLfq3BOUsVaZGZijxog3zsmn7mG0iDg/QaCyHjZZ3RMwPMb+qX4wDWbcUwSL6HyNgOmXZPhVnJ15AKAg3WJs9s93Rj" & _
            "jiDzBQig2+3S7fZw/cBEdyUt4zRJHXhKZbDGsXBGixyup6gitseA9fsR3TDMib/YfTJey/7TOv+stDYp67Ug1tJEzwlASOqO4hrZ4ldf1eV/PD" & _
            "jKPy1tZJMr8VEmbFYpPMv8yiIeDWghSKKIJApRKs4EU6ISYpUmrrBIQ0gSLcBxsiCVJEmIIhO5l05ByRGT0ow2EQ8Isywfx8YMSRKzySjR2obd" & _
            "GmHVSxT9qI/rOFR836S8sgJJJTHSkVn4sDYpN4wAcFyE44HjoXBJtCDSkkhBFMdIoaAfovo9tErMtmNt7PAktkxvIwrjJCFJjFBSSZr4QzA5MW" & _
            "63fdsQaMfMtrTaUmlFpxfS7vYw53KYg2J2bt/M3j3bcKQgimKWW23m5hc5f3HGIIWpGY62eyCgXqsy0qwzOtJkZGSIZqNOrVqhEnj4nmdiBewe" & _
            "ikQldHsJYT9iYmyEb3r583ny0Al63R7tTsjs2cOgFlGqQm9lFW90AqKQRx47xEtfdjtgxj6f6nSrsChMp8gd9UVUn/1X8IsVFXdqm6ccoSHbu1" & _
            "NUcAUhYOIA1pRcGhlGFQV4UtT++YOyFypp/vQRZExfSrhhvzWMLfAqVdDKMEiSZK+YQX8L+xFJFvGG7Z8RAEmGABwhaLfbdLph9sxccNn2RKG/" & _
            "mRDIB0oJ40yRNm+YtoMXCMVyCHc9KOitCHZVQuJYkoRtkihCSEmlVkMIh6WlxewYdLRJ2xXFcRaym8R9kiTOcg4ibNyBI0A6xLgoLcxauiqP43" & _
            "oUIiCL20gTmmQh0JkgNQQhMxMI4jixSUgTazpZ5GQFr7Lr+RrrxCVBK8ck6dUQa42rFDEOwnGRCOOAjRJUbIWbjVVIV2MSldhsx0a4xYlBBEmS" & _
            "ECsFjsPmDRP0VU60WfhMilqx0YuaLDIpjmOWoyiDu65jjmHbs2s7B/buAqDT7TI/v8zF6VnOT80wfXmBoyfOEsYJ1SBgbMR4/0eGh5gYHWZoqE" & _
            "4QeFngkOM4qCTmRc+9mYcfexaf+eL9+IHP7IY74fox5MUjdC4fx5cCkcxz/MnDmYUc2zGXlpfSJDuZni4s4hdX3zL+Ljq90y/S0RlE+Fkjtl4G" & _
            "fvOKZSeg7WW2+YiitMilUAkxD9BhBmcskxdj0FPGTxKdMYYjJfNTp3CDKtX6MEG1juu4RJlNaPPBSXv4os1OK2XB9tEYZ582mi4Wgl6vR6cbZo" & _
            "7EdHBz/0ThvYuBRgVhoLQB/6nHVWlNu5+wo9HlLb/qE/0VzD24yqyriOPQpKnSmmqlSj/qE/a6aGE0aOa/EIJ+1Gd5ZZEojgpDl38yZ93LzIcQ" & _
            "x1ZLauP3kI4sDnl5vgtzbk7LzYV3vpxq4Z89ot2xx1ub1QBlN/9oO7x5RqAUr6l0P7s1khQQa4EUdmMUwvg2oigLxFJK46RgRZtY/CiK8izHWp" & _
            "MgiJSiF8X4gcemjdaRV6K1AkGn/wtR6q8jUrxq5rEb9ml3QzTGnPI8l4nJcbZu2chzpQnqWVlZZXp2kYvTs1yamuHS1DQnz1xgdHiIXdu3sHXz" & _
            "BkaGGwjX0ILnuaA1b3/Lt3DPg49y8ewFWrf/Cu4PjCLdZbrnT9Kdugy+4PFomF6kqPgp/Df9jaxgR+SGgaFBWYinSfVtqpCL19ZSQXrmoC7cm6" & _
            "P7taaAO3hjBiGyHGZFq0Bkmn9wKbCo1TWFeBtNxvxGGBTisi2DO45D0u8x31rE8yuMb9iO43q5TY9NBCHTgySwPgSDApTCxqObPPkxGIdZnFiF" & _
            "rzPtk0F/yM9SgwwlpL6K9CdC0DOpK+kpzap0eGgm4LMfiViciziWVHGVY6CwcIjjmG63i2sFVqJisysvHRdlILDrukghMw2dEqzQmpoELztp0g" & _
            "bvYF49ig1stpRPKqzWpIkik8MIe1Cq0sbpBvnuQAGmr5hNP1oV1pLTlGtCg5CW+TGZgJFoHCQOSrgoLdHSQwlJXxkfjUpsBzSoODbIzhX0+xHL" & _
            "KzFhr023F9KPIuTKMrQ6xFEHtTzF8OgwI6PD1qcjCsw/YMtlL13URPm8Gnq3kZGYNuIoNn2wiMqREt/zuWbXdg7u32VM0l6P5VabD3/ii3zt/k" & _
            "d57rNuphJsJ6iasw0cR6K0Zmy4yX94x5v51ff9AfE//DeSp16Ifsn1NG69jclXQO0Hv4mlRbjzUMxWKbixormjLrh9RLCtCl5BBSsFkVVATi72" & _
            "7DvYdy5NMOup/AI9DFbOiD1HAOlQpsyf3ZDVSR+sC4xU6htZgs1Uy6eOvxReWw2obBKFvL7ROEG1hucHzE5fIOr36HZWaA6PZ2vPRgDk0kgLZU" & _
            "NQc+GfJvOMYwOpI8+sX5eWD9OXT4lE56Si0/6SQmedBRBFyrxPpBJWE8HZoT381CciJD3ERp9A1OiRsNo3jq5ur0O92gCrwRNlAoHM3oDYBAAp" & _
            "E/prHQWkwARt9sdLUltZ4ThuljBUKYOgUjI3mdhKIjqlehP2K9NwaZVDccjSqWmlbaQfWYyHLjI/0gqL1OFqdmJqaY7zUtJBaUksXBzh0tcOUg" & _
            "uksspCCxtf0KGqQmpCsLjUJgrboGN6qyusXr7Muee/GPWaV0G/Bl94jJHeJWr1BnGcpnKz0Ffn84WFz5mpW2IDUfg7vSe3tdPNZNoKqDDs0wtD" & _
            "0jwTjuOwecM4YeMazj5xnMmTpxkbaTIxMYLnp0u0BuW8/M7bOfGmb+Yr7/glxOOfQ/3DGJ1dN7D8nDtpPms/m67fgJqoMVX1OSfhky2orWgmlG" & _
            "anhFuG4DlN2FsRVD0zg3Ea2JiZrfkEiwLcT52DZj+AyL7P37rgX1inuMXrKfw1DReSDWTCoLzbioF78yU2lSrqTFunzGTkQQqxDaO5rovvB6X2" & _
            "0o09WmmTvSa9B6OQtNSgjM2cbq5IEYPWmiSOzRFbOreZM2YvaIq089m/YuCQMAEzSsVWAJrAor5wcDbUUUlCxfXB8+jFEUurqyZDT7+PdPo4vk" & _
            "+y2iOKImOexLExKxyPSlCh224ZDS/MBhqEOfasHZlw2jwlm7ZbsoUVKKrwBkWNXWAAIW1eP2HfwcTGOzL3nUgkCkXqgsgTrDggLXoSArOrKuUc" & _
            "B6SLlr7JnCt8YuGBdnGRxEqgEoPYkihCRDHnV3pMLXfZXYlpd/q0w2W6q0voOCTs9Uh+4V38wNu/DZbh8wtwdN9LmAyhHkQs96JSdl2NxpWSii" & _
            "eJlaafKCMQLZ0MLolngtV2X1vOSZVQej3b+2FfV2nFarvH5VWBs+Eg01MnOHN+AiEFw0MNoihBOiZ0uh/FfN/b3sgH//JjfO3LD+L4wyRTx1j4" & _
            "XJuF+56C0Qn+H8L+O86W7Krvhr9rV9XJnbtvzvdOTpoZDUqjHEAgLIIQICGDwQmMMckvjtjP4/DYBvvB2MImJ4tsBEiABMqaUZikyeneuTl138" & _
            "4nVth7P3/svauq74w/75XO9OnT59Sp2rXXWr+Vfivat4/5Gw+y95bd7Dnao7eniekpXlTCE8bya+sQFbCvgL+lLN9wg3OtMLakEq8UnffRS+vt" & _
            "jW74e23En1x3/X5zlHtnRwxAdmygIDTUFMFO4a+svheioATYqQz0DoFXPgZgg3Yoo6zldys3kil0+CnAKuMng4nbjwYMgd1XeZfC+a/iFUGe5a" & _
            "WlqKB+DTl494FKhfi/ucWz4NNTLumu4gZJ0nRjwgYjF/Brg9UFRZaSpy5l1u30WFraTf+lk+RZ5t0TQ+jCs8aii9QLdnBrXO19Nthk7dIF2kv7" & _
            "KYNd3gKGCUYSYF7tZoaba4Pwg58e5GYL2IDCrGv0sTg6bGNwgbsohkBeUipV5e+Zc+lCatJI7OYDWFW6idpCYWO0jZwSKCz5JMNmmq1x5lCO0Q" & _
            "yHA4rBBqPhFpNryyz9yI/wz773vTzyCyM+/uAVRvE1pFFw7G2HaDb2o0feWvt7E0eKte2MR09vc9P+LvvmWnSbLpaRa0NeGF8jEUxkTTOG/Vta" & _
            "1OB47djUWGNpxBHDiaY/6NOYP8bahYu8+OKLiIo5diRyCtoYiCM0kMQJv/ar/5E3vuE7WF4ZoaZ6mGiMSgYIHUx/wLVnlrn23DZPNlowN03v4D" & _
            "R7j3Y5fDhhblHR2RUxzoR3f87wgw/nfPjbWpimuP1Ru78B7gQLX48NeA3gkYAtrzEov51o0dcB7BwqWPetruMKCNEFu3PRfOKpstJBERhbbSBj" & _
            "XKAOUwp/8E+LtMCYUXU8Y3z0uOLlV8a1qSoEY8QXAOFtWA22a40RFw2epBlKBBNcxxJUue+PVITEQl64fv3IwmTi+tYTz/hbrash7a+SiKHZ7p" & _
            "EkDTevkBB/0IhExImrQV9dWfY1/+F6xUfVHbtOlgtRo42MUqxxwzedr9vl0x/5Rd7/r9/IZR8jsMTlMBPxvvzL/tXutakpOeX7xI2BIsRPxFc4" & _
            "KIWVqrwXiVyaj4gy5Ufk3oPCiCP8sFEDoqRKBaomJupQxG2MROQGbO7KbmPt0ooxBoqUyXhMNhoz2t5m3Ojyxr/x7fzqhwse/OgqdLdg4yo8/T" & _
            "iHD74aokMeiUnprjWjiMvrEz768DUWnt9isRezb67Bib0dDi22WOjFdJpxWdqsTeUqOUtf9wKDW1itnXVhF6JIsdYf0R8XdBOLnr+Vy1cepDN1" & _
            "lcX5aQRLq9n0sRXLOE254fgRfuu3/gvf9I0/hE1bRGIxURPbmHGxnsSimgZig81zBmdHnDxrOCkJtBWthQY/+C1tfvO7Y773Y5be72/znz40Te" & _
            "GDhCHuVlJySrWjK9m1tQuSHRe3U87dv/8jH0DpYwQlEF4EAuNHsP7BCtQVQl0ZVKkkWyqDUP2llGJtY9UX61RHMN4fd2W8ghFXF2dUQD2CkVAk" & _
            "ZMvPu+9SaG1I87wMcAQXJvKdXVjL9PQ0xhrOnjmFzlKarSa7lxaxvYRrWwOsxE61BfgNpOMtBptXSVpTTM/vJUoabG8PsdalzRBXv9+fbKOLos" & _
            "pelJY/p9lIUEkTk/YRW3j16VKZ0pnisc98kmT6Rzny6vcgRU4kICqm0Uhc9JkgEHWfP9z6GsKxnvrLlK/6fncp24J1iPKLqvxqXKTfSuSJfwU3" & _
            "wjt2iEUEJAKJMd4V0KoB0qBAgXWZj8JYYmspsjENnYGdkGcTFyfp92ncfgfrLPCVR4ZEsxNsnqKUpmik7D84U1IAVMDTxROO7unxoTft5eSVEe" & _
            "evjXlgZcyDz28y1VHsm21w494ex/d22DfXpNeKMFbIC0OuXcxJSrRc6zCteYXaOGqyzUFOrkGZDOkuMW7u59KFc0xP9dje3qbdajI3O8Pe3Qss" & _
            "Lc6Qpjnvetcb+S8/9xP8yD/8J5DdADSIevNQDLFZ29+jGCI330ASt5RIRLpi+X9/MePDP9Xkh96q+JlfsHzvUwW33ZWgtfH3NLiE14ts/ZedhU" & _
            "PuYqX23poCsPWLfwUXoIIelYRbW4+oB2teCXyAJ5qABNxNDC6AG29tSyXQaDSYW1hC24jly2fLGIGDur5RxqqS4BFfA4CAUSFbEeILVf291j5z" & _
            "4OF8HDsiiDzLGA+36W+t0eu2ueu2G7nzjrs4duwoB/bvQyTmd3/vd/mLT3/Rcf97H1iiJlMLe7HpJv2Na5D3Ga5vs7mxyeziHu+PW8bDPoKbOK" & _
            "yLMPfOYIwj48iKAmVHpWLB05phcmACGJ7+9B+w9+0f4txt7+fmyRNMS0YD0EZRWCnXecdNtZWwOF1UzU5QSrn+CuuhPSEFpTzZR4Qm8hY/9sLu" & _
            "N5pSbgCIF3pbe2TSoCBGk2CkSRo1MapBYccYI0xyg05HJCbDmNzVQuiCbDhg6sYbGW0p7HYfQwFFjmQjKAr27ZpB14Qy4LbCQDNRvOHmeV574x" & _
            "ybw4wLaxPOLo85uzLg7MqYZy8MaMSKxekGx3d3uHFfl0OLbeZ6CUmcoI0hyw2F5ziodrh7bowzTCsbE7QfOoWeEC/dzLVTF1m6do3di7NM0oIX" & _
            "Tl3g2ZPn6HXazM30aLebfNO3vIfnXjjJR//os6xtbpGfegG2M9jVh4U9RLg4DkRY1fSW3aAagmwV/Nxfw3/8e01+4XiXP33acttdTlmJ9a5qCA" & _
            "QGQSvRra2uohR4e53w79w0sXcar9ML1ZteIdW4431VkM3fpxBA8z55GfjzKMD6IJaLJ7lNePCGO2koy2Dbjd8Ok2h3NP5Y47Werz4xumS3Ldlv" & _
            "y/drjK8sUyoCKZzFo6AVwQ0n9nPs6Bu56aabOHb0CIPBNo8//jU2Vte5fPEKK8sXOH/hMkbnGN2oLtcYJuMhzWaP2T3TTM0usbgww8rF02yODH" & _
            "GcYIxlamqaOG4wvnoFa1KvuJzvjUCj0SJSwmCy5dfORdZV1MAWwuLuPfzMH/wZX1pf4k/+0b/k3Df8GK+6a8j0gYhb5nostBt0E+UVXk3JExQt" & _
            "5Xq4uoHIK5maRZcIUD6aDYVRrqIvRPZVglVgI4XVxsUMxAf/VOIsv2q41KfEQEKhGqTSREvC0CSIickLcXTexlDYAp0XLi5STJi+4z4GF8BMcq" & _
            "SZQzHB5BMksezZPU1W2FLwqS6JJPZ1BsYy1U6483CDu4/OME4LljdTzlwd8NLKmHMrE77w7AYPPLfObDdh33yLG/a2Oba7w9JMi14rJiuMZ4qq" & _
            "CDWxzsO8vDYsgbSxhkarg913F8vLz3Do4D5uu+kY3W4bbQyj0YSN7QGXVzZZWR/wgz/8gywdOs6x/fvYWp3w8JOXePTkOi9d3SCz08i+Q1hJIH" & _
            "ZFY1YJNrfYJOLysiXPBbUgvPDYEGhQuuBUbmnwyOuyXQKDeutxeH8p2tWn4lfyC8If3YKEo4ZDV15GGYQISsBWmzBY99D5V/2k9ImDX3x1eYVG" & _
            "kjA11ePoTa+i3+8z7PdRUeTLci1GCcoKJRe7UlVZcTgHcK+FmiHjCEGjOGZrbYX3v/cb+eAHvotOt8ckzTnz0mn+8Y//MM888xSTScpdd7+WN7" & _
            "/5rSTKjebShcY0dFWph9O8UdJy3WujAVuNBrkvnJlMJlhj2druO1896A1brVikIibjAVZryhIXFaGiBqrRpRhu8Q9/4v/ihjtu5E///DKcf4j1" & _
            "j5/iM48d4qGbV7n/nV3e95pp3tNJ6FRiAdqSW5dHLgxYURjvtjgG4cQz0xi/fLFnIxYkakDUhCgBlWBVE5RbR2MijHLBUqtirCRYaaBVCx21Ka" & _
            "IOqDZEHYzqMFEtYhUzpom1DbSOoCiwRYoxE0wxQU/GyPxu2je/ltWHMzBj0CkUE+xkyHRHWJjvkubar19loyIlPPj8Bo1Yccv+LlPtGCXONRCl" & _
            "2L/Y4dCuDm80ls1hzrmVES9dGXJmeciLlwY8fW6LRgxzvYRb90/xDa/eQ6ykvEeBAFdEuLY1IY5KccMWKY35w2xtX+TUyZPsWlpkaqrDVLfL/O" & _
            "wUe/csUGjLVLfN1uY6Tzz9LM1Wg69/2+v4vu//etJJxtWrfX7+177Er/zJC6gbWpjGlEupElCgkKJ4ZCTYF3IakxEwWxm5mrSX5D2h0rWK91EK" & _
            "MAEtBIGuufMi15cC7/QF6qm/EHV2BzLlW6s8e531J/yk7PCyNQWga+jAMcdEFIVmbW2dKIpJmu3K/zcGI6C0C36JBKbgiq7MivP5wxUYY9wQF+" & _
            "ODgsa1lj7wlce4977Xk483WVtf51Of/iyPPvqI21hRxEsnn+HGm24jKyyNpFnSPkO9HNiC1RgjRFGCsZbO7G4GVy77LETB9PQUSaPF5sYG4/Gw" & _
            "iuL7a07iBsSQFoXLCngXQWdDiIU7X/Ma9Mhw3427eOidf4PLn/4krdv+C8Pnr/GJr7zAJ3afY+99M7z6NUvcf9sCbz7S4paeMI0rLJkSw8pYWM" & _
            "vBaIWVBoVY8iihUM6tIoqIkhY2sohJUJ0xNAegE2wWYYoIY3KMaFezYAUtMVolGGmQJx100sVGHSTqQbyITpboR12XutJdbNFG59bFF9pzFNIj" & _
            "VT3SjQHR0ZsZt/ay+dJlYATFBMlH2PGIhZkGU9Md0sxQ1pT4UrkI+PyzG5xfSzkw3+TQQouju1oc2dVhz2yDWDl0UGhLrxVz19EZ7jk2yzAtuL" & _
            "I+4fTykPPLA86sjPjK8+u8+Y4lptphPIb1htYNR9kcZDQSPwrdGxuKAhZu5fzFz7H7zDmWFmfptFtl7UCSWGamOly8dJFBv8/ly8u8dOYS090O" & _
            "rXbCvoMz/PJ/eT/Drd/gdz/3DPH0IkXSBgpsFMEEmouWR6+B/VzGfd+aVAKrKgn1guitfS12BzVAX0H/wAtYcQ54BFDJfPAVrsf8ttQhtj6JtC" & _
            "7ktShglf4LHPQ7S0y1cQ0aOpDKYUlH2y6y3mg61KCL8lhBM2tfEBQKOMTTXochjNY4S22MRqxCGz/dxeKHTLp6g43tAZ38Ep3Y8vDDD/lqQpfu" & _
            "m0zG/OHv/Sq33XYn+4/ehi6K2mKLX0D3XEnYGNpfeeQUjxLG4xGDwYDR2HWR4Qt+xLpcu2u5LcgKVx+A0S4+oDOQhOdXDB+4TzHYHPIv/s2P8n" & _
            "P2j3jxS79B9Lr3E524Hz2acOXhy3zss+f5WPccHOtx8KY5bjnW4c4TLW471OLITJduUzHdTWhstGhvTNgYunbmXFuIYpJGk7SwZDJBq4yMEUOd" & _
            "MNAJY9NhYjIK7ai/Cm0oSMilBRID08AsyCJMH0b27EVu7MAh0AJqbY5oZYbiQheG6ww3zjJcewmz+iysPkPyuvtY2xLSaxvACJtNUNkEJgMWDr" & _
            "XpdZusDV0A1IDrXcClG997326ePNfn/FrKc5eGPPrSFp1GxP75Bkd2tzm6q82BhRZT7QRByLQhVsLhXR2O7elizCIrmymr2ymdZlRmTfBGTIkw" & _
            "GBecvLRdci6GeROYgmZ3jsnsDZw9fZpDB/YzM90jTmLPquz6D66trjMYDIkjxcx0l0YjBitsb0+Ik4h/+HfeyO//5f/AbC8jrSWsihGrsEboHo" & _
            "q4ehGSwRZvuHPGiWfZRFgh8YD/g6NUBXG9jNbCAOX7xCsT/0u8I4z8f/xXCX/JaOqFl1LgvfDji2k85K03oWjPPhOq9RwUFbLtVfLBBnG7R9zs" & _
            "0mpPhW/FFd9YQKNQWOUKWMrQjTagKItjHOuQy927hpbAFSglQcbXXtzgK19+gGF/Z/bB+NhDqzfnSkdF1Vwd+3J4JZTW2xpftSeKPHNMOkWYYl" & _
            "NeTVAk1pfnRm4CUrmOlka3xZMn17jh0Uvcest+ktUR//fPf4iP/PqX+MRH/gdZ6xa49y203nwM1TiG2bZk14ZceCjjwicH/FW2DlNN1KE2e29r" & _
            "s2ffLHsW59i7ZEn2FjSAuQaeGFURGwu5IdkzS2//HmSYIpkmygpslmElZhIlpFY7QtBGE+IEWj2kM4UkTUwngmaOyq/AtQ3MS9ewz13GnnoRuf" & _
            "AodusiJk39SuRAC7nznWSXLGa4BYkTfMmGMO6zZ2GeuBmTbaU0Y6+gwz0qLDft73HLgSmGqWZ1a8Lp5RGnr464vDHhzMqIz2JZmEo4tNjm2J4O" & _
            "R5baLE43UeIIUwoNc1NNFqabjlXY38+gBwqtaWL4rree4LkLGyxvZqxvTxhnxjcX5TQWbmD1wgpPPfMMMzMzHD20iyR22SVRsL6xTRxHTE/16H" & _
            "bapRzFscIYSBKQySp6awWZTyFquPLQbkSyP+bMg5ZjyTYnju8uYzoljA/iB86wiDjOQAn7THymzP1n5+87swE7XYAS8ocgQuXTl+GHKiezIxNQ" & _
            "crP7EzQ++l+m/7wrYHxLaFAQxlhUnJA0WoyH20wGm8jcHuJGy814D+XDPl4gVrDKltFt412UclBFqOk3hqLQVR+8gLGaOI75yoOf45GHv/SyvK" & _
            "jjXE9QjdZ1sMpfs68Qa7XbOEjvyTx0gbGuZFXFMZNyvLfvarRV5Z5zBhzZmFhfdRmyARbQGa2m4rc//ghvO/MC7/2mNzGxEQd/8o1887fcxif/" & _
            "9xM88OhTLK/sh8PTcEOb6NYeyRSInscOCswGmBXLpVOGS49Z6AOJcoXfCTTmG8S9GOkIzSmQyKCkS7Ozh3jGTQXOrOt9KCaafJxj0wwmBaxr2B" & _
            "pjB5vYzYuwugpbA+wYzFYOo5HzOJMOunEEZAna2xAPIV+G3JFn6oV7MS+suDHc2kC6DVkfxhsc2HOLr+WAWNUsnrjflYK8sCgF+xY6HN7V5Y23" & _
            "GjaGGeevjTlzdcD5ayOeOb/NE2e36TYj9sw2OLTU5shSm73zbaY7zvZJrFy9gA7Gy+3TlbUt7jve4023zaNRbPTdgJYL14ZcWOlzdjXnitnH6N" & _
            "mn2LP3ALsXZ2m3GgGpc3VlncHEECcNOu2mlwHnBrZbTZ588gX0xmWicR9T5JDkDjodUEhHMX5ywOuPGZrtJmlufNejl6+Q5qs2qPvhswMSjFMQ" & _
            "/Gqa6M44AC9rBvJiLq7uW8IhykYEbw8D3Vf49po/EmIBlIigOsfgDlSfdQUoFnxE31lqrQsSqYg9BesKZZQgxrGyGnGsQW4VVDlVWILI2qBwTO" & _
            "kOhGBes9UqoX+9tNkiiEp8u6evXTB+8fwKi3KFPoOtTXozc+46fSOS1Y6zIMzSUzYQcVBF43XImpgdmjj8YooJmYaokfBHH/ssLz73HN/z/ndz" & _
            "44mjHHnVPG+5961c27A88rUhf/WFMQ893ufaEwn6aBvuaMLtMckBRXPWBfpNCroPdttgNhV6Q5ONhSwFtgzDLQNDBdsCAwuZdhtxYCE1LqKoAR" & _
            "v5waDWHVgaoOZg+ghqJkGaPeK5BFOA3nS+rN0G1l+E9a/C+BkorgBPYXcfRI92w8mvQrYF2QSyPnbch6zPwf0zpL4xJgrNSQINBav9nCsbE47t" & _
            "ckIcR+J6RqxlrttgabrJPcdmGE40y5tjzq2MOHttzPL6hPPXxjwcCfO9hP2LbfbNN9kz51iWWw1XB1EUmol2saprmyMK3SdSEY0k4sSeDvccny" & _
            "eOI7aGKSvbN/JHf2p55rkXuPH4YWZmOp6TEDb6EzItnLl4zbkOoZ3auH374APPADGitZs8rHNsFqMORzQy4PyId3z/nNt2xu5sggzGORiQmhLA" & _
            "x5uCHJS4v/IMdiiBOOiTHYGDUglUPkQl7lIeeCfsv+594XmZEqy97oXOaUXDwuJuenNLXLt6ke31lRqyqCC2G1bh2yTLKSiVEggtrKHK0MS2dF" & _
            "UCCnH0U1IWJ0WRKlOoleJy3P6zM3PeXNek1McadF7Q680gKOKkgfaZCW0cq43yx1WiMOJckFCDLpFCRQnGFC7WkY+dQPnji/ElwiimZ6Z49uRp" & _
            "/tN/+wjvfvvredv9r2LX4gy7F2Pu+IYe3/0NPZa3Nc89lfHYM4ZHzimeOWdYWYLRAQt7gfkC5iwciFCi2I3iVhS34DIEDyOcQTHClWgzAkZg+2" & _
            "BHEXYMZAIZ5cNOwA6BApI+5B3gHgsHBb2WwtkRrLRRz6aoB7+IrP8eJhli2xo7iWHXN8LlBHv1HBTboEdIugWTDdCagwd2MU4hLfyMAq/nu82I" & _
            "5y+N+K0vXuHgQpPDiy1O7GlxbKnNrpkGnYaryssLSyNRHN0zxbE9PfLCsDnMuLw25uLqiIurY54+t80jJzWxgoVewv7FFod3tdk/32amm9Btxr" & _
            "SbCZOsCgBnhWZ1a+x5FSNef+suHnv6Bv7qY49z+twl9u9doNdtAdAfjjlxeB83HNlHpFycIRIXKBwOhzz08DMQdTFJx1HBFQa0pX0wJr0A7eE6" & _
            "X3f3nlKmK0MVBANC81Yl7D54H5z+cm/7vRcEOgQDRUIzUIBZwZrXaufDn4OUeKjvFFEoAQ7vrcUD2Gn9q5x+4ATEsb9gWF9bYZKOmZ6epdNuMp" & _
            "qEAF5VYxBowRBxo6kkwGkX8dee/98YRxhSTQqqaubFD7I0Fo8A3NVHIrSnZhyLj87Yu2uJLNeuLj6sAT5O6lFMp90hTVMn6FEDiZv++PgMh0Mb" & _
            "SkWI92CNLhCJyfrXSAer6GwE1qJmDrnknL++dhKhmy2KqEmn3abRUDz+3GlGGdxx81GOHlxkYa5DLxHmp4Xb39DmO97gznF90/LCVXh82fLEec" & _
            "OLJzXn24q1PZAvKtQ0jBqGSQTHImFsINU5T7srcdbfGrCFw7JRBEZBXxzN7zpwJYN1jdpskr9OePffMfxwLPSN4qvTEY8fiHlOCSumQ7H67bD6" & _
            "Nvf5s1fhK58i0W9E1obkV89iJ+tgUqwdYfUQpGD3/l30UxhlbiMnkSVWMMwsh3a1+Pq75ri6mXN6eczXzvSJRNg1k3DDnjY37m1zeKnN/FRCJJ" & _
            "bcx51mew2WZlrcdWyWwdihiAsrYy5eG7KyOebx0xs8enKNqXbMrpkmS9MNbjk0w+JsG2vxQ1f81CDrOATWh4azF5dJJxO2tvu+Wk8YjjMuXV5G" & _
            "gN1Lc8RxVDapdTttzp25wqlT56F3BBt3wORImmFbbdoLCaufKbhlKuXIsR5pUVn7INelV293SCl1DoGXl/gHl8CWEg8Q110CRzHktUt52Drsr/" & _
            "RAaeuD8NcRQQ1Wh4+XT00oFHJCorUBrdlaX2VrfZVOp0Ozt+gXLGiXoOdC2iPIigumARXxhLU+BegYZwLxiIiz1kopCk9UEf5pYxkOBtzxqpv5" & _
            "xvd8G+vrGzzx5JOIt5Lh7MP1uyERCotFmwLveRFFrhcgiRPyPKPIJhTpGNWccbl2IsZbK0xWzxA3mz65+HIG1ySKUHEEuHhJkReI1WRFysr6th" & _
            "vFHUfsnmuDhsIr3kjB/Cy8bhZed7PCJc1iRpllMxfWDVxUcE4U5zBcLSyNrOD2ieFYEaHHisG6ZbIB+UCYjCxZBqJd8GykLJMuTG5Q6I5QdOHr" & _
            "Xws3rQgfvmzZO2e5dVrx+laLudhiY7jYm+WxfbM8mVlOvfoIy9/5WvIBsJbS/O4PEL1wBvv8aexLFyheukSSb7N/Zob+eoZOC0bEJLHr5y8w7J" & _
            "pp8Z2v38c401zdmHB6ZcypK2OurE/48oubfPnFTXpN1x9ww942J/Z22DffopVEaG1JC4f8Du/qcmLvFNpYtocZV9dHnFkecPbqkLMrYx4+uUG7" & _
            "mXBk7wyDSVGJmd/LSRyRa2F1fcPvTTe2Po4jhuMJ2/0hvU6bqZ4bTuJo2SztTpNHH32GyXhINDeDiZtgCshy2Jugmor0+S3edKciTmKyceE8r1" & _
            "L6g0ELRlhKmSh3ar3hwVKKfT2tXyqA6sDBT9gh/aViCAerUg2VemDHMy+odUBB8GGqlGDlKjjLd+DAUba2Nun3N7DRkEa7izV5LcVoK7Vlqm9U" & _
            "Bqz4XgDrugCViEtbFUWltDwimGQZnU6Xt73jXYgkfOmBzzM1PctwuI3JJwxHE0bjCVHS8AK6YykAoShy0nTiS20jsJoiGzEZD7HGMNhaZvvaRQ" & _
            "bba0RRzPzx1/gYgGC0IwiRqIn1MwEJE4itQawlUYJEUcUkZA1FnvnuRkMcOfeivNm49Ngkh3FmmKQu+NhMFL1WRKsh7GsI+4Db3bsJ+Ilus1pQ" & _
            "hFVgHWENxXr5HFaAi8Ap4DIR14CDQOeS4ec+HyCZuKhSwzDdstw8K9w9ZzkxJby1rVlsKrSCs03Fc7NNLp04ypm3HuVS8TayFIbrfbbPX+UfM8" & _
            "eB5ZQ7BA5nBb1E0Wsq0qaj8y60RhTsmXOw/a23wfYo58LqmBcvDzmzPOallRHPXujTjGFpKuHQrjY37O1wZFeb+V6DJFYUxim2TivmxIEZTuyf" & _
            "YZQWbPZTLq8NObir56sRg5T4NjILjYZikhsG/QFgXZ2Eccp70O+T5wXNRkK71XL3EeemRpHiSw8+CcRIawpit/42L2BPE50ClzZ407d2S/moFI" & _
            "8/FwkBa14WR3JiVrf+3qWvP68HAaXmD7xy22/wLaoTuZ5ZJygFWy+YqUGD0u8P/rivBHStsYaF3fuYmplhfWOt/OSO+X1Y5/d75tGSCsk3BFks" & _
            "WlU8/FZAtEMA4H1+a8jzjI2NTe593VuYmp7jaw99kde/8S2cuPFWOt0pRqMRZ86c4erVS1xeWaPRbNWWQnZcb54XJI2kPEdjDKPxiJVLJ+kvny" & _
            "ZJEkyhaTZaYApMNgIUEsVYLJPRtmvMidwMPm0MxDHgmHxBlTRQATEZbcoSa3CsymJ9jA6HZNJcszFIWd+aMJpkZBoKEkzSpNFpEbcTJBbiRGi3" & _
            "hPkmRCgmOQw1jAyMLYyVmyzUzzTrE9fTv7KVMtwYkW9sU1zuc+h9N/PI2gKiDXHTkZVIASZXbPfhoRV4SFkXaeoqpuaE4z3LbdOWe3oFb2gLc5" & _
            "ElioWrTcWp6Sm+eHiKT1/NGI8K0E2SIuNmEd5hIr7baLa3M4wI090IlQg2c/urkUTccnCa2w9NkxWGa9sZp68OeP5Cn3MrI77w9IAHnlUsTsUc" & _
            "XmpzbE+Xw0sdlmaatJtuRmKhHTvQ7vkOB3f1SHNN5mF9MGYiLmkRRxFrg5xBf5uk0aDRbGJxdG3b/SF5rul0WrTbTYpCoyJBlNAfjHjo4edB5j" & _
            "CNDqiktMHxvjbjKzCjB7z67gMUQRxNgPRU8lnKcK1ZL/xJqn1aEabsjGUFQYuBUiOEyD8h8n89fLfBs7/OLga3wQYqMPeuMtlXjx141h5jNCFV" & _
            "kUuLcWY4dOQEqysXGY4LrNEeWLsVKN2Kmh9U/eq62qxxo6odAihI09QXH2ks4hp7sGwPRmxtjzh45DjNVsyli5d4+NFHOH/hIoOhs+StqQUazb" & _
            "Zn86n980Qb4vsQiqLAFBmiIqIooUjHfiO0iMyIRqNB0my56/QjwFSU0J2eY2pmkX5/kzRquruMQiLKSLKViOAAueo2Q66Lsg7eWkdeGvolrLGI" & _
            "NTSUIZEcsiGj/pjNYcHWGIZFRKFamKSJTprQaNNsRVhtOXtpg6tX1hlsbzEYTxgbQ380YjwcMhlPYHMN+huQjSAfwNUrDG/6J2T7345NDYU/V1" & _
            "HW5aRdlbEfqyboMfQn8LjA48rykYZA0zLVFm6YEm7pGm6fgg80Nd+3P8KomGu55Wu2w0cKeMoKj68Z/sapy0RSsG+hw3w3ptOK6TQjOk2nRAuP" & _
            "UnfNNNg3t8Drbp5ne5hzeX3EmeUx55ZHnLoy4vHT2yiBxemEw7u73LC3y6FdXRanmySROOEvKgbiEFB2QWTfxbo1YTToM9dt0mw2nSOgFNfWNh" & _
            "mNJ/S6HZqNBkVRoIzQ7XU5f/YKp168AJ3D2KSHFYUYi+22SPZ1GH214P4Fy4FDU4wmOTtobMqKX1sTdC+ruCDfDo5OKf9T/tvZFFgnBLE7NUNp" & _
            "+UKeoTLolfWvva+uEmz5xur1esYgkGyEi1i/cprNpEV3ap5ub4FOQzMebBJ7a1kGH8uTqPUf+IsUXbiUn+ewN1YzSVPfVuwEd2ttGeVpqM6fP8" & _
            "3Vq5e5urzMKC0QFZM0W0TtaXqdGSKlfGbBBFUKooJKokxm2lDq7II8ylN5t7tdxoMcxJI0WiBCkU8o8pSZxb1gDatXTrvGms4U9a5AEZDIMeyG" & _
            "rkZTW/9gkYyxjkE4/MH/08a4ASKeeLPIJ87dyByKasaJG9Edt9EbilGaoa5cpbm6QjHskw+G6MmE1jhF5TmRLhgXOSQp2DHIGMMaxfmTzNz8dp" & _
            "ZzizTDbSqjsxj/QCgVgnuIQwpa0R9aHrtmeQwFkYWGotuBG+Y098wr/vYi/GBb8b6B5rPbltxO84PtTdYGKVfWxxQamo2I+V7M0kyD+Z4bQhor" & _
            "V85rrKXXTrjl4Ay3HpwlzTXLmxPOLA85faXPhdURD7+4wVeeX2W6HXNwV4eDC22O7e5xZM9UGSuqYnAOwUZKsbE1Is9TVNSjkcTg07/LK2sUeU" & _
            "6v20VEeb4Jod1q8sQTz5OmY6LZGXSj5YbNFsBSh2RGMX5+ldffERPFCXqc+inPtvLbvZBLTdDrfJD1YaClONemCFXAwb0vLtMIUnoQNUF7mQKp" & _
            "ef+1aKGpib8N0F0qbUHNbagrEB8TiASKbMT22ojt9ZjO7F6U3/zBBQgEnk65mJpS8Rfno6xF4VpuRRwhheN3KoibPc6cO8WHP/xfGaY5o9EEFS" & _
            "c0W21609OoKKoUV7jW66BTmXI0BmWMYyYO7L06x1hLnLSx1jI1M8fBIzcwGo/ROgdTYLXrStxcueAiylGMKcZII/c5drDWYMUrEhVjDSUvvyOG" & _
            "kaqG4bq7Ymv3wBhDlhdkWYHJc0yRojPtJggXCUlTk4hzj4o8xeRDjB4jJgM9xhYjl5s2BVLkSJGj8wzSESrrQzqi/8JLzH0bTsq1rcyL4Gipwg" & _
            "gz5ZdVgY08uBRbUniJ8ljPgBlHDIfw+JrweAy/NgX//XbLzzSF928ZHo1nWG8UnGiM2chj0tyQ5porGxPOroxJ4oiFqZil6YS5bsJczyEEax1j" & _
            "kLGwZ77NoV1d3nT7ElvDjEurY05f7XP6ap+XLvf50rNr3HZ4mh9/782MixoPprhNYXH3fXVziC5ykkaLOKnmNK6sriNKmJ2ZJtDTGSVEccRXvv" & _
            "IUECGtKSRuuRhOAeyeQlLg3DVe/8HpMrsW5CagkFLw/XpinY2qujwr4a4L746sQWBLAmKpiXRQBlXYoNpipcWvKYP68+pf8EeCwIbASZUdMHVN" & _
            "4KvpulMzGK0ZjwYYPUElTVdeW4cbNfl0nWwGTIYuLDSaIIq8KEpolOduzFhRFChRTO06wvpgmzhq0JvpOGGKhEYcVw1FoeIKPBFnhWvC2pboJp" & _
            "BtlGhHEIm46Y7XMBpscvK5x+n0Zmgs9QBfXBU1wFoa7S5ZNkGJo0OzokrmG4MjLnGISdWWyrqxXNZtxFD6KT4nWr6vRCSOhktrPyNQCqzWWK1d" & _
            "7EQAFLaYYIsxko8gHyLFCMnHSJEiuUYKV6wieeY69vIJKNh+7iSHrYbIWzGpHgGllHaitpRhfwahMlLdX8EpDlG+4GsDfvhRw397nfCqhYjHti" & _
            "y/eTXmJ2bGtKc77J1p0m4m5NqwPS7Y6Bes9ydcWBmSFW747EwnYt98k/3zLXbNNEj8tKRcQ7sRc9PBGW45PMNoUrC84SoJ282YwlrcbNFwwv4s" & _
            "xXEqrKxuOgXQ6hAnTfz2YXllnSRJmOp1y2yW2Ij+YMjDX30GmME0OxA3XGBRJUR7pxm+BHPjDe68Yz+TXAMGayrSkhoMKc+n8vdLyF5b3IAOwu" & _
            "cqQt/g6v8f+QAC8YC1NURQSkD4wmrjB4i+UylU8MXieeVsqAYEk6cQu0Gg1mimZhcrUauRc9atshMyQRVb5HnCJF6i1YXh8lmK8SZRMo2KE3SR" & _
            "k6bjcuAFuHx/rzvla/5tldc1niJbxPEH4Mg5xTrCsaDUahgECAQnrtowdGtYNOdOPkWSJBR5yni0TVxkYC1R0kTpnEhBq9Wi2e4iUcJYOp78VD" & _
            "sYGYUYg/jv8Xx32jPRmkpcyntiA4Kr8FnkBavkZjAG8ehJF5oiyhGJsCZHa9ejr4sJVudgC7Aa8cjFlWVnoHOkKCCOGZ2/TDvfJG4vUIxNZfEF" & _
            "CGUWPoVlrVQNLRasqthqy2q2oDOsG0RixOff+4pfPmt48wHhsTOaJ1WXx9csN5sB1rpoeacVs3++xcFFxSTrsradcmVzwsW1lGcuDPjKC5s0Y9" & _
            "g1m3B0V4djezrsm++4hiGBNHfmb8+8Ky3WBsapQ5N1khusoMRSGMW1tQ1A02y1kThxWYXCcG19k163TafTLA1Sp5Nw7twVXjp1CboHsUnXkata" & _
            "gXaHaK5D9qUht+017D3YYzT2fSQl8q1QcJDWkqBfqud1m79Don3soDTu/kBxBRkqF6BuTRAQEyBmqQV24IYQ/3e++U5qr/Dfsq0zWEwEW0zQuW" & _
            "Jq6RAmGzDsb5KlYyLVxFpXHRfcfBsUjRh0VjCY+y64733c9vU38bpXCxsPf4EnfvuXOfXQk+itDWhFbq5d4OTzG8356MFHcvCqMNYLnaLIU3Q2" & _
            "ImlNl0tYVvJbd51VZX9Y65DR0BR5SjoZIbTJ84xGq+NWQCxKuXl6SwdvRUUx2+tXGfW3sF1P+GByrI/IZ7mhLObwm9Ba3/tQmtqwyqE0OyASEP" & _
            "w04Eg5HgBj/MSlin5Ma+fGhE5Ka7QrucYFE8VqxGpHvmJ0yTRiAZKY8fI2srVMe3qB/rZ1E02CsTS2DJSWaKCGQINBE+XdgVCGTt3iuRIqFcHT" & _
            "5+HNh+HoHuHMcsTvXO1yx1OPs2fPLDfuneHA4hR75nvMTzfothK67YQje3qkueHaVsr5a0POXB1yaW3Eqct9EMVst8GBxQ4n9nQ5tNRk10yTVj" & _
            "MmKyyjrCAKsZbrdnQUKTIN62sbKKDRamNRFNYyGk9Y29hmdmaaJGmQ5W6uxfRMwte+9jiTcUG0Zx7T6GElQTTYuR60FTy/yv33NWklMdv9jDiu" & _
            "0CiEwF8tABiMdw0YVEE+L2NhD9Xcs7rRj0voWi6639DOpFSBtnDzgrYuZaCuCsIbqiNW4YEKCVgL1hQQt7AqZjjOaDanaPV6xO0NJpPUVc150g" & _
            "pjqzKgIjU0b/uP/Oy/fD9vuhua0/DANpz9pvdy+ze9l2uPP8GXfutXeOZjf8hwYwMtEaqROAhsbVkQFCnlinXSCfl4G6tTTD4hT4c0mm2a3XmK" & _
            "PKt2annepiZk+EaeyMUHEF/dCEsHjqOzMa3eAgMTl8cwxrC2cpo8nQCgkgRMBqZAmnMUo1UunT1Nd88dTiAiN8VWPGuQBE4+P7A0oGdj/CxA3w" & _
            "ufa+Om7xqDtlU5svbnJxIKsaRspHJaUlUErybMBJRSgQY7IlGEScfo0y8xt/tW+mdsOU/dSlWjLtY6typszIAK6q0QZVln9b7AfYcViMCMhEfO" & _
            "W959XPiFy4arnUXu63UwwwGPvJDxyMk1lua63LBvmn3zbfbMd+m2YhqJ4sBim8O7O7zmpgW2BikXVsecujLi4uqQ585t8tjJNToNxZ75JgcX2x" & _
            "xc7HLjgemy/76qwnMC1UqESQGbWxsuKRTHaAsiEf3hiI2tAUcPH0CpiCwvfJwj4rGHnwESaM9gGx2IYsgjZPe0c6FWNnjdaxbJPEI1ps7BEdS8" & _
            "VAbRZ+oMzvUI9PDuVL1CDei+5pFVbEGBE/BlLsB1/+oapnTqCDk/v7et3xo7YUpNf2GpGION0ai44Tc1pJMR43HqUmBR0/mk4cQNjqBSb5DOfI" & _
            "Bf/4/v5z2vy/niBBZMxHunoZ8anp8Ij91+F6/+9/+N27//x7ny+U/xxB9+hI0zJ4mabVpTU66/vMhIx9sU6RAlMN3rMRlkEDXJJwOSxM2Yt35o" & _
            "Z0WK6iF/Werrc/hhPQAVJxy98U5m5xbZ2lhhPBoSzy4icdNVJ2YDsnRCZ3oB5a/bJh3naCRtrGrz+F//Nm/7e/+dSCLyMlIm1ZBOUaV7FtbY+j" & _
            "sQ5gga67oVs9xQaG9qfRzCJxz9hvZzB6117kDwLcMAkJIU1VGFu8J8zyNIQf7SKXbfAOcziyReMQaB9zvT2lpA0P+njAkExACBGe1le81aR2L6" & _
            "8Gl4+2E4tKi5sBFztneC72w8h+50kEYTqyJWNgY8dXadt73qADfsm2KcaiaZI9RUSuh2mtxxpMXtR+YYpwXXtiZcuDbk7PKAcysjnr/Qp5UIP/" & _
            "X+2+g0Ezen0AYd5dyvKIrojw3b25vEcQMkosgNSezq/AfDlKlel0JbLJo4ihiOxzz1+EmQGWzScwxMgI0S1ME58nOGhWKFW+44zHDkGtuCXLn/" & _
            "27IAqHLrd1L5h38lSqgherHslEz/I67VATth8xcaLHX4dMkFUsLh8qjha91J1jZlkIsQyTTGkuc5zVaHhdlptq9dhN4u52Jox+BrDCVHvS0/ax" & _
            "ExjMdw7P438ebXWP5XH7a1YuwtyY2J4u4ZuDvXPLVleeb4UaaO/R2m3vU+lj/9cc594k9Ye+EZiu2rmGyLmd2HaPam6fTm0NkI3bakE0fU6b43" & _
            "CLmUmLXQBVFhiGOflvNU3UZrinziBEspLp8/xZkXnwSgNz3PzMxBh2asdshHhKTRYri5gkFIkhaFSjD5CGnOcfrhT9De82H23/g65NKTmKnZGn" & _
            "1XVFOvwTWqK1qnho2vcguug7au36TwyhQitIkwCIWNHNWXckSfhshRgItjECrKyHeMKI1VMUgOxGycOsviFK4aSfsTMpTrKIILRgTWq8jvK6eF" & _
            "HMNbgKYGN/AlDPwMO9VBCYq+8LkzhrfdKPzGGXi+tY8H8zVu2lpnacqwMO0s/R0HZklixcpWThIrGrFy5cRiScWUCihSij3zXfYv9Xj1jUtsDF" & _
            "KurA0ZjHOiKGKSmwCkfdUnZNoiSrG+PWbY36LbaCASlQHH9dVtJmlKp93xE6Ch2Wxy+fIKZ05fgM4RbNIGid16tVuoXR3MZ65xx/6cPfs6DAa5" & _
            "myIcULd3Osum3LC21NyBus8fXqtZffeOOobwCiAIqIP9UgpsOOTOzVW7KVLjIRNwE24IDmC5McO/QApaFDnGWH7ox/45f/Xx/82DX/oqaTqERs" & _
            "+z4lpPRx070x++0RoKmzA9N8+WETIrNLy/mBn42gi+OoTdkfB1s8LfjDWXB5bP7Z7jhQ98iH3f/EEuPfoA5//wf3D1U3/MaPk8zbk9bF1z48i6" & _
            "M7sxNnQU1nL/YRX9uuS6IL16Ej23m97cPp9nT10aEIWKYtLJiOnZBbJ07D/oGpSipOmvyzLYuEp3ZoHOzBJr22MnutYALmK/+dyn2fu+H2UFw5" & _
            "HVJ0iIiJI2Kk6wPsJW864qZRCgtFcGxqMCYx3PvzP8kVcKbjtYFTkuQImwRFgVoyVxfUECWixWGVe1Jtq7ZgqkyfrJ09wUF85Rz7VHCZbAcefs" & _
            "hONwEF+zsKO7XKrN6iC37Nw4YQ+K4wH48ouW9x1VfP3d8MlV4c8md9FeH3BUjTk8GXNwnHND27CYTsiTnHY7oWjESKxAuZ6CSCliASWaEbqssY" & _
            "iTmBsOziEWhmlR1S3gRm8pJWQahIiV9U3S8YC5hVkH9Q1EccTlq9fQWtNsuQCgApJmwouPnmI8GhDtnkEnbXe9hYG5aSQBXtrgtffPEScKXRhP" & _
            "Fe4F1tbafsN95hV6AKAU8fo613+pAwZra5WAJdzwisCGD3koEQJfwR+p4c7qTvpjWALkrysQKWGJ0Rnzi7v5zu/9IS6vRjzz5NdQc4ehfxUxQ6" & _
            "9QNAGy4iEvEkPs2FVy46xcbqDwF2IsnJ4IT4xgNoL7OsI37TN8a254qBnxqfvfRPeeN7H7Q89y4U9/jfHnfo8ic754OnHcfa12h1az6WMX3lSE" & _
            "8LW1xJGQm4zR5lWmFg5iEYoi88FuF0hrt1q89v638MXP/CV5NqkW3WiiuMXioVuIkg7jdMLaoCA3FoljVGMKPRpy8OgN/Mvf+TifeEHz6a8+xd" & _
            "a7vpX7Gi/Ra0QoLRiJ0b4moX4LynVGyI1LJ4qH7oW2fhiIYwjWOG4FlJvqi6iKMlxitBR+IIj13AvGKf3IjQZDImg02Dx/hSTbImrNo0fGxQGM" & _
            "QsT3GwRrHlh3LSXhqJvBjnsePMugxKhtXm/+rAh2ovhvD1l+/U3CNxyHP76seVFP8Ww+xbNjYGwgyzk4KTg2yjg+KTgaFSxFOVORpZ0IUaIc27" & _
            "FSnknHKRclQn/kRosrd+oVBZ0SRx5qXBDw6rVN8nRElCwhohjnzjW4cvUakVIkcYMsK1whj1I889SLBP+fuOkNpUIWZ7EDYG2Du++eZ5Jqn1ny" & _
            "GrLs/XcIpBS/MAvQ+t9t1fX6iv9CTCXE6HzcJQ7CWwV4QtSwgvM7D1TfdFVuf4c1qvKH5Z0MGsv4AKEuMgbDEY1WG2ZP0JxdYrxxDWumMFFCZM" & _
            "eEIrcwFwUSomYLI5Bbi+D878I6FJAZV3bes7CZCn80tHxU4KaW4m3Tln86o1meCJ+auZXfOfSznPmmH6Xzhd+j+PSvI5dO0104wPTew6SjAZvb" & _
            "fRcVV6oULJSi0eoys+84o/HEKSZf/WGskKcTsnTMeDLhc3/5MRrNhIPHb6afjTBZitUalbSYWIsepw49aA06gyJFxquQD/jgD/47Ort203/iAv" & _
            "aL/5vz29/MylvfwPrtW7xnYYqlhQ6zjcinyyhHdLsgpXOjHI234/l3XP9+3JpYrOP7dqPBUGhr0H4KkAmjvyRGoykQ/1ntlWGCVQ2njBtNtq+N" & _
            "GG6tMNVdYHNDI00FaB8c9ULupMshACsuBeg9GSsWMR4hmMpVKBWAt8IWH1cQ4aXzwrd8zPIDtxjeuyh0u4akaVkxwsmx4alBzAujBp8fdvn82M" & _
            "LEEGeaQzrjeF5wVKfsQ7OgcqYjSzMWolgwkfLX64QtEojEKf0oUsTKk3pY4eKVVfJ0gkiE1obBOEchXFlepdVyfQFpmpM0YgajCc88eRZk3gX/" & _
            "lBvuIlGC7JqhOA8L0Ta33HyQ8Tj36KgG60R2KIIdMi6VzJc2y79eBwB1OFDKqYQYgK2i2qG45DqZv+7JdTohHLFEA+GtpRPzsuMpFdFstpib24" & _
            "20UxYP3cTVa8vklx7FjjsYGaNbHUzUIbYFyqRARNxo4WnsiKx1fq11hWi5htRYMg1GC10rpAU8PLZ8dhX2NBRfNwNvmtN845ThM4sH+PiNP8mp" & _
            "b/lh+o99kcnn/oTxM59yffrNrhuQ4d0BkQhpdlxhR2eW6W4TazVJ0kDnTdfdZzRx0mT3vkMs7j1C1JqmPxwx7q/5GJzv8psMXA3EZBuZ9LGFQy" & _
            "FGZ0DCra95E83UcPPhvXz1676F/rMPYxb/Lp99aJuvHVvhsfcKf+stu3njjKLhV3SrcGsy0U4RSqhQRKFxVtuI8rBfoVQDlKOwyo2hsDE2amGU" & _
            "xpBicHz/hbIuvYAv4VOCxB2sKpBEo/tDBlcuMjV7C5tnDCS2rF9ASVWTYivhJwrIzh3PQVkBHx8QHxcI2Stb20PWOg9j/RL8zDmgYWn1LAdn4d" & _
            "gi3LQbPrQI84uGcSRcyy0vjhVP9oXnhw1Oj60nNtEkecHRQnMiyziYFuwxBXPkdCNLK4ZCAUoRJYoocoKocNOir61ewxQZBiHLMibjMVprriy7" & _
            "lnZjDOM0R6KYq1dXOX/mErT3Y+O22wemgG4LtdDBfGaNW3dblvZ0GfthqOa61LxLtXsUUMtK/P/95+W5Phl5RzdgEEjB+VlSdyr95qpcAigDe/" & _
            "VfyuBfXWuFG1fFFsCVscZR7Jh0rGJh127i7oh9B47RP3uazUuPITp1saR8QJZeJO90iRsRxFM0Oy1EILNCbB1tVF5zBQr/PPeCkGtIEKYEro7h" & _
            "N/rwK0a4c0p476Lm/9llWDnS4i+PvJM/OfY2rn3uy/Dwb8KFT5HYMdJacISN4uoHxA//CC6KihuOv9AYdD6h0Z2l2Z3i2saQTPedto9bIBH99c" & _
            "voIkNP+lid1u6RVIuL4sWrBe+5RXH88oDv/NEf5Ld+7FdIT3+e5J43s/nSNT7y05f4yJF1Xn3/HO9+wzTvuqvDLbOK2QhiYyhGMVta0IVy1l4l" & _
            "rvHbGNdEJBEqaUDUcHwDWHJpkak2Whm05GgMhQgmhJyV4JxV7boWm9rD9Q22zpxj6k4gty40VGexFFfia5UXfqUcKogkoGD3VsGlBpVTBI75ic" & _
            "r61bakyTw1nAKbKSYrlpOX4GRh+GQEtDVTM3BkD9x2UHHLkuHNC7Cw3zAylgu54oWJ8HTe5OkJvDjuwsghhUaqOZzlHMkzDhUpB0WzqDS9uKCV" & _
            "CJ22QgrD8pXLoBSFRAzTjM44ZTJJWVldp9VsMslc23en1+PMS2cZDsaopWlslLgAt7EwM+PQztmr3Pv2DnEjQg9yVCxlT79S1XVXob8gmr4JzN" & _
            "YNt+w0uLZ6zXtSlZ8lvg5ACL8HH2GnErGVuFf7dIeND/HF6r67Q0n1DhGUEl8MExMnTXItLO7ahSx1mNlzmN379rP5pMV1lrgQsWQam62jRUOi" & _
            "aPrKLefjXqcAjHjWV/H5cPda7t0DjGUayBG+tg4PXBMWWop75wxvnte8450Rz951P597+n4e+cpTDL/8UXjh95DtCw6VDpbRojCzbRcJx/Xp63" & _
            "wCNiOKG0Rxg9FoRJHnFPmIfDwgHw+w+Zh0qxqAWhbCl9VdDsZHTeELX7vKoT372DXTpRFD+7//fT7yb/+QtS9eQ17/N2jfvUS2lvPIJ9d55M+W" & _
            "+Td7Eo7c2uHue7q8+uaIozNtov3Q7caY1Sb5asokNxTakFnjrLtOyFRMgSGLMvLIMEGTohhHiu0oIZOhCzhKjNgcqwWxsTPBJoF0AjZi88WLdN" & _
            "+KL/U0WG0d4tFSDdrw8QarPI2b/z0UOrkgoLj4gKd8R9lyP5dbLnf30XrU5wqXQBLrZu1pixkZ+tuWp85ZnnoEaFiYjlhaEo4tRNy5pLl7l+Kb" & _
            "pyzJImwJnEk1T02EJ4cRpyYJJ8dtyAUyQ2dScNhobjAZN+cF66uaS6urRGmO7o/I29uYuUW2RylrG5vs3n2A0Th1whLFnHr+lLvfrS5lV5SOkI" & _
            "V5zADob3LPPTNkuQaxrirVQyBXZFoJvpW6Qd4RJHmZ8AejG95X/qnWEljSgjtkUfcvxOcTfaChZt136Iean1/XHDVvoKYAXJRcJQlRbIgS2Ltr" & _
            "Eb3nKNuzxzlx67288Im2F/4EV3NnQBLE5pC5VIsRyKzTXrmV0upnxgUHi6AMrPWts6A1FLpSBg0R4giGKfz5JfjjSxGLHfi6pYK3vAO+6x13cO" & _
            "rFO/jUX36IJz7/v9FP/D70HyFaO8329kUGrSlanRlkbg9FOsJYy2SSMty6Rj7adEJfs/KgyoAc2Koaboej6yYMN1oRf/jxR/mB997Cfcf3Mz+d" & _
            "sv9//h0+/Udf4/Mf/yyjK/vgnhMkt+1GUihWc86+WHD2ac1HoxxmYW5/zO5DPZb2T7PvuGKxAy0bMaUNOrVsb1tMCk2rUZOcYbOFkRZpkjNpaf" & _
            "JeihkPHfyP3JgwVIRtTcH0DKKHsHIBnr/Itt3P7h4QK2yROagfxvmUVtzheTFOIVgj3tpL9fegFKzbAlKvHrIOupdgwG8wKUvGqYIgCqThE6LW" & _
            "usTKasG1Zbhmc74aCbSBjmVxPubmJbhlT8x9S/BtC4qZJgyB0zk8PhIemzQ4mcJz4xZ/NimcEP/oD9G5eJHhyhrra31O9Do0dMpmf8iuXYbRaE" & _
            "ySxBS64PTzZ4EeNNoOARiDqAayaw5z1TIXr3PDDQcYj3O8TkM876X18Q+pB9qvg/FB+OsvvbJzUIsKeNhQGw9uqwqhWnnhdVLu/+57k215X3f4" & _
            "/jsowbzwi/KUWbEh1glJYsiNYmFxhrndi6ykc9xzy6uImgfR6RWQhofZuva906hGQmYdYS0IuXYwP/d573yHEvBci9r9XlbKGXFBQ2spEBLljM" & _
            "3yCD72UsTHYsvibM5rDlq+9SeP8qG//5M89diP84U/+AvOfP5/wMW/wORr9PvrDNcvg7WYouD8k5/BlXSF6w5MP04BhKksISC681a5n27okqBR" & _
            "/M9f+Sjf+Z7X8Ja33seBMdz7/7uP930w40/+4DkefPBRtk4fhVt3IXcntBcTl7LrQ7Gi2bics/Fl4fmRchc+LTRmLL1pRWsOSISoKTRnIho9Ib" & _
            "9pmvEN+0iNG6/eiIRcF9g0R6xF5VCMRpjNDdjchvUMBk3YShk98iIdyVBNwaSmKlQpg3lOsDHixmCJcTyDyvsAqlICzuC4XgjE+ngBSG6qbRiE" & _
            "Hx+ErvdKl1WbVSdpiKZL4vkJAHFNj6wupzzwtOUBJdAEZhX7F4UT+xLu2ivcOx/xrXPQSuCqgasm5gWteCbbxXM37uKKBRvDn6wU8Pxz2OEQK4" & _
            "rxZEKn02Z9fYtL51agPYuNmiAxWIXtTqN6HXhum1sOx+za0yOdFH4UWa0c2iu/wPsf0pJ1o/9K0l7GVa7TE07uPaKwO2YDvvwoUj9QCVWpbsQO" & _
            "o1/7RRygFakgnoP+EMWWSFvixEKR0+60OLq3xxObEVN3HGDXoVdx5eRVRFpYm1KFhBXIDHEjrikAF/TKvaBnJkB+F6jJvdBnxlaxAQOFtRRWKK" & _
            "w4JeB51ZTFVaIZYXU15s/XLH/e1hydN9z9mojvv/89TF19D//rKw/w2L/4AeTqSy6Yh8tIWGvczyDM3mcKPn4Q/rKP8xXW3OIKVOJEsZ2P+R+/" & _
            "9BEeefQZPvSd7+Km4/s4elODV/+ru7h4TfPww2M+/7jliSc0Wx0DR4ATAndDPNdANZRj+F0DvWHJ1jTr68BAwSqwiaf/tp75N3J0QLlbXCk0Nh" & _
            "3DZAipawUmG0KhsUZBPAv2dWz3W4xzRWsqYtQ32MiUvj/iYkvWW/cdUe0wxDHyKc2wLMZA5IbAYP3NNbbmedoKiQaht7UVtFBVGNVayS1olwz1" & _
            "77T4Qciu56EQ9HLBpStw6ZmMzzcUtCKYU+xdSjg+D3fujrhzTnNvB+bm4YYYfnEg/IZS/IfWYY7c/HWITplkOZnWnDtzma2tDFmYxaoWEIEGmV" & _
            "9AWsDFa7z2zW2ajZjxKIdIyulE4XLtjq0i1CP6pfWnvtcC6q98/SoC6F4L2b4dQcBaNKH2qvVLVbNZwa2w1ymhEu75Ly5PWHyZp0JFEVFkUbFF" & _
            "IkgawvGZgofXDTKdcOT2+7hy8gtOAQAV4VUEqkeSxBic4FucK1BYN+4qpAKzYPlLoRdS44ZnZtYjBocoKXyVnK/49My//pSVQnLLmSuKM5c1n9" & _
            "xb8GN3CidG9/PI/u8huvLTiGqXBUxBcweBt/76Q+HOjkcFnQja2F1rRNxKsIVBJKLXS3j62Wf4jz+/xTe+4/W88/6bOLzY4+Aexeu+rcff/TY4" & _
            "s2J46GnhK88bHn8k41wvIT8ocMg4avDbBVoWhSJCaCMc9WfywrAgG2gkS2CrAesNGOAUx7CLncxjM7/QWiAHm4KMQPXBrIBegUEfOjOa0RmNtG" & _
            "y590q46q27WOsEG1VBdiKsUpXf6wuZMCCmGiFXuU32Za7ATpRaQwT+9wBSnS2zpS+xA7GKK2euVLXBjgxmAFfOZVyx8ECMQwpTMXv2NfjOuxN+" & _
            "+pjiajvlE3umWfvmf8DoY/+VeDJGW+Hi6fPO9Wn2QDUdArIC+xcwGmT9Cq++Z45cV7wDEvgTSiWws4CH63z9AMVLGXwFWFBXEZQowjMCvcwOWd" & _
            "gZ1qtYcGqn4AkpKy0gNiyclAtanXCEEuMUQGyJI0sSC5mNOTFn4ULBSp5w06tfxZc/ugQyBmkCeXmzUNNEUeQGyWhX250bW7kBGtcya9zPgAJy" & _
            "ny4Mk3MzhNRanzWQoOPKDRa2kC6cnzO1GHH0cEy8UfDz/2qT7U8JcuYxDC7KLkQEPsSwGLasffU3XMQ9D0HWeq1msFIeMUSNJlrliDjiylarST" & _
            "MueOyZM6yOFK+/+xh3HZ+h14amsty9C179togffFvEJI+5vCI8edXwxBY8swrPS8HVdsFwNsbMxkin4FBiOBS7gN8LXQstAx2BeZwDPAT6FtY0" & _
            "9DWMIhhHqAmwauHiFqytwOZFWHuBwYtvpDl3m2MmTXCb3nf5uVqu4A4Fq+QttGcLEVVyiLliI63LFKytbTNsEOaawIdKuVIjSPl6eXN37O1Ke5" & _
            "RKAeuouXbs+2AJHEpQfkvbVLBjzdXljP/6dM4X3pnwe69v8p51zSm7yNXOAdr959H2AJfPLgMdiJuunsJYaHRQS3PoK4Y9zXVuuPkQ6bhAlJRz" & _
            "EJGq3auE/f6cgmGp1IOqlnWHQEu1zcq0Yu0NDgHYciPu5Aurr699+Ys74H+5XLW4j9sAzv/3wqXE5adVhIpdM5Q1cHAqoilwahU+8Obj/GZyFF" & _
            "s8j0s7CWBc+iieJolchD/TQmS98Bc+4u8DfZnGuwGWzIhzC6z3/QPipdbn7YvcbG2TkVnUjGLmsGJmkHL1f55l5RMFLK+gBh/GbHwcpAtW1yx8" & _
            "QAEKl8sK03QCCgqdfP695f60+LY7d4MbMRI5chFr8RRqlmYCidJcWhvRm+pydE9Cq+GKn4y1NJTQSYT5/cLt+yM+AIBmMIlYHkdczOGihvOFcC" & _
            "7VXBbLcStMbRu2twySCaYvpOuWvF+gxxY9BMYWkzvlTRNGuzXpkQFmdgydRZjsYnTzQXpXPOzSpuSvCwjAKqcAbRR516C2Jkq5QiAfJ8AYJNwc" & _
            "qRqEwx57RSVQ7vx630r5iQr9UmEz64/vZkfY8tWd2zyk2qzjX/RKzO1rQ1IovvYJ+J0DCX9z3vAv14Xt5kH09rNsb21z5eIVaE55/18h2mJ7s8" & _
            "hsE55c486jlvmFLsNhThxXyNFdX02ia5a9BPoBXYXLD+ccRNr7DrVM4svQRFxaoTK9YMs3WL9qQq0v2Zn+6ptqLIQiPh6jBN8fWS682/fKtU9G" & _
            "7uEnJjHViTnRgmfPaQ6+aZq9N93N5adfQqJgFX0himqTKEWhISvcuLs8CH6ZBvQDIH12IPNugLYOAYz9z3Lqt3+EtgObg+oqpm+CZFQw+dVHOP" & _
            "u7X4W1IdI+i4w/gZ1cBJnylx1dt2kc2sFz+iHe7y8jOKpm7f2ONIYKkhbYRuS6xVRVhqyN9UbRILZAxDUkZR7R5DkUmVuL3BiUCJ0mzLWFXkvR" & _
            "a8HxcoMroFUKDLZBbmHTWFY0rGrhkklYNZBFwjiCjQS2I7iKcI4GZzjEiENuWMjzbl0PLmpeQNyoK1u78T7hH1qQHSrw1YHe5ImyDh4rwQ0joF" & _
            "y76+tddqLfSmzLDLb1Sqe+6aXeqGYqUZBK8HfatGANVPUdwcxaX02JUEQWlWr+6PGcb31dDKmiaM6jml1WrlxlsLmB9BYchACXSl1YdNvm8ir3" & _
            "vn0aiSIsWSWcXoCD6xRMhlSX+/L1kOo9lYEPGMHLXynrlP5QfP2KXr+49bIAKZfNlr9fjxhK/8kXFUnt0yIBGYSUoNvjjUbCnQvC7560rCu49/" & _
            "5Xcfnpv0ZFY7QGpEBsBFGbKHJW/GUKwMP/TFcpwMKIjwNYMuum4OQ2ZDCksv62sv7T+yCJh+jf/xqrv/Ax7LVrSHMC8iB24zyWFqh5HCp5+dUj" & _
            "UtbLW6X8TQgtvaq2kWoPcRwD+LpxGymI2hhiLK5xx+JjFX5zaz8VNvKj0gqEcW5Z7RuubuQsb+UMU4tqRMStiN5UxOxsQrstNBOYbUEvgW4kJN" & _
            "YpyEIJVuGYc4CGVyp57uZ7ykgzGBTIyghzbhV7ehk5uwwvnGG7N0Z+9idRjQiT54jybpH36d1sN/EeUa2lWBmnHHzJsISBLeJcTKEqAQ77Kxip" & _
            "0lAFAQ3Iv1xzqg1fftLWXINKaux1t7IcqOmPXTLRl+6DgziOG0JzbVVxJk1AII8bGFGsXrmEtRqJE0otJgnsWkAPQQ3XuP32OdKsGkNfCetOeb" & _
            "S17bVT1mpvkus/9QryWX9PqQBC5Z4XeKd5r9eI4fkrA6WdaMAjB8HBOlv/YlVmfZSCOIJCxdy6G3jc8uw1eNM7b+Fjv7gX5LxPAngQIxGRZ3vN" & _
            "dRX8yzUURYgHOAWR+2xAZoXMCBOc5bfGwxQXEi4VgViQxHLTq4SNX32Bk//XTyCMkc4SdvQFoECki4ugalfhp3YKdrB2ZbecUpX19ww9bu8Zjw" & _
            "Ks20jGp8YsEAk6Eoxqokl8jT5Vn79x31dStPtjmhAsNwZbZKh0G9sfszbSbKcwNhF53CJLWphGA9VtoroxzabC5rB6bUx/OGKrP2CwuUma50wG" & _
            "KWY4RucF6WhMtr0JowEMNmFrGcZr2HQDRhtMyBj2v4f23DTDKzkkjlnICa+inIBsIBCbWBW5/eHXUYJg+lhJCW6Doq3t/sqsXG8S/T0QQxWprq" & _
            "kLW8F96628gOtPkOtxgHuXUO3r8ln5tU5qs9SW5SupVYxHA1YvXwWazhhI5Lo9W23Urhn0smFf0ufo0d2kE12a1UrN1a5TwmXJjkel3aT2iXBy" & _
            "3vpLHVV4Ga3BibhcoFo9QAWhdjhTJQKAKuiyUxvbl73X1v8meH/P3ePIuwKpgcN7IrpNyxeeN/w/b5intecmJitXkER5gXXZACW+3r+AIg4xAC" & _
            "mDfpl2Y61duk+YWEuKkHtZw/v6nlC//F0SMCI89gXDHX/rHg5t/XvO//SHUc0etvdtsPoxrBmC9Pw6KoiTsrvO3aHQAqvKTVypbW8JwVeyeb/D" & _
            "uuaZEpkDhVLouIGNXAmxwaJRWFQZKjAe3ZSehLUlG5A1mjTNyLIJJk2RSYHkFjERDRWjogRpdCBuYVBkuSa9ukJ/bY3JcEA+3GI8GbKV55h8As" & _
            "UE8jGix4h27EW2nUFknRBLC7uxRXr1LL35r2N4OnXrgg9QeSUZGoTcPPsIlC5dgbCzqhSTqqxhuZY1RpwAY/1nQhVr5W4pv55h7WuygbPwYe0Q" & _
            "r3/L+1WKgf/a4A4EGBBUSEhzW9KJU3ZJAkXcpN8fsLWyCkxjVQLi0n9Mz8J8A55a47b9ipmFHuORIUm8cQg2Raq8f7iKUraCwF2nEMsynh0FfZ" & _
            "WSYMcKun/x9ZrCQa5X6AQsFaPXnQFFWfFQz+uh2o0J04YCqqC8KFW6t0oZTAGzi4p7l1K++rSQ/I2E17z2Zj7/0S+hGhm6ZI5w4bXcOmKGDCkj" & _
            "/7lxbkFqXHQ/NzCxkCKOSTcE6WvwvyR7U/hJREIxUTzxWc0tP/p2js3u4fS//B2k28Qu3Yyc/iUYL0O05G6o+Ehm2TIs3ro5qxVIPOq3UHCdb9" & _
            "gQ5dbeMhpQ2n0uEnSksBLjuvrwXXvKoyDle/wrL0JbnKvglULIsOWFIZ1kZJmmQGGUQqmECEtM7jb+JMNM1pF8nciMiWREQyZ07ZiRzTBm4mnL" & _
            "PHegNo4YtMgRzzgMGf2zL5HMvQZGI2g1a6ksb9HFCbXrCTCIVU4BFB6BBmsV2r9Lay4l0ik3cWmtqyW25T3wqMGU0nSdENlSaVh/AOuD1qV4+D" & _
            "0bZL/MkNu6E+wqGhHIU2ddkwYUzSkGgyHpaALxLlCxU4QGZH4B1QB9ZZ173t71MyB1dd41U2rDWUuFCXaIYd3olwsh14l8bc0I6xiMvdeR1trS" & _
            "D94h+HXHqHx956GlPLn6ax6mBJei9g4lEKnQF+DfB2Sx8KojivSk4SvL8I533wj0aldqAuRw7b8F5P7h0n6u4CczHvIbl+rLzcsDfqG1PQQpgT" & _
            "LHjQUzVDzzFwWND93Gfb/8D7HshegEvPbnYN+9WL0NSdux84jvj1cRvtIJGycQNVy7Z9RwAb2o4Z83IHJ/J07c85ASiWP/HGwjxqgmSMN1JRJh" & _
            "bERaQFq4TMN1mTCnCIzLoLmf1nEUWo2xBaZIsXmG1Rm2yDBZis4n2GKC6BSlM6SYQD5C8hGSjZF8gi3cXAMCaajx5beBSNSfyNbZM5g9Taehde" & _
            "4URJH56GTuyoSLDClCxDJz36FTFzgs0h3vo8h8q3SGzVOHPorUByaq57YIbMX+pylAFw6p6Ny9pv1r2l2HYzrWiNHuGnQB/vdwneW1GpciLIcz" & _
            "hGExpcAYitRgNDRisEmb/taWi+LHjgTGqZoG7FqkGEK8tcJtt3TJMl2CCwliXzeYQXrCVpVKAkvTUgMupb6Tnc6R+C8JnwmhT1VG/cWfgNQQT5" & _
            "grVgp+7Utf9guVEtvxrZWWDg+lQEWKSDlO/CgShplw6w2KuF/wp1+23PGmgySz+9BZ4RfIW0sTBF5CxsnHANxrmXFFQql/j6smdlAfDeWwxXBm" & _
            "xiKh4lhTKgHJIp7/M01+/x6++SPfQzK7F7s5g3rHr8D93w2jTSyJdwNUpQhiL/RxExs3Hfd7nEDc8I/YK4DYsQMp97tEThnYqIE0FCpJ0JHru7" & _
            "dEaKN8iXNEYdxkWhcbqAEb626xNuHhhphobdwsAGNcSlFrN6zCb3qjC4wXHLEFWPdTbI7o3L9Wcwetq1sIPruLqiekL57CThtQDS/QOTakJ/LU" & _
            "C22OLdxxycZOiL0wS5GDzpwgBwHPUyf84RheMdigSHRWfhc6c8f1bgo6d4Lt/2Z17oq2dIEYx3hsS4Hf+RwTpkJ5KnX/3kCWWikBF88hMxTGjT" & _
            "EvrGJrawtw996iEK2RZg9ZmsdeNOxrDzhyYsr5/6pc1nJnes+iLkwE9ykgTCdXNRRUh/22+lv1UmX9w19U+Wlb+fdABcFKvBHO43rfoH6KtZOp" & _
            "uQv1SEAQPOUplqJIucDexDK3L+LVezK+8oCmv9Dk7tff7rSyiBN+nTv2W1uV9eYaMo3P97ssQOr/ZkrBFvfThG/3m1nj6tO1hxU5bkpLarEFSK" & _
            "p4/KOaUwttvus338bSjfvRzyvU6z+M+r5/4bRFWiBxo6xvEBUEOXFtuEHAVey59Ly1V7F7j1cG7pGAgUmaYWzkfX5P9GkVhpiC2FsUP/SUqg26" & _
            "MBaDe5/2aVBjHB2Y64lwysCRgLrKPOPdIzfd1s0OwFO3l5A7uE/U9YBL5Ulg9pAG+ux5MgYO/meZEzRdeEEtSgtNkWHT0U4LXmQOneQZtkirv+" & _
            "UVArB5UAzVwykYr2R0EHqvBLRTNFYX2KLwyqHwaMYhAAeXvELwyMEGKnSvINEa0V4ZeGRQPrTfaJmhyIVGA6xWZKkCmlgiR4lWFNjpBWSqARe2" & _
            "ueOoYna+4+nTVSXYL0sBVIa3FFvrxbCOEGquQ/ncXi939d+9CyC1br/wVSGFV9312vOXS339K6tTqEGVgHHq0EXh+rkjJUSRJTKGLI54y72Gyd" & _
            "fGfOk03P+eu4FeZf3tmKKoyD+y2mNiHBvUxCljJ9TGp/y0xWpv+Y1TCFZbhw4KoBAoQArrftcCGdgClFE896eGz1wWvvmX7uDurz+IeUxjTvwY" & _
            "jX/9m7SPHcZuDrBxC4kbrmNOxV4ZuKIHG9BBVLf2jdrD8fFJpGB7hauPf41ClDNEXqCNNB1Lj5Wy69H4yI8loFNhksMog1wrCuvIQAwxVhK0JB" & _
            "hpUNiYXAuFcXEFp1wcHyD+p7EKjXs4n1xVd9BWxU6WBIggaVJc3qafbSEzXUhTJ3xBwPO0Eux87N2AAPdTb90rwQ+KgiJF8rSGIGoWP7gRuv5+" & _
            "rxSC4qgpA+puQFAEXvit0VgvzKKDAtDlJCXnJlSIoO5riXYBqHxiaDUBSZB4BvCKHrcHZWG3K269dI17b2sS+Wb/OrSvi5WqBQLrwcBQ4xDsrK" & _
            "2JfR2wvxJad6JYoTkVPrUjUxIkOPxW95VrymCHkHPdmdYuRZCSYy34KeHtkXKTVhpiGPfh1lcnTI1X+dSnDYfuPc704jHfcFOAGTnlTYD4ofZf" & _
            "yIxl4oXDevRWMdXig0I+WhZQQYGz+sHyX/+ad31VLFz6LPzOpwy3/dQsH/z7HaJnU7Lifnr/9+9y+DvfRzIeYzKDxAmuC7CqeJLIFQYpFbvnKv" & _
            "ZKwLsBEnl3xG28i5/8XYqOpSENtEpcAFAiCqsotCLTytOA1ZpcLL41Wkg1ZFrItCLTQmEVVhIHzVXigosSlZRh2tOGFcQURGhxSCPHUYYJvpyZ" & _
            "mqsjMa69LnE/kwQ7GaOvnEcWejDxwhcENghh7hWDrgvxdf596f97tKC9C1BMyvejU+/712MM7lF+Z0AHOkeMm3OIriYdSV0JBKH3lt0GATe6Fv" & _
            "8IiqLmJgTEkOekY0NTASbBNqYQohJdQwL796BTSDavcNutM2S5QdWJ/twKe3TvIb+iguylNgjwPkT7r5e5mhbYIctBnisZVuWLVCdSBiN2OPXu" & _
            "C3eWYARJrg5et/pVQKKmCuqxACBW7hGhkZGhu3uKN9455NSnr3LNNrjn7a8GO0a5yZHkhXFkoEVVAOSE38F+NyIblBEn0ID1E1YJrxUghRf6Uu" & _
            "DFNb2Uwm89dRSY1DUuTZ4Q/tcvF1y5z/DP/1nC8a2Ma0/M0/++f89rf+Y/c+LAbszmAOs5D/zUCETFqBoikFAKqWLPyOui1VbnSHOa9Guf4uRD" & _
            "f0629wh2uInWYIMLII66OwyDdAVCjvPAsycgKETFGBtjSDwBiEKbCE3iEUGMsVH1kBhN7GoPTERGRG5jsDHYCEcdEbuCLCIv/I1Sqbi0X4GcO4" & _
            "sstl2U1hQ+qOaFMJ+Uwi1FWgv25TsFv2b5y3iATivhD6ig9ns4jvj4QhVwzFyASHsXwAQXISiGgAgqd8FB/sKjgXANweL718s4gXZuQZ4zHlui" & _
            "2IKOIen4Ha8cQmjPER1cxC7nHGxuceDIFFlaoCQ02tUxtN0h08Hq1138kFGjJlP/J/l36XyH3HampsssAJVl9wd9pZLDUqj9CVXgoO6L1L9bPN" & _
            "wPn6kCEBG+8E0ssVhiNA1tGOXCa98+hT13noceGXP8LfehoibapmAmpJMCbQPvPb7cV5h4dw4t2NRgcuu+JAmLJi6S61FBSTXg3QCpWX2puQXB" & _
            "RbApEFnUNcVnfkn4zXXLt/9YzPtvK1j/as4X97+DPf/11/n6v/UB5onQ4xybNNyMA0/Q6WjFvALw038lZBA8UaQLsEVs/eLf48XlCdt7X4s2KV" & _
            "Z1XD150sCqhFDOYrBlILC6QcrBeYmd0jAJOQ1ym5DbBoU03XMStLjXC5ugqf0kcULvFY7jFIt2PiRxLM1R0yuACP3SBcxs2wUmdBA87/+H4F9R" & _
            "E7qiKN0BKRx0Fx/gs15JiM5Ka++yFEHgJ0iRectfBQCtF/xSCZTBQO1jAQUULi5gy3MJ/r5HJ/XXTFGhgLr1ryuCIiObFDQbXtiSrhc9hc00zO" & _
            "2DhRjOXuOOY5rudMs3mwWBdrJX1ilgw0sV/PeWv64MKnAu1OS6pinC8b1yKQvQqBTAjqqicALySvCiPLvyy2tndh0S8d1gXqmEC4nEelfAEZAo" & _
            "LLEyxKJpiKbYttx43x6O7l/nq3/1DPnsIvvvvBdtRyAF2bggt+LWvBYItNov3tgyuzviJ96hYMnWa0hcHbauCXaIAeRgawrAxQZsTQH4R4rv1l" & _
            "Kc+xPhZ/7A0v464T+9L+LG1YwHLs7w9N/9Md79qz/PO9/0WpL+GD1KIXbQ3wZfWimURG7MdxQhkRvK4QKDChvNIKM10t/+Fq4OD7N18HspOj10" & _
            "JGhpkJnIM/Ts3BjgAqsSOdpvN9wjRouD9VoSCkkopIGWBpqE3MYUNkbbxMcZEveggZUE1zDq0pDWlyY74Y+d5Y+bnuY6ARLs6XNuRqCS0u92Al" & _
            "p4+OxSczYIvHcNrBdk0Xkp0GUaUOfeRZiUcQRbBhBTpHQJUqzOSphPPQZR1N2OWsrQC7wtP1OUSqBCDLpyF7xLsDN7UIDJydOCduy3f7ONS127" & _
            "vSSLB50xurLKnbf3SmEtRfH6iH8pahXKDgQfO4xwaXpt9byuFMpj1MOD1b+yUciW/63eUrVXhmh+ZevrB6w7BmUFU/l3KYU/uB5iK7qmSOEQgG" & _
            "giW6DSgkanyTveNc32449x7uxVbnzLNyIkYEakuXYcAAbX5adBu3lZ2IGhd1QxOHcW/fkL/PPXKWxsiCwu1VcIti7YHvq/TNDzV/rdZwkyMJlz" & _
            "CXhB8Zv/HT5yxvJj3xjzEzdblk9lfGTpBooP/1v+/s//NK+78zYYFuhxhokTJI69K+QKY8Rbf5cqbELSglYXm+xDBufQf/w6rj7yAC9uvp2L48" & _
            "MUScT0NCRxKG4Ku8GVombWkhsP923kAn+q6YRZNTCqQUHi0YDz+zVOKeQ4pJBJgwLv40vi3QCnBCBCglKQJsQdiLs+FtBEXTlHrAeuUSP437rw" & _
            "UNsLXxmUy2uvBWEMQl+LAfhUILlrTNhRR1AGEb3CqAUA6/GHEkGYWkqwhPwBjTh3QXzGwNb/btxrYvJaitErFa8A0mFByfXS6DgFYAwibWTvAf" & _
            "QQmuM1br11ljw3O21mCdf9r6UBDrJVE+m6F75Dcl/JD/B7ozYXoJ4eLGMAlTYJLkE9K/BKB78uDuDO+rqTlZ0XaevKJAQ8HCKIsCibE1vDYMty" & _
            "3ztvZ7q1zDOPvMD0wePMHjgK5hJ5obHiGnycW+bSZAwN3cMR8foW+h/8FD/3j/4KOWP5ltdAYS1RXYi9IHtGkMoVqLkEaPk/K4XcYlODpSAaW5" & _
            "74KPzQrxnWBH7h9QnvS3I+u5zxx9/wRl7/Oz/LP/65n+L1r76b9sSRSGoEG0VVfbxSLiWYtJ0CaE8hM4vY1kHINfYr72fwyffz7IPrfPbLu3nq" & _
            "bEwUaxbnDd22QzkGqu5HlIP54oTdSsM1F6lm6ecXklDQIBf/ICGjSSoNJtLEqCYiLaAJ0kS8hQePCkIMIGo7JRAlkDSxq6vocR9pNZwgGldXYM" & _
            "t4gC/AKYJCKErIXUbsg0DnWS0DkJYCb3PnBohXCmXgL0+9WxDchFoMwSMFW1TCH5QOtZ9B+ZS1CrrAmp3pQ4cGrssqmMIpgMhteNVoub1uCmxr" & _
            "AbV/AXs551BjzKEj0xS5Lucl7vivULIBvVyQKyP6MlRQM8ql+Q2/Wu9+A9e39sc7NYd36kP+MLSollxNtaOGt9VObke5gP/4y6qUqFBDEH4lPh" & _
            "hoDIXJmQyF2X2zvP2dJ/jox5/iyg272Puq17Jx8VmKwp1tyHMXAmZgmNqvaGYpq3/3D5HhWZRK+Xc/sso//a1FVl5j+NJnICoEHYQ51AWERy1j" & _
            "ICGNqKVSEGUVWHi45Lj2sNucVvzGL0f8+b2WH3ib4r8uwV8OC363UPTe/gbmX/MG3vHAY1z5+Md54dHH6W9tQ9JAGi49KCJYo5Fmx1n1xhQSt7" & _
            "DDDoy3YfXPkPXPc/nsB/nlx3+AP/vj2/n6+xXf8Ta458aCxVnIleJaH18EFKNpoEVTKEsu1ukvK0BMpBJXpGKFIlJo1UWrnIyCAuOCjEohkcKa" & _
            "GGtyRDLXsoufdqysC2CaNhJ3sc0p7GAV2diCThc2C2ySuEAZUJaj1rZSyDiFPR2Mg3OLd0asodqaSKhDqDVk+SDrdRVnYFznYVmy7Z87YtIaWa" & _
            "v/nIuxCRhxCM2qWmdiLfjmz1asYE3BZJSXAkniJjZgDEwfhIUIvrrCnYctvdk2w6H2BMFB/F3fREDPr2TNK4MsXqCvQwWv9M8vpitlDp+opD7e" & _
            "aZ39Je2I/O/kSEGk7GcvdQWUAYsy0OgVSLiHVZjBEgqZlPJ7SHCkoQqULkhMzKRvefu3v4W/+OMv8sLDD3HTjbfB9B2k48xrMp+uH1sW9gmd2H" & _
            "Dh+z8JV65g4zuhPQUvrPKzPx7zzz88Q3E/PPRXEHnDEwRefE/ODmXgOwUl1Aq4cbvuZu4oA3XPjTWghNgorj2g+A9Pxhy5J+F77le8fi98fDXn" & _
            "K5cFDtzDgX9wD0cvnWLrwc9w5UtfIr962X1/4qoGbUuQonB1Ab0lpDWNnQxgvIQdriNXPwzLv8LyyTfzW498H7/1h2/nhuML3HEX3HgLzC8VxD" & _
            "OWaauwSQtjYDwWssySaiFHYW1CI3YpPBspCt2kSCyTuGASF9gYt6mtAkkQSbEygZAOtJm/fgf7URE27kMzhdEIefxJZOkN6NOPImqq2kHiLVAQ" & _
            "dFvuz9rGDFHr0KjhrBe2lu32G8oJrvLTiN2GEvH0YmH+QOlmecypIv8zKAK/EYMC8Ki1UiphylHVV2DZWbRjlQJTkA3TcsyZjZtug5kIWTruWI" & _
            "jPXuGub+o61090TbkFpeg4JQlfX5Pr6q0hkF79L2iAVwjDUWYMytZzKeXd4geDlO9+BVVStUzY8oMVFHGNQ/X3hqCfstWNLddTfHMQXgngKDQj" & _
            "5ab8REqIrSWxOZMB7Dq6l/vffhOf/sSjDI69h4U738Zwe0CmlxAM40xxcC/smhUe/3tfg/OXXUP/4K+x403U/jeRPT3hP/+LDj/1nxJG91ue/q" & _
            "wQGYfa/BxOyppaTw9mjYAORUTXVX752e31UtBAXFl4wkm1qTj76Sb/9uEm+2+LuPu1Cd9xFE6va545Y7mYniB+/Qm4+4PI+SewzzwILzwB6yuQ" & _
            "F1jcEBKSDrTmkE7hYOloGzvcB6NN1PBJosGPoFcWOPnsqzj5V2+EmfuI9tzC7uMd9hyBuSVoTjXR011MZsgzi9VuM1ulkIazfCkxm/E8A9XGyj" & _
            "yoMVZNgDFIjo0yYOx+SgpqDI0IOnNId9H1PwzX4PLz0DuN/spfIHcvILvvxW694COsxltQzwVQ29WOdcfWXMSgaMPGqu8xCPP8CC3WWkqrTqTB" & _
            "KI8O6kjAf68PxBIsv1LeVa21LEs4T/HIoa4AfMrWP5dg9UzOuD9h2/jTjVo4qNlDHTlKkUJz4yI33ryfPDeuAE6kzPtXEf5KRmsxvprSeyVkUM" & _
            "MLAVGUyMKL7Y7fK00RB2eh7HF6JV6wcLdKz8Bpkh1ThD3jq9gdeKGCK9ZBG4U4xVxHAoQ5bC4gWFhDbHMm/YR3fdd7eeCvH+H8yfPM7Z1nksWu" & _
            "0EfD3kW49aDiMz92AX1qAxaPwsavIPqL2D6Y7dehjv042w+u8Z//RY9/8u8b/LqxPPdJiFLxaUNcFY2VSgmEGtu60GtfXWS87xCEP3T0GV8zjk" & _
            "FjERmg1iIufbbJpS+3mbq5xZGvS7j3xojVLc3ll2C42cW0Xw+veT3cs4EsP4t9/stw4Sns5jWYbCHNWWzSQZqzSG+v+65sghkOMdsbyPZ51PbH" & _
            "EP4A1hfRF+/g8lP3crl3N0wfh9l9xPPztBZbRAvQXoKZPUAT0hh0E0a7BXNYoXSCzaadHEYgPjtirdMFjHAR7bTADgrY2MKursD6MqxdgOXnYf" & _
            "A0FC9hP/t55IYPwvx97lgmc750kbqiHFsgnjCE0p+sKVTP9x9cgnKfBYQqAZZ7wQxKwFRuQBBoVzsfOAejUjHYQE+FVGigVAReufiJUC57E44X" & _
            "FAqUhfymIB2OWNMGhcKqDpAi8SJybAkupRzqDNh/aIo8NyRRCI5LJQf+XJV/QPg9GM+aSNYVw3WiGvz/EonXDP/1/+IdS3v9G0ucT034615aQA" & _
            "hOoG1JCloij/BXZxkFjFcG4WClgraOHToyEGPQAuPhgCM3HOGt734dn/izLxPffRy129BWcHCfcPd+4ZM/dpL04QzZdQR76V/B+KNYZkAKOP2P" & _
            "Mb29qMXvZv1T1/hZpvnhf9fgt6zl1MdATVxcBy074X/Z+RW6xUyZAnKNIaa2UWvpoLJxxHpFABJNkEmf/sPCU4+0YG+Pqbs7dG5t0DkO/fOGyU" & _
            "kwq3NY+wa44w1w+xD6p+Hq89jVMzC8hs0mTmrbu2FhiqYU2OEa2dYR7OBuGA+R8RYyXkG2fxu2fgmutLBqgSLezSA5DM0b2ercwNXePogXQLWg" & _
            "AdJsIu02ttVycB4LorG5hrSAyQS2BzAcItkYm16DyTlk8gI2fwbMRWAbxw82cHtHg33+55DGXugdh+4xZOoYtrvkquQiNwjQFhPIh67Kz2ikNE" & _
            "YCVEog+OXVzqP03csAdi0OEIRWwsar+f4EOjKPIqy39I64VPk4h1cCATkohTWh1TsomvC9ILrAjFNya1Ex6KjrNtTsAexeBV+4xt03dZia7TAe" & _
            "5EgcFJEXfKV2KIFKyCspL5FBKXmVCxCQQ+Wq14r7hZqvLjtcgdIFkFLQg49W+8bypdA/Xb3mAIO3/nh4hkU835sASnnl4r+3HL0cbmoIBipDrF" & _
            "wQKzeWBEsxGPGeD3wzX/j4X7D50inSuM94aPme2yJ+5W+fYvxAihzfjT31I8j2H2JlDrGFD1w24am/ibkzQS2+j5W/usDPjWf40H+Y5tPvNTz9" & _
            "v0EyD/kLv7N0sOzXd4gZxx1vCsoqooACaujA2lB77JdOF76K1qLUGHtlQP9Ci/5ft5BDTaITbeSGJnIjsGpg2WI3uhDdAYfugKMAA6RYRWWrqG" & _
            "LAtDUsWUUjaWJE2Or3ubZymcnVM7C1jB0PfNXdCPQAMdtgHoPRYzASWI1dBF9aYFsuRWhjsA23sY0BMwE7QpiATbE2BTPCwYDUvU6GkAEaS4Ik" & _
            "TWyyH5IZRPWwNLDZEIYbMPgaLD+NGyveg84U9PYg3X3QnIN4yjftjNx5FxOsH7Jigx9fbv0QH1A7BGQHtJcwXESFTViz7jUfvlQMriIzkIKUQc" & _
            "PyZ+w3rQsKEsabheOYAjtKyVKNxJGPAUSw/wh2Gji3wqveN02w6qV34mVAeTmqvJCq4Kfy7WvxiUoTVHutbsA9kneyX4/r1T5fKoAaxnKC6vXw" & _
            "TuxVD/KXBwqRWmtDZJLSnRBxxwJb3QcLJrgF4voAglKI/FbydWxECOloxK5DB3nXd3wTf/I/f4fR3m1+5r8J8bMPsv2VMXLzHdjTP4Ss/ylWls" & _
            "DmlFUJ0nCW/KkPYu5KUAvvZP1zL/ErP7SLD/zn3TQ/aHn0tw1seGiTW+/zFy+z7k64i50KILCMmBAkDCWG9Qqv8vZgRIEySJRBOsQ+H1M8l0C7" & _
            "iextw+E2crgBJyx2ZNzgjr5A2oNmDzt7BN2CYsowPa05MG2ZbSjGo5xLFza4dOYs65cv0F9bxmytwmjoshjGb9bQwhsEyg+qxBbYfIjNBm7wRz" & _
            "7yabixy8sb7aYJx01Qs472ptmF7rx7tLoQNV2uWbkCIWsMUgxhsobNRpBNYLgOg2XoX4X+FnbZTUWWxiz0DiHdE9A7CM1FaM74oqAxFGNX8FNi" & _
            "2SDw3oJTwWVsFRgMQUBqwi6qYg0KsYRQoh3gffD/y8CiikFpx3OojEMDpWvghdIWkGVkucFEYKMERROOH8Kk0BmvcOKmBdI0tP/WhNsLv1JSCn" & _
            "/VCCS1h0V8/KRUCtdnA67TCyX+rhhNdrwrDuSt4bUdyqXcwC7Y56iwgrV3B6sgR3XsEDj0iROUVMwq7ju8cvCVgA5wVWnBSFli44yyCPQ3t/im" & _
            "D34HD3zsr1k7+/uMZg/BuTYytYw99SEYPIiVXe4mUFkKR8HSADNCnvwA9q4/JFp4NcOHn+VX/+Yyb/v527n7H0Y888ua/IzgRlbVhN46yF8KfS" & _
            "gCQe/wVcWGnnj/KKPbxmni2mqJ1oBy/k5iQDLXmHIuhbNDbNJC5jqofQ3YHcEJkJZxAXhnlOlb4UqSYLGcyy1bcZPtY/swh/cRjQ22P8b0B07o" & _
            "jC+bzXLXQCGCa0n2RCUop7zyMaRDNwUoG/vYRrCMLaw0XWAriv3rsStqUjGIQajlxfMUNleQ5Zew+RDJtmC4CWnfCVprHvQsElBFNoL1Z2D9CX" & _
            "d+jSlo74XeMaR9GGkuYFXP8RKE3gKTuQo8G4TcP6zbR2H2YOiOEBty41U6TwUE4AlJqyCf25EVCig8f13ilUCEhMGlXqisNZClFIV2NVMqBpaQ" & _
            "I/vgUsGx2TG79vWYjHNajagmZN5SqxALqEJ6VVFdODVVugiVkIuXnp1iWCGGENd7JfUQ0oA1/736d/2hav+VwK/qT8TutPxB69ha7X/A/0HwhR" & _
            "ATEBSGSNytisSWAcHwvEjHzCzM8+1/97v4xZ/+V8RTI/TsUbj0e0h2DmTOQW+JKCNYCKKMs25WOWj56HvQxz8MyZ2Yhx7nU+++wJ6ffR2tfzBP" & _
            "9jsWHkp8ZaC36la8/+9qxDG5UzKO+xx3p4PLUEvnGIOLAIdCyxqcVL7/H99RF8eOGbURQRK551HkRtaOLFy1MA3MCywAewQ6sNK2jBuWWIPJwO" & _
            "Yai5AjTKsucdwtCwsbDcdU044dE/BU5GaAtP1KZcZNCOtbGGtHqJKFRrrCHd+EWhxfczMYWSYDi90GNoD1MSyvwNXLcO00bJyG8SoYP+ClsQBR" & _
            "rzpgMXEKys4AKW4SycBpuHQD0jXYfLq2HZeguRtaS9A+4I5V1mVQWbgSagaMXUMAARN7/96WMQHcmtdjCXGCJL6EWynQETbSjuVJRVilCbO73a" & _
            "cMdjJEpzm2gbvPzUPI7ll4+CJ3HClotBukI7dPnUGss2JVbomE1wI6qAt96b5QM9i2+nxddEuLfJ1cW1vSr8XBqQ8RQ+cv1AIG7tUdvn8ZEwyG" & _
            "dof6cVrH+u8tyRh9bED501VOWaOURVlxHXzi5qE7ajxfJmzARsJoY4O3fvM38oWP/TnPPf4s0e2gd++BC1cgzA2wtQXAYs0ASGlPzdNZ2E8SQ9" & _
            "z4bfTuv8dkd4RMTlP8lxFT5i2Yty0ys7VJ98oIpQwJBbFoYmWIxBF0l/tFFJFqkEQxUSREUUwUqRJKRkAcW5rNqJT7OFHEsSJKIlSiiCJxrEgN" & _
            "qeYkxA5dS2K9mykus4X4obcOrqnIEjfBtkA1LK2G0I2EhkCsLA1licVlVBoCbS/sbWAKoeefX/+vDwyxTERIsY5+3TqOhRz3c1sLk7ElHUC+Je" & _
            "RbFj0wqNyC7mI5ijH7Efs6V0OPe1idYYxGGYMxGuMRlik0eZZhdIbRKVpnaFNQaMskT8mz1H0OV3Of5QWZbWGTObR0yWzTEZ6MM9I09YQnlsIU" & _
            "GKO9PjZoY3xCx7EiFYXGWIMxFq0NhdFo6wyh1pbRKGM0GGOIoN1waMe4yb5WxY67oWw0qdCdTQukAUIDs+swdIDzl7nt3T2MNjW76qRXiaBK35" & _
            "5SkMXLTGnxVf31lxvk6veK4aumAkpUERRlwAHlePDSW/AQvy7gdXhP6TLU4FWpkJxmUf5wji/Rt+fiyDBDRZKyDkkqY33aIygDqqBgcA+87xpZ" & _
            "yw/85I/wzz70QxRXNpADN2MHa7BxHqRXXqgbKppy+Ja7ueE1b2fpxrtRzS7jzU10OsGKYXVqL0XzOM0oovPCeda2E8zxiANz2/RiTRILSaxI4o" & _
            "hGFNGKFK1YEUdCFEESCbFnM0oiJ9zBvYlEaMQRSewju0oRK3c9seS47uSwblIPaxOow8t+bw9FjV9nK24+AIiL000c460RMEpQyvUpaAUSK7LY" & _
            "kisYenCxqpxC6IrQwY2507jQ3shaRn5ysjZCETwf/0i0mxcQIa4XaBHsLq/WbQdL1zHS+tZZwd0z8XES6zMk2lIKqrYVm3HgMdTWgHEl3HmhyQ" & _
            "sbarMojCEvCvIipzCawo/zckJdOAH32VkPxzDWUBQanXtaNGso8gKtC0+RZkjzgqzI0RbiOCLGcu3SGlcvbHH23DbFWKHaLazSSByDCXyQzqQh" & _
            "uNLyce4KJY1FHZ/HjGFquMmRE9OkaUGsIqgh4AoV77T0FQqoUEJp/amEUwIUqPxvSuvr99ZOhRDiduIVQBD+ev5fxM/JqyMB99z5u1Ja+8rqU7" & _
            "EwQ00p+Ie44ZRGGb8xwFin2ZT11tUG9BZ6BWxZKKFQpMM+t77qDr71b7+f3/+FXyKabqP33YEM17FZhqgO1qR0pqZ447d8L0fuei22t4tuu0mk" & _
            "J2SJJcu6YBWzrSnS9ixRHNGNLCfiPtc6u2i09rFUDEgaMSoSGkrRUA6ht+OIOBZvZcUXc1AqMPHKL/YZIqXE8x1I9Vq4P+EGSo2lVXwku6Z363" & _
            "cvKGVbtxiqtsj44yhbZr78y14w3esxYMWSivd2vBKIgJb1qMtQEihL5FuPlY9leNhtrbhqSeMjzZhS2F1NhFPcbm1cfCTUXFnlyqiNtRgMGkOB" & _
            "xYrBaIMJKC52PR+ZNmTaYU/bsBjjGI8KY9HakuuILFcYP1hEG+sLNp2zWhhNmhe+f8QhD200eVGgtcFYS641hTbEcUy326CZRMzMdThxdIovf+" & _
            "5FtjZTVLeFzRPXlh3FPkjo70dhsOMU2wXaMermmzFXLQebI2YW58gzQ9yOKpGqWfrrLf9Ot8C7C3WASz1lWLnX5T4p0UFdK/jnpWX3LoCtdEO5" & _
            "GavSIEt1CCmPJeHoPr8XfJoS/gc4g9+IxqMBLyxaPOQXcbUB5T4O2tG7A2KI8EWSSuhvbvAdP/AhHv7s5zl98hnUTa/C7H8V6tzDGLNNb2aae9" & _
            "/x9bSXDnJk9yxvfvURDi72aMaqLFyqYpuR067+d4XBSBMlrZKpJSy6kipKG36vo6rQZ11tukpQKq2MFxwHGcufwVp5BBFgXlh5a3V5I0s4SPX9" & _
            "FXSs7mN5nuWG8p+nissEHR7OLXBG2FoctTpv90JVI+XXsizgCW8X3LBUVfNDK5RYkl9c15RS+rVlcdl1uz2UAltnHa+Hso7f0JVlh3tgjC3X2Y" & _
            "Tx4oA1Dn2U7/WvQfU+EeHa5pC/ePAZHnpmm3tuT3jyyT5r27lDAkYjiY/nuMi1ayoaZtgesHAAdp2ARy9x4kBK0mq4Iqr6NZf3xrNkC6UycQHB" & _
            "OjKo3eM6Eij/XVd2H/ZOWLPS4IQ9GRCA1BY7vF7LG8qOU67X+O24fSix5diq8AViTXlCSoE1UtZOuNHw1vcCuNcjAe17AiLjEEAkDt5iA9QraL" & _
            "U7/Mi/+af81Pf8A/IrV5H9hzG77qQ3Psmr3vwWcl3w/rfcxrvf/Gq2+yP6m9tseN8P8f63CFEUlcKkIkXkF1opIfJEjUHolVLE3s8PsD5Yb2Ms" & _
            "hbceRhtXEOw3n7HVBjTW+jHkFvwGrN8oh+xV6fsBrmDFC7ubpxCUgI9U11+PQhWZc0NqQ3dKOrbIIwPlgEIpYBrK6mbzcuDn3mM8TLe2vNYgNA" & _
            "59VGHPkj235pOWQWavderzJndu59qJEdCGLfsI4shxKZRrIZSW3bkWmqIw5IW7J1obcm08K7LFGEOeu3hCmufkuabw7kChNXnuikKmu22+7f4b" & _
            "ee3N+/jwr/0et5/QPP78mK2BQbraBWESUw25LHLYGqGWQHdmMUkEZx/hhne1KMuGpX6xgSpPdkD+sMfC3gz/e+V/1xk1rrtp9rq1rQuwtfVegO" & _
            "qkdkYNa4cOFv8VvtB66+/ulztGKAZSuA0m3uI7BeA0thJBRZbIGoxVRNZilPGEoa4/wBiLjRz7jYhi0O9z4+2386Ef+dv8yn/6f1FJTDw9w+2v" & _
            "fjtREvOv/9H38fr77uKZUxexFie4XvE4VOFmE+K1a1QKeSXY7kZQCn8URSWLsbvqylcLOdtI/EAPL0EmIAHPsmssjnnXS7v2NNPuRvvcs61ZKr" & _
            "/IO2rE/Rq6YivK84xUON9aWhW8IpDKmngU4HRQZbkD3NwJWCwocePGLOWmVD6VZkShtdmR13ZrUUMh3gTZ0tr6rWzrezEoBPcHpaLyc1KpDR80" & _
            "dvcuipUrK/dxBRFDFHmaeauIIuOUeqHJchcM1CIYq933eOKUyETeDVFuP3rjl2Y5F66scursJe657Rj/9ie+n3/9M7/ALcc2efwFyyRVCBpLA0" & _
            "zi0oKTMXYSIRaiRDCrOd3VU9xw6zHSiabdSMoy33BPKJVzDQmUir1yAcI+QOqyt0Nq/ZOdfw0BfetR107kINcpgOtrge2OQ18X7a+ey3UYV0kI" & _
            "wrhNifGJOQ+3EWc1lXWwXBnczbLOuqgIYmvQ1jfu+OAg1qcKo4jt9XW++QPfzlMPf5WvfvZB7rz9DRT5mH/ywz/A3XfdxteePUun7RY8WLTKau" & _
            "DLdpWDfioq4Zg7f9m5lrLTBWg1G0S1ZUpzB9E1gHFBrCiKaLWauJcs4/GEPC+IlNtw2liarQ5R7G5BCGI1m03vllRWv7q5UllLgTQr0MZtfGud" & _
            "1e91Ypq125cBeVYAqnR3LEIS7kXtvYUJ5sLi8uXueSeJKiEExpkFURipFEkUCZ1WUpbIaw1Fnpen3Wgk5dYKiiHsp/+vvf+Ot+wo73zhb9UKO5" & _
            "zUp3NWzllIgIUEEiAEQoggMDkajAPOHucZMDbjiG2MzQzBYBtkRDAITJBQzjkgCQUUW6HV6fQJO65QVe8fT9Va6zT4zsz73vePe9XVn91n77XX" & _
            "XqFWPen3pNqTJ+siG49J0pQkjlEKyqIky7JK9Y20AKVpOyVtPIjCwmAwxBalPGsljCH8BpwE6TiFaTBtF2ms0VhlfbUmSdTptBPSWHPbPQ9z1K" & _
            "Fb+PUPvoMP/8UnOfLAjHufTLF6PSpdKS7BchF1wNG4zhGw05G0NeOvXsXZp8K6TVPY0hF1tBcYWgSNDrEIygsmjfaaQjMAqGlueqr66VyAhtCo" & _
            "AvSoTL5ltO3XUKM5qFq+gwtSnepkivqhBWVA4TMCfUSRanIaFSL/5GwaB5HCWUdYUr5qmrwiASWsk+C1SEOkrdcCwikczoo6F+mYN/3CzzMsDH" & _
            "Ga8KF3v54zX/R87nlwG51WIogyvkxWsBurCjqqBrOsE43E+tx+D5YFaaUqjUbTbqXs2rGDQb+HA5IkZesBB1AaIQTlHHESUWQZjz39BFoLQr1q" & _
            "zXp00sKWUgmmlcYszu+hyDPGeUnaarFp0yZ2bH+KLM988NRyOzc8fKVEe1q1dj3pxCS2tKycSlDAI488xpNPbGM0HjM7s4IjjjictWtXATAujX" & _
            "gulGJubi+79+wljmKsLdm4YT2diW5tHipJ3Iq04vFtT1HkBc5ZoiRhw6YtMj8KIg+UJlrxzJNPYkphSqtXrWLlyhXSsbkoeOTHD8vvta7xDdew" & _
            "WwPmoiM2bNzEwtweBv1FANrtDivXrK3WXhTHdFsxS0s97nnoAXbv3oPSmi2bt3DYEUcSTXbZM7fkGbbonxUm4EFDa/3LWaypzTVjvIbg599Yx9" & _
            "REh7vvf5RTjzucX37vW/mrT36OI9cscP/9t8DEUeipQ7CdNbjocLj3acziEuaxhzluyy7OedNRDAcFU5OxCLko9tpkaIyjvebizRql0FGtVWpV" & _
            "r8Eay6mWcMN8qgk1rBcFOOXxvCq6V9WcQlXtwZcTvjAD777BA4FO1Ingpgo2X2ACVfGQSs1sKAo6ZA7qZcfHX5xTFmeceAWsr5QSuF+k0Q4SrU" & _
            "j8ZDkcC4MxN95yG1ddcgljZ/jABefwunNfyr0PPkE7jQmdjqsUZC9lrLPCXZSYF3KRIfVUgCsLPiCsnnSlFGkSMz+3h9PPOJNnduwmilNUMeA7" & _
            "3/0WL3nJWWR5gbOOqak2N999B2e99GyiuE1ZjPn+97/Li886k7m9SzinmJ3p8oH3vJ1LLrkcZwvOe835fP3fv8pprz2fxx7fjm51pWNPJZVVZZ" & _
            "7oKKYczvPFL36eN7zxAqyKuOG66/mzP/kY1992D4NhBroFySTrV3U576Uv4L995I/YsmUzwzyjm7b4x3/8DH/63z9Od3Yro8WdvO89b+Z/furj" & _
            "FKWRDsXGksYxN994M+ec8zpsPEMx2svRRx/CjTdeC2kihVdxTLYirrziSs4//3XodAV5NuLkk47lqqsuJWm1eOKxbbzotNMZ5XLtYs/XiT4i+c" & _
            "CZgqnpLg8/9CP+8i8+xqc//XnAcf7553HRV7/KUm9Ap9OmyDP+6E8+zL/921d4cvteTJGDLWh3O5x0wjH8zu/8Due/7rXs2rNU44ir5AAAbB9J" & _
            "REFUtaAL1CIAoXgrQhqyxANYTFlSFqXHDoxnEpayLJmenOCWux/kpS86kQ+860185ovf5KBNim0PfYVjtp5NZ3oLo2wHi/0pyt48h52Y8uJzjy" & _
            "LPCkwrrZ5hKAOnoggdRUL8ka4a5EQeD2iGAlOZBDVhL8cSmqp5TcNVFTACvTZYhefCcUNn8CeqQyYDFqCCzlnZZY1TVlGE9QU45Sp3F8r7/J2q" & _
            "kOMQOaiVIvYBMXEMrQRK47z/1zHOSgZZQV4W9IcZg/GYpV6fJ57ezh133MEDd97EuNfnd371fbz9gnO5+/7Habfi6kZrECwQstjvARiLGra+XJ" & _
            "ZMXFSFXFKBNM5a0kjznf/4Do89uhO99UhKBWbH03zu81/kzDPPEts1tDI1hlx1YGI99BdxrgZ8LOLvHmaOTM0ChlJ3wRj2LI3IykmYXCn1mmJv" & _
            "QyldVyZSQDbPYDAiVooLL7yQ97zn5ynT9bD2MOhm4DR0JtihLZ/7yuVcesV1fPsbX+L4k04EkJJgnS0MZtZhWjNc9O3L+YPf2caWA7ZirCX2ku" & _
            "cv//rj9MaaeNNaymiKsr0W7ddFpBTOL9Yv/POFjMppolWbsROWW269l2uvvpZXnPNyyjxjIdPQWg/4cN7UN1XFwWhcLdp8NMaa0rd5XwmqpLDS" & _
            "VLSVJpTZmDe87rVcfsUVMLUFJtbCOAMM43aHm257kNe//nV84hOf4EO/+qs8tX2ufvYqYBnKR/8K8WkrYHWkFUZrtLZELgLrvGkaUZqS6akJrr" & _
            "n5Hl511vN5c2/AZ7/0bVZvzXnskfvYeGDBuo05B26aZXJqgtk1K8FYuu2EFdMTTE9M0Ol26LRbpEkkQWFBM0U04UBsASOo121D4tOg+33eexZT" & _
            "bVSBhl3jx411LiaAV3XC1676X3Q8OYZqHMOTuqsvunL9VWhAA0xyYJxFa023VV+EAbICssIyzHJ6w5y53pi5pTG7l8YsLGX0R2PGRUmeF2RZzm" & _
            "Jvkb179rBn9y52PvMMcZTyX3/rA/z8u97EDx94nDiSxBBjvLtRi12r/XtrbGXfa6VEEQCwPinJUfmN66QLYb1RHOGc48KLvoaaXoNL21hjURsP" & _
            "4TuX38i2J55gywEHMhx7ZNw5VNImmlqJKYsKEAwPQIDNFNWdFns7aYOCY449ju0bMlozKymM5ZEnnsT42nSbt2xiZmoKW2aYvdNs2XogDz/8Y9" & _
            "73gd/ErDuBKI0x2ZiTTziODStnePCJJ3n0yR20jziJpx57gDe/64Pccv1lrFgxg07aqHYHncToqMvitif53Oe/xEc/+odYY0jTlLvuuJPvXnI1" & _
            "euuxuKSFUil0p6u6NcpL/yee2MZ3Lrseve4gjM2JWi1s1OFLF17EOeecTbfT5cSTT2HkWkQYxlnG48/uIpRCP2jrRrqdDkbFtO0ApTTGKlQqZc" & _
            "fj9gQa6LRTPvjzv8rlV1xHa/OJZPO7WT3d4tQzn09vMOaGW+9AT01j3TS/9mu/xhFHHsPJLzidub3zlQcmyLHgKsSBNc73VhCNRISj85pv0BDE" & _
            "9EyThO9eeSuvOuuFaKX4pwu/xbzdzo/nBmxbeoL2xDzTM7PMTi+wZtUeVm17ltUrJlmzapaNa1ezYd0q1q6aZtWKKdrdDp12QiuJiSNCD2zG40" & _
            "KwseASDKa4n/PK919hdg1toEZW9wF0m1xCVb+NCYu8+ct9+Uo4vmMZRwlv6+PW+QFKeZQZ6LQiScp76Gnuf+xZdswtMb80YvfigMG4kCKZOqIw" & _
            "jjiKiNOUJIlZMTPB2pUzrFmxEh1pdsz3eejRmGzY59ifOYl3n386Rx9xEPc8+ARJHJHEca0ma7V8ArVoG2EmldLouAbYlM8U01ENxAT1TOGYaK" & _
            "fccfutXH3dLbjpzWycSOm0Yh57eheLO3byta9+nd/+nd+uQBJrna/fL22+UdLNV/zP9TlFS9I+sSbiyxf+K8YpOu0WvbmdnPzKd7B3pKHX5y9/" & _
            "++e44I3ns3dxSBRFrJ7u8J73vp9czxJPzZD05/ns3/xX3vqmc9FaMRwM+f0//Uf+/nNfJt2wmR8/8QRf+/q3+cD730k2HuKyEc4XV1XrDuGfv3" & _
            "E5v/kbv8zU9BQAn/rMP1PEa4jbk9iyFP+5qT0CpbNEKuLLX/4KS3N99NoJjti8ge175uhNzfK9K25gx7M7OPiQg7nu0q8zykta7TYP/PCHvOi1" & _
            "78GkCWRDvvQP/8jJJ53AUm+AdY7u9ApGo4EQoC+XrhXcetvtfP6fv0iy8Viy/oBzXvZiPv3Jv2JmdhWR1lx51ZW89Z0fgHSS89/2c6StDqNxRt" & _
            "XJmOCd0CjtUNbhMN4HH0J7nUSkKovREdaVBNXdIh6bdivle1fdxhmnnsA/nnAsF/3HlfzgtgfISdiweSsbN21iemqCMs+Zn5vj2ceeJfvRwzhT" & _
            "EjlLK4mY6LaY7LSY6qasml3ByhXTbF6/mqMPO5DjjjmcOFKM85ImfTYFcA0IN0jcAypBxQ9a+b7YX6X1s29JsCavWPbH6wWe6KuDBE6CSNCmE8" & _
            "FZSxJJ1NPlV9/Jl797CzsWeug4Yqm3hCkNOpKLa7XbdKem6UxMkCRtJtptVq2cZuXKGdaummbDTJeZbsJxB67m9KPW03UnsW7lJAu9IXfd9xhp" & _
            "KikNpTHEeNvdaaylZgQEUK9W+Y2x/uE3s6kCt1ONlyz4L114EaVtwXDEG15+GodsXctv/NZHUSvW8q9fvZhf+bUPkaSJ549KiD7UESSg3a5+Bu" & _
            "H4TnSm3ELmS3YVRFgVSWVaF8kxlMJqTUlEmrbZOTfPFdffhloxQ7nrWd719vN5+5tfTb8wKOPoTHT5yw//Kt+97Foe29tDTa/h+1fdxgfe/04x" & _
            "x3yvQmtyou4ETz32GF/56jf44Affx6MPP8pXv3sdav0BlKMROtKV6RZerSRmPB7xpa9+C7VyA3ac8ae/9yt8/DMXcvM9j7J3YQ/fvPg/+MVf/A" & _
            "C5U1id4CLfHs0nbykf959bTWZcDQwGoWRKTCnehKuuuBxTiNkw1Y3527/8KGs3bGLX7t04FGe97Gz+5fP/g7Vr1vK8U57HwtKAwXDkTT/vnaof" & _
            "RP3EPRiXxJF/DtZrgLYyHwL+Jc/LkkYRl193Gwdv3ci73vhK3nTeWTwzN2DgUkzcYpiX7N4zTydRzMeKhXnLeNjHFAWDwYilhT0UWYY1wlh1FE" & _
            "luCY6DN6/l7W86l9ee/0qp9lyYyv0sV+yWkWpF/NXH2lxHqQZdLjcHHI64WSzAeaCvyRTCQlUBFNzHllANJhC+slbcYIP+gN//k3/khnu2sWLl" & _
            "NNMz07RaKZiYWKesnF3B1HSXqW6HtWtXs2b1SlZMdZmZ7DIz2aaVBHDIUJYjTGFoKUt/lHPPQ3NEWtNttyq7XRJy5OZVw5+KJ8hg3lTbnapcPj" & _
            "oKIFsdxhvcJ51Oiz27d/G1/7gM1h4Ie57ilS89jSOPOITf+vBf4WbWcu/9j/GDSy/jvPNf4xlGFRIjxSKcRWBQwQAkQs1UD85ZS144rDFo7cB7" & _
            "OqSfnQWTSwirE5dhHCmeeXY7c/OLMDkFjHnRKcdIKKx1RHHEMC+ZbLc47dSTePRbV0KseGTbNgCSVgeSDibPOHrTap5+9ll6nSk+86Vv8cEPvo" & _
            "9/+sKXWJpbQqVTPO/QA/jRk7sYN+7JWiGC7116Gfff9zCsOZBVM1Oc+8qzuOu+H3HztTejJmf414u+xfs/8F6iKMKUBdpJyC1lQSiiYkoJyrHG" & _
            "VOaaapzLGAPAY088Ba0ZTH+JrYeuY+26DfR6S3RaKaVxzM3t5SVnnoW1jmd37iF0x61LYdfiTKIGvYrv4zQqx6fzwU1OnmPpTBWIZEydzNRpt3" & _
            "j48ae55/5HWDU7zdYNq1k3M0mr5eis7JIcsAXHVrKiZHGpz9z8AvPzPfbsmWNubo6lXo/RcMSg32c8HkkQU5lz/8OP8F/+21/w3e9fxp9/7A9Z" & _
            "uXIlZWkkdqWBFVQMTJZyYwTCV8tNhmW/k9/GNTJYo80Q3DNNtWNfI6OhWlQ2Se1q6C31eOvP/QZ7hoo1q2fpdtucceqxHHnwFlppRKzFn661xl" & _
            "rDOMspC4PJB+zdscD2LCfLC+kF6BxxHNFKEtrtFp12SiuJRSJaSxxH/kFaX83WeyuUuD8k+EP7CVSUpuGOclIECO8ztla4vVYOpeWBt2LN57/2" & _
            "dbZv2w7r2hx98om8+tyzATjvVS/n25feBNbx+S/8C6/xDEAYkW85bSWyrAKj/WKyoe0UtZ89TGdws0lFIsB60KoBCOVFiUVajDkd026l8rB9QF" & _
            "CkhRl3W1oc83Hi7VykM601uMW9vOCc57N51TSX3ey4+4k5Lvq3r/G1b1+C6kywfjLhLa8+i9/9xIWyqMqiAtIAPv/Fr0BnBYwy3vOBd9Httvm5" & _
            "d7yJT3z6QgZRh9vufoA7br+LF7zwVOayvHJvWlP4SkrBs+RjQ6J6YddrWd7nRSEbTEErSUmTmKKEohRVOYkjBoMBpY9QlLXl/Hp2dcKQR/et8U" & _
            "zZM3uZ++CjF+1NaU2SJLLN/zMenKO0dDtt2mnCcDjirh89zHiUURRiw8exppXEdDspU5MTTE1NMt1qsfrgjaRHHUgcxTjrGI0yiVi0hscee4Jb" & _
            "br2NrNPi+lt/yBvf/C4u+tI/sWbtWlnfutYE8DS6zF3f2C54x3KAvjm0agQCLYcBf4rdQGViLFc9WP7eOUcURfzyb/4hj2/fy9p16zjhiAP52f" & _
            "NfzrO79rBt2zZ6gzF5IUkYKImuU0Aca+I4Jk0S0kT8pXEc00pjkjgmjiOUQoouOHngTsk60lpQcqWjOujDgTMOrXXldgphl9Yar+apSk1yVoEP" & _
            "qpEIMwH/8qLgX750EXRmUEXGVCvik5/4BKCJ8gHkA9T0Ci67+iYefujHHHr4YSK1ipEvXmFII42yBmMtRemzKAWOEibgo+2s/IcJGI+jMiGgDm" & _
            "oqDUxMTpFOzJIrDdmQbU89jVKKsjTSncvJvT/66CPgMhQdVq7dAkCRDSHvQdRmanaWD77sdH5w5R+hVnT54G//MaNkBhdPcd7ZZ3HsMUdghyW0" & _
            "Y1xZYIwl1ppHH32My2+4B7VyA248ZHHPLv7+E5/C2ZLZNesY7h1gRhmf/+d/5YUvPNX73Rt4kldTw307z8S9teO1I+cZN0x0O6hsCdfdyN6lPq" & _
            "7MsE6T5wWmdOhYnv3ExCRKJywsLmGd9eHB1gOBjrL06cBe8pdGyriJZkC1PWjMzX56Id+jLK2o78ZgjPFu4oQo0pgywfqQ4nGeMxqP2LF7rw9F" & _
            "Fk2nFgiKJE5ot9vMrphh6+YNHHDAG7jp5lt46IEH+PET23n/z3+If//6v8k8NLRt1xDebh+aDRpNtalhEjQJ+idDgZdVBf4J/HAfDrD8e2MNcR" & _
            "xz0Vf+nWtuuostBx3G6acczete/TK+c9kN7F1YYqLTJk0TkiQmiSMi7wsNBO6QWG9Vhep6UvHql9yDxPOjQvKG+JXjOAo1GgSFDyRmQ0lqR6y1" & _
            "5NdXYGXT3eJNAI8bWGeZ6U5w0w3Xcdsd96JXHQRaccsPH+CWa28SztNpo2dWoqOUwfwCX7zwy3z0ox8mbbX9/WhwMbfefhdnnfUSZldMoyLN7l" & _
            "27+fFDD0gjkEGPFVNdHy9B9QIlEV2SfSMBSwBoRlnBho2bOPjAg7jn0e2odouvfO2b/MaHfp4VnVb1TO64/S5uvPF2olVbMXsXOPnog4SBFL4y" & _
            "UdKlPyx49StexPq1XXYuDliKV6CjFFyPX3z3G3n6mR0htFP4lSeGf/3S1xgslcQbImwa8bl/+bq49HQEa9YTxTFmYpJvffs7/Mkf/ze6M7OSf2" & _
            "9rHzwN7wjeTHPhP+HKVULWscedgNMJSXeCJx7dxjcvvph3v/td7NUxsY8afMsF51MUJb/667/JMcefjHEhmk57qajF9EIwPyn/XmMCQRCKi1rj" & _
            "sJIO7SQU3QXu5c1sCbTxgddawoC1lulS2hE7h4oi0iQAdMqDqaVkIpYFxpQsLS2ya9cu7rvvR0xPTXLSySfRbbe56eYx193yQz796c/yoQ/9Eq" & _
            "YsRTv5KcK3SZF1WvlPo1v8vIcuBNXhGoqoa/xgmfkQcAGW7+slf5Zl/OOn/5mJ6ZUcdchmznnZi/nshd9iqT9gZqpLmsaeUHVFaNo75kMykVIR" & _
            "cRTRSlNanlmkSUK7ldLptGi3U1qtlCiKiZOEJEmI4og4EU0hafxN04QkTUhb3t2SxD4/XyKxmsBcPZ2edzpFrBUXXvhlrJEwV9tfBJ3CpkNR6w" & _
            "+AdheblVg0TExy4Ze/wu69ixx6xBFsPfAgXF4SrVrPn378s/z1X32cW268nkv+49u8+21v4amnd5J0UpyxvOSM0yl9wlDFtPa1umS9UjpHXpRM" & _
            "TbR41xtfhds7Rzozww/ve5xXv+YtfPMb3+La667nE5/4JOe//h0M2+vQOkGrkje/9uUAJGkHkinAMVxaotVu87Y3nIsblbQmpnFLi7zg5CM46f" & _
            "gjmV9YkDqBFlTUopUmLPV6/POXLkJNTGBKg80sTK9BrVmHWrsBjMWMBkQTU+x6tscPfnA5U+2YrJBEHVyNsVRutiB1VQMf8RWZBpnhnFeczcZD" & _
            "DqIcDok7XT70q7/OX/z5X/DgfXdx841X83Pvfivf+/7lXHbN3bzmvFdx+Q8uYXJ6mtJa30XZ2/paQs9D1XeUorRWTAdnKzegWA8Cymrfxj1gSV" & _
            "orSUqKQlBPiOjTaK+5pmlC2moRxQk6itAqkkhEazGeiJSO0DoijhO6nQ4zMzOUxnDttdeyceMGDti6hYmpGT792S+wMD+P9sB6SJ1fTtASibqM" & _
            "EyxbQA3pUsUBhKihevU3jymuvaAUBARRwXL2Ilw9jjW33HIrjz+1g00HHcqrX3kWl1x9K91um4lu27vnfK6pUj4SKqpSb53nSjX+E0CcGrQJD9" & _
            "EY4zmhSAjtVXdjpaKR1hJBaAMI4oN/lJP7cV6r0JVNpaosQO0N7Yluhx07dnLxdy8l2XAAZmmRD7zzjbzvXW+mNxrjrKPbSrjuxlv5g4/9Pa3J" & _
            "Ltsee5BrrrqKN17wOn73V3+RD/7qR1GdLsNkgv/ye3+Cigyu1DCxlmTDkeRPPc5JP/M8XnnuK1lYGoCOfMadhD9HcSQYR5xWz8k6YZo7+iXvfP" & _
            "ebueib3+O2m+8l3no4V/7waa5864dA51AksPFQ1PQUxVNP80e//wuc9oITAQnhjb2pFEfCCD/wrgv4zFd/QA44nfBL730LzjmKoiTWFlREFCW0" & _
            "Wwnf++53efqxbcRbj0EXIz739x/mgK0bGWY5uYGpTsKH/+SvuPH2B4hnN/Llr36Ln33rW3wxEzm/izQqToh0KJEVZIkwh1jJShcAsWTNug187I" & _
            "9+i/e++xcop1cxTNfwe7//p8QtRZmNgIR4zaGUe+Z48ctfy0vPPodevw9oSbyq6CIEZfnYKl87oEbHw6q2fsn7BCSrKrXbGlebC76cef3rEH4e" & _
            "y3dWUZaizSy7Bq/SSysK5zVaiZlptVrcf//9HH/CiezYuZs9O57hyiuv5g0XvB5jDJGO6it1qhLOTZld039Dq98HMdTLxYxqYnzVQas6/uERBS" & _
            "mFcEqnaqT1jrt+SFY4Tjz6MPLSMb+4RLfT8QTm/eq6jn2uovaCNqDCzYQADONLY+lKlRPEX+LUgx0VgiW08plxodpwVEf+1XPQfNAhbyGocrLd" & _
            "GEu3FfO5z36WnU8/QdEfYZ3jQx98Ny98/km8+EUv5CUvPo3TTzuVX/y5t7NiKiXbtRdjJ/jsP/0rZWl477vfxh9/5DdJRz3s3G7orsal62BqE0" & _
            "QdisUeLz77TD73Pz5B7iJpGOnn31iJ3V9YXKQsYsqBIc8Lf31yv3luGUddLvznT/Ha159H2S+lWefsJpg6ENYfCSahlZX81z/4EB/5ww8y8Ak6" & _
            "i/OLlPNDSreajAmUgiMPP5DzzjiB/MH7OfTQA3nDq89CKUWe5ZTzY8qBZqFXUuQ5f/sP/4p1qyie2cWJRx7MO978ak584Umc+qIXcPILns9pp5" & _
            "3MWy84j3LPbkqV8P3vfJdrrrmedidmNBpRLOymXBpTLI6qp1GUkqbrLALmjXqUA8O4sCRJzLM7d/Oa176Bf/ifn2DNVBu7NIDuSko3JVGG6UrK" & _
            "vbt41atfwuc+8ymIWhRFWeEuwYR0eKwBfKmwOhOxKWSampfyQiZIeB3HKN/iPaoEmf9eh1j/YFYK7YjwdZUQllOoakUGU9QpRRQn5EXJeDzmsE" & _
            "MPZXJ2DbfdcVd1PWEdhDUc7ovmq8JZapNyX6s+Xs4u9gEJwheVLy1MVPjaLf8LbN+xm+7kJAcftJWdu+fpttt4TBLrbb8oCpdfo65RHJP4CQ4c" & _
            "VyY79kTvc/SrPAHtg3viChnVKqTyihQXtJpKyldIbiM2QCmIlPZuwMAI5IveMGPDpq38tz/5O1SrxaqZLgcfchAL/bFfTJaeg253gr/7sw/zyO" & _
            "PPknSnSO2AXXOLGJ3wiz//Xn7mBady5eXX8ti2bSwNSzSK9evWcOZLXshLX3o6hYHRYEQURxWDstYSpx1+93f/iDKegvESRx53PFlmSWJfC0Ar" & _
            "iqxkavVa/u1fP841197Fd6+4iUcff5LxcMzsqjUcfcTBXHDeizjpqK0sGStuLeDcV72SVQeeglq1nuM3tMS96Bx//Psf4qUveiHHHH84nakJLP" & _
            "CC55/Kh//6zzGtWVZNxsz1Rpx3/ps4+w3vIe/Nc9oLjmYpt+zt5UJApeGpUcQZZ72U3/+TP4SkQ7awk9xYxqOMmVVr+Y0/+GOSyVXEdszk7EqG" & _
            "4xzjza65hSXOO//1HHHCGTidcPjWVcwv9kFFzM0v8Oa3vI0XnX463/vOJdx9730sDUZEOuKATRs468zTedGLX8xwnDEajyrGHylfMk1plI2lYK" & _
            "wPDY505KsBmUrQlEqjIkvksRdjDcr4YvVRQpRI7oANdQTKEm0MOkoAVwVNKVVirNRbMroErX1dxFCfoqwEsikNIO5rg3iq5ubmmJ6ZZnJigmd3" & _
            "7PLMqLLcCRDgvpK/ChAKQOG+ZrsfytYB+mFTrd07/0uvQtTmxXLuCKK6JEnMb/yXP+LiS27kQ7/0c4xzy9JSj7Tdquzu2HPLJImJ4lgCIOJYpH" & _
            "ockcRBMxAGEPsIvzSNSeNE8AN/jDiYD96WDN4E4bi2oRl4rSJ81qEgiKgGddx1DaAE19Ds7DRpVDPN3iAL3I9QyKcwlm63S1uePaMc9swvYq3Y" & _
            "6q1Om6luhyQSwi58vfqiNKKiOmFOQd0M5Z+d0kxMtWn58nODEZiyrOw9UFW2mNOKiamIJCx46vJjJZDn4omIPT9v7+Pmyb1ISnQdHTnysbOpVv" & _
            "hC1mRAv4RVHj7OgUEJg6HB+cIozhONVYrpyQ7KOYxTjIYjijxH6YhWu0XsBcrCYg9rywrsc9YyOzPFVLeFc5bBqGCpP/AansbakiRp0e50/LkE" & _
            "1EtbKdY6er2eL/OFLwhiqjyUUJPB+IImpTH+s1x7Vvg6gZ5IpWioFBqRfUNhF1sRflnKb5zxER7WVoVFiiIXRuE7TFkf91CWhcQTGOO3FT6TUr" & _
            "APa+XYSZIyOzvDvffex0GbVnPhv3ymKnu2Dyk33ro6D4A6pa+5XyDvRjpwWNee+gPxBw7j6p8Ft4Osf6+EeO5gjKUsC3qDMUVpyfNc7LkkgchV" & _
            "C7y0DufdSdZJOrDyQKBuSmkl2kEUJ0RJQpTEaO0ZQBKJVuDPX0l0X2AjqFt4MwFVg47hOgITUP7eaxNExt69C94zIESZJELlWmtasXgrUgdZNm" & _
            "ZpMa9q0Sk/S0kSU2QZc1leVQ32kATWOmJfD6Aorcc/JF0Xz/z6/TE9paVStY8DiHy9gKoCkwet+v1SkGdd58w7az1gJV4NmV/o+4UsEscJ41WK" & _
            "zFhKT/iBKQ0LAcgckobstGJ7Hur/CV5hfEKYVhoTisE4x669PY/6+8IsOkI5y1KvLwRhJEU52MMK0FFErz+k1x9U+FAUybw5KwVD8iJnOBpRWp" & _
            "mDKIrQg6GcJ46I4hhbGtHowoQ7qgxP0SYtRBptHcpYbOk9RFoLMRsjwK+SBKF2mpLlpY8dsbjSEOG5c2Rlrp1gAtpYlC7Eba0V1kZYU1IWvrai" & _
            "Vr5pTiA5b+ZaU1WRqrV5iRkJNCau1FoCB2m/DKtbpuvvo/c7V2EZP5kOHA5SIwgN4KAJYXj7319HcA0FmzrYWMGCUB4YCUEWQbrHFejWiNhSik" & _
            "gL+JWmKWkrZcO61cxMT6JjTZLEPq/dexI8eBKucDgcsbQ4qP3LVuCcSAWQT9Pttlk1O+HrDcrvNLDYH5ONC0IiiLgcdRWKqbViutsWoi0sS0tj" & _
            "tFJMdFNmJ2X77t6YLDNop7EO1q+ZoZUoSn+OGFgYWYZjsU+TJGZ2SvBY4+erhSRLtZOk8tWW/lp7BWIKKImam+nUAR1BUveQjMMVUdjyvx6Zf2" & _
            "ZJHC2zU7VSsg2YqhrKLz/uGJgfOExpUCryPR5gxUyHVkuWUEh20UjfgV17+r4qb91OLY40G9fM+LRvSYZ0wMLikF5/hKpcbBFxopjuTjC7YpI0" & _
            "FsLISxgOBoxGPgcAWL92JXGsKKyoz2ms2DPfwxHR6aRgLaV1FEYYXcALjJfkCnCmpNcbMjU1hXWSsVoaSRW2ZVkB00UhyU5LS30W9i6QJCmmzC" & _
            "nyjLwIa9xVwkkKllgsGqWseApUTUcoVQVvNXP5q1Tfplm/DJgPn2vMq2nSh13jZTvLWRqPtWFYVBpEDWbUP3XLPoO4dpwlIB31DShB6SWeWW64" & _
            "mf4YRVGjUIKo+Ktnp/nuxVdw6y0PEXenGiaKnxgt/LDT6XDEAet52VkncNxJh7Bn7xJ5XnqVyVUYwszUBA8//DQf+tC/EXVXehe3qLB/9Ftv4J" & _
            "BDN9IfjCpQJmgZk5MdnHV85aLr+Nbl93Hftt3MLY2JdMrMRIsjN7Q472Un8PqffTGdmZTBIKPTSvnLv/wKDzyygyhuo6KIYtTnN3/ldRx74oH0" & _
            "x5alPfP8wW//K7maluAlVTLuZfzKz7+Km265l7vv20k6OYW1hry3wC/94rk8/7TDGY5KZtsxn/3MpVx+9f20plejI8V4YQ/vfc9LedXZx/MHH/" & _
            "kqP35ygVZnqqrIG6BOBSRJxJY1U5z5goM4++yjhZitqxZWYALWOSZTzf/47BVcftWPiCenkCpDlnww5Jgj1vM7v38BCyPRTpyxrJiKufqy27nw" & _
            "Xy4jXbFaWqM5RzEesWnTKn7rN9/IKM+9tLMkkSZNNH/wX/+JnTsXZK2gMXnJBz/wak44+VDmFwYepDVMT09xyfeu5fvfvZHuinUYkzFaWuRnf/" & _
            "Zsznz5qSwtDeikER/9488yt5gjnaMs+WDM2976Ch555HFuueUB2tMrJePS+nwLr2IHLddkGQccsI63v/d1/M9PfIH5ReO9Tr4cmZWGdkGQzKyY" & _
            "5OAjD+XQYw5maX4PvYVF7z6UI+ZOzA2tJQnMi1IsEToGVwYGIbELwbwN0ZfWuWXyeblwdxXiHez+SsEPUF6DnGsGEPZwtSrRlPXLTYEm4S/XBI" & _
            "DaK+BVgDrIRhaH9lI1juIK5Iu971Qkv/fhJ/L9VLfNjXc/zbdvmYf1E8F5S8UCle+sUfThmrtJPnsNv/C65/HR//Zm+kpT5DlABQzOTrX57qX3" & _
            "8PVbMzh0QnoCphqe2cWRlzzAn/z2VgbDulagUoqpiRZPPr6D9//iJ7n6sQIOOhZmT4a1KeiIp8qS+7Y/xdc/dimf/+qdfPFT72H9ltVYY7n4zn" & _
            "nueTaGiVRaci3kvGUh49RY0ZmM+LOPfod/uXoBDj9IOuf0F9g6O8GJx23m1/7uMu5fmIYVs6AM7LK8YbFkOoKxhkTBVffN8c0nOrBxlYjX7Rln" & _
            "7imIgK/fvsTD5SxMz0jgUgjFE/tA5vJHi/z3b/6AV3z2Bj77F29g80GrGBsJngqanm+9wlUP9PjGEy3pze6UtBEzbb69bRfvfOcCazavYDCwRL" & _
            "FUCfqHf7mFKx5OYPMqcW2UGYw1B45Kfi+CPJI0ayysmJng3rse5R++/QSs3yItw5IWLOVMXfE4p512NHvVSMKkrWOym3L/I3N887YRbImkq9PO" & _
            "Eced1uPlccK6NSv4whd+wKcuegA2bJa+h8M+LTL+7E8P5n988UquvGkRVkZQjMEHCAkX9hVStYb+iIMPM7zj3ZavfudWBuNpabcU1nwVJOXAZN" & _
            "ICzV3O8044jA/8xpuZWrGCxbk5YlNKFCuhoGskMQ9eSquK3MPzwQcpNUJ2PAOQgq7Bnt9H8ldbXfNjjeXVP/0pkYAqxM81QlURUK0mcldpAYEB" & _
            "BK4p9nwoqqGJ40TAPtHTJROsgR9YH/DinDAICQeW6MDY2/4K6K7ZSvS8o4jXraUsJUUzuBTRoie6ssS5knI04JMX30DSupg/+fDPsmt3WdmScS" & _
            "J29aV3bCc641yi2ZWSFRgn2C1DLn/oKf5rVpCkMc7HirfSmKXFAa9519/wgDuQ+NwXSWNNFUklfCWFsN36LehjT+Ha+x7kDb/8Fa748s8RtVIm" & _
            "Nx9ItH4T0UQHtMLMLxF1J4gc3Hn3Nj57fZ/klW8CFaNabdg1z5d+6yBWr+oyteVYogO3EE1PgAIzN09rZkakt1fHJzYcQvS8WaLVM6DBbOzTXp" & _
            "UCjqkDjyaaPhjdSeQZKT9vClnkZY4thTB/cP/9nPtLX+e6L72NydlJ8hCX0Vhb3U0HEJ16LPHaWXkOZUmUaopHn+bqO57l/QesYKAdM92IHdvm" & _
            "uH2+S3z2qySOAVDOYHPDVHtJPmuptoyCiW7MFTc+hj7keSRHHoMZj1FRhLWWG3ZsY2FxSKudYooS4pgkUkyu2UR0wizRxk0oU1Lu3EE6s5qJtu" & _
            "aJR7fz55+7iujUM9GdNjpOyHfs4W/efxRbDl5Pa/VBREcdSDyZYspSzECtqAKQnJFS8f0+M5s6RMDMukMZ6zWodgeH9pWvLc6UaBwuhPqagjse" & _
            "eIK5D3+aj/zZLzDqdCiMQekSrQvx41vpk6BV5ItlOTme1qjIHzskkKg6X8I5J5WnnQDdVSSLF+IKfP8OPBgo1FY9yIa236w42ZDu9RMP9X+aCn" & _
            "5QDW3DxnY+Xl3hA3w80St8+euKi/lqqE4KdATgLWTiBcgh0pHXFCIJGonbGBdT5hZTWExpKMaGvG/ltTiW8s6FQiXTRKe9lM/dsIunntxNp1uX" & _
            "yZycaPHII8/ywz0KMzFNMc4xuaEcjTGtlLv2Jjz42F4mOkkVOz7ZTvjUZ3/AA+XBpKe/irJQmLykHOTYUYbr9ykXe3JNhSY5/jju2NvlC1++ic" & _
            "lWRGZjTKExpaIsFSY3Uv5Mwe98/DrGG47FughbluRPz/P+F0xwxnGzjEupPW9ySzkqMJnBZKZithVq7pN8TFZgxgXGxwuAwkQRZpRjshKTW0xu" & _
            "KJbG5HND8rmMvGf9d5CeeAo/ig7icxfdTaIVpW8OYl1tRapYai2W41zOV1rM2OAmZvjmHQs4a4kimNZw9S1Pspiux+mUclxQZgUmN5jMUpbCOJ" & _
            "UHBqMkIR8UXHb3TuzULOU4pzSKIpMW7Y/ujbn3sQWmJ9s1gSiFVRGmKDHjMSYvMC5GxzETseK/f/L77FYbIE2xRUG2e55zTlzF+S87kj3zQ6Ik" & _
            "xuQZZZ5jCkHhi96YYqFPsdCjWBiS9TKKpZzBUOa8JMZYLUVEjKG0imJgKXs5+dwCxTDDEGFUQnzYkTzxrOGGK25j1eqVoGPiJBVA2wPIEkEYSa" & _
            "sxLTUJVKNBKRVtyOewJiXNPIjRWhgT3nsCdxXFLsfYAjOIA2VLFl8g/srgbxT98IygIfXrz3X9exBkO440ubHi9wxmQCPsV1Sg+r1cYMM6VUqS" & _
            "O7zLz+moyoqLVIwZF7z9RSt4xxmbGRWWmx/Yxce/9wy205VKPXHK0uRmntw5YN36FQyHDpSj24657vYnydLVxFFCWeaE+OyIgqywXHbbMxx/1D" & _
            "pAkSaa8bjg2zc8hTrkZMreAO0cduQ4+8g2H3vjVhKt+OOLHubi+wdE3Taun6HXb+I7d8zz686Kb9g4PGQNJayYneJb37qdK+8fEr1wDS4rcaXj" & _
            "gGnLh996IAvW0cJhjRMTJfcdagtbYx+VJqVkn8KJCVDWDFtpDYVD5aJ42mzMR86Z5KStE/SGlk9d1+fGbVKQ1SyN0Ws3cumPd/HbztWFVJvDKb" & _
            "mP0opK7yTakk6b6x8fs+2ZJTZsXoFyjm9c/xTMboBxWavJ/v6V9VWb5CPdbsrDD23n3u05HDqFzUtvqYgpYlSLq+7azYtP2cy8UigiCAVVihJV" & _
            "FHKtecnszCQ/vOtRLrpyB9FRJ+CKAlBMp44Pv/tEFsYFU61YMhLLEkwi67yU7w/aOMViL5MW9ZHGWcN0VzoCJ51pyOJKAk514aO/fBatVDMcDP" & _
            "jc12/nwSf76DiSkgcrN3Hvw4uc/kqNimLiOKGMIgrlGYDTXgvW3lEhFKCVeCOCOzy4pev+CMHMXm7Yq2ZZcBfS9VUN7u8z4rC7an7tNy7Ppw6O" & _
            "LQRd8LZJ8EnXiSqKJE1pJ7GkRQabs2I6Ph5bibtHeTegsZYI29jPczLPOBQKrFRxAQfDMYfNGF55/AyDouT1J6/g8lu2c+eeXCpN+esprD+9Ny" & _
            "9cafn+zU/B5DrcaCT7OTFxKB20J/je7dv5tbcej9aatBWzd9ciT4yncLMt1HgkpaN7S/zpecdx6sETAPzFBZv43k03kqvVQuxxwra+Ix/lJHEs" & _
            "LXh1Lta0s+x+do4//cwdqAMPx40zkWaLQ/7q1w9ldkWLPbmTktelhSyT8sqRlvf7EKUqLYxzaEu4MFmB9gSnrP9OISpDb8DLDpjm9GOkPehxK3" & _
            "JO/dh2iskpVJljjWGPTcjykihNJGNX1V4eZ1yo5ebXAF7qK3qjhCtu28n7N6/goUd2ce3DS3Dw4djRqCZ+FGQG1TZVnwEHTHQ01976KGM3QYTD" & _
            "ZOOwoiV0Okm57K49/GY/kzRfY2VtWAd5jgvzYgrKLOOP/voq7OQsUT5CaYVZyvj99x7DoQfM8viOJaZbEa7IIBtCJ5FrGw54wWHTHH/sBnbu6V" & _
            "EYyEvRuOIkJsszH4LrtWVjaNmck45ZjWrFzE62WDeT8q7f+QZMdiVGIUoYqa70U/QEHioBWxv5WgcNw7zCy1xNsUqJ+9QThpgAdUp27euWtVy5" & _
            "CFUo5deQ/DVx49S+ZcGhseNyblC1uwpSn9D4otYAQrCFROfhG0pYX3lHY6wVzm8DhmAxBtCRD6ywvrmjrYIvYn8ubS0UJS4fo7AwWCBhDQATSU" & _
            "ye5fSfehzUelQiN5qUA9avmsA4iXef6LZ46qk93PhIDzYfhB2N0MqxMjXsGYFVEbQSbn1swGNPzbN5yyygyHJDTiwgmpEZ6bgxE92YnvGuvdgx" & _
            "nS+xlE9JJWCVUOaWrLToMofRAFSCM5YocvzNF2/nvnwVzHbQ+RizMOaCF87wmjPWsX1gSSNFqRSqyGE0EgBQK8jGqFBhKDzofAzDDFoeDB2PUU" & _
            "6apbpsDMMBzhWiQZSOYWbJCksJTLQgXXyK3G0RJlM4QbS95mcrADgwmxLGFpVlYFxVph3lII64+OYdvP8NR3DJ9Y/RL7rE1lIWmZdEfm2NS1wn" & _
            "BFSJuecKy2W3boOJaRgPwZSsaEf0coVkjTt+tG2Ohx/fyyGHrqbfz4RePI5BPsYWBSTwlf+4m9sfHsPMOsjGmP6IUw+f4r3nHcGuhRGJlsxVTC" & _
            "mgpJF6DQz2kmc5k1NdQJMVjlFeMsoKds/36TqDLUdIY9BaOxoOC/KsJCstsys6aJdhTErk5BwSu+EqN6jobLXwtM4S8g5ClA3Od17SrvKOSY0C" & _
            "Tzu+E5c0021EBTRoWYUn11AKmnqAwudbNIV/5axYJmVc7QGoBL+r3/t669Y3WdQ+4k9rcQcK4Vu00xV/Ea3B1uWQvYoTFAu5aVGLrANbFlL9NZ" & _
            "MECyK49uaHafV2kBeW625+iB8/Y1FbVuOMxj6zi1e/ZC0HbZ6hN8y8upZy8U2PstQ3RLbAZAWtFH7htFn+4nvPUCQdokjTX8i49vaneP/Ba+hn" & _
            "vm10PoLhgKoDajYiVo5EwWhcMDk7yff/9pUQp3RSabpsXIltpRS9BRh2cbotWXK25NYeqIku9BawFrZMWT72nlMZlILwmmB6lWMYR6AKnFYw7K" & _
            "N8hRwTAsKKMQyNMIAokn3KFfJdNoKhRrm29LkfZKzobqGVaFrAgw8+zXDnLnQ6I3ZnpkhmDDrW5K62/6vgszITjWKkwBhvhnqcp6W54eEee/cO" & _
            "ufSWJ1HtGdygB6Ebj/NJ2OMSJopq7bRaMU8+sYubH5qD1StxowHklnc8fw0X3fgMe7KUKNHk/Zwbbn+CY47ewN5iRFH6wiLZEMYdkejAjY8sQW" & _
            "cWZSwOzVTi+Mj7TmFQSGBaURpMGeFMAUUOhSR20eryd5++hK9ddDllkeNsQZ4ZtmxazTt/4XWMewZX5t5jINqZyw0rJ2NotSiM4ZvfuQ6TGfSk" & _
            "kl6A5ZiJpKA00mpZYXxFIYn2wxjJ4PNeGa0ArbFWV1GeWkfoKK5cic5ZcNpnTVIV7q2Iaxnl0ogf8P9VmkYVP1Lb/eGB4lFGV30TpH/NaUIBh1" & _
            "BhRWKelXS7UeLSqCSJD7c0Pr7aGCOODy3FFJRVEo2ljW/O4KrSS6b0Ez9agrEWtUkrLr1jD5de8SNQCXS7qJWrYNQjsor3XnAUf/jO49mzNCT2" & _
            "qk9ZWi655n6IEvSojxkOWLtK846XnsSnv7eN3cMBKgKwfPeah3j3G07whTmcl7I9UD6UJVuSSDEcWEuSRhx+0KwwypDUpJVEmWUjGJZAJiWxrR" & _
            "XQZzQg0opycciZJ6zliM1TPNErJTrSR9gxHsCgRNEWDWC4hLOF1IoLTLvMYDAUV6YCFuehEO2I8RBGDocEqzAe8jefvpLD17VZHBi+fNlj2M56" & _
            "dH9JTK3emK2HrSKOI8aZxZdMqQBBiiH0e9Ir3BiSNELphLywaBwLS0M+8blruOvROVw6he0tSf/MUAhFiQlAJiHNZeGYnor59o0PsbhQEq12mH" & _
            "FBUg550xnHccX1P2LPUgqTHYgiLrv+x7zrTc+rIBVX5jDuQ9aWMmPGoJTFFWOU0dgcDtykOe7QNeztDcFZH7qboGwuDK0Y40wJWnH1HbuhvwQ2" & _
            "A2cgV2w+pM+7f8EzOTOGQovZaA3z82Pe8/N/SyuOWVpc4PFnF1CrD8ZmI5IkxmQFJx2/hXE2xpoCUxQ+f6DEeRwkEGgVLlwanycgpKh9olGliX" & _
            "sMrvbzq+W2P/Vb1YwY2odBOOfqdOAmcFDb//5ILpTMRlSV6n3AQupqK0qJ+85Zx3gs5ZG0BlyMRkmqqTUkiQdSqLOjUErqseP87zT4kN7I5DBc" & _
            "QnW0iEet0Z0ubmJa8rSdQeVjnBujhgv07tvJru3r2Hrweob9EWkr4amndnHNbQ/C1NG48QD6Y44+aiWHHTzLoZNDdj9hcG0NuuSGu3ey/dlF1m" & _
            "5cKZFYxRBGfc8AgPGSVH3x0WMYyDKp2edruaI1rJ5IiWwBwyHQEjMCD9yBhM0m8K1v38m9bzueDYdvoN83EElpbLK+JAHoCUGJRz2cKSmRkucO" & _
            "oMhguATtWFTxwbyoxYDKBjAogBJXlihX8JXLnvVE3IF160Fr3GiASsHtmePVpx3PEChK51OGawagsgEs7kGlBnLHhg1tDp1tceWP+pACyvC3Fz" & _
            "/MUHfRqo8dao45ZJJiMOKB7TmqFcFIzAhrJTTZFo5LrrwPogg96mFGloPWRTz/+I0cub7NA4/NQSTRgrff9yTbn9zF9NoVUtKszGHUg3FHAD3n" & _
            "EDtNXGU6jrjv1kf5wWV3cuY5p7Bn1zxFKUxAOSdMIx+jjNRtjKY6MD0BrhTtM3dMrZpgOMzIshzKkSRAuMgDoJoHtw9kTUYJauVmnBGTp9i9i6" & _
            "NPOozTX3g4jz35JKbIGWe+ZJgpcdZID4RSXIeiRUvb8pCRGLIKdRR59N+LaYcvRvLTwb3K1IeG+fWTu9WF8RrIf/XL6kg1yh/U/3CBQSsISRPO" & _
            "Oe/iEMQ/iSWJJ00SCfbxbZCC3WKpowjD9YXmms5aX7rJB5CM+kK4/hUXYyaUZUor6Pcxi31cPibXKV+94mle986/Zc+zc+goptNuc8ftD7Nz1w" & _
            "BNjhsuQX+Bl52wBh1FnHLIBOzchhotos2I3Tt63HrnY7QjqTas8rFfaH1hBPmgwi2K0mAszM52WLeyw+aVHTaubDOzok0vd5jBXhguwriPyoeQ" & _
            "DVFZH531ccNFdDFkqVfw15+8hIlYURppX1VaJwtuvOTP2xMGYI30/DNQANgcBouo0ZJoSaMeOlS9KUYwXJDXaBE3GpDMzpBu3US6bgWRGcJgDt" & _
            "dfonhingvOOZJXn3sYe4YW4zR5CXnpyEvHGLDZEAZLuOFATKLhgJcf2YW5J+Ue84KemsQQo7IxLO7m7KMmaOV96C34+1iC8YBxYbFKs/2pPdx8" & _
            "z9PQimGwAHue5PmHtGm3Ek47YQMs7ITBXqJ8icU9I+6861FaccRoVGCLTJhk5tdFNoBsLLhLNoLxABe1+fQ/X0Y2HJOXoS6gr8dYjKHMcaX0Xj" & _
            "CDRWxvDjccQVZiegvobIB2JQpf47EQrQGTe4auodv2bcPF3I2LAa84+1h+6xdezLbtz1B4VyPWQOUyr4iQkAELqmomKyXbRUDHvqNSaIbaJNkK" & _
            "F6jIumnn+x2bVkBjLM8FaIKBDb7gwj6+hVZQQercZlelP0qjSJ/Cq1S1HUpc5KpOKNY5tHHExmLjcDdi3zhr6448OEbjjLIYS9RZLoiqmR/w8+" & _
            "8+hV962+ksDsbYwvArf3oJdz60B51a4o2r2fHE03z+i1fxe7/7s0QKrrrhPoim0NkYU5TooscxW7osLQ153hGroVjEjlKJGCxKLr3yPt702lOE" & _
            "QRUZuL5PKnEoO/K95ATH6C32+eQnLqQsCqI4xZqIyakWP/eB1+OKAYxLVCuShafAFQZXFKhWiskz9HSLL198B+9710s49KSDWeoXtOJYFlw2pk" & _
            "rzG/ck5hworBNhVBay8EcS/MN4UC8yU8B4hNK+urCOKHqxJB04CVjRseaA9St553uO533vOZrFErTxOERYXBZyA7bMvc09gqJguGuRl5x0Cqvb" & _
            "JXv6fVSsa/MQiBjxqhds4juX3Av5CDXKBbDMY/LSkEy0ufG2h9m1a4jeYrHjERQDjjtggrmFPodumiSmhxm2fDUcy2XXPsjZrzwFqyMhqHwkJp" & _
            "ovH+6sxWUFqpNic4uebHPbXY9y0zV3cuoZJ7Jjx966IGuZQTkWYDob8+HfeBWHH7qePCuII8VwNEY7w/Zde5hsxUJQZYG3FdFac/ThG3jy6b30" & _
            "BgN05MvNZUPect6xjPIeo+EYUxSUZYEpC5wV6W9M6WsgWpwx2NJ/9l610oTkIkkq08pWTEGH1noVydZgn2oK8Qr5l31UIOwqDqAaPuqraedXiG" & _
            "STEQRaXY4BGO/KA3zJL+VVPB8lqGSyQoln5bmLVeCswlrxtzqjsbH12oTFGSXVXEzhOW8mD2G0xIoWrFqRMM4HHHTwKt71igO586b70WtmMIVF" & _
            "pTE/evBprLHsWVjiypsehe4UdjwSmw/L+37tH4nsmFJ1obsGm4nLysWOa25+iL1LmWTWlTnYkU8st5hiiSwryIsSrRTjwZD//rcXS1ZM0oUiYu" & _
            "XmLr/8wfOlAm8xxuVDtDPYPGfD+ikOW7uaa+/Yie6IDVeYiL/75H/wT//668yVwmk1VhZ37s2GrCfRacZS5paRlSYWZEPI24CFYixJNgCmEAYS" & _
            "KTn3cMCHf/1cjjn+QMZjKYw6PdNh44FTTK3SzPUdqRPV35gA9MpiLGzkr2coUrcoGRdDDjp4JWedtIWvXfYIeqaNKWVO7GDMcUet4vgj1zLo9a" & _
            "AoQfvryVsY4+hoxbXX3yN4SpFJdGG7y19+8tv83cc/h3UpNt4oKnOZQWS4+Y77mdu9wOqNa6RsepGhigxlClxpWbuqxekvPJBv/OB+1ERbbJdk" & _
            "gs984VJeePpxWCvpu1hfnrz0kjkfcvjWFWzeOMGeuUUx7SJNnjvmF/q0Vvow9NKgIosrLVMT8Nk/fxMXffV6PvGPl6BXr0ApRT5SXPjla3nne8" & _
            "9iR5FX6r4QvqEsC5zzlYSUY1nCvqDnAJ6mFEmSonRWlYyzzhE1CLmp4QdKXkbVAYBVDYGPx7QrP/9PsRHqbV4tb6j9IbMp5E4bIxwqjkTFNybk" & _
            "Vocc5zqH2oVY6yrv2taahc8rD40apZCIoM4ETWDcI4010ysmmZzo4OIWO57dDqN5QYOLDOcs47wgiRPuvvthHn3sWVQMNh+BKVDWsmPY5ZnhDD" & _
            "tHbbTNoSywRY6K4dHHdnDXnQ8zu2qabows3CJDu4Lx/CK7np1j5YoJpme6jEYZ7ZnNJIecRLr5YOIN69i0ZQPtVgxOQ1mgsoGo5Ht38htvfx5/" & _
            "/5HXEY/3Qj7CZmP07DTfufRH3HT1A3QmUgojuB7FCMocbQrIMnZsn2NlpJmYaTGhFdue2AWuEE9FkUNZonTEGGqVtfTJLuOCU5+3kjPOXMdp52" & _
            "zkhees5+DnzcCEYn7B4koojWKcS8ZeXkq/RmPF5LDGHy8fQzFGFSVZFHH2Sw4VFT8biIljMuj3eOWLDkFNdrGZVE+mGMv9mAKrNYt7F7nh1keg" & _
            "3caO+pCP0eWYuazDs/ladparhCCKDFtkKG14+uk9PPDAE6RpSlkWYAqczcXttjjP2889hr/72FuYajuJEcjH6KkOt97xJNdfczeT0xOM8hLr3X" & _
            "R4NJ5ijNaaTqdDp9MlTlukrTbT05OsXDGJM1bm0xRe/S9ItGXbjl2cdMqBTE5H2KzAFiWq2+LGm+9n17NzxLEvwe5qV3cTdA/Eq3yasLO10FRK" & _
            "QPVQmjzUWqjpdh/zuXpnl9v8in16B8ioIgErEt/HSHDNjRUGsHz/EJ3kfEHFIOnDzVZtmaXmS626+PfKn2jfPGjrrG8KUorkKQW1DW7AO+94gI" & _
            "u+lDDKLLt27+Qz//QtVHcNdtwn0hGqKJlZMcvK6YRrrrkDN8yJyxGll2x2OJBz6QRsic0K6HTAWomMGw35weV3ctaZx3Lgxil23TuPmkwlGCZp" & _
            "8/sfuZD5xSXSVPPJf7iY8ThCpyXKFtilBdbOrKLUidh+RQEFOKVBJWxcM8UBR67npadt4QdXPUK0ahaMpbSKv/vEN/inC3+PQmvWrJ5A5UK81l" & _
            "nU5DR//XeXEMcRBx68nqsvvZtrb3oKNbsKmxeioeBYuX41iyALu8zBtMXNR0xvaNljHL1FI+5XKZIoUXlGTAucaGkhPcVan0fkgtos9xSnJc8u" & _
            "lBx90sFMTeT0hn10lGAdpN2Ys844kt1LBdqMhaNEVphzmZCmCXfe9WMef2I3anYTNh+jcNjxWGwOlchSLvqQCjisI40pNNdffx8vf9WLMKYEV/" & _
            "pEJwMmY2YiYtWGlbzx3JP4whdvIJrtCtG2unzuXy7lL489BAOiBfqS7DiJWr30kuvZet8sRSGFO52TAPap6QlOPPkwitzHAViff2w183uX6Ex1" & _
            "eP7Jh3DlNY8STbfAlYwWFrj95h9yxitO5cltS1Xqc5Uo51TlQhdSUEicmKv2CThanCRQBDd5re5XWnnFSMIX3qHvIwbrfoIs0wBiqDsDLfP9e+" & _
            "p21WGbqEMdamoDkh+4Eo7e4oJvd1RX/bE44hD+6EuB411lwetgjKVQBq1LKantHA5fjMJmXoKkgsq321z8H7dx8b9dAXFLrn12BaQK8gyVprjB" & _
            "PKc//2CKouSaGx+B9iRuLD5crTXHHXMgaWsCohZawdLibh54+BnflcNBe5qrb3gAZx2vOecEbrnu39GTayjyEtpt7nl4nne848/B5dBeDas2Yf" & _
            "MRcZLgMssrXv48FkclphiCyXDGB5CUhsEwY0+/5Ofe8zKuumEbZent8ZkprrjqQW658k5edP6pnPbCo/jaN36EUlqSYKKYZ5c0v/ahf/LmSAvW" & _
            "bwLjiKIEO844aMsqDjpmC7sHeDvfV+lxFvIRkZOELWu9rSh5L1inJCHOm3jit5enb62TSGbwDEV86EqPmF8q2HrYGk49/gCuvHkb0UxK0Rtywg" & _
            "lr2XjQWuYXhkT46yhLSUAqcrrtmFtvugczGBNNZ6JBliWHbF3JylWrcHEXhWG4uIcHHnoCG6U4F0Pc5oYb76ff68vaNaVH8WWBl6XlqZ0LvOZV" & _
            "x3PR169hXBhQFj0xwe23/phbb7ibM17xQkyZiyS3BlcaVNzinz9/JZQ9JPcxRpTkEes3r+Ezn/sdrMllzqUiKJQ5RVHS37vAi884iquvf0wCkm" & _
            "wJnWmuufYBXvzSk6WGQNCGGxpzM/VYUsERHMFpjJMIxDgWADCKogb2to9QhirHJjCFQOZBwC7bGBhAbS0Ed4GruYojoAIS/VtxhgZK2cAClJIM" & _
            "wCe2PUmWjVmzegWLj/VI09jPl8W5qMHhXNVsUpaaxAQUpUbrUtyCkVTA0doQ2RERMxXrUyvWoGdXiWRTsRRmMIWU3Xp6B8eechAXvO5nuO7G+3" & _
            "j4kV1EU+vQlDDOOOqw1VzypV+QIhjOEkUxu3fu4RWv/QgLWRudpjA5xf0P7+KOux/hbW87i69ffBN337GdaP1KsCVqchImj/SLBJzNAUe5fS8v" & _
            "eflxvP51P8PiUp9EFUSulKwvLMouYa0UE3neCw7nZWcczKWXP0QyOwEqpmyv4lP/81IOfeGJnPjikzn9Z+7k+ut/jF47K6bi1DRqZjWh5bg1OW" & _
            "CFQfTb/OavnI+dbmFHljhtST4FBqukN0LhxBUfpLq1PjzBg354k1TqKsndGSehDMYaIgzC0n2UG9BuwStefgJXXreNWDvKwW5e9Lznk+uUWA2I" & _
            "o4SInAiR2JFW2LzgxhsfImp1icoxyljakeF//OXbWLdxNXmWkxmDzXLe+d6/4ek9Fp06VEvz2CPbeOapnbRaCZE1aCcdltAJWmnm5hZZu3kVL3" & _
            "/x4fzHd39EumoGZ0tU3OHr/34t555/BjpKiBREtoqoQK/d5CMtVaWdusES0ysnUEqRRC1pJadAOYO2Bco5xqMxm7bOcPghE/z4wV1EE+Ki3vXs" & _
            "PPff+xSrt0yzZ9cQcL7QiPURgL74rW8wEtKQrbOUpmSyNUlpDTt37uDA9dNEUSzuSHRDp/dCugEIqn0pfdnHGjEQpuGq/wIn2GfnmnnsYyEA1C" & _
            "mKDrZu3sji/Bz3P/hjDti8Vlp+laL6GH9T0q3FUJSF1FQLWIELHWgN4zxjNB4zHo9xTgAvM5SsP7MwxCyOKOcH5HMD8j198j0LlAtDzJIhKh2v" & _
            "evXz+ce/fT+diRYXf+MysrkdmIGhWDSYXXMce9hq0k7MaDxiPB7T7/dZv2Elhx8wg3l2L8WSwfTG9J95gh/84GYmZib51Cc+yEvOPAazN5PzL4" & _
            "0phyXlqKAc5HJd84uc/bKj+Is//VmGRUkrUoxHOWZ+QLE0pFgqMEvSoCRWsKdX8sY3nIob7CWfN+Q9h407XH3pD7nk36+j7Ezwa3/0Fs5+2Um4" & _
            "YYoZtzFZlzJrY4ouRdbG5FOY8SrWTBzIRz/2Zk573dHs2Wtoac2oX2AWHfkgpRwkmJ54KEoHuVOUKAoUhVIUOPEuAKXSlEpRAJlTjKwCDbYwmC" & _
            "VD1gMziOkPE1raMd+D408+hFj1GT0zj3Oa5//MMfSGOThLf3ERM98jXxhiFnKMiXnswUe49fp7MGVEvlRQ7lhk09ouq9dOsXvvAov9AfMLPdqT" & _
            "LU44chNmx26KxSXMMGe4MODm6+8Dl2NGe8gXhuSLOWZxiWw0ItFSc/Gtb3kJShny3fMU8wOMa3H7TT/k1uvvJE06mH5OvjDAzC9iFnoUcz3yvX" & _
            "3yvT3yuUWyPQvki316SxK70u8tYRb7FAtLmIUl+n0JTS/znF17l3j+KZuxowWKvqXsjXGl4XvfvYVOKxUg0Fq/3sX3b8pSshC9azIE1eEsRVGw" & _
            "ds1q9u6dZ/szT7J+7RrRAiq8DCpdXDXoF7WcTpWwhIDfCVnL3xjlEfnK/ffTSLxWM1TFX7xR4O12paTo44knnshUJ+XKa27jlS8/k43rV7N7z1" & _
            "4mJ7pV7rGxDqdCayTJeLNYjFYoJXnZsZNFaq3jyWd2csSRB/Lmdx9E3G1TFAUo39/Od3yxtqDTitm4doYjD1/F4UesRsea+flFpmemefM730I6" & _
            "tZ4oajPu7+K8Vx7I/NKwrmNgHXlheOMFZ7H1oB7d6TUYUzBaPJ60NUNvscfk7CR//fF3cN3VD3LznbvYtkcxMBNYFzOh+hy03nHGCzdz/CkHkg" & _
            "F5b8w4U7z4xc/n8GMmMFGMcwkuX2Rm9QqWhhnzvYzVh2zlA7/yRvrFWmynS55HuN5usjGQjxm1u7z9997IGffPcf8jOdvmNEslWK2IrGNtJ+Kw" & _
            "QyZ53hmrOeCgmCfmLKnWbB9YTnvly9j6whmiiUmpJDMa0lq7lqUMMiex5M5JReCmfWiqbFORLCWK7X3HIaf8DK+feB7JxEqsMbTtPPO2xdycxU" & _
            "2t5B3veg1LSy3Wr0tZvXUNi0sj5rKcs1/5Akb5LFHapsxKDtwa8/TOBc573cvpzm6RLLnxgMMP7bIwFKERR4pWosnzkjNfdgI6mSadmCVO2tjR" & _
            "EB0nbNy8nje87QK6Kw9AqZhsaRdbDljHcDRmPByzbtMqfvkXX8WOnSVJe5IoUmSLT/PU9j2cdMJBtFsrabUnMDavclkkA9DhkGswZcnqlR3mlh" & _
            "Y599zTGGeT6EhhjWOy6xhkIxZ7ffK9BWs2zHLBW89FxTNYayjyEa2oR5nlOHyB0bL0FbNclfdSg+t+e2npdLpMTc9w9z0/YjToceqpp1Q1NgNN" & _
            "LsPof2pEkN+vChsMngBP7tZY51TtKmgmOVTgXlUJ1fk66j5hx0dU5WVJkUsN81a7zX/53Y/w3Stu4txzXsIH3vd2vvT17zMzNUm7lXi1XrCBUO" & _
            "o7dFjRsVT6FdDDd/CJYvKiYDgasH7NStI0waFJ0xaT3TbdjnSqiSNNnMQo5chzQ1E40iTGWktvNKbdaZNoRbcd+3vStEIzTer68Iv9AWk7JY1j" & _
            "jIW8lMCOblsAqbIsQUsRB2MjMpMwLhzK5qQtMZJHo7LytmRZyeJgSLfbZlTAqJDaiK009c08IS8svRJa7Q6ZVRROUqCVtbQiRWkdvcxgkoR22k" & _
            "LpFFqgUt/Y1EGmxHc/7Qyp76qcO8ezhSZJ5YEXGtIYZoDpuGpoVQNGHpx2KGonjc+WdFAYxzNDTTuF2IcRjEaOCVUy3YKsLOmPCiZbCZiCqCxo" & _
            "RTDKC8Z5znQn9i7FQgqolCWRMrQjkVlaSfXiVhKTxsGglTU43+tjrEWjmeymtNsJ/UHGUn/M1ETKZKcFnsDK3PjGs4rSGAbDYdVnMtKQ5SXzCw" & _
            "OKImNqqk0cJTiUb9Ul5oD09ZNmpM4WjMc5i72BVLCOfNNRH1a8sDQEKyZsWRasmOmiHIyysS/1DcORRAeaUEG44SK3Nvj3JbeiLAr6/R5nvPhM" & _
            "7rrrTu666y4OP2At//L5z1KWhfQgjKOqmGpVLkypqultVYHrJ8z+oMoLrce140BYSMUo9vlNk8NUQH3ACwIgoRTjLOdn3/g6rrr6Wq66+lo2rV" & _
            "/DO994Lt/+wXXMzS/S7XZotaSUs41ijNYSTBOLXzP4Kx2O2KdeRlHERGeSLJPzJEmMs0pCb23OeFT6wp2+klAkVYVAQimn2u0qmSXPpNNwkkQV" & _
            "kSpx7aOVYqrbIS8MWVkKCgtVHX4QF2dpLLkpKU1OYUaUhahkxkiPAcnidVVF3sl2izwv0VbTUlL3ACuLHSVgXGRhNMh8hV1Rv3UU49IElKbbjn" & _
            "BOMcoNI5NjhhpiJTashk4MrURhtGJUOsEHUXSNRY0dKoJEAwaitsKqptIXAFxVAYBOKclP06r2AGjFTGzJxs6j6JA4RxwrcgPKaVpaMxxkGGNo" & _
            "x1L9OUKTKMma037d6MgRK40ppO2XtZIenPreCFnVyENSx9M4pSiEOEfjktGoIIo0E+0UU1iWilG4A9pp3TUniSImOh3yvCQb5xgj4batJAKXsL" & _
            "Q0xpgRyoWmIL4EeGko/Mt6371CMxrmUjDUx6lYaz1GYnwAm2b3niXyvKAockKLtyROcMoH/Fjfmbhyo7vKXZ5lOcaUnHbai9i27Ql++MO76e/d" & _
            "xbv/8NeI4pjCh3gvo9EAHtY+gMa3qvGnwQr82zhIfCnC4bw0WD5CVSC8gqDwIJFafjSlFP3egIMOOZg3XXABX7zo61z8/asoSsubLziP+x95kh" & _
            "899BijcU4SxTgnqnwcxcSRImmlxFFEHuVVIZAk9r39kqRGSv0pHV5CaR8cgSBaDlmszknDjyTxPdxQ0gDENxWRfVydVec5aCtVvq4hVYxEZUN5" & _
            "Qkh1TBRBYh1xbL2v3EpbL9/SHES1Nk7hVAyRQkJpNIWREupKa2kDpjQuinC+or+SBnYYLWHVTkdSNBJFxzMuIiFyq6CIwWlHrATYkZwEh2orVA" & _
            "JxLO70REMrVsR+38g/y8DQrfFZhlaAX+WoSuWVFuJEVUxBJl0WcGbBGE3pYlwk9e5K5SUaES5qoyMBXLUzoL0WGargaoUV/kRuBPgtbRUPI2Xm" & _
            "4liI03PzMhfkX6u6AUykoTAGXTaEgJLO09ZqrCmxOPJS8hCiKAInpb6VdVWlH2NNdWwLhHr+lRbsTJW0Y33XZ+eZvgSu+RJh3sOVZSPK0kf/Ge" & _
            "td5rKI5feGOIpYv349hx52GPfeew833HA9c7t28qbXvZqXnHkWS0tLtFstWd/eZAt0HQruVoTRSDJaZh1UzN7TsrVmGexflQDbxwywlRngSyb7" & _
            "V2lK8rykKAqyPGc0yljqD1E65hN//3kuv+Y6ulOTrF81w6vPOZMjjjqKJE3p9Qe+th9VwkMVD+0rBUmD0IRWK5VYaN8WLDT9bP4ujkKhRRFtsa" & _
            "6bfUQ+/wB8EQXPz3SkqxTmipUF5NeJWeA8g1M1t6NGQfDhwFImOi+lN2HtchEJWFZeDjBoYRJeAbcocb8pjfHMQUeRxDFoSYkWaawrF49Swsjw" & _
            "eVEqclIEBUXiLTiLlAYgrtujRUrKbCcKKZGukOYcNLwBAROwwrgw4g0oS4cp5XyhJqusC2pzwQQs2UoshZMMwWDrKmdQzhIpi8JHelpbBYqJR1" & _
            "iiEGMfcm19YozU3vOr09vLkQ9PF0JVaCWaTxL73gpK+hSArN2iMGRFTllaub9SgGnrc0608o1bGpI/L0pK315MbPdgFhtvIoXYfN84JOSuNLxl" & _
            "1ljfoixIfyNNbJTytXUsrXaLyakp+v0h1153LY8/+ihL8/OcdfoL+au//jPSOKKVxCSpuAXjpgngq2gL2WiPrQVTIAjnaulWH8TsE2OGqpKIaq" & _
            "CFfjHUDKD2X8qEGAkRLTwDyHJG45zBcMxgNMI6xRc+/2W+d8kVRC0pDrrlgK0cfNBWpibaUiIpiihNSVkU5HlOnhceHfV5+A6UjqrzWSuqmFPa" & _
            "o6VBl/XX6/9WPd5CRSIXsufEvi2tbxrhPAF6Qg+2lKj0vruQkjRbC6K+KyFu0ZqimpCtN6N8SzP5TmGdlkwxHftAIHFXSUsOIXqnEs/4EnScor" & _
            "VoPFonWGIsCagWOkpQUQuiFBclONVGRW1UPIHTLWjFOO8h0jGoWKFSh2opifpIkay9rsN1QEutTuwY1EjBCNQYKSuWKVQOqnTYsWTtKRGHngAy" & _
            "lM3A5fKyOQqJrNPGf2cyX0RDvncmB0qvPhcoV1YBOcoZpGKS5IxoHK7IcMan5noGECrJ+dQZzzxkzSpnpbRe4EhYX0NfKk6Jne21Bi/2JO9eTJ" & _
            "Cq+pGT51glqimpSiWl+5RP5aXqTRn6UygUKlKVbS7dqrwgCg1BtCKOEqkHqDVxIg1Sd+/Zw0MP/Zhdu3aS98ec/+qz+d3f/XXSRJMkCZ1WSpL4" & _
            "TlpRRBw3MYDAAJqdrrwzsNIGggQJAh/PAESnqNSH4CoIrr0qSs8K5ww2TOn7qRWloci9BjDOGY8y+sMxvcEQHcXcfutdfOtbl/PUs7uI2indiZ" & _
            "TpqQmSNPGEJu2VrHeNWBsYjrR2kjxpJ91YbJAACrxJYBvAlW0QlXHCKAKIBVFD92kWXoypa6vpanJqsMNLtcor7l8qqo/j8MfwlBfFEmEYJfJX" & _
            "+Q4yym9X4RXL/gGajVqgW7IvGqK2fNYtSNpSJltHUl48aUm13TiGJIEkgo6CNpA66S7SVjABTDiYQl6TTl4dLbEuDun51QOWHCwq6COvITBCch" & _
            "xyBbmTfUsPepRG0nCLEB6b+eg6/7nMfOlwYQCYsXxHAa5Yvp8ta1HlE5Uo63r+9cMIGXXGfxc+BwDL4kPq5DuCLRM+++8RDUJsHesTbFx1HMlb" & _
            "89V7VABNHRpDqBiMCtqHpH+H7tKht2UAupMkqqR+1f/SY1ZRFNPr9dm9czej/ohN69bx1re9nvPOewWmLGilMZ1Om1aSVAwgjn3/jMBktFT4rb" & _
            "peecakPLGH7NtlHr+KAYTV3igwWHkAoArcCX3cJeZfghmMFQ2g9KhplokZMBxnDIZD+oMhoBj0R9x770P88J6HeOrpp+kPBsK/HR4RRVRC8KW2" & _
            "IxwplpYn8BinUiwpIJLUqcjvJ4QOEU4nqCjBRQlKJw2Crs2D6tUk4iYRKgXOV2mNpCGksPuW/40XFWiIYlScQKSlcKny+0YRKkpxUeyP4ZlLIg" & _
            "Sr4hTC71DeQI9QbU/IkcKlGpVGuEh4BRNAW7Qy3fbSW8l3ri3SXaUO3YJWy7GqA5vbsC6FmdgxE8OMhpXAahSrUUwj6e27cewEdjlHz0rRnn4G" & _
            "WakYZvBMBjtK2Z5lijJTkkuTe1rOwWWgigaNlkhxhDFSEzH3By6kvBu5ZyB5IXURfbap1619XkMR1NA6ZDek8lqDMjlYr0W4kG5bNqIDjfg6tS" & _
            "ds5xrHkIrDy+yYYAYrJ1qJr+SDL/+NKyQfwOYSCETjvN6I84YeEmVh0boIIkk+e9BFWohLh6tOO2XzpvWceOLx/MzPnMy6tasw1tDtdGi3Ezpp" & _
            "Kt6uNCaJ676YoSuxuMSh7rCtanPXYw21GVujAhUDCDI1fFG3MGoG+tTVf6wV26b09lNZloyzgrwoyMY5w3HGcDiiPxgxGI4YjkaVHba41Gdubo" & _
            "HRcETmNYcsL70pUZIXJXmlWRjyvBT7ykm4qrF4e8r5gqJihxsTIhMlz9w5RWkt1qlaS1CqJvSgGVRcsbb/KyBFB1DFMxgTTIog7SOUErmgdCzo" & _
            "gFOVmu90KszFV3h1USTaQZT4UwoTI0pQcQuXdES6RynoFBUl8vukhUvbEKcoHUNLGIgigiQWZpJEEGlUrInamqQN7QlHaxKSSYgmHMm0ojUNuu" & _
            "VIUugkglOMcocZwXgRyr6CIZge2IEI7dFQivhYCyaXDsCudLjS4HwdfPJM/rpCModMCSaTikXlGFeOfRhxLglFpqxzFWzhidBIpx1rUVZSZ8GJ" & _
            "eWAKL9lLv6+twDDn9yEQfFB3nY9f1nX4Ot7MwOf4g+9W5cQtKjBUhHKQhIIcPvov0lRt6bUOFeL875QAznGkiSNVeaOSNCJNYlppKk1uPYbVar" & _
            "VopwkT3Q6rV69kdnaGdishjWO63Q6TEx067RatVkK7lZI2MQCtiSJFaEUeCD/002xqAUClCVTD84AqHVgtYwyusdVVoQFiy/gyRtTljIIKFGuF" & _
            "1RrjO/omaUpaCPGWpWUwGpFlUoZ7anqCtJUyzjKyvKDIJbW2KEJcgTCToigoS10xmTJkFFrr86kDMOnRWa+dBNPAejPGOtEsJMBFYZyUYbTO+h" & _
            "BnXQU7VW+sj41vEnylIXpNwXgTA68RhBDNANPruKH+CzruItE2nE/OEXVf4aLUi/YkGPDeexCLmI/FFHBRS8R/1PIaRhvijpgPaQfiDiZKyeOU" & _
            "QRwL9N92kifR8ppER8nn2D/rQsHYwUBJvb+xgpETld9anzYbJG9Q9cXGx4zkb5k11Hr/clJbT5nC4wCl/50ner9NIfa/ciKVFYHA5W+opizOyc" & _
            "oFIe89eCj4T8N1ENayRziFSH0DUiXqfKQFOAwlyiXE11aqemhVF0VKCE75Wn1aCwMI/vcoIo4UUVx3wU6ShCSRTL5WktJqpaRpQtpKfBxIi1Yr" & _
            "pZ2mKK3I8oxYK7rtFokHueueGZ6wg/CqXo13TdXeE3OdCFSH9KOUx0WcMIAAnNWETi0JwwGDdeAanMVzPuslZRSAj9g39kxiTLstxNsStF2hKs" & _
            "BCaE0u1EMl1Q3HSrhnmSY+hdhQFEXD+1BjECHPoMo6tCGTyzVCJr0W4LVM29gnMIeQ+2YaTAM8DlLPCpXp4s2Iqp+B84wk4ALVK6olvdJBxAiD" & _
            "UEGD8FiAjlAetndhX9+ijMjJSxmcLkA70Tq0gaiEOEfFGcRDYRA6BdUGm0ot+zKCTKMGKiSCeyTM31dgeMb6GmC56PS6gKjAKZ/k4gqUzSX3IR" & _
            "BxIHhboio1XBIMnHU441BOS8CMjcDEHkxM5bxWCXE7Jft5Ahfir2PkXfWkvO3ugo1eCysdwEAv6jSWCCF07fcJbd9C4x2Nrnh6KEYT1mKkAzNQ" & _
            "NVEqhdJUDWqjSOzx2Nv+SewZQBwJE/ApvUka00qE6FtJSitJaKUi4bvtNu1OSxKAohAg5wG+pl2/nNYD9TclePWuWRC0qQQEhuGdR0LMrtEBJu" & _
            "zV3CKasvcPNy5Ia4WyGhVFaOeIrATbpDbGWEe7EYhTTawHP6IoJo5zskiYRl4WJIXBpLHv1Cp5BKWxFKb0sdPWawA+gMLV0j9ELFZegMAAGhpB" & _
            "YAzWiizBOUlU9lqO0ICTKLsGPw22FEEGOSF+gxLzBIX1kt+pIOHFTBAGEEKXpaNNc1tTWxAsIRC/fO+CvqksaOv/Gr/dCgPQGh9GIN8pD7apFF" & _
            "wMNgYX4+w+QGdIIws2srevIUepHOdKlBYbFyWIvVOFZw6e2LWRVF/vIWhMuPcdUuN0VjAWZWKP1seelg3aF7FUntjFvxKJeu5sg5idJ+6GcFL1" & _
            "Z+0r7OqKrVPdo8L5rlVUDTcCUVXrs6FOR5GPWNXKE6R8F1zQgUFUDMAHpSVRVDOAJCFJEuIkppXEtNtt0QK8RtBuiYbQStOqfF7kW+RV16KD/K" & _
            "9s1AaxOm96+vlrfKeab/b5WaMegFq+I6qhAgTuKnZzjaNJj3XlvBtEK2Id4SKHS+L6ty40AgmcMiJKhPDjSGyaJI4pypKikCQh44m+LEMVVwmw" & _
            "MNbUWkAg+kZqZSByE3CLCr9QVf3BoCWKViDMwLhQ7NR5jLhWsYI5GZZQ9QiC5uCUJ35duQmD9yEwAuU1gUDwzpsATnlA02sODmEATgmmoFQsn3" & _
            "W93alAQwqnEftWO5w2OK9wWJ148MvfhjaAZxIBxGxoeLLNS1VqoM1Zn2/vjBTc8K47nFS30dZIc44QQGC9Ce4DiQSQV2ijRYW3GuViD7zLdWhn" & _
            "0C72JoD1dQjkKWgc2gN3yjOGyCP2ldvNh69KrIA8pSo4SLEP0ch1NqW4aJ41A1BK4iQCUUceqIs0qEhVyH7QBpYxAc8k4igi1pE0SU1i2kkqAW" & _
            "2pr5GZpqQtCXATfMDb+WlKKxXTIIB9Ubz8XD/xCs/Pg37qJ1SEsHLDenbV974moFvOM7yUq4oJNJd/xS2db7gpBBA7jYtcmH6ci/3D8RPkm32m" & _
            "SUySFKR5LDefFqR5StEqKcpCgMCypCwkuqq0xtv/RpqGOCvRWp4ZSGRWTegSxWUrLSAAyKYh/YOLMUT3BQ9EVQLchQlUngf6Zox+amxYRyqYDe" & _
            "Ge5TtxuUgkn1PCGAgYgVKeAWjZrqKKIcg5ApMQsFDMATENLFH1G6dinI7FC+LPI/5/B9piI4vVkXgotcFqMDgMElhkoAr7rojEOenO5Bzag3EY" & _
            "sccjL3215w84JaXcfVizW7ZNe0J34ARMw8i+Co0AfVLJWaR/sO2Dq00+6wrkqxkADrSPYuSnEHh4fqINKLR2ni5Uva+q6+ZonChbwTRVNNx52g" & _
            "N/uhJwOtKV2q9UQPFV9TnSEtkqmIAQbxzHtBOR9ImX7mkq5kDqhV+aeq0gaAF+e2iUG0Uh2MdrAk3iJ9xX4Pc1NlCRtL/30Ik4jDhIe1VxhsZP" & _
            "mwqAt9GFFEQ10lic0r7styMmtC8KrhQPRXiMQGtBSJMkplWk5K2CPC/IipK8KITQi5K89O9LcTPaUqR/aUUrCKXHqsSkIOmrICX/3hO0C8RPwI" & _
            "PqJiZVhePGlLlg47OcGVi8CxQqokeEnl9K4mUWNbSW+E7pSqMIngilJLovBDWJxgBVcJGKpJOy1oRYAesZh3gYvNuRSMwOX2zV1aJMXInKVoFB" & _
            "JQ6jnA9zVtWjrrxkyvr3EqUnkL93XXnbW3usQDmfN2IQTcdp707TKCc2tbKlMAMXEXz1KlTFdR7o88UIKl+7C5EcdfRfpbq7IOQCUQeVHZ/PYJ" & _
            "c9t0h50BpXEY3k8gdt1oVHK627KiQdsfkb5upyPCAQoGgIgTlIdGXtm0+80KsFn4/gi0VDSJNUTIUk8l6BYAKIORz5/WIPRIZrqDUBquCfagRN" & _
            "wL+viN3TtoIGMPgT7cHrogKVluAC8bsG95AJxYoNhVPiHwkPK4oCWxaMoKxDFqNIoppapaFsGfKiZgKl759elqVX/QXtF5U91BAwtbofpL+rTY" & _
            "CqpDLhO1fb/rZhHvgSW0FzqHUnGrhBmEi5LeN/G3hj5Zp2qia8wPCCSeAlLk55rdubBR72rMHA5TKQgAOgKikvnz2OEDViIYI24dFipzxVK1uZ" & _
            "C1Y5rNM4LdelmosjMC0nmY8CxhmUL5bS1AAUDmXF1nYevJNMOK/1eUNfdBotvQlD8cvKddd04cn3tZ/deaQ+ZCp6xkC90JV/vsH1phQes/Ds21" & _
            "s34fvKBA3Rep5BylUHk9ahKg0geAQ8qK1CpF+I8lxuAtTMwbc61z7M2meoJt7MFZteiQtP66raTwDMU+81SD2IHse15K+Ci8I1NEwAGnhczQdU" & _
            "NR8VYxC11b+VNR+HfYKga6oUNZggUkNcCPJDSXTQ8iC0AqsFBPIuLf9U0EoaR8amZgCmrFH8pPQ+0aKkLAsKL/VLI6G/xliRvCFRw5pG/0Cvzu" & _
            "MqLECu2nmGUIOAVRBTSL2sAEKf7kwIgZaJ0J5dBlzAEaISXeUBcJ50mkaS8olG2n8vIKMK5jFBC8CbDyoEDxE8Ef6YSjf295pA+J2vgOQCwQez" & _
            "IcQaVKaGnxssVkk5KbRUBcKngCv//JW3t0O15mZQnAO08+o+mqpvpUNCYi0oooqAJbU3+OWdMBMnKDxKABhrPQNA4XxknbLWq+6B4GnMiKrWXr" & _
            "02xZ1X95Vw1cIWgvYCqLmu/UIX6akrr4AK9rMnHvH1aw+ZqNoUiKKfwACCai4YmG/3raWaUhTwgDgiTiIiJb/XPpIvbtj5SRQtV/tjOVasQ9BP" & _
            "kxEtD/ipmGOg9UD+lfbuKtO+ulEqDKDmCE2m4ZuO1Z89X618rkpu0gZuWrlvau6ktcIYhdaSKqkjjU1spconZUwZlxSpoShi6TfvQqGEhrrvGi" & _
            "XIPSAYQoYdjlBVGOcqSR3KW4kWUOMCgYiDsVKBgcEr4O1FIcqgDijvefBxA14zCkZjjZeG+/bS2zOPMPe2Wrrh9yLZbTiWkzlexgx0wLG9GaH8" & _
            "70LHWBVcj0KgqIqcKyYWyv85T7lCB64irCbhVwvJ+R84XQsSJ8vJ51aKlmRtpZbLfhJ3r4g9cVovbeUuQrBWcA25hkYgdqyAeBVBVlPrQOkqB8" & _
            "DJw62nsprpGtRbrue4+t6hXqMVriV7BWmr/PpWSnCCSEdV5J0Obu+wr8/Dj5cF5lDjXz67tQ7hVTXA6AVjrH06exzyCOqaGTq4IP2xK3ytorXA" & _
            "xOoZC0zac3iCOd4ccZgYVbF0PxMNae+8688tAx2qpy0LQiufVeetXRURTABRhwNHVRjriCNB8eNIU0YRsSlJk1gi/mzw69cEXyUjVQCg9Sq4rW" & _
            "vZEez8wBioqq5K1pfcow12oq2Xg8P5JJCG1Pd6pEIkeGmNqPwNiV+tpjAz4WEQkH8q5hCMB+vxApnu2l2olPaeiooERWJ7DwbBZAjGn44k200F" & _
            "ABH/vGoPBODNhLA4EKm8jKiCe0mJel2ZfQjxe9VRpL8kJUsgjQWks3MtfQNjcdW58NWig+SWzbb6rkJPCaq6104aa7Wy/8NCdwHwa3As7HIXdb" & _
            "inRsxJuIYa7pIdoyBV/f4heCZqnDNSClVl4PniG4EZBM2vYg6y7oP7LjCAULOijkOo4wiEwYT32jObgEPU9LMcAwjPrkmXNOakXoBNmg10Hu+D" & _
            "/zePFMRFtRaVJwxU8xfeHMDbbFq6lsoD1RXgYq1kyyml0NZinUZbi9GaKLLEJmpUG6oTjmQbFfFLH8IQ9FNLd1nUcrPCALx0DxLY1SHNjgaBUy" & _
            "PHTS9BrQ8JsZvGPmFbFWHl57WSgGF+VHMywXOThjkQZNJyzu38MULYcgAl5VANBhB+4xlAAHeUFtSvOm51ToUEzikIQt2fK6TN0iTk8EzBYwHy" & _
            "nUhpr8u4EIHnqjmoYkX83NbJNDROSs0AGuppkMRBGwhaTDA/A1FTHbu5Xr3O1OB1EIRQ2E2YmfPHcp7RRLrWCJpSVfu5Uo5K9a6C3hqqv24IuO" & _
            "Y25bdHWqNjRRQ0hHD8KsjIexcqfKHhVmzY/Trcj9Y1g/OT9pMYgKsnIbgBwmT597Gqvmjs3FicVX58ddBwCFWpXc4TgXX4GnN+apWqcqNlQiXE" & _
            "0jnRArTVRNpitLQHq7sM+/fBpddQ2wOxB1ee9f5nvwwb+4Q16ar1VUv2WlMI5czDIg+goSzu2o6vwcWG9G9IqUAy1f8qBGPKwnEqeFGCoqqqa6" & _
            "vnOxBrrU1U+wfGorxsrY4fgEI8cKu8R0DTHHK/VETSZDi11uL3bDCAxtP3mmRzW5Di4eo9ARLWhWcG9QTX6ywQr6ueXLWuaqzJNWe0urba0xRA" & _
            "vMCBG2BhA81uMuPqrptiMxxHNzSHppRV/rr885E8AL2ckBsegaZdrr2Urr5XTYahlmkNel9tQu3LTLTPPcBrF9WH6lorzaa6//rea2S/fh/vw0" & _
            "LrRdTQW51fumHmRDlwy7iKcMh6YSsN1oWL88ixUljtsFYCiITg5QZrAvcS3FiMjZDmIHVkn1x7w30X1Hi3/G8I+Q3qbr1OPbOoJD7LzAeZg+XE" & _
            "GRiJ9cetJjUIzWp9B6bIsskXezYEpoZpVcu0sXD+envwGoSH3NAQqkmXpdvk6PJsmiZGkzk1mKFSQY+piabJxgIRuqDvaP+dW3asYIsrX5ijkk" & _
            "o60FiTXdamR8UMXD0j9RILBL0PnVbaRj3nwcUsqr9nDvXP62ejXBXGHk4XJGd1z4FogQCSah2krKqPjWowgXr+VENiC/CofUDnckwsxBtUeTRa" & _
            "7RNPoKvYBKX5iVDgwISqa6omJFzj8jlqTFbFuoM530gHDk+9mo7Gg6kndfmegSAD8cmJJUzW1YTqT1HZ69X2EL3XiNirEPp6W52ODKHEUmiSWF" & _
            "9HYGCuXlMsD/11nhOE661Qf8I6bBAIjX0D42ks/6ANBWZS60L1Ilm+sOpzVGQWCpE0BVwl3ZZL6PpvYFCq3l493PqacBVpLpuTwAiD7RgOW9vE" & _
            "TYIL/zUgSL/AKvW7mje/X1hY1YzV66TmeNUyrK8/HENR3UdjGhsegwYTcIHwqMpZCE9UPiy2eY2NeQ4TQRNnCKp0IPjlRKYq4ReEGjRt8X2j9G" & _
            "qiD9K6wSgCETfcebWLr9Y6tPJqvmcqgYD3zQtoroOm7G7eW/Odc/WmRkGQ5lNvztRPG419HDhfXKEiMEIhkQahNWzr0E04SOAA8FXVhz21NgnX" & _
            "NY5bMwUqraDm7K4yQYLkt0HqW5CaA/Xib0qkiphdjf5XjIGaWLVSNSH5b5uCbBntBo1pn7lrysVKWwjX3BDn1ZX61Vl5JfxCdM2H21gIgYFZ6v" & _
            "mTn6pqX/WfPGYVVkk9OY3FXT3Yxk1XcUiBDS9fQc7yn43mFQcm1NQyKkWqcbqK6XspXklBV0tIOY6fI1evD7XP78PGJuNW1PEF9fHDd64G3kLc" & _
            "QJNJqFqyV3+9SyNoHP7Pcsn+00yHoCnQIPhwjcuuqxY0P8Fk/7OHHH63XAP4/24sa1MUiEhREWlgAriG2l0RXGACAc23FZMAD+YtU/0bzMA2pP" & _
            "1PUnQt9f3mqgFpWDiNn9SaQK2xhK1BWa5ANqUa16jqBRWKzPjPKnDw5lw1GEClCVBz7nDMpmrnqs8NbwVU25ZJspoWKhqu52/5VP3k4lAEL05T" & _
            "lLgmA6h+35hcAgMIQmH5/FXaQli0Dc2rumwleJHckyVoncqvH7mvJh5FVe5tH0WI+ok12G/1sGvhEP5rSvWgSSlc5QGqxUWDkSyT/kKsFeOpmI" & _
            "KmKfHrNVcTcNAUqmMuO7b/vMwMCfOmqme97DHWkrDxPBoTvc9QzjWe4v9dw4V5bsrIn7rbPm9+coP76Zt/Yu///CzN3/7v3er//RPy/8uolnxj" & _
            "277k878eP+2efoJn/pQz/p+f6T8780+7/v/Vlfyfj//d6/y/oInlkvQnZqF+/395LtX889OeYb3f//7c1sIC/vND/p+M//8wgP1j/9g//h8x9P" & _
            "96l/1j/9g//t869jOA/WP/eA6P/Qxg/9g/nsNjPwPYP/aP5/DYzwD2j/3jOTz2M4D9Y/94Do/9DGD/2D+ew2M/A9g/9o/n8NjPAPaP/eM5PPYz" & _
            "gP1j/3gOj/0MYP/YP57DYz8D2D/2j+fw2M8A9o/94zk89jOA/WP/eA6P/Qxg/9g/nsNjPwPYP/aP5/DYzwD2j/3jOTz2M4D9Y/94Do/9DGD/2D" & _
            "+ew2M/A9g/9o/n8NjPAPaP/eM5PPYzgP1j/3gOj/0MYP/YP57D4/8DtrFogDHC9AwAAAAASUVORK5CYII="
            Dim iconBytes As Byte() = Convert.FromBase64String(iconBase64)
            Using iconStream As New System.IO.MemoryStream(iconBytes)
                Using sourceIcon As New System.Drawing.Icon(iconStream)
                    Me.Icon = CType(sourceIcon.Clone(), System.Drawing.Icon)
                    NotifyIcon1.Icon = CType(sourceIcon.Clone(), System.Drawing.Icon)
                End Using
            End Using
            Me.ControlBox = True
            Me.ShowIcon = True
        Catch ex As Exception
            WriteLog("Application icon could not be loaded: " & ex.Message)
        End Try
    End Sub

    Private infoTimer As New Timer()
    Private ReadOnly logWriteLock As New Object()
    Private Sub InfoTimer_Tick(sender As Object, e As EventArgs)
        LabelInfoBar.Text = ""
        infoTimer.Stop()

    End Sub

    ' Helper to safely get cell value as string
    Private Function GetCellString(row As DataGridViewRow, index As Integer) As String
        If row Is Nothing Then Return String.Empty
        If row.Cells Is Nothing Then Return String.Empty
        If index < 0 OrElse index >= row.Cells.Count Then Return String.Empty
        Dim val = row.Cells(index).Value
        If val Is Nothing Then Return String.Empty
        Return val.ToString()
    End Function

    ' Helper to prefer Tag over Value when reading paths
    Private Function GetCellValueOrTag(row As DataGridViewRow, index As Integer) As String
        If row Is Nothing Then Return String.Empty
        If row.Cells Is Nothing Then Return String.Empty
        If index < 0 OrElse index >= row.Cells.Count Then Return String.Empty
        Dim c = row.Cells(index)
        If c.Tag IsNot Nothing Then Return c.Tag.ToString()
        If c.Value IsNot Nothing Then Return c.Value.ToString()
        Return String.Empty
    End Function

    Private Sub EnableDoubleBuffer(dgv As DataGridView)
        Dim dgvType As Type = dgv.GetType()
        Dim pi As System.Reflection.PropertyInfo = dgvType.GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance Or System.Reflection.BindingFlags.NonPublic)
        pi?.SetValue(dgv, True, Nothing)
    End Sub

    Private Sub ZeilenNeuNummerieren()
        For i As Integer = 0 To DataGridView1.Rows.Count - 1
            DataGridView1.Rows(i).Cells(0).Value = i + 1
        Next
    End Sub

    Private Sub Button2_Click(sender As Object, e As EventArgs) Handles Button2.Click
        If Not accessGranted Then
            ShowInfo("Please unlock settings first.", Color.OrangeRed)
            Exit Sub
        End If

        If layoutActive Then
            HideProjectAdministration(False)
            RestoreMainWindowSize()
        Else
            LoadDataGridViewFromCSV()
            layoutActive = True
            DataGridView1.Visible = True
            Button3.Visible = True
            Button4.Visible = True
            Button5.Visible = True
            LabelSaveStatus.Visible = True
            ButtonOKDelete.Visible = False
            ResizeForProjectAdministration()
        End If
    End Sub

    Private Sub DataGridView1_CellContentClick(sender As Object, e As DataGridViewCellEventArgs) Handles DataGridView1.CellContentClick

        ' Beim Anklicken einer Zelle keine Zeile löschen.
        ' Das Löschen erfolgt ausschließlich über Button4.

    End Sub

    Private Sub DataGridView1_DataError(sender As Object, e As DataGridViewDataErrorEventArgs) Handles DataGridView1.DataError
        ' Ungueltige/alte CSV-Werte duerfen die Bedienoberflaeche nicht blockieren.
        e.ThrowException = False
        If projectRowsLoading Then Return
        If e.Exception IsNot Nothing Then
            WriteLog("Projektliste: Zellwert konnte nicht dargestellt werden: " & e.Exception.Message)
        End If
    End Sub

    Private Sub Button3_Click(sender As Object, e As EventArgs) Handles Button3.Click
        If DataGridView1.Rows.Count >= MAX_ZEILEN Then
            ShowInfo("Maximum 10 lines allowed! ", Color.Red)
            infoTimer.Stop()  ' sicherstellen, dass der Timer neu startet
            infoTimer.Start()
            Exit Sub
        End If

        Dim nr = DataGridView1.Rows.Count + 1

        'DataGridView1.Rows.Add(nr, ".plc", "C:\", "C:\", Date.Now.ToShortDateString, "ZIP")
        DataGridView1.Rows.Add(nr, ".plc", "C:", "C:", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), "ZIP")

        For i As Integer = 0 To DataGridView1.Rows.Count - 1
            If i Mod 2 = 0 Then
                DataGridView1.Rows(i).DefaultCellStyle.BackColor = Color.LightGray
            Else
                DataGridView1.Rows(i).DefaultCellStyle.BackColor = Color.White
            End If
        Next

        ShowInfo(" new line added, please don't forget to save ", Color.Green)
        infoTimer.Stop()  ' sicherstellen, dass der Timer neu startet
        infoTimer.Start()
    End Sub

    Private Sub DataGridView1_RowsAdded(sender As Object, e As DataGridViewRowsAddedEventArgs) Handles DataGridView1.RowsAdded
        If projectRowsLoading Then Return
        RefreshDashboardCounts()
        If layoutActive Then AdjustDataGridViewHeight()
    End Sub

    Private deletingRowIndex As Integer = -1
    Private Sub Button4_Click(sender As Object, e As EventArgs) Handles Button4.Click
        ' Prüfen ob eine Zeile ausgewählt ist
        If DataGridView1.SelectedRows.Count > 0 Then
            ' Zeile merken
            deletingRowIndex = DataGridView1.SelectedRows(0).Index

            ShowInfo(" please confirm with the 'sure' button ", Color.Red)
            infoTimer.Stop()  ' sicherstellen, dass der Timer neu startet
            infoTimer.Start()
            ' OK-Button sichtbar machen
            ButtonOKDelete.Visible = True
            ButtonOKDelete.Text = " sure ?"
            ButtonOKDelete.AutoSize = True
            ButtonOKDelete.AutoSizeMode = AutoSizeMode.GrowAndShrink
            ButtonOKDelete.BackColor = Color.Yellow
            ButtonOKDelete.ForeColor = Color.Black

            ' OK-Button sichtbar machen **direkt neben Button4**
            ButtonOKDelete.Visible = True
        End If
    End Sub

    Private Sub DataGridView1_RowsRemoved(sender As Object, e As DataGridViewRowsRemovedEventArgs) Handles DataGridView1.RowsRemoved
        If projectRowsLoading Then Return
        RefreshDashboardCounts()
        If layoutActive Then AdjustDataGridViewHeight()
    End Sub

    ' ----------------------------
    ' Timer Tick (Countdown + 06:00 Uhr Check)
    ' ----------------------------

    Private Sub Timer1_Tick(sender As Object, e As EventArgs) Handles Timer1.Tick


        ' Zuerst die Variable deklarieren
        Dim remaining As TimeSpan = accessGrantedUntil - DateTime.Now

        If remaining.TotalMinutes < 3 Then
            ' ProgressBar rot
            SendMessage(ProgressBarTime.Handle, PBM_SETSTATE, PBST_ERROR, 0)
        Else
            ' ProgressBar normal grün
            SendMessage(ProgressBarTime.Handle, PBM_SETSTATE, PBST_NORMAL, 0)
        End If

        If remaining.TotalMinutes < 1 Then
            LabelTime.ForeColor = Color.FromArgb(255, 138, 128)
        ElseIf remaining.TotalMinutes < 5 And remaining.TotalMinutes > 1 Then
            LabelTime.ForeColor = Color.FromArgb(255, 209, 102)
        Else
            LabelTime.ForeColor = Color.FromArgb(143, 224, 177)
        End If

        If remaining.TotalSeconds > 0 Then
            ' ProgressBar aktualisieren (sicherstellen, dass Wert im Bereich liegt)
            Dim secondsLeft As Integer = CInt(Math.Max(0, Math.Min(ProgressBarTime.Maximum, remaining.TotalSeconds)))
            ProgressBarTime.Value = ProgressBarTime.Maximum - secondsLeft
            ' Zeit anzeigen (doppelte Anführungszeichen entfernt)
            Dim countdown As String = remaining.Minutes.ToString("00") & ":" & remaining.Seconds.ToString("00")
            SetAccessStatus("ZUGRIFF ENDET IN: " & countdown, "ACCESS EXPIRES IN: " & countdown)
            LabelTime.Visible = True
        Else
            If PasswordProtectionEnabled() Then
                LockForPasswordEntry(False)
                SetAccessStatus("ZUGRIFF ABGELAUFEN – PASSWORT EINGEBEN", "ACCESS EXPIRED - ENTER PASSWORD")
                DataGridView1.BackColor = SystemColors.Window
                DataGridView1.ForeColor = Color.Black
                Me.Hide()
                NotifyIcon1.Visible = True
            End If


        End If



    End Sub


    Private Sub TextBoxPassword_KeyDown(sender As Object, e As KeyEventArgs) Handles TextBoxPassword.KeyDown
        If e.KeyCode = Keys.Enter Then
            ' ButtonLogin "klicken"
            e.SuppressKeyPress = True  ' verhindert Piepton
            ' Enter-Taste nicht weiterleiten, damit kein "Ding" piept
            e.SuppressKeyPress = True
            CheckPassword()            ' Prüffunktion aufrufen
        End If
    End Sub


    'Private Const admin As String = "mubea"
    Private accessGrantedUntil As DateTime = DateTime.MinValue
    Private accessGranted As Boolean = False

    ' Zeigt Unterseiten als flackerarmen Maskenwechsel.
    ' Die Hauptmaske bleibt sichtbar im Hintergrund; die modale Unterseite
    ' wird als Owner-Fenster exakt darueber angezeigt. Dadurch entfallen
    ' Hide/Show, erneutes Layouten und der sichtbare Neuaufbau der Hauptmaske.
    Private Sub ShowSecondaryMask(mask As Form)
        If mask Is Nothing OrElse mask.IsDisposed OrElse mask.Visible Then Return

        ' Unterseiten werden als vorbereitete, borderless Dialoge exakt ueber
        ' der Hauptmaske angezeigt. Die Hauptmaske bleibt sichtbar und wird
        ' weder versteckt noch nach dem Schliessen neu aufgebaut.
        mask.FormBorderStyle = FormBorderStyle.None
        mask.ControlBox = False
        mask.ShowInTaskbar = False
        mask.StartPosition = FormStartPosition.Manual
        mask.Owner = Me
        mask.TopMost = False
        If mask.ClientSize <> Me.ClientSize Then mask.ClientSize = Me.ClientSize
        mask.Bounds = Me.Bounds
        mask.DialogResult = DialogResult.None

        ' Die Konfiguration kann beim Hintergrund-Preload noch mit der
        ' Mindestgroesse vorbereitet worden sein. Nach dem finalen Groessenabgleich
        ' wird das responsive Layout mit der echten TabPage-Breite neu berechnet.
        Dim configurationMask As Configuration = TryCast(mask, Configuration)
        If configurationMask IsNot Nothing Then configurationMask.RefreshResponsiveLayout()

        mask.ShowDialog(Me)
        If Not Me.IsDisposed AndAlso Me.Visible Then Me.Activate()
    End Sub

    Private Sub StartMaskPreload()
        maskPreloadIndex = 0
        RemoveHandler maskPreloadTimer.Tick, AddressOf MaskPreloadTimer_Tick
        AddHandler maskPreloadTimer.Tick, AddressOf MaskPreloadTimer_Tick
        maskPreloadTimer.Start()
    End Sub

    Private Sub MaskPreloadTimer_Tick(sender As Object, e As EventArgs)
        Try
            Select Case maskPreloadIndex
                Case 0
                    EnsureConfigurationForm()
                    WriteLog("Konfigurationsmaske im Hintergrund vorbereitet.")
                Case 1
                    EnsureHelpForm()
                Case 2
                    EnsureLogbookForm()
                Case 3
                    EnsureRestoreForm()
                    WriteLog("Weitere Bedienmasken im Hintergrund vorbereitet.")
                Case Else
                    maskPreloadTimer.Stop()
                    Return
            End Select
        Catch ex As Exception
            WriteLog("Maskenvorbereitung fehlgeschlagen (Schritt " & maskPreloadIndex.ToString() & "): " & ex.Message)
        Finally
            maskPreloadIndex += 1
            If maskPreloadIndex > 3 Then maskPreloadTimer.Stop()
        End Try
    End Sub

    Private Sub EnsureConfigurationForm(Optional showCameraTab As Boolean = False)
        If configForm Is Nothing OrElse configForm.IsDisposed Then
            configForm = New Configuration()
            AddHandler configForm.PasswordProtectionChanged, AddressOf HandlePasswordProtectionChanged
            configForm.ClientSize = Me.ClientSize
        End If
        configForm.ZipCount = zipProjects.Count
        configForm.CopyCount = copyProjects.Count
        configForm.WatchCount = watchProjects.Count
        configForm.ZipErrorCount = zipErrors.Count
        configForm.CopyErrorCount = copyErrors.Count
        configForm.WatchErrorCount = watchErrors.Count
        configForm.SetCameraTabAdvancedAccess(showCameraTab)
        configForm.PrepareForFirstDisplay()
    End Sub

    Private Sub EnsureHelpForm()
        If helpForm Is Nothing OrElse helpForm.IsDisposed Then
            helpForm = New FrmHelp()
            helpForm.ClientSize = Me.ClientSize
        End If
        helpForm.PrepareForFirstDisplay(Me.ClientSize)
    End Sub

    Private Sub EnsureLogbookForm()
        If logbookForm Is Nothing OrElse logbookForm.IsDisposed Then
            logbookForm = New FrmLogbook()
            logbookForm.ClientSize = Me.ClientSize
        End If
        logbookForm.PrepareForFirstDisplay(Me.ClientSize)
    End Sub

    Private Sub EnsureRestoreForm()
        If restoreForm Is Nothing OrElse restoreForm.IsDisposed Then
            restoreForm = New FormRestore(DataGridView1, AddressOf SetDashboardLanguage)
            restoreForm.ClientSize = Me.ClientSize
        End If
        restoreForm.PrepareForFirstDisplay(Me.ClientSize)
    End Sub

    Private Sub ButtonMinimize_Click(sender As Object, e As EventArgs)
        Button1_Click(Button1, EventArgs.Empty)
    End Sub

    Private Sub ButtonLogout_Click(sender As Object, e As EventArgs)
        If Not PasswordProtectionEnabled() Then Return
        LockForPasswordEntry(True)
        ShowInfo("You have been logged out. Please enter your password.", IndustrialTheme.Warning)
        FocusPasswordEntry()
    End Sub

    Private Sub DashboardHeader_MouseDown(sender As Object, e As MouseEventArgs)
        If e.Button <> MouseButtons.Left OrElse Me.FormBorderStyle <> FormBorderStyle.None Then Return
        ReleaseCapture()
        SendMessage(Me.Handle, WM_NCLBUTTONDOWN, New IntPtr(HTCAPTION), IntPtr.Zero)
    End Sub

    Private Sub CheckPassword()
        If Not PasswordProtectionEnabled() Then
            GrantAccessWithoutPassword()
            TextBoxPassword.Clear()
            Return
        End If

        Dim input As String = TextBoxPassword.Text.Trim()
        Dim storedPassword As String = ReadSetting(1).Trim()

        If String.IsNullOrWhiteSpace(storedPassword) Then
            TextBoxPassword.Clear()
            SetAccessStatus("PASSWORT NICHT EINGERICHTET", "PASSWORD NOT CONFIGURED")
            LabelTime.ForeColor = IndustrialTheme.Danger
            LabelTime.Visible = True
            ShowInfo("Password protection is enabled but no password is configured.", Color.Red)
            FocusPasswordEntry()
            Return
        End If

        If String.Equals(input, storedPassword, StringComparison.Ordinal) Then
            GrantAccessWithPassword()
            ShowInfo(" password accepted ", Color.Green)
        Else
            TextBoxPassword.Clear()
            SetAccessStatus("FALSCHES PASSWORT – ERNEUT VERSUCHEN", "INCORRECT PASSWORD - TRY AGAIN")
            LabelTime.ForeColor = IndustrialTheme.Danger
            LabelTime.Visible = True
            ShowInfo("Incorrect password. Please try again.", Color.Red)
            FocusPasswordEntry()
        End If
    End Sub

    Private Function PasswordProtectionEnabled() As Boolean
        Return ReadBoolSetting(2, False)
    End Function

    Private Sub SetProtectedControlsEnabled(enabled As Boolean)
        accessGranted = enabled
        ToolStripMenuISettings.Enabled = enabled
        Button2.Enabled = enabled
        ButtonConfiguration.Enabled = enabled
        Button3.Enabled = enabled
        Button4.Enabled = enabled
        Button5.Enabled = enabled

        Dim protectedMode As Boolean = PasswordProtectionEnabled()
        TextBoxPassword.Visible = Not (protectedMode AndAlso enabled)
        If ButtonLogout IsNot Nothing Then
            ButtonLogout.Visible = protectedMode AndAlso enabled
            ButtonLogout.BringToFront()
        End If
        If dashboardHeader IsNot Nothing AndAlso Me.IsHandleCreated Then
            ApplyMainWindowLayout()
        End If
    End Sub

    Private Sub LockForPasswordEntry(Optional showWindow As Boolean = True)
        Timer1.Stop()
        accessGrantedUntil = DateTime.MinValue
        ProgressBarTime.Value = 0
        SetProtectedControlsEnabled(False)
        HideProjectAdministration(False)
        RestoreMainWindowSize()
        TextBoxPassword.Clear()
        SetAccessStatus("PASSWORT EINGEBEN UND BESTÄTIGEN", "ENTER PASSWORD AND PRESS ENTER")
        LabelTime.ForeColor = IndustrialTheme.Warning
        LabelTime.Visible = True
        TextBoxPassword.Visible = True
        If ButtonLogout IsNot Nothing Then ButtonLogout.Visible = False

        If showWindow Then
            Me.ShowInTaskbar = False
            Me.WindowState = FormWindowState.Normal
            Me.Show()
            Me.Activate()
            BeginInvoke(New MethodInvoker(Sub() FocusPasswordEntry()))
        End If
    End Sub

    Private Sub GrantAccessWithoutPassword()
        Timer1.Stop()
        accessGrantedUntil = DateTime.MinValue
        ProgressBarTime.Value = 0
        SetProtectedControlsEnabled(True)
        TextBoxPassword.Clear()
        SetAccessStatus("PASSWORTSCHUTZ: AUS", "PASSWORD PROTECTION: OFF")
        LabelTime.ForeColor = IndustrialTheme.Muted
        LabelTime.Visible = True
    End Sub

    Private Sub GrantAccessWithPassword()
        SetProtectedControlsEnabled(True)
        accessGrantedUntil = DateTime.Now.AddMinutes(20)
        ProgressBarTime.Maximum = 20 * 60
        ProgressBarTime.Value = 0
        ProgressBarTime.Visible = True
        Timer1.Stop()
        Timer1.Start()
        TextBoxPassword.Clear()
        SetAccessStatus("ZUGRIFF FREIGEGEBEN", "ACCESS GRANTED")
        LabelTime.ForeColor = IndustrialTheme.Success
        LabelTime.Visible = True
    End Sub

    Private Sub FocusPasswordEntry()
        If Me.IsDisposed OrElse Not TextBoxPassword.Visible OrElse Not TextBoxPassword.Enabled Then Return
        TextBoxPassword.Focus()
        TextBoxPassword.SelectAll()
    End Sub

    Private Async Sub HandlePasswordProtectionChanged(enabled As Boolean)
        If enabled Then
            LockForPasswordEntry(True)
            ShowInfo("Password protection enabled. Please sign in.", Color.DarkOrange)
            ' Die Konfiguration schliesst sich kurz nach dem Speichern.
            ' Danach die Hauptmaske sicher in den Vordergrund holen und fokussieren.
            Await Task.Delay(1500)
            If Not Me.IsDisposed AndAlso PasswordProtectionEnabled() AndAlso Not accessGranted Then
                Me.ShowInTaskbar = False
                Me.WindowState = FormWindowState.Normal
                Me.Show()
                Me.Activate()
                FocusPasswordEntry()
            End If
        Else
            GrantAccessWithoutPassword()
            ShowInfo("Password protection disabled.", Color.Green)
        End If
    End Sub

    Private Sub Button5_Click(sender As Object, e As EventArgs) Handles Button5.Click
        ' Funktion aufrufen
        SaveDataGridViewToCSV()
    End Sub

    ' ----------------------------
    ' Speicher-Funktion für DataGridView
    ' ----------------------------
    Private Sub SaveDataGridViewToCSV(Optional showMessage As Boolean = True)
        ' Pfad im Projektordner
        Dim filePath As String = System.IO.Path.Combine(Application.StartupPath, "Daten.csv")

        Dim lines As New List(Of String)

        ' Spaltenüberschriften
        Dim headers As String = String.Join(";", DataGridView1.Columns.Cast(Of DataGridViewColumn).Select(Function(c) c.HeaderText))
        lines.Add(headers)

        ' Zeilen durchgehen
        For Each row As DataGridViewRow In DataGridView1.Rows
            If Not row.IsNewRow Then
                Dim cells As New List(Of String)
                For Each c As DataGridViewCell In row.Cells
                    ' Wenn Tag gesetzt → Pfad verwenden, sonst Value
                    If c.Tag IsNot Nothing Then
                        cells.Add(c.Tag.ToString())
                    Else
                        cells.Add(If(c.Value IsNot Nothing, c.Value.ToString(), ""))
                    End If
                Next
                lines.Add(String.Join(";", cells))
            End If
        Next


        ' Datei wird automatisch erstellt oder überschrieben
        System.IO.File.WriteAllLines(filePath, lines)

        ' Status auf Form anzeigen statt MessageBox
        If showMessage Then
            ShowInfo(" Settings saved successfully", Color.Green)
        End If
        infoTimer.Stop()  ' sicherstellen, dass der Timer neu startet
        infoTimer.Start()

        If showMessage Then
            LabelSaveStatus.Text = "✅ OK"
            LabelSaveStatus.ForeColor = Color.Green
        End If



        Dim csvFile As String = Path.Combine(Application.StartupPath, "Daten.csv")

        Using writer As New IO.StreamWriter(csvFile, False)

            ' Kopfzeile schreiben
            Dim columnHeaders = DataGridView1.Columns.Cast(Of DataGridViewColumn)().
            Select(Function(c) c.HeaderText)

            writer.WriteLine(String.Join(";", columnHeaders))

            ' Datenzeilen schreiben
            For Each row As DataGridViewRow In DataGridView1.Rows

                If row.IsNewRow Then Continue For

                Dim cellValues = row.Cells.Cast(Of DataGridViewCell)().
                Select(Function(c) If(c.Value IsNot Nothing, c.Value.ToString(), ""))

                writer.WriteLine(String.Join(";", cellValues))

            Next

        End Using

        StartWatchers()
        RefreshDashboardCounts()

        ' Optional: Status nach 2 Sekunden wieder ausblenden
        Dim t As New Timer()
        AddHandler t.Tick, Sub()
                               LabelSaveStatus.Text = ""
                               t.Stop()
                           End Sub
        t.Interval = 2000 ' 2 Sekunden
        t.Start()
    End Sub



    Private Sub LoadDataGridViewFromCSV()
        Dim filePath As String = Path.Combine(Application.StartupPath, "Daten.csv")
        If Not File.Exists(filePath) Then Return

        Dim wasVisible As Boolean = DataGridView1.Visible
        projectRowsLoading = True
        DataGridView1.SuspendLayout()
        Try
            DataGridView1.Visible = False
            DataGridView1.Rows.Clear()

            Dim lines() As String = File.ReadAllLines(filePath)
            If lines.Length > 1 Then
                For i As Integer = 1 To lines.Length - 1
                    If String.IsNullOrWhiteSpace(lines(i)) Then Continue For
                    Dim sourceCells() As String = lines(i).Split(";"c)
                    Dim cells(5) As String
                    For column As Integer = 0 To Math.Min(5, sourceCells.Length - 1)
                        cells(column) = sourceCells(column)
                    Next
                    If String.IsNullOrWhiteSpace(cells(5)) Then cells(5) = "ZIP"
                    Dim mode As String = cells(5).Trim().ToUpperInvariant()
                    If mode <> "ZIP" AndAlso mode <> "ZIP_FOLDER" AndAlso mode <> "COPY" AndAlso mode <> "WATCH" Then
                        cells(5) = "ZIP"
                    Else
                        cells(5) = mode
                    End If
                    DataGridView1.Rows.Add(cells)
                Next
            End If
        Finally
            DataGridView1.ResumeLayout(False)
            projectRowsLoading = False
            DataGridView1.Visible = wasVisible
        End Try

        RefreshDashboardCounts()
        If layoutActive Then ResizeForProjectAdministration()
    End Sub

    Private Sub DataGridView1_CellDoubleClick(sender As Object, e As DataGridViewCellEventArgs) Handles DataGridView1.CellDoubleClick

        ' Prüfen ob gültige Zeile
        If e.RowIndex < 0 Then Exit Sub

        ' Nur Spalte 3 und 4 verwenden
        If e.ColumnIndex = 2 Then

            Dim backupMode As String =
        If(DataGridView1.CurrentRow.Cells(5).Value, "ZIP").ToString().ToUpper()

            If backupMode = "WATCH" OrElse
            backupMode = "ZIP_FOLDER" OrElse
            (backupMode = "ZIP" AndAlso
            (Control.ModifierKeys And Keys.Shift) = Keys.Shift) Then

                Using dialog As New FolderBrowserDialog()

                    dialog.Description = "Zu überwachenden Ordner auswählen"

                    If dialog.ShowDialog() = DialogResult.OK Then

                        Dim zelle As DataGridViewCell =
                        DataGridView1.Rows(e.RowIndex).Cells(e.ColumnIndex)

                        ' Ausgewählten Ordner übernehmen
                        zelle.Value = dialog.SelectedPath

                        ' Kennzeichnung für die Ordnerauswahl
                        zelle.Tag = dialog.SelectedPath

                    End If

                End Using

            Else

                Dim dialog As New OpenFileDialog()

                dialog.InitialDirectory = "C:\"
                dialog.Title = "Datei auswählen"

                Select Case backupMode

                    Case "ZIP"
                        dialog.Filter = "PRO Dateien|*.pro"

                    Case "COPY"
                        dialog.Filter = "CSV/TXT Dateien|*.csv;*.txt"

                    Case Else
                        dialog.Filter = "Alle Dateien|*.*"

                End Select

                If dialog.ShowDialog() = DialogResult.OK Then

                    DataGridView1.Rows(e.RowIndex).Cells(e.ColumnIndex).Value =
                dialog.FileName

                    DataGridView1.Rows(e.RowIndex).Cells(e.ColumnIndex).Tag =
                dialog.FileName

                End If

            End If

        End If

        ' Nur Spalte  4 verwenden
        If e.ColumnIndex = 3 Then

            Dim dialog As New FolderBrowserDialog
            dialog.Description = "Ordner auswählen"
            dialog.SelectedPath = "C:\" ' Startordner optional
            dialog.ShowNewFolderButton = True ' Neuer Ordner möglich

            If dialog.ShowDialog() = DialogResult.OK Then
                Dim fullPath As String = dialog.SelectedPath

                ' **Den kompletten Pfad in der Zelle anzeigen**
                DataGridView1.Rows(e.RowIndex).Cells(e.ColumnIndex).Value = fullPath

                ' Optional: Tag trotzdem setzen, falls du später nur den Pfad brauchst
                DataGridView1.Rows(e.RowIndex).Cells(e.ColumnIndex).Tag = fullPath
            End If

        End If

    End Sub

    Private Sub DataGridView1_CellValueChanged(sender As Object, e As DataGridViewCellEventArgs
        ) Handles DataGridView1.CellValueChanged

        If projectRowsLoading OrElse e.RowIndex < 0 Then Exit Sub

        If e.ColumnIndex = 5 Then

            Dim zelle As DataGridViewCell =
            DataGridView1.Rows(e.RowIndex).Cells(2)

            zelle.Tag = Nothing
            zelle.Value = ""

        End If

    End Sub



    Private Sub UpdateFileDatesAfterLogin()
        For Each row As DataGridViewRow In DataGridView1.Rows
            If Not row.IsNewRow Then
                ' Pfad aus Spalte 3 (Index 2)
                Dim filePath As String = If(row.Cells(2).Tag IsNot Nothing, row.Cells(2).Tag.ToString(), row.Cells(2).Value?.ToString())

                Dim dateStr As String = ""
                If File.Exists(filePath) Then
                    ' Änderungsdatum holen
                    dateStr = File.GetLastWriteTime(filePath).ToString("yyyy-MM-dd HH:mm")
                End If

                ' In Spalte 5 (Index 4) schreiben
                row.Cells(4).Value = dateStr
            End If
        Next
    End Sub

    Private Sub AdjustDataGridViewHeight()
        If layoutActive Then ResizeForProjectAdministration()
    End Sub

    Private Sub AdjustLayout()
        If layoutActive Then
            ResizeForProjectAdministration()
        Else
            ApplyMainWindowLayout()
        End If
    End Sub

    ' Die Hauptansicht zeigt die Backup-Uebersicht; die Projektverwaltung wird dynamisch darunter angeordnet.
    Private Sub SetClientHeightSafe(desired As Integer)
        If Me.WindowState <> FormWindowState.Normal Then Return
        If resizingMainForm Then Return
        resizingMainForm = True
        Me.SuspendLayout()
        Try
            Me.AutoSize = False
            Me.MinimumSize = New Size(836, 450)
            Me.MaximumSize = Size.Empty
            Dim area As Rectangle = Screen.FromControl(Me).WorkingArea
            Dim targetWidth As Integer = Math.Min(1040, Math.Max(836, area.Width - 24))
            Dim targetHeight As Integer = Math.Min(desired, Math.Max(450, area.Height - (Me.Height - Me.ClientSize.Height) - 18))
            If Me.ClientSize <> New Size(targetWidth, targetHeight) Then
                Me.ClientSize = New Size(targetWidth, targetHeight)
            End If
        Finally
            Me.ResumeLayout(False)
            resizingMainForm = False
        End Try
    End Sub

    Private Sub RestoreMainWindowSize()
        If Me.WindowState <> FormWindowState.Normal Then Return
        Dim factor As Double = Math.Max(1.0, Me.Font.SizeInPoints / 9.0)
        SetClientHeightSafe(CInt(410 * factor))
        ApplyMainWindowLayout()
    End Sub

    Private Sub ResizeForProjectAdministration()
        If Me.WindowState <> FormWindowState.Normal Then Return
        Dim factor As Double = Math.Max(1.0, Me.Font.SizeInPoints / 9.0)
        Dim gridTop As Integer = CInt(210 * factor)
        Dim gridHeight As Integer = DataGridView1.ColumnHeadersHeight + 2
        For Each gridRow As DataGridViewRow In DataGridView1.Rows
            If Not gridRow.IsNewRow Then gridHeight += gridRow.Height
        Next
        gridHeight = Math.Max(CInt(72 * factor), gridHeight)
        Dim desired As Integer = gridTop + gridHeight + CInt(20 * factor) + CInt(38 * factor) + CInt(30 * factor)
        Dim area As Rectangle = Screen.FromControl(Me).WorkingArea
        Dim maxClientHeight As Integer = area.Height - (Me.Height - Me.ClientSize.Height) - 18
        desired = Math.Min(desired, Math.Max(CInt(410 * factor), maxClientHeight))
        SetClientHeightSafe(desired)
        ApplyMainWindowLayout()
    End Sub

    Private Sub InitializeDashboardChrome()
        If dashboardHeader IsNot Nothing Then Return

        dashboardHeader = New Panel With {.Name = "DashboardHeader", .BackColor = IndustrialTheme.Navy}
        dashboardNavigation = New Panel With {.Name = "DashboardNavigation", .BackColor = IndustrialTheme.Navy}
        dashboardHeader.BorderStyle = BorderStyle.None
        dashboardNavigation.BorderStyle = BorderStyle.None
        Me.Controls.Add(dashboardHeader)
        Me.Controls.Add(dashboardNavigation)
        dashboardHeader.SendToBack()
        dashboardNavigation.SendToBack()

        dashboardTitle = New Label With {
            .Name = "DashboardTitle", .Text = "AUTOMATIC BACKUP MAKER",
            .Font = New Font("Segoe UI", 17.0F, FontStyle.Bold),
            .ForeColor = Color.White, .BackColor = Color.Transparent,
            .AutoSize = False, .TextAlign = ContentAlignment.MiddleLeft
        }
        dashboardSubtitle = New Label With {
            .Name = "DashboardSubtitle", .Text = "BACKUP MANAGEMENT SYSTEM  |  VERSION " & ErmittleProgrammVersion().ToString(),
            .Font = New Font("Segoe UI", 8.5F, FontStyle.Bold),
            .ForeColor = Color.FromArgb(190, 207, 224), .BackColor = Color.Transparent,
            .AutoSize = False, .TextAlign = ContentAlignment.MiddleLeft
        }
        dashboardSectionTitle = New Label With {
            .Name = "DashboardSectionTitle", .Text = "BACKUP OVERVIEW",
            .Font = New Font("Segoe UI", 10.0F, FontStyle.Bold),
            .ForeColor = IndustrialTheme.Navy, .BackColor = Color.Transparent,
            .AutoSize = False, .TextAlign = ContentAlignment.MiddleLeft
        }
        dashboardHeader.Controls.Add(dashboardTitle)
        dashboardHeader.Controls.Add(dashboardSubtitle)

        ButtonLogout = New Button With {
            .Name = "ButtonLogout",
            .Text = "LOG OUT",
            .Visible = False,
            .TabStop = False,
            .FlatStyle = FlatStyle.Flat,
            .BackColor = Color.FromArgb(43, 78, 113),
            .ForeColor = Color.White,
            .Font = New Font("Segoe UI", 8.0F, FontStyle.Bold),
            .Cursor = Cursors.Hand,
            .UseVisualStyleBackColor = False
        }
        ButtonLogout.FlatAppearance.BorderSize = 1
        ButtonLogout.FlatAppearance.BorderColor = Color.FromArgb(104, 132, 158)
        ButtonLogout.FlatAppearance.MouseOverBackColor = Color.FromArgb(57, 91, 126)
        ButtonLogout.FlatAppearance.MouseDownBackColor = IndustrialTheme.Navy
        AddHandler ButtonLogout.Click, AddressOf ButtonLogout_Click
        dashboardHeader.Controls.Add(ButtonLogout)

        ButtonMinimize = New Button With {
            .Name = "ButtonMinimize",
            .Text = "—",
            .Visible = True,
            .TabStop = False,
            .FlatStyle = FlatStyle.Flat,
            .BackColor = Color.FromArgb(28, 56, 88),
            .ForeColor = Color.White,
            .Font = New Font("Segoe UI", 10.0F, FontStyle.Bold),
            .Cursor = Cursors.Hand,
            .UseVisualStyleBackColor = False
        }
        ButtonMinimize.FlatAppearance.BorderSize = 1
        ButtonMinimize.FlatAppearance.BorderColor = Color.FromArgb(104, 132, 158)
        ButtonMinimize.FlatAppearance.MouseOverBackColor = Color.FromArgb(57, 91, 126)
        ButtonMinimize.FlatAppearance.MouseDownBackColor = IndustrialTheme.Navy
        AddHandler ButtonMinimize.Click, AddressOf ButtonMinimize_Click
        dashboardHeader.Controls.Add(ButtonMinimize)

        ButtonGerman = IndustrialTheme.CreateLanguageButton("DE", "Deutsch", False, AddressOf SetDashboardLanguage)
        ButtonEnglish = IndustrialTheme.CreateLanguageButton("EN", "English", True, AddressOf SetDashboardLanguage)
        dashboardHeader.Controls.Add(ButtonGerman)
        dashboardHeader.Controls.Add(ButtonEnglish)

        ButtonPlcChanges = New Button With {.Name = "ButtonPlcChanges", .TabStop = False}
        IndustrialTheme.Primary(ButtonPlcChanges)
        AddHandler ButtonPlcChanges.Click, AddressOf ButtonPlcChanges_Click
        Me.Controls.Add(ButtonPlcChanges)
        ButtonPlcChanges.BringToFront()
        plcChangeToolTip = New ToolTip(components)
        plcChangeToolTip.SetToolTip(ButtonGerman, "Deutsch")
        plcChangeToolTip.SetToolTip(ButtonEnglish, "English")

        AddHandler dashboardHeader.MouseDown, AddressOf DashboardHeader_MouseDown
        AddHandler dashboardTitle.MouseDown, AddressOf DashboardHeader_MouseDown
        AddHandler dashboardSubtitle.MouseDown, AddressOf DashboardHeader_MouseDown

        Me.Controls.Add(dashboardSectionTitle)

        dashboardZipCard = CreateDashboardCard(dashboardZipValue)
        dashboardCopyCard = CreateDashboardCard(dashboardCopyValue)
        dashboardWatchCard = CreateDashboardCard(dashboardWatchValue)
        Me.Controls.Add(dashboardZipCard)
        Me.Controls.Add(dashboardCopyCard)
        Me.Controls.Add(dashboardWatchCard)
        dashboardZipCard.SendToBack()
        dashboardCopyCard.SendToBack()
        dashboardWatchCard.SendToBack()
        dashboardHeader.SendToBack()
        dashboardNavigation.SendToBack()
        ApplyDashboardLanguage()
        RefreshDashboardCounts()
    End Sub

    Private Sub SetDashboardLanguage(code As String)
        If String.Equals(My.Settings.PlcChangeLanguage, code, StringComparison.OrdinalIgnoreCase) Then Return
        My.Settings.PlcChangeLanguage = code
        ApplyDashboardLanguage()
        If layoutActive Then ApplyMainWindowLayout()
        If changeIntelligenceForm IsNot Nothing AndAlso Not changeIntelligenceForm.IsDisposed Then
            changeIntelligenceForm.ApplyLanguagePreference()
        End If
        If restoreForm IsNot Nothing AndAlso Not restoreForm.IsDisposed Then
            restoreForm.ApplyLanguagePreference()
        End If
        Try
            My.Settings.Save()
        Catch ex As ConfigurationErrorsException
            MessageBox.Show(Me, DashboardText("Die Sprachauswahl konnte nicht gespeichert werden.", "The language preference could not be saved."),
                            Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Warning)
        End Try
    End Sub

    Private Function DashboardText(german As String, english As String) As String
        Return If(dashboardEnglish, english, german)
    End Function

    Private Sub SetAccessStatus(german As String, english As String)
        accessStatusGerman = german
        accessStatusEnglish = english
        LabelTime.Text = DashboardText(german, english)
    End Sub

    Private Sub ApplyDashboardLanguage()
        dashboardEnglish = String.Equals(My.Settings.PlcChangeLanguage, "EN", StringComparison.OrdinalIgnoreCase)
        dashboardSubtitle.Text = DashboardText("SICHERUNGSVERWALTUNG", "BACKUP MANAGEMENT SYSTEM") & "  |  VERSION " & ErmittleProgrammVersion().ToString()
        dashboardSectionTitle.Text = DashboardText("SICHERUNGSÜBERSICHT", "BACKUP OVERVIEW")
        ButtonHelp.Text = DashboardText("Hilfe", "Help")
        ButtonLogbook.Text = DashboardText("Protokoll", "Logbook")
        ButtonBackupFolder.Text = DashboardText("Sicherungsordner", "Backup folder")
        ButtonRestore.Text = DashboardText("Wiederherstellen", "Restore")
        ButtonPlcChanges.Text = "PLC Change Intelligence"
        ButtonConfiguration.Text = DashboardText("Konfiguration", "Configuration")
        Button2.Text = DashboardText("Projekte", "Projects")
        Button3.Text = DashboardText("Projekt hinzufügen", "Add project")
        Button4.Text = DashboardText("Löschen", "Delete")
        Button5.Text = DashboardText("Änderungen speichern", "Save changes")
        ButtonOKDelete.Text = DashboardText("Bestätigen", "Confirm")
        ButtonLogout.Text = DashboardText("ABMELDEN", "LOG OUT")
        If accessStatusEnglish IsNot Nothing Then LabelTime.Text = DashboardText(accessStatusGerman, accessStatusEnglish)
        plcChangeToolTip.SetToolTip(ButtonPlcChanges, DashboardText("PLC Change Intelligence – Sicherungen vergleichen", "PLC Change Intelligence – compare backups"))
        dashboardZipCard.Controls("DashboardCardTitle").Text = DashboardText("ZIP-SICHERUNG", "ZIP BACKUP")
        dashboardZipCard.Controls("DashboardCardDescription").Text = DashboardText("Vorhandene ZIP-Sicherungen", "Available ZIP backups")
        dashboardCopyCard.Controls("DashboardCardTitle").Text = DashboardText("DATEIKOPIE", "COPY BACKUP")
        dashboardCopyCard.Controls("DashboardCardDescription").Text = DashboardText("Vorhandene Dateikopien", "Available backup copies")
        dashboardWatchCard.Controls("DashboardCardTitle").Text = "WATCH"
        dashboardWatchCard.Controls("DashboardCardDescription").Text = DashboardText("Gesicherte CSV- und TXT-Dateien", "Backed-up CSV and TXT files")

        IndustrialTheme.StyleLanguageButton(ButtonGerman, Not dashboardEnglish, dashboardEnglish)
        IndustrialTheme.StyleLanguageButton(ButtonEnglish, dashboardEnglish, dashboardEnglish)
    End Sub

    Private Function CreateDashboardCard(ByRef valueLabel As Label) As Panel
        Dim card As New Panel With {
            .BackColor = Color.White,
            .BorderStyle = BorderStyle.FixedSingle,
            .Size = New Size(300, 120)
        }
        Dim accent As New Panel With {.BackColor = IndustrialTheme.Blue, .Location = New Point(0, 0), .Size = New Size(5, 118)}
        Dim titleLabel As New Label With {
            .Name = "DashboardCardTitle", .Font = New Font("Segoe UI", 9.0F, FontStyle.Bold),
            .ForeColor = IndustrialTheme.Muted, .Location = New Point(20, 13),
            .Size = New Size(230, 22), .BackColor = Color.Transparent
        }
        valueLabel = New Label With {
            .Name = "DashboardCardValue", .Text = "00", .Font = New Font("Segoe UI", 25.0F, FontStyle.Bold),
            .ForeColor = IndustrialTheme.Navy, .Location = New Point(18, 37),
            .Size = New Size(110, 42), .BackColor = Color.Transparent
        }
        Dim descLabel As New Label With {
            .Name = "DashboardCardDescription", .Font = New Font("Segoe UI", 8.5F, FontStyle.Regular),
            .ForeColor = IndustrialTheme.Muted, .Location = New Point(20, 84),
            .Size = New Size(260, 20), .BackColor = Color.Transparent
        }
        card.Controls.Add(accent)
        card.Controls.Add(titleLabel)
        card.Controls.Add(valueLabel)
        card.Controls.Add(descLabel)
        Return card
    End Function

    Private Async Sub RefreshDashboardCounts()
        If dashboardZipValue Is Nothing OrElse Not IsHandleCreated OrElse IsDisposed OrElse Disposing Then Return
        dashboardCountRefreshPending = True
        If dashboardCountRefreshRunning Then Return

        dashboardCountRefreshRunning = True
        Try
            Do
                dashboardCountRefreshPending = False
                Dim jobs As New List(Of DashboardBackupInventory.Job)()
                For Each row As DataGridViewRow In DataGridView1.Rows
                    If row.IsNewRow OrElse row.Cells.Count <= 5 Then Continue For
                    Dim mode As String = GetCellString(row, 5).Trim().ToUpperInvariant()
                    Dim isFolder As Boolean = mode = "ZIP_FOLDER"
                    If isFolder OrElse mode.Length = 0 Then mode = "ZIP"
                    Dim targetFolder As String = GetCellValueOrTag(row, 3)
                    Dim sourcePath As String = GetCellValueOrTag(row, 2)
                    If String.IsNullOrWhiteSpace(targetFolder) OrElse
                        (mode <> "WATCH" AndAlso String.IsNullOrWhiteSpace(sourcePath)) Then Continue For
                    If mode <> "ZIP" AndAlso mode <> "COPY" AndAlso mode <> "WATCH" Then Continue For
                    jobs.Add(New DashboardBackupInventory.Job With {
                        .Mode = mode,
                        .SourcePath = sourcePath,
                        .TargetFolder = targetFolder,
                        .IsFolder = isFolder
                    })
                Next

                Dim totals As DashboardBackupInventory.Totals = Await Task.Run(Function() DashboardBackupInventory.CountFiles(jobs))
                If IsDisposed OrElse Disposing Then Return
                If Not dashboardCountRefreshPending Then
                    SetDashboardCount(dashboardZipValue, totals.ZipCount, totals.UnavailableModes.Contains("ZIP"))
                    SetDashboardCount(dashboardCopyValue, totals.CopyCount, totals.UnavailableModes.Contains("COPY"))
                    SetDashboardCount(dashboardWatchValue, totals.WatchCount, totals.UnavailableModes.Contains("WATCH"))
                End If
            Loop While dashboardCountRefreshPending
        Finally
            dashboardCountRefreshRunning = False
        End Try
    End Sub

    Private Shared Sub SetDashboardCount(label As Label, count As Integer, incomplete As Boolean)
        label.Text = If(incomplete AndAlso count = 0, "—", count.ToString("00") & If(incomplete, "+", String.Empty))
    End Sub

    Private Sub ApplyMainWindowLayout()
        If Not Me.IsHandleCreated OrElse Me.WindowState = FormWindowState.Minimized OrElse applyingMainLayout OrElse resizingMainForm Then Return
        Dim w As Integer = Me.ClientSize.Width
        Dim h As Integer = Me.ClientSize.Height
        If w <= 0 OrElse h <= 0 Then Return
        applyingMainLayout = True
        Dim factor As Double = Math.Max(1.0, Me.Font.SizeInPoints / 9.0)
        Dim S As Func(Of Integer, Integer) = Function(n) CInt(Math.Round(n * factor))

        Me.SuspendLayout()
        Try
            If dashboardHeader Is Nothing Then InitializeDashboardChrome()
            dashboardHeader.SetBounds(0, 0, w, S(116))
            dashboardNavigation.SetBounds(S(14), S(128), w - S(28), S(58))
            dashboardTitle.SetBounds(S(250), S(25), Math.Max(S(260), w - S(530)), S(38))
            dashboardSubtitle.SetBounds(S(252), S(64), Math.Max(S(250), w - S(530)), S(22))
            dashboardSectionTitle.SetBounds(S(22), S(199), w - S(44), S(24))
            If logoPicture IsNot Nothing Then
                logoPicture.SetBounds(S(18), S(17), S(210), S(82))
                logoPicture.SizeMode = PictureBoxSizeMode.Zoom
                logoPicture.BackColor = Color.White
                logoPicture.BorderStyle = BorderStyle.FixedSingle
                logoPicture.BringToFront()
            End If

            Dim topButtonWidth As Integer = S(42)
            Dim topButtonRight As Integer = w - S(20)
            If ButtonMinimize IsNot Nothing Then
                ButtonMinimize.SetBounds(topButtonRight - topButtonWidth, S(10), topButtonWidth, S(24))
                ButtonMinimize.BringToFront()
            End If
            Dim flagWidth As Integer = S(62)
            Dim englishLeft As Integer = topButtonRight - topButtonWidth - S(8) - flagWidth
            ButtonEnglish.SetBounds(englishLeft, S(10), flagWidth, S(24))
            ButtonGerman.SetBounds(englishLeft - S(6) - flagWidth, S(10), flagWidth, S(24))

            ' Statusmeldungen links unter dem Anwendungstitel anzeigen.
            ' Rechts bleibt der Bereich fuer Passwort, Logout und Sitzungsanzeige frei.
            LabelInfoBar.AutoSize = False
            LabelInfoBar.MaximumSize = Size.Empty
            LabelInfoBar.AutoEllipsis = False
            LabelInfoBar.UseMnemonic = False
            LabelInfoBar.TextAlign = ContentAlignment.MiddleLeft
            LabelInfoBar.SetBounds(S(252), S(86), Math.Max(S(220), w - S(252) - S(270)), S(28))
            ' Im Projektmodus wird nur der Projekt-Footer gezeigt. Die allgemeine
            ' Statuszeile bleibt ausgeblendet, damit der Hilfetext nicht doppelt erscheint.
            LabelInfoBar.Visible = Not layoutActive
            If LabelInfoBar.Visible Then LabelInfoBar.BringToFront()
            Dim logoutVisible As Boolean = PasswordProtectionEnabled() AndAlso accessGranted
            If ButtonLogout IsNot Nothing Then
                ButtonLogout.Visible = logoutVisible
                If logoutVisible Then
                    TextBoxPassword.SetBounds(w - S(250), S(42), S(140), S(25))
                    ButtonLogout.SetBounds(w - S(100), S(42), S(80), S(25))
                    ButtonLogout.BringToFront()
                Else
                    TextBoxPassword.SetBounds(w - S(250), S(42), S(230), S(25))
                End If
            Else
                TextBoxPassword.SetBounds(w - S(250), S(42), S(230), S(25))
            End If
            LabelTime.AutoSize = False
            LabelTime.SetBounds(w - S(250), S(70), S(230), S(18))
            LabelTime.TextAlign = ContentAlignment.MiddleRight
            ProgressBarTime.SetBounds(w - S(250), S(92), S(230), S(8))
            LabelTime.BringToFront()
            ProgressBarTime.BringToFront()
            If ButtonLogout IsNot Nothing AndAlso ButtonLogout.Visible Then ButtonLogout.BringToFront()

            Dim buttons As Button() = {ButtonPlcChanges, ButtonRestore, ButtonBackupFolder,
                                        Button2, ButtonConfiguration, ButtonLogbook, ButtonHelp}
            Dim gap As Integer = S(8)
            Dim left As Integer = S(24)
            Dim right As Integer = S(24)
            Dim availableWidth As Integer = w - left - right - gap * (buttons.Length - 1)
            Dim plcWidth As Integer = Math.Max(S(158), availableWidth \ 5)
            Dim buttonWidth As Integer = (availableWidth - plcWidth) \ (buttons.Length - 1)
            Dim buttonLeft As Integer = left
            For i As Integer = 0 To buttons.Length - 1
                Dim width As Integer = If(i = 0, plcWidth, If(i = buttons.Length - 1, w - right - buttonLeft, buttonWidth))
                buttons(i).SetBounds(buttonLeft, S(136), width, S(42))
                buttons(i).BringToFront()
                buttonLeft += width + gap
            Next
            Button1.Visible = False
            Button1.Enabled = False

            Dim cardGap As Integer = S(14)
            Dim cardLeft As Integer = S(22)
            Dim cardWidth As Integer = (w - cardLeft * 2 - cardGap * 2) \ 3
            Dim cardTop As Integer = S(230)
            Dim cardHeight As Integer = S(126)
            dashboardZipCard.SetBounds(cardLeft, cardTop, cardWidth, cardHeight)
            dashboardCopyCard.SetBounds(cardLeft + cardWidth + cardGap, cardTop, cardWidth, cardHeight)
            dashboardWatchCard.SetBounds(cardLeft + (cardWidth + cardGap) * 2, cardTop, cardWidth, cardHeight)
            dashboardZipCard.Visible = Not layoutActive
            dashboardCopyCard.Visible = Not layoutActive
            dashboardWatchCard.Visible = Not layoutActive
            dashboardSectionTitle.Visible = Not layoutActive

            If layoutActive Then
                LabelInfoBar.Visible = False
                DataGridView1.Visible = True
                Button3.Visible = True
                Button4.Visible = True
                Button5.Visible = True
                LabelSaveStatus.Visible = True
                Dim gridTop As Integer = S(210)
                Dim gridHeight As Integer = DataGridView1.ColumnHeadersHeight + 2
                For Each gridRow As DataGridViewRow In DataGridView1.Rows
                    If Not gridRow.IsNewRow Then gridHeight += gridRow.Height
                Next
                gridHeight = Math.Max(S(72), gridHeight)
                gridHeight = Math.Min(gridHeight, Math.Max(S(72), h - gridTop - S(82)))
                Dim bottomY As Integer = gridTop + gridHeight + S(10)
                DataGridView1.SetBounds(S(20), gridTop, Math.Max(S(300), w - S(40)), gridHeight)
                Button3.SetBounds(S(20), bottomY, S(130), S(36))
                Button4.SetBounds(S(160), bottomY, S(110), S(36))
                ButtonOKDelete.SetBounds(S(280), bottomY, S(110), S(36))
                Dim saveTextSize As Size = TextRenderer.MeasureText(Button5.Text, Button5.Font,
                    New Size(Integer.MaxValue, Integer.MaxValue), TextFormatFlags.SingleLine)
                Dim saveWidth As Integer = Math.Max(S(190), saveTextSize.Width + Button5.Padding.Horizontal + S(32))
                Dim saveLeft As Integer = w - S(20) - saveWidth
                Button5.SetBounds(saveLeft, bottomY, saveWidth, Math.Max(S(36), saveTextSize.Height + Button5.Padding.Vertical + S(10)))
                LabelSaveStatus.Location = New Point(Math.Max(ButtonOKDelete.Right + S(10), saveLeft - S(170)), bottomY + S(9))
            Else
                LabelInfoBar.Visible = True
                DataGridView1.Visible = False
                Button3.Visible = False
                Button4.Visible = False
                Button5.Visible = False
                ButtonOKDelete.Visible = False
                LabelSaveStatus.Visible = False
            End If
            LabelInfoBar.AutoEllipsis = False
            ' Die Footer-Controls sind ansichtsspezifisch und werden nicht
            ' zwischen Dashboard und Projektverwaltung verschoben.
        Finally
            Me.ResumeLayout(False)
            applyingMainLayout = False
        End Try
    End Sub

    Private Sub Form1_LayoutResize(sender As Object, e As EventArgs) Handles MyBase.Resize
        If resizingMainForm OrElse applyingMainLayout Then Return
        If Me.WindowState = FormWindowState.Normal Then ApplyMainWindowLayout()
    End Sub

    Private Sub Form1_Shown(sender As Object, e As EventArgs) Handles MyBase.Shown
        ' Das Layout wurde bereits vor dem Anzeigen vorbereitet. Kein zweiter
        ' Resize-/Layoutdurchlauf beim ersten Sichtbarwerden.
    End Sub

    Private Sub ScheduleMainWindowHeightUpdate()
        ' Layout wird bereits durch Resize/VisibleChanged einmalig gesetzt.
        ' Kein zusaetzlicher BeginInvoke-Durchlauf, der die Maske erneut zeichnet.
    End Sub

    Private Sub Form1_VisibleChanged(sender As Object, e As EventArgs) Handles MyBase.VisibleChanged
        If Me.Visible AndAlso Me.WindowState = FormWindowState.Normal Then
            If layoutActive Then
                ResizeForProjectAdministration()
            Else
                HideProjectAdministration(False)
                RestoreMainWindowSize()
            End If
        End If
    End Sub

    Private Sub HideProjectAdministration(Optional applyLayout As Boolean = True)
        ' Beim Verlassen der Projektverwaltung alle zugehoerigen Controls explizit
        ' deaktivieren. So koennen beim Zurueckkehren aus dem Tray oder nach Logout
        ' keine Teile der Projektliste am unteren Fensterrand stehen bleiben.
        layoutActive = False
        DataGridView1.Visible = False
        Button3.Visible = False
        Button4.Visible = False
        Button5.Visible = False
        ButtonOKDelete.Visible = False
        LabelSaveStatus.Visible = False
        RefreshDashboardCounts()
        If applyLayout AndAlso Me.IsHandleCreated AndAlso Me.WindowState = FormWindowState.Normal Then
            ApplyMainWindowLayout()
            Me.Invalidate(True)
            Me.Update()
        End If
    End Sub

    ' Crop surrounding white space so the original Mubea mark fills its picture area.
    Private Function CreateCroppedLogo(filePath As String) As Image
        Using source As New Bitmap(filePath)
            Dim left As Integer = source.Width
            Dim top As Integer = source.Height
            Dim right As Integer = -1
            Dim bottom As Integer = -1
            Dim stepSize As Integer = Math.Max(1, Math.Min(source.Width, source.Height) \ 700)
            For y As Integer = 0 To source.Height - 1 Step stepSize
                For x As Integer = 0 To source.Width - 1 Step stepSize
                    Dim c As Color = source.GetPixel(x, y)
                    If c.A > 30 AndAlso (c.R < 225 OrElse c.G < 225 OrElse c.B < 225) Then
                        left = Math.Min(left, x)
                        right = Math.Max(right, x)
                        top = Math.Min(top, y)
                        bottom = Math.Max(bottom, y)
                    End If
                Next
            Next
            If right < left OrElse bottom < top Then Return New Bitmap(source)
            Dim pad As Integer = Math.Max(3, CInt(Math.Max(right - left, bottom - top) * 0.07))
            Dim rect As New Rectangle(Math.Max(0, left - pad), Math.Max(0, top - pad), 1, 1)
            rect.Width = Math.Min(source.Width - rect.Left, right + pad + 1 - rect.Left)
            rect.Height = Math.Min(source.Height - rect.Top, bottom + pad + 1 - rect.Top)
            Return source.Clone(rect, source.PixelFormat)
        End Using
    End Function

    Private Sub LabelSaveStatus_Click(sender As Object, e As EventArgs) Handles LabelSaveStatus.Click
        AdjustLayout()
    End Sub

    Private Sub ButtonOKDelete_Click(sender As Object, e As EventArgs) Handles ButtonOKDelete.Click
        If deletingRowIndex >= 0 And deletingRowIndex < DataGridView1.Rows.Count Then
            ' Zeile löschen
            DataGridView1.Rows.RemoveAt(deletingRowIndex)
            ShowInfo(" line was deleted, please don't forget to save ", Color.Green)
            infoTimer.Stop()  ' sicherstellen, dass der Timer neu startet
            infoTimer.Start()
            ' Zeilen neu nummerieren
            ZeilenNeuNummerieren()
        End If

        ' OK-Button wieder ausblenden
        ButtonOKDelete.Visible = False
        deletingRowIndex = -1
    End Sub

    Private Function ErmittleOrdnerZeitstempel(ordnerPfad As String) As DateTime

        Dim letzteAenderung As DateTime =
        Directory.GetLastWriteTime(ordnerPfad)

        For Each datei As String In
        Directory.GetFiles(ordnerPfad, "*.*",
                           SearchOption.AllDirectories)

            Dim dateiZeit As DateTime =
            File.GetLastWriteTime(datei)

            If dateiZeit > letzteAenderung Then
                letzteAenderung = dateiZeit
            End If

        Next

        Return letzteAenderung

    End Function

    Private Function ErmittleOrdnerZustand(ordnerPfad As String) As String

        Dim eintraege As New List(Of String)

        For Each datei As String In
        Directory.GetFiles(ordnerPfad, "*",
                           SearchOption.AllDirectories)

            Dim info As New FileInfo(datei)

            Dim relativerPfad As String =
            datei.Substring(ordnerPfad.TrimEnd(
                Path.DirectorySeparatorChar,
                Path.AltDirectorySeparatorChar).Length).TrimStart(
                Path.DirectorySeparatorChar,
                Path.AltDirectorySeparatorChar)

            eintraege.Add(
            relativerPfad & "|" &
            info.Length.ToString() & "|" &
            info.LastWriteTimeUtc.Ticks.ToString())

        Next

        eintraege.Sort(StringComparer.OrdinalIgnoreCase)

        Return String.Join(vbLf, eintraege)

    End Function

    Private Function ErmittleZustandsDatei(ordnerPfad As String) As String

        Dim zustandsOrdner As String =
        Path.Combine(Application.StartupPath, "FolderStates")

        Directory.CreateDirectory(zustandsOrdner)

        Dim normalisierterPfad As String =
        Path.GetFullPath(ordnerPfad).TrimEnd(
            Path.DirectorySeparatorChar,
            Path.AltDirectorySeparatorChar).ToUpperInvariant()

        Dim bytes As Byte() =
        System.Text.Encoding.UTF8.GetBytes(normalisierterPfad)

        Using sha As System.Security.Cryptography.SHA256 =
        System.Security.Cryptography.SHA256.Create()

            Dim hash As Byte() = sha.ComputeHash(bytes)

            Dim dateiName As String =
            BitConverter.ToString(hash).Replace("-", "") & ".txt"

            Return Path.Combine(zustandsOrdner, dateiName)

        End Using

    End Function

    Private Function HatSichOrdnerGeaendert(ordnerPfad As String) As Boolean

        Dim zustandsDatei As String =
        ErmittleZustandsDatei(ordnerPfad)

        ' Aktuellen Zustand aller Rezeptdateien ermitteln
        Dim aktuellerZustand As String =
        ErmittleOrdnerZustand(ordnerPfad)

        ' Noch keine Sicherung vorhanden
        If Not File.Exists(zustandsDatei) Then
            Return True
        End If

        ' Zustand der letzten erfolgreichen Sicherung laden
        Dim letzterZustand As String =
        File.ReadAllText(zustandsDatei,
                         System.Text.Encoding.UTF8)

        ' Beide Zustände vergleichen
        Return Not String.Equals(
        aktuellerZustand,
        letzterZustand,
        StringComparison.Ordinal)

    End Function

    Private Function PruefeZipBackup(zipPfad As String) As Boolean

        Try
            If Not File.Exists(zipPfad) Then Return False

            If New FileInfo(zipPfad).Length = 0 Then Return False

            Using archiv As System.IO.Compression.ZipArchive =
                System.IO.Compression.ZipFile.OpenRead(zipPfad)

                ' Leere ZIP-Archive nicht akzeptieren
                If archiv.Entries.Count = 0 Then Return False

                For Each eintrag As ZipArchiveEntry In archiv.Entries

                    ' Verzeichniseinträge überspringen
                    If String.IsNullOrEmpty(eintrag.Name) Then Continue For

                    Using stream As Stream = eintrag.Open()

                        Dim buffer(8191) As Byte

                        While stream.Read(buffer, 0, buffer.Length) > 0
                            ' Inhalt vollständig lesen
                        End While

                    End Using

                Next

            End Using

            Return True

        Catch ex As Exception

            WriteLog("ZIP-Prüfung fehlgeschlagen: " &
                 zipPfad & " | " & ex.Message)

            Return False

        End Try

    End Function
    Private Sub DailyCheck(sender As Object, e As EventArgs)
        Dim t As Timer = DirectCast(sender, Timer)
        t.Stop() ' einmal stoppen

        ' Backupstart und Updatefreigabe gemeinsam absichern
        SyncLock backupUpdateLock

            ' Während eines Updates oder einer Wiederherstellung
            ' darf kein neues Backup gestartet werden.
            If updateVorbereitet <> 0 OrElse _restoreAktiv Then
                Exit Sub
            End If

            System.Threading.Interlocked.Increment(aktiveBackups)

        End SyncLock

        Try


            For Each row As DataGridViewRow In DataGridView1.Rows
                If row.IsNewRow Then Continue For

                Dim projectName As String = GetCellString(row, 1)

                ' Sicherungsmodus und Quellpfad ermitteln
                Dim aktuellerModus As String =
                GetCellString(row, 5).Trim().ToUpperInvariant()

                Dim aktuellerPfad As String =
                GetCellValueOrTag(row, 2)

                'Rezeptordner anhand des Sicherungsmodus erkennen
                Dim istRezeptOrdnerEintrag As Boolean =
                aktuellerModus = "ZIP_FOLDER"

                ' Fehlgeschlagene Rezeptordner erneut prüfen
                If failedProjectsToday.Contains(projectName) AndAlso
                Not istRezeptOrdnerEintrag Then

                    Continue For

                End If

                ' -------------------------------
                ' Bevorzugt den Tag (falls gesetzt), sonst den Value verwenden
                Dim filePath As String = GetCellValueOrTag(row, 2)       ' Spalte3
                Dim zipTargetFolder As String = GetCellValueOrTag(row, 3) ' Spalte4


                Dim folderPath As String = String.Empty
                If Not String.IsNullOrEmpty(filePath) Then
                    If Directory.Exists(filePath) Then
                        folderPath = filePath
                    ElseIf File.Exists(filePath) Then
                        folderPath = Path.GetDirectoryName(filePath)
                    Else
                        folderPath = String.Empty
                    End If
                End If
                'Dim backupMode As String = row.Cells(5).Value.ToString().ToUpper()
                ' -------------------------------

                Dim backupMode As String = GetCellString(row, 5)
                If String.IsNullOrWhiteSpace(backupMode) Then backupMode = "ZIP"
                backupMode = backupMode.ToUpper()
                If backupMode = "WATCH" Then Continue For

                If File.Exists(filePath) OrElse Directory.Exists(filePath) Then

                    Dim lastWrite As DateTime

                    If File.Exists(filePath) Then

                        ' Einzelne Projektdatei überwachen
                        lastWrite = File.GetLastWriteTime(filePath)

                    ElseIf Directory.Exists(filePath) Then

                        ' Gesamten Ordner auf Änderungen prüfen
                        lastWrite = ErmittleOrdnerZeitstempel(filePath)

                    End If

                    lastWrite = New DateTime(
                                 lastWrite.Year,
                                    lastWrite.Month,
                                    lastWrite.Day,
                                    lastWrite.Hour,
                                    lastWrite.Minute,
                                    lastWrite.Second)

                    Dim csvDate As DateTime

                    Dim cell4 As String = GetCellString(row, 4)

                    Dim istRezeptOrdner As Boolean =
                     backupMode = "ZIP_FOLDER" AndAlso Directory.Exists(filePath)

                    Dim sicherungErforderlich As Boolean = False

                    If istRezeptOrdner Then

                        ' Gesamten Ordnerzustand vergleichen
                        sicherungErforderlich = HatSichOrdnerGeaendert(filePath)

                    Else

                        ' Bisherige Prüfung für ZIP-Projektdateien und COPY
                        If DateTime.TryParse(cell4, csvDate) Then
                            sicherungErforderlich = lastWrite > csvDate
                        End If

                    End If

                    If istRezeptOrdner OrElse DateTime.TryParse(cell4, csvDate) Then

                        If sicherungErforderlich Then

                            Try

                                If Not Directory.Exists(zipTargetFolder) Then
                                    Directory.CreateDirectory(zipTargetFolder)
                                End If

                                If backupMode = "COPY" Then

                                    Dim targetFile As String =
                                                            Path.Combine(
                                                            zipTargetFolder,
                                                            Path.GetFileNameWithoutExtension(filePath) &
                                                            "_" &
                                                            DateTime.Now.ToString("yyyyMMdd_HHmmss") &
                                                            Path.GetExtension(filePath)
                                                            )

                                    File.Copy(filePath, targetFile, True)
                                    ShowInfo(" File copied: " & targetFile, Color.Green)

                                Else

                                    ' ZIP-Quellordner bestimmen
                                    Dim zipSourceFolder As String

                                    If Directory.Exists(filePath) Then

                                        ' Direkt ausgewählten Rezeptordner sichern
                                        zipSourceFolder = filePath

                                    Else

                                        ' Bisheriges Verhalten bei SPS-Projektdateien
                                        zipSourceFolder = folderPath

                                    End If

                                    If Not Directory.Exists(zipSourceFolder) Then
                                        Throw New DirectoryNotFoundException(zipSourceFolder)
                                    End If

                                    ' Verhindern, dass ZIP-Sicherungen im Quellordner landen
                                    Dim quellPfad As String =
                                     Path.GetFullPath(zipSourceFolder).TrimEnd(
                                        Path.DirectorySeparatorChar,
                                        Path.AltDirectorySeparatorChar) & Path.DirectorySeparatorChar

                                    Dim zielPfad As String =
                                    Path.GetFullPath(zipTargetFolder).TrimEnd(
                                    Path.DirectorySeparatorChar,
                                    Path.AltDirectorySeparatorChar) & Path.DirectorySeparatorChar

                                    If zielPfad.StartsWith(
                                    quellPfad,
                                    StringComparison.OrdinalIgnoreCase) OrElse
                                    String.Equals(
                                    zielPfad,
                                    quellPfad,
                                   StringComparison.OrdinalIgnoreCase) Then

                                        Throw New IOException(
                                        "Der Sicherungsordner darf nicht innerhalb des Quellordners liegen.")
                                    End If

                                    Dim zipFileName As String =
                                                Path.Combine(
                                                zipTargetFolder,
                                                Path.GetFileName(
                                                zipSourceFolder.TrimEnd(
                                                Path.DirectorySeparatorChar,
                                                Path.AltDirectorySeparatorChar)) &
                                                "_" &
                                                DateTime.Now.ToString("yyyyMMdd_HHmmss") &
                                                ".zip")

                                    ' Vorhandene Sicherungen niemals ueberschreiben. Bei mehreren
                                    ' Sicherungen derselben Quelle innerhalb einer Sekunde wird
                                    ' ein eindeutiger Zusatz an den Dateinamen angehaengt.
                                    If File.Exists(zipFileName) Then
                                        Dim originalZipName As String = Path.GetFileNameWithoutExtension(zipFileName)
                                        Dim collisionIndex As Integer = 1
                                        Do While File.Exists(zipFileName)
                                            zipFileName = Path.Combine(
                                                zipTargetFolder,
                                                originalZipName & "_" & collisionIndex.ToString("00") & ".zip")
                                            collisionIndex += 1
                                        Loop
                                    End If

                                    ' Zustand vor der ZIP-Sicherung merken
                                    Dim zustandVorBackup As String = ""

                                    If istRezeptOrdner Then
                                        zustandVorBackup = ErmittleOrdnerZustand(filePath)
                                    End If

                                    ZipFile.CreateFromDirectory(
                                        zipSourceFolder,
                                        zipFileName,
                                        CompressionLevel.Fastest,
                                        True
                                         )

                                    ' Erstelltes ZIP-Archiv auf Lesbarkeit prüfen
                                    If Not PruefeZipBackup(zipFileName) Then

                                        Throw New IOException(
                                        "ZIP-Sicherung konnte nicht erfolgreich überprüft werden: " &
                                            zipFileName)

                                    End If

                                    ' Rezeptordner nach der ZIP-Sicherung erneut prüfen
                                    If istRezeptOrdner Then

                                        Dim zustandNachBackup As String =
                                        ErmittleOrdnerZustand(filePath)

                                        ' Prüfen, ob während der Sicherung Änderungen aufgetreten sind
                                        If Not String.Equals(
                                        zustandVorBackup,
                                        zustandNachBackup,
                                        StringComparison.Ordinal) Then

                                            Throw New IOException(
                                             "Rezeptdateien wurden während der ZIP-Sicherung verändert.")

                                        End If

                                        ' Zustand erst nach erfolgreichem Vergleich speichern
                                        Dim zustandsDatei As String =
                                        ErmittleZustandsDatei(filePath)

                                        File.WriteAllText(
                                            zustandsDatei,
                                            zustandVorBackup,
                                            System.Text.Encoding.UTF8)

                                    End If

                                    Try
                                        Dim plcComparison As PlcChangeComparison =
                                            PlcChangeIntelligence.RegisterSuccessfulBackup(
                                                projectName,
                                                zipSourceFolder,
                                                zipFileName,
                                                zipTargetFolder)
                                        If plcComparison IsNot Nothing Then
                                            WriteLog("PLC Change Intelligence | " & projectName &
                                                     " | " & plcComparison.ModifiedCount.ToString() & " geändert | " &
                                                     plcComparison.AddedCount.ToString() & " neu | " &
                                                     plcComparison.DeletedCount.ToString() & " gelöscht | " & zipFileName)
                                        End If
                                    Catch plcEx As Exception
                                        ' Die bereits erfolgreich erstellte ZIP-Sicherung bleibt gueltig,
                                        ' auch wenn die separate Vergleichsanalyse fehlschlaegt.
                                        WriteLog("PLC Change Intelligence Analysefehler | " & projectName & " | " & plcEx.Message)
                                        ShowInfo("PLC comparison error: " & plcEx.Message, Color.OrangeRed)
                                    End Try

                                    zipProjects.Add(New DailyMailZipBackup(Path.GetFullPath(zipFileName), projectName,
                                                                          Path.GetFileName(filePath), DateTime.Now))
                                    ShowInfo(
                            " Folder zipped: " & zipFileName,
                            Color.Green
                        )

                                End If

                                Dim projectInfo As String =
                        projectName &
                        " | " &
                        Path.GetFileName(filePath) &
                        " | " &
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")

                                If backupMode = "COPY" Then

                                    If Not copyProjects.Contains(projectInfo) Then
                                        copyProjects.Add(projectInfo)
                                    End If

                                End If

                                ' Fehlerstatus nach erfolgreicher Rezeptordner-Sicherung zurücksetzen
                                If backupMode = "ZIP_FOLDER" Then

                                    failedProjectsToday.Remove(projectName)

                                End If

                                row.Cells(4).Value =
                                    lastWrite.ToString("yyyy-MM-dd HH:mm:ss")

                                'SaveDataGridViewToCSV()
                                SaveDataGridViewToCSV(False)

                                infoTimer.Stop()
                                infoTimer.Start()

                            Catch ex As Exception

                                Dim errorText As String =
                                DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") &
                                " | " &
                                Path.GetFileName(filePath) &
                                " | " &
                                ex.Message

                                If backupMode = "COPY" Then

                                    copyErrors.Add(errorText)

                                Else

                                    zipErrors.Add(errorText)

                                End If

                                If Not failedProjectsToday.Contains(projectName) Then
                                    failedProjectsToday.Add(projectName)
                                End If

                                ShowInfo(
                        " Backup error: " & ex.Message,
                        Color.Red
                    )

                                infoTimer.Stop()
                                infoTimer.Start()

                            End Try

                        End If

                    Else

                        ' Set last write time into cell 4
                        If Not String.IsNullOrEmpty(filePath) AndAlso (File.Exists(filePath) OrElse Directory.Exists(filePath)) Then
                            row.Cells(4).Value = File.GetLastWriteTime(filePath).ToString("yyyy-MM-dd HH:mm:ss")
                        Else
                            row.Cells(4).Value = ""
                        End If

                    End If

                Else

                    Dim errorText As String =
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") &
                        " | " &
                        Path.GetFileName(filePath) &
                        " | File not found"

                    zipErrors.Add(errorText)

                    ' Rezeptordner nicht für weitere Prüfungen sperren
                    If Not istRezeptOrdnerEintrag Then

                        If Not failedProjectsToday.Contains(projectName) Then
                            failedProjectsToday.Add(projectName)
                        End If

                    End If

                    ShowInfo(
            "⚠ File not found: " & filePath,
            Color.Red
        )

                    infoTimer.Stop()
                    infoTimer.Start()

                End If
            Next

            ' Den nächsten Backup-Prüflauf einplanen.
            SetupDailyTimer()

        Finally
            System.Threading.Interlocked.Decrement(aktiveBackups)
        End Try
    End Sub

    Private Sub UpdateInfoBarHeight()
        ' Höhe: Zeilenanzahl * Font-Höhe + kleiner Puffer
        Dim lineHeight As Integer = LabelInfoBar.Font.Height
        Dim padding As Integer = 8 ' etwas Abstand oben/unten
        LabelInfoBar.Height = (infoLog.Count * lineHeight) + padding
    End Sub

    Private Sub ShowInfo(message As String, Optional color As Color = Nothing)

        WriteLog(message)

        LabelInfoBar.Text = message
        LabelInfoBar.Visible = Not layoutActive

        If color <> Nothing Then
            LabelInfoBar.ForeColor = color
        Else
            LabelInfoBar.ForeColor = Color.Black
        End If

        infoTimer.Stop()
        infoTimer.Start()

    End Sub



    Private Sub ToolStripMenuItemOpen_Click(sender As Object, e As EventArgs) Handles ToolStripMenuItemOpen.Click
        ShowMainWindowFromTray()
    End Sub

    Private Sub NotifyIcon1_DoubleClick(sender As Object, e As EventArgs) Handles NotifyIcon1.DoubleClick
        ShowMainWindowFromTray()
    End Sub

    Private Sub ShowMainWindowFromTray()
        Try
            ' Das Tray-Symbol oeffnet immer die Hauptuebersicht, niemals einen
            ' zuvor verlassenen Projektverwaltungszustand. Projekt-Controls werden
            ' bereits vor Show() versteckt, damit kein alter Tabellenbereich kurz
            ' unter der Dashboard-Oberflaeche sichtbar wird.
            HideProjectAdministration(False)
            Me.Opacity = 1
            Me.ShowInTaskbar = False
            If Me.WindowState = FormWindowState.Minimized Then Me.WindowState = FormWindowState.Normal
            If Not Me.Visible Then Me.Show()
            Me.WindowState = FormWindowState.Normal
            ApplyMainWindowLayout()
            Me.Invalidate(True)
            Me.Update()
            Me.BringToFront()
            Me.Activate()

            If PasswordProtectionEnabled() AndAlso Not accessGranted Then
                LockForPasswordEntry(False)
                BeginInvoke(New MethodInvoker(Sub() FocusPasswordEntry()))
            ElseIf Not PasswordProtectionEnabled() Then
                GrantAccessWithoutPassword()
            End If
        Catch ex As Exception
            WriteLog("Hauptfenster konnte aus der Taskleiste nicht angezeigt werden: " & ex.Message)
        End Try
    End Sub

    Private Sub ToolStripMenuItemExit_Click(sender As Object, e As EventArgs) Handles ToolStripMenuItemExit.Click
        If Not Convert.ToBoolean(ReadSetting(2)) Then
            Timer1.Stop()
            ProgressBarTime.Value = 0
            LabelTime.ForeColor = Color.FromArgb(255, 138, 128)
            SetAccessStatus("ZUGRIFF ABGELAUFEN", "ACCESS EXPIRED")
            LabelTime.Visible = True

            ' Buttons sperren
            'Button1.Enabled = False
            Button2.Enabled = False
            RestoreMainWindowSize()
        End If

        HideProjectAdministration(False)
        RestoreMainWindowSize()
        Me.Hide()  ' Form komplett ausblenden
        NotifyIcon1.Visible = True
        NotifyIcon1.Text = "Automatic Backup Maker"
    End Sub

    Private Sub ToolStripMenuItemClose_Click(sender As Object, e As EventArgs) Handles ToolStripMenuItemClose.Click
        If accessGranted Then
            Application.Exit()
        Else
            Me.Opacity = 1
            Me.ShowInTaskbar = False
            Me.Show()
            Me.WindowState = FormWindowState.Normal
            If PasswordProtectionEnabled() Then
                LockForPasswordEntry(False)
                BeginInvoke(New MethodInvoker(Sub() FocusPasswordEntry()))
            End If
            ShowInfo("Please enter the correct password before exiting the program.", Color.Red)
            infoTimer.Stop()
            infoTimer.Start()
        End If
    End Sub

    Private Sub ToolStripMenuItemSettings_Click(sender As Object, e As EventArgs)
        Show()
        WindowState = FormWindowState.Normal

        Activate()        ' setzt Fokus
        TopMost = True    ' kurz nach vorne holen
        TopMost = False   ' wieder normal

        Dim isPasswordCheckEnabled = False
        If Not Convert.ToBoolean(ReadSetting(2)) Then
            isPasswordCheckEnabled = Not Convert.ToBoolean(ReadSetting(2))
            ' Passwort korrekt
            accessGranted = True
            TextBoxPassword.Clear()
            ' ProgressBar starten
            ProgressBarTime.Maximum = 20 * 60  ' 1200 Sekunden
            ProgressBarTime.Value = 0
            Timer1.Stop()
            SetAccessStatus("PASSWORTSCHUTZ: AUS", "PASSWORD PROTECTION: OFF")
            LabelTime.Visible = True
            ' Buttons wieder aktivieren
            Button1.Enabled = True
            Button2.Enabled = True
            ButtonConfiguration.Enabled = True

            ShowInfo(" password not active ", Color.Red)
            infoTimer.Stop()  ' sicherstellen, dass der Timer neu startet
            infoTimer.Start()

            ' **Datum aus Spalte 3 nach Spalte 5 schreiben**
            'UpdateFileDatesAfterLogin()
            UpdateAutostart()
        End If

    End Sub



    ' CSV prüfen / erstellen
    Private Sub EnsureCSVExists()
        Dim path As String = SettingsPath()

        If Not File.Exists(path) Then

            Dim lines As New List(Of String)

            lines.Add(Environment.MachineName) ' 0
            lines.Add("")                      ' 1 Passwort
            lines.Add("False")                 ' 2 Passwort Enabled
            lines.Add("1")                     ' 3 Check Interval
            lines.Add("True")                  ' 4 Autostart
            lines.Add("True")                  ' 5 Mail Enabled
            lines.Add("10.111.3.40")           ' 6 SMTP
            lines.Add("25")                    ' 7 Port
            lines.Add("")                      ' 8 Mail1
            lines.Add("")                      ' 9 Mail2
            lines.Add("")                      '10 Mail3
            lines.Add("")                      '11 Mail4
            lines.Add("")                      '12 Mail5
            lines.Add("")                      '13 Backup Folder

            File.WriteAllLines(path, lines)

        End If
    End Sub

    Private Sub EnsureHelpFileExists()

        Dim helpFile As String =
        Path.Combine(Application.StartupPath, "Help.txt")

        If File.Exists(helpFile) Then Exit Sub

        Dim helpText As String =
        "Automatic Backup Maker" & Environment.NewLine &
        "======================" & Environment.NewLine &
        Environment.NewLine &
        "ZIP = ZIP Backup eines Projektordners" & Environment.NewLine &
        "COPY = Datei kopieren" & Environment.NewLine &
        "WATCH = Ordnerüberwachung für CSV/TXT Dateien" & Environment.NewLine &
        Environment.NewLine &
        "Nach Änderungen immer Save drücken."

        File.WriteAllText(helpFile, helpText)

    End Sub



    Private Sub SetupDailyTimer()

        If IstTestmodus Then
            dailyTimer.Stop()
            Exit Sub
        End If

        ' Während eines Updates den Timer nicht erneut starten
        If System.Threading.Interlocked.CompareExchange(updateVorbereitet, 0, 0) <> 0 Then Exit Sub

        Dim minutes As Integer = 1

        ' Alten Timer stoppen
        dailyTimer.Stop()

        Dim valueText As String = ReadSetting(3)

        If Not Integer.TryParse(valueText, minutes) Then

            minutes = 1

            ShowInfo(
                "⚠ Invalid interval in settings.csv -> default 1 minute used",
                Color.Orange
            )

        End If

        ' Mindestwert absichern
        If minutes < 1 Then minutes = 1

        dailyTimer.Interval = minutes * 60 * 1000

        RemoveHandler dailyTimer.Tick, AddressOf DailyCheck
        AddHandler dailyTimer.Tick, AddressOf DailyCheck

        dailyTimer.Start()
    End Sub



    Private Async Sub DailyMailTimer_Tick(sender As Object, e As EventArgs)
        If dailyMailReportRunning OrElse Not CanCheckDailyMail() Then Return
        dailyMailReportRunning = True
        Try
            If Not ReadBoolSetting(5, False) Then Return
            Dim reportEnd As DateTime = DateTime.Now
            If Not dailyMailSchedule.IsDue(reportEnd, ReadSetting(16)) Then Return
            Dim endUtc As DateTime = reportEnd.ToUniversalTime()
            If Not HasDailyMailEvents() AndAlso endUtc < nextPlcHistoryProbeUtc Then Return

            Dim zipCount As Integer = zipProjects.Count
            Dim targets As List(Of String) = GetPlcChangeBackupTargets()
            Dim startUtc As DateTime = dailyMailSchedule.PeriodStartUtc(reportEnd)
            Dim report As PlcDailyMailReport = Await Task.Run(Function() PlcDailyMailReport.FromBackups(targets, startUtc, endUtc))
            If Not CanCheckDailyMail() OrElse Not ReadBoolSetting(5, False) Then Return
            ' A new ZIP completed during the history scan. Include it in the next report attempt.
            If zipCount <> zipProjects.Count Then Return

            Dim hasEvents As Boolean = HasDailyMailEvents() OrElse report.Entries.Count > 0
            If Not hasEvents Then nextPlcHistoryProbeUtc = endUtc.AddMinutes(5)
            dailyMailSchedule.CheckDue(reportEnd, ReadSetting(16), hasEvents,
                                       Function() SendDailyMail(reportEnd, report), AddressOf WriteLog)
        Catch ex As Exception
            WriteLog("Daily mail scheduling error: " & ex.Message)
        Finally
            dailyMailReportRunning = False
        End Try
    End Sub

    Private Function CanCheckDailyMail() As Boolean
        Return Not IstTestmodus AndAlso Not IsDisposed AndAlso Not Disposing AndAlso updateVorbereitet = 0 AndAlso Not _restoreAktiv
    End Function

    Private Function HasDailyMailEvents() As Boolean
        Return zipProjects.Count > 0 OrElse copyProjects.Count > 0 OrElse watchProjects.Count > 0 OrElse
            zipErrors.Count > 0 OrElse copyErrors.Count > 0 OrElse watchErrors.Count > 0
    End Function

    Private Shared Function DailyMailCheckpointPath() As String
        Return Path.Combine(Application.StartupPath, "DailyMailLastSent.state")
    End Function

    Private Function SendDailyMail(reportEnd As DateTime, plcReport As PlcDailyMailReport) As Boolean

        ' Im Testmodus keine E-Mails versenden
        If IstTestmodus Then Return False

        Try

            Dim smtpServer As String = ReadSetting(6)

            Dim smtpPort As Integer = Convert.ToInt32(ReadSetting(7))

            Using smtp As New SmtpClient(smtpServer, smtpPort), mail As New MailMessage()

                smtp.EnableSsl = False
                smtp.UseDefaultCredentials = False

                Dim machineName As String =
                If(String.IsNullOrWhiteSpace(ReadSetting(0)),
                    Environment.MachineName,
                     ReadSetting(0))

                mail.From = New MailAddress($"noreply-{machineName.ToLower()}@mubea.com")

                Dim recipientSetting As String = ReadSetting(19)
                If String.IsNullOrWhiteSpace(recipientSetting) Then
                    recipientSetting = String.Join(";", Enumerable.Range(8, 5).Select(Function(index) ReadSetting(index)))
                End If
                For Each mailAddress As String In Configuration.ParseMailRecipients(recipientSetting)
                    mail.To.Add(mailAddress)
                Next
                If mail.To.Count = 0 Then Throw New InvalidOperationException("Für die Daily Mail sind keine Empfänger eingetragen.")

                mail.Subject = "Backupüberwachung | Täglicher Sicherungsbericht | " & machineName

                mail.IsBodyHtml = True
                mail.BodyEncoding = System.Text.Encoding.UTF8
                mail.SubjectEncoding = System.Text.Encoding.UTF8
                mail.Body = DailyMailLayout.Render(machineName, zipProjects, copyProjects, watchProjects,
                                                   zipErrors, copyErrors, watchErrors, reportEnd, plcReport)

                ' Logs Ordner
                Dim logFolder As String = Path.Combine(Application.StartupPath, "Logs")

                ' Heutige Datei
                Dim todayLog As String = Path.Combine(logFolder, "log_" & DateTime.Now.ToString("yyyyMMdd") & ".txt")

                ' Gestrige Datei
                Dim yesterdayLog As String = Path.Combine(logFolder, "log_" & DateTime.Now.AddDays(-1).ToString("yyyyMMdd") & ".txt")

                ' Heutiges Log anhängen
                If File.Exists(todayLog) Then
                    mail.Attachments.Add(New Attachment(todayLog))
                End If

                ' Gestriges Log anhängen
                If File.Exists(yesterdayLog) Then
                    mail.Attachments.Add(New Attachment(yesterdayLog))
                End If

                smtp.Send(mail)
            End Using

            Try
                DailyMailSchedule.SaveCheckpoint(DailyMailCheckpointPath(), reportEnd)
            Catch ex As Exception
                WriteLog("Daily mail sent, but checkpoint could not be saved: " & ex.Message)
            End Try
            ShowInfo(" Daily mail sent", Color.Green)

            ' Liste leeren nach erfolgreichem Versand
            zipProjects.Clear()
            copyProjects.Clear()
            watchProjects.Clear()
            zipErrors.Clear()
            copyErrors.Clear()
            watchErrors.Clear()
            failedProjectsToday.Clear()
            Return True

        Catch ex As Exception

            ShowInfo(" Mail error: " & ex.Message, Color.Red)
            Return False

        End Try

    End Function



    Private Sub ButtonPlcChanges_Click(sender As Object, e As EventArgs)
        OpenPlcChangeIntelligence()
    End Sub

    Private Function GetPlcChangeBackupTargets() As List(Of String)
        Dim targets As New List(Of String)()
        For Each row As DataGridViewRow In DataGridView1.Rows
            If row Is Nothing OrElse row.IsNewRow OrElse row.Cells.Count <= 5 Then Continue For
            Dim mode As String = GetCellString(row, 5).Trim().ToUpperInvariant()
            If mode <> "ZIP" AndAlso mode <> "ZIP_FOLDER" Then Continue For
            Dim target As String = GetCellValueOrTag(row, 3)
            If Not String.IsNullOrWhiteSpace(target) AndAlso Not targets.Contains(target, StringComparer.OrdinalIgnoreCase) Then
                targets.Add(target)
            End If
        Next
        Return targets
    End Function

    Private Sub IndexConfiguredPlcBackups()
        For Each row As DataGridViewRow In DataGridView1.Rows
            If row Is Nothing OrElse row.IsNewRow OrElse row.Cells.Count <= 5 Then Continue For
            Dim mode As String = GetCellString(row, 5).Trim().ToUpperInvariant()
            If mode <> "ZIP" AndAlso mode <> "ZIP_FOLDER" Then Continue For

            Dim projectName As String = GetCellString(row, 1).Trim()
            Dim configuredPath As String = GetCellValueOrTag(row, 2)
            Dim targetFolder As String = GetCellValueOrTag(row, 3)
            Dim sourceFolder As String = String.Empty
            If Directory.Exists(configuredPath) Then
                sourceFolder = configuredPath
            ElseIf File.Exists(configuredPath) Then
                sourceFolder = Path.GetDirectoryName(configuredPath)
            End If

            If String.IsNullOrWhiteSpace(projectName) OrElse
               String.IsNullOrWhiteSpace(sourceFolder) OrElse
               String.IsNullOrWhiteSpace(targetFolder) Then Continue For

            Try
                Dim imported As Integer = PlcChangeIntelligence.ImportHistoricalBackups(
                    projectName, sourceFolder, targetFolder)
                If imported > 0 Then
                    WriteLog("PLC Change Intelligence | " & imported.ToString() &
                             " ältere Sicherungen indexiert | " & projectName)
                End If
            Catch ex As Exception
                WriteLog("PLC Change Intelligence Historienindex fehlgeschlagen | " & projectName & " | " & ex.Message)
            End Try
        Next
    End Sub

    Private Sub OpenPlcChangeIntelligence()
        If openingPlcChangeIntelligence OrElse IsDisposed OrElse Disposing Then Return
        openingPlcChangeIntelligence = True
        Try
            Dim window As FrmPlcChangeIntelligence = changeIntelligenceForm
            If window Is Nothing OrElse window.IsDisposed Then
                If Not plcHistoryIndexed Then
                    IndexConfiguredPlcBackups()
                    plcHistoryIndexed = True
                End If
                window = New FrmPlcChangeIntelligence(GetPlcChangeBackupTargets())
                changeIntelligenceForm = window
                AddHandler window.FormClosed,
                    Sub(sender As Object, e As FormClosedEventArgs)
                        If changeIntelligenceForm Is sender Then changeIntelligenceForm = Nothing
                    End Sub
            End If

            If Not window.Visible Then window.Show(Me)
            If window.WindowState = FormWindowState.Minimized Then window.WindowState = FormWindowState.Normal
            window.BringToFront()
            window.Activate()
        Catch ex As Exception
            WriteLog("PLC Change Intelligence konnte nicht geöffnet werden: " & ex.Message)
            ShowInfo("PLC Change Intelligence: " & ex.Message, Color.OrangeRed)
        Finally
            openingPlcChangeIntelligence = False
        End Try
    End Sub

    Private Sub ButtonConfiguration_Click(sender As Object, e As EventArgs) Handles ButtonConfiguration.Click
        If Not accessGranted Then
            ShowInfo("Please unlock configuration first.", Color.OrangeRed)
            Return
        End If
        ToolStripMenuISettings_Click(sender, e)
    End Sub

    Private Sub ToolStripMenuISettings_Click(sender As Object, e As EventArgs) Handles ToolStripMenuISettings.Click
        If Not Me.Visible Then ShowMainWindowFromTray()
        Dim showAdvancedCameraTab As Boolean = (Control.ModifierKeys And Keys.Shift) = Keys.Shift
        EnsureConfigurationForm(showAdvancedCameraTab)
        configForm.UpdateStatisticsLabels()
        If configForm.Visible Then Return
        configForm.SetCameraTabAdvancedAccess(showAdvancedCameraTab)
        configForm.ReloadConfigurationFromDisk()
        ShowSecondaryMask(configForm)
    End Sub





    Private Sub UpdateAutostart()

        If IstTestmodus Then Exit Sub

        Try
            Dim appName As String = "Automatic Backup"

            Dim registryPath As String =
            "Software\Microsoft\Windows\CurrentVersion\Run"

            Dim autostartEnabled As Boolean =
            ReadBoolSetting(4, True)

            Using key As RegistryKey =
            Registry.CurrentUser.CreateSubKey(registryPath)

                If key Is Nothing Then
                    Throw New Exception("Cannot open startup registry key.")
                End If

                If autostartEnabled Then

                    Dim exePath As String =
                    """" & Application.ExecutablePath & """"

                    key.SetValue(
                    appName,
                    exePath,
                    RegistryValueKind.String)

                    WriteLog("Autostart enabled: " & exePath)

                Else

                    If key.GetValue(appName) IsNot Nothing Then
                        key.DeleteValue(appName, False)
                    End If

                    WriteLog("Autostart disabled.")

                End If

            End Using

        Catch ex As Exception

            WriteLog("Autostart error: " & ex.Message)

        End Try

    End Sub

    Private isResizing As Boolean = False



    Private Sub WriteLog(message As String)

        Try

            ' Logs Ordner
            Dim logFolder As String =
            Path.Combine(Application.StartupPath, "Logs")

            ' Ordner erstellen falls nicht vorhanden
            If Not Directory.Exists(logFolder) Then
                Directory.CreateDirectory(logFolder)
            End If

            ' Tagesdatei
            Dim logFile As String =
            Path.Combine(
                logFolder,
                "log_" &
                DateTime.Now.ToString("yyyyMMdd") &
                ".txt"
            )

            ' Logzeile
            Dim logLine As String =
            DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") &
            " | " &
            message

            ' Anhängen; mehrere Hintergrunddienste koennen gleichzeitig protokollieren.
            SyncLock logWriteLock
                File.AppendAllText(logFile, logLine & Environment.NewLine)
            End SyncLock

        Catch ex As Exception

            Debug.WriteLine(ex.Message)

        End Try

    End Sub

    Private Sub ButtonBackupFolder_Click(sender As Object, e As EventArgs) Handles ButtonBackupFolder.Click

        Dim path As String = ReadSetting(13)

        If String.IsNullOrWhiteSpace(path) Then
            ShowInfo(" No backup folder set", Color.Red)
            Exit Sub
        End If

        If IO.Directory.Exists(path) Then
            Process.Start("explorer.exe", path)
        Else
            ShowInfo(" backup Folder does not exist", Color.Red)
        End If

    End Sub

    Private Function SettingsPath() As String
        Return Path.Combine(Application.StartupPath, "settings.csv")
    End Function

    Private Function ReadSetting(index As Integer) As String

        Dim path As String = SettingsPath()

        If Not File.Exists(path) Then Return ""

        Dim lines() As String = File.ReadAllLines(path)

        If index < lines.Length Then
            Return lines(index)
        End If

        Return ""

    End Function

    Private Function ReadBoolSetting(index As Integer, defaultValue As Boolean) As Boolean
        Dim value As String = ReadSetting(index)

        If String.IsNullOrWhiteSpace(value) Then
            Return defaultValue
        End If

        Dim result As Boolean
        If Boolean.TryParse(value, result) Then
            Return result
        End If

        Return defaultValue
    End Function

    Private Sub ButtonLogbook_Click(sender As Object, e As EventArgs) Handles ButtonLogbook.Click
        EnsureLogbookForm()
        logbookForm.RefreshLog()
        If Not logbookForm.Visible Then ShowSecondaryMask(logbookForm)
    End Sub

    ' Neue Sicherungen während eines Updates verhindern
    Public Sub UpdateVorbereiten()

        ' Neue Backups sperren und Unterbrechungszeitpunkt merken
        SyncLock backupUpdateLock
            updateUnterbrechungSeit = DateTime.Now
            updateVorbereitet = 1
        End SyncLock

        ' Unterbrechungszeitpunkt für den Neustart speichern
        Dim zeitDatei As String =
    Path.Combine(Application.StartupPath, "UpdateUnterbrechung.txt")

        File.WriteAllText(
    zeitDatei,
    updateUnterbrechungSeit.ToString("O",
        System.Globalization.CultureInfo.InvariantCulture))

        ' ZIP-/COPY-Timer stoppen
        dailyTimer.Stop()

        ' WATCH-Überwachung stoppen
        For Each watcher As FileSystemWatcher In activeWatchers
            watcher.EnableRaisingEvents = False
        Next

    End Sub

    ' Warten, bis alle laufenden Sicherungen beendet sind
    Public Async Function WarteAufBackupsAsync() As Task(Of Boolean)

        ' Maximal 60 Sekunden warten
        Dim startZeit As DateTime = DateTime.Now

        While BackupLaeuft

            If (DateTime.Now - startZeit).TotalSeconds >= 60 Then
                Return False
            End If

            Await Task.Delay(200)

        End While

        Return True

    End Function

    ' Backupüberwachung nach abgebrochenem Update fortsetzen
    Public Sub UpdateAbbrechen()

        ' Update-Sperre aufheben
        SyncLock backupUpdateLock
            updateVorbereitet = 0
        End SyncLock

        ' ZIP-/COPY-Überwachung neu starten
        SetupDailyTimer()

        ' WATCH-Überwachung neu starten
        StartWatchers()

        ' WATCH-Nachsicherung nach Updateabbruch blockiert nicht mehr die UI.
        StartWatchRecoveryInBackground()

    End Sub

    Private Sub StartWatchers()

        ' Im Testmodus keine Ordnerüberwachung starten
        If IstTestmodus Then
            For Each watcher As FileSystemWatcher In activeWatchers
                watcher.EnableRaisingEvents = False
                watcher.Dispose()
            Next

            activeWatchers.Clear()
            Exit Sub
        End If

        ' Während eines Updates keine WATCH-Überwachung starten
        If System.Threading.Interlocked.CompareExchange(updateVorbereitet, 0, 0) <> 0 Then Exit Sub

        For Each watcher In activeWatchers

            watcher.EnableRaisingEvents = False
            watcher.Dispose()

        Next

        activeWatchers.Clear()

        For Each row As DataGridViewRow In DataGridView1.Rows

            If row.IsNewRow Then Continue For

            Dim mode As String = GetCellString(row, 5).ToUpper()

            If mode <> "WATCH" Then Continue For


            Dim sourceFolder As String = GetCellString(row, 2)
            'ShowInfo("WATCH founded: " & sourceFolder, Color.Blue)
            If String.IsNullOrWhiteSpace(sourceFolder) Then Continue For
            If Not Directory.Exists(sourceFolder) Then Continue For

            Dim watcher As New FileSystemWatcher()

            watcher.Path = sourceFolder
            watcher.Filter = "*.*"

            watcher.NotifyFilter =
                         NotifyFilters.FileName Or
                            NotifyFilters.CreationTime Or
                            NotifyFilters.LastWrite

            AddHandler watcher.Created, AddressOf CsvFileCreated
            AddHandler watcher.Changed, AddressOf CsvFileCreated
            'AddHandler watcher.Renamed, AddressOf CsvFileCreated
            'AddHandler watcher.Deleted, AddressOf CsvFileCreated

            watcher.EnableRaisingEvents = True

            ShowInfo("Watcher startet: " & sourceFolder, Color.Green)
            activeWatchers.Add(watcher)

        Next

    End Sub

    Private Function WaitForFile(fileName As String) As Boolean

        For i As Integer = 1 To WatchDelaySeconds

            Try

                Using fs As New FileStream(
                fileName,
                FileMode.Open,
                FileAccess.Read,
                FileShare.None)

                    Return True

                End Using

            Catch

                Threading.Thread.Sleep(1000)

            End Try

        Next

        Return False

    End Function

    Private Sub CsvFileCreated(
    sender As Object,
    e As FileSystemEventArgs)

        Dim ext As String =
        Path.GetExtension(e.FullPath).ToLower()

        If ext <> ".csv" AndAlso ext <> ".txt" Then
            Exit Sub
        End If

        ' Backupstart und Updatefreigabe gemeinsam absichern
        SyncLock backupUpdateLock

            ' Während eines Updates keine neue Sicherung starten
            If updateVorbereitet <> 0 OrElse _restoreAktiv Then
                Exit Sub
            End If

            ' Laufende WATCH-Sicherung registrieren
            System.Threading.Interlocked.Increment(aktiveBackups)

        End SyncLock




        Try

            If Not WaitForFile(e.FullPath) Then Exit Sub

            Dim sourceFolder As String =
                Path.GetDirectoryName(e.FullPath)

            Dim backupFolder As String = ""
            Dim projectName As String = ""

            For Each row As DataGridViewRow In DataGridView1.Rows

                If row.IsNewRow Then Continue For

                Dim mode As String =
                    If(row.Cells(5).Value, "").
                    ToString().
                    ToUpper()

                If mode <> "WATCH" Then Continue For

                If String.Compare(
                    row.Cells(2).Value.ToString(),
                    sourceFolder,
                    True) = 0 Then

                    backupFolder =
                        row.Cells(3).Value.ToString()

                    projectName =
                        row.Cells(1).Value.ToString()

                    Exit For

                End If

            Next

            If backupFolder = "" Then Exit Sub

            If Not Directory.Exists(backupFolder) Then

                Directory.CreateDirectory(backupFolder)

            End If

            Dim targetFile As String =
                Path.Combine(
                    backupFolder,
                    Path.GetFileName(e.FullPath))

            File.Copy(
                e.FullPath,
                targetFile,
                True)

            Dim projectInfo As String =
                projectName &
                " | WATCH | " &
                Path.GetFileName(e.FullPath) &
                " | " &
                DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")

            Me.Invoke(Sub()
                          If Not watchProjects.Contains(projectInfo) Then
                              watchProjects.Add(projectInfo)
                          End If

                          ShowInfo(
                              " CSV saved: " &
                              Path.GetFileName(e.FullPath),
                              Color.Green)
                          RefreshDashboardCounts()

                      End Sub)

        Catch ex As Exception

            Dim errorText As String =
                DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") &
                " | " &
                Path.GetFileName(e.FullPath) &
                " | " &
                ex.Message

            Me.Invoke(Sub()
                          watchErrors.Add(errorText)

                          ShowInfo(
                              " WATCH Error: " &
                              ex.Message,
                              Color.Red)

                      End Sub)

        Finally
            System.Threading.Interlocked.Decrement(aktiveBackups)

        End Try

    End Sub

    Private Sub LoadWatchSettings()

        Dim path As String = SettingsPath()
        If Not File.Exists(path) Then Exit Sub

        Dim lines() As String = File.ReadAllLines(path)

        If lines.Length > 14 Then

            Integer.TryParse(
                lines(14),
                WatchDelaySeconds)

        End If

    End Sub

    Private Sub watchKontrollTimer_Tick(
            sender As Object,
            e As EventArgs
            ) Handles watchKontrollTimer.Tick

        ' Während Update oder Wiederherstellung nichts starten
        If updateVorbereitet <> 0 OrElse _restoreAktiv Then Exit Sub

        If IstTestmodus Then Exit Sub

        For Each row As DataGridViewRow In DataGridView1.Rows

            If row.IsNewRow Then Continue For

            If GetCellString(row, 5).Trim().ToUpperInvariant() <> "WATCH" Then
                Continue For
            End If

            Dim ordner As String = GetCellString(row, 2)

            If String.IsNullOrWhiteSpace(ordner) Then Continue For
            If Not IO.Directory.Exists(ordner) Then Continue For

            Dim vorhanden As Boolean = activeWatchers.Any(
            Function(w) String.Equals(
                w.Path,
                ordner,
                StringComparison.OrdinalIgnoreCase) AndAlso
                w.EnableRaisingEvents
        )

            If Not vorhanden Then

                WriteLog("WATCH-Kontrolle: Überwachung wird neu gestartet: " & ordner)

                StartWatchers()

                Exit For

            End If

        Next

    End Sub

    Private Sub ButtonHelp_Click(sender As Object, e As EventArgs) Handles ButtonHelp.Click
        EnsureHelpFileExists()
        EnsureHelpForm()
        helpForm.RefreshHelpContent()
        If Not helpForm.Visible Then ShowSecondaryMask(helpForm)
    End Sub

    Private Sub Form1_FormClosing(
    sender As Object,
    e As FormClosingEventArgs
) Handles MyBase.FormClosing

        ' UserClosing wird weiterhin in die Benachrichtigungsleiste minimiert.
        If e.CloseReason = CloseReason.UserClosing Then
            e.Cancel = True
            HideProjectAdministration()
            Me.Hide()
            NotifyIcon1.Visible = True
            Return
        End If

        ' FormClosing can run while Application.Exit is enumerating its open forms.
        maskPreloadTimer.Stop()
        ntpCheckTimer.Stop()
        cameraMonitorTimer.Stop()
        NotifyIcon1.Visible = False

    End Sub

    Private Sub Form1_Disposed(sender As Object, e As EventArgs) Handles MyBase.Disposed
        For Each window As Form In New Form() {configForm, helpForm, logbookForm, restoreForm, changeIntelligenceForm}
            If window IsNot Nothing AndAlso Not window.IsDisposed Then window.Dispose()
        Next
    End Sub

    Friend Sub LogUpdateFailure(stage As String, failure As Exception)
        WriteLog("Updatefehler (" & stage & "): " & failure.ToString())
    End Sub

    Private Sub LadeUpdateUnterbrechung()

        Dim zeitDatei As String =
        Path.Combine(Application.StartupPath, "UpdateUnterbrechung.txt")

        If Not File.Exists(zeitDatei) Then Exit Sub

        Dim gespeicherteZeit As DateTime

        If DateTime.TryParseExact(
        File.ReadAllText(zeitDatei).Trim(),
        "O",
        System.Globalization.CultureInfo.InvariantCulture,
        System.Globalization.DateTimeStyles.RoundtripKind,
        gespeicherteZeit) Then

            updateUnterbrechungSeit = gespeicherteZeit

        End If

    End Sub

    Private Sub ButtonRestore_Click(sender As Object, e As EventArgs) Handles ButtonRestore.Click
        EnsureRestoreForm()
        restoreForm.RefreshRestoreData()
        If Not restoreForm.Visible Then ShowSecondaryMask(restoreForm)
    End Sub

    Private Class WatchRecoveryJob
        Public Property ProjectName As String
        Public Property SourceFolder As String
        Public Property TargetFolder As String
    End Class

    Private Class WatchRecoveryResult
        Public Property Success As Boolean = True
        Public ReadOnly Property LogMessages As New List(Of String)
        Public ReadOnly Property ProjectMessages As New List(Of String)
        Public ReadOnly Property ErrorMessages As New List(Of String)
    End Class

    Private watchRecoveryRunning As Boolean = False

    Private Async Sub StartWatchRecoveryInBackground()
        If IstTestmodus OrElse updateUnterbrechungSeit = DateTime.MinValue OrElse watchRecoveryRunning Then Return

        Dim jobs As New List(Of WatchRecoveryJob)
        For Each row As DataGridViewRow In DataGridView1.Rows
            If row.IsNewRow OrElse GetCellString(row, 5).Trim().ToUpperInvariant() <> "WATCH" Then Continue For
            jobs.Add(New WatchRecoveryJob With {
                .ProjectName = GetCellString(row, 1),
                .SourceFolder = GetCellString(row, 2),
                .TargetFolder = GetCellString(row, 3)
            })
        Next

        watchRecoveryRunning = True
        Try
            Dim result As WatchRecoveryResult = Await System.Threading.Tasks.Task.Run(Function() ProcessWatchRecovery(jobs))
            If Me.IsDisposed Then Return

            For Each line As String In result.LogMessages
                WriteLog(line)
            Next
            For Each item As String In result.ProjectMessages
                If Not watchProjects.Contains(item) Then watchProjects.Add(item)
            Next
            watchErrors.AddRange(result.ErrorMessages)

            If result.Success Then
                Dim marker As String = Path.Combine(Application.StartupPath, "UpdateUnterbrechung.txt")
                Try
                    If File.Exists(marker) Then File.Delete(marker)
                    updateUnterbrechungSeit = DateTime.MinValue
                    WriteLog("WATCH-Nachsicherung erfolgreich abgeschlossen.")
                Catch ex As Exception
                    WriteLog("Update-Unterbrechungsdatei konnte nicht gelöscht werden: " & ex.Message)
                End Try
            Else
                WriteLog("WATCH-Nachsicherung unvollständig. Erneuter Versuch beim nächsten Programmstart.")
            End If
        Catch ex As Exception
            WriteLog("WATCH-Nachsicherung fehlgeschlagen: " & ex.Message)
        Finally
            watchRecoveryRunning = False
            If Not IsDisposed Then RefreshDashboardCounts()
        End Try
    End Sub

    Private Function ProcessWatchRecovery(jobs As List(Of WatchRecoveryJob)) As WatchRecoveryResult
        Dim result As New WatchRecoveryResult()
        For Each job As WatchRecoveryJob In jobs
            If Not Directory.Exists(job.SourceFolder) Then
                result.Success = False
                result.LogMessages.Add("WATCH-Nachsicherung: Quellordner nicht erreichbar: " & job.SourceFolder)
                Continue For
            End If

            Dim files As String()
            Try
                files = Directory.GetFiles(job.SourceFolder)
            Catch ex As Exception
                result.Success = False
                result.LogMessages.Add("WATCH-Nachsicherung: Ordner konnte nicht gelesen werden: " & job.SourceFolder & " | " & ex.Message)
                Continue For
            End Try

            For Each sourceFile As String In files
                Dim extension As String = Path.GetExtension(sourceFile).ToLowerInvariant()
                If extension <> ".csv" AndAlso extension <> ".txt" Then Continue For
                Try
                    If String.IsNullOrWhiteSpace(job.TargetFolder) Then Throw New IOException("Kein WATCH-Zielordner eingetragen.")
                    Directory.CreateDirectory(job.TargetFolder)
                    Dim targetFile As String = Path.Combine(job.TargetFolder, Path.GetFileName(sourceFile))
                    Dim ready As Boolean = False
                    For attempt As Integer = 1 To WatchDelaySeconds
                        Try
                            Using stream As New FileStream(sourceFile, FileMode.Open, FileAccess.Read, FileShare.None)
                                ready = True
                                Exit For
                            End Using
                        Catch
                            Threading.Thread.Sleep(1000)
                        End Try
                    Next
                    If Not ready Then Throw New IOException("Quelldatei ist noch gesperrt.")

                    If File.Exists(targetFile) Then
                        If File.GetLastWriteTimeUtc(targetFile) >= File.GetLastWriteTimeUtc(sourceFile) Then Continue For
                    End If
                    If Not String.Equals(Path.GetFullPath(sourceFile), Path.GetFullPath(targetFile), StringComparison.OrdinalIgnoreCase) Then
                        Dim sourceTime As DateTime = File.GetLastWriteTimeUtc(sourceFile)
                        File.Copy(sourceFile, targetFile, True)
                        File.SetLastWriteTimeUtc(targetFile, sourceTime)
                        If File.GetLastWriteTimeUtc(sourceFile) <> sourceTime Then Throw New IOException("Quelldatei wurde während des Kopierens verändert.")
                    End If
                    result.LogMessages.Add("WATCH nachgesichert: " & sourceFile)
                    result.ProjectMessages.Add(job.ProjectName & " | WATCH-Nachsicherung | " & Path.GetFileName(sourceFile) & " | " & DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"))
                Catch ex As Exception
                    result.Success = False
                    result.LogMessages.Add("WATCH-Nachsicherung fehlgeschlagen: " & sourceFile & " | " & ex.Message)
                    result.ErrorMessages.Add(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") & " | WATCH-Nachsicherung | " & Path.GetFileName(sourceFile) & " | " & ex.Message)
                End Try
            Next
        Next
        Return result
    End Function

    Private Function ErmittleProgrammVersion() As Version

        Return System.Reflection.Assembly.
            GetExecutingAssembly().
            GetName().
            Version

    End Function

    Public Function BeginneWiederherstellung() As Boolean

        SyncLock backupUpdateLock

            If updateVorbereitet <> 0 Then
                Return False
            End If

            If aktiveBackups > 0 Then
                Return False
            End If

            If _restoreAktiv Then
                Return False
            End If

            _restoreAktiv = True
            dailyTimer.Stop()

            ' WATCH-Überwachung während der Wiederherstellung pausieren
            For Each watcher As FileSystemWatcher In activeWatchers
                watcher.EnableRaisingEvents = False
            Next

            Return True

        End SyncLock

    End Function

    Public Sub BeendeWiederherstellung()

        SyncLock backupUpdateLock
            _restoreAktiv = False
        End SyncLock

        ' Automatische ZIP-/COPY-Backups wieder einplanen
        SetupDailyTimer()

        ' WATCH-Überwachung wieder starten
        If updateVorbereitet = 0 Then
            StartWatchers()
        End If

    End Sub

End Class




