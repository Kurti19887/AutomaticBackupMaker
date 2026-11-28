<Global.Microsoft.VisualBasic.CompilerServices.DesignerGenerated()>
Partial Class Configuration
    Inherits System.Windows.Forms.Form

    'Das Formular überschreibt den Löschvorgang, um die Komponentenliste zu bereinigen.
    <System.Diagnostics.DebuggerNonUserCode()>
    Protected Overrides Sub Dispose(ByVal disposing As Boolean)
        Try
            If disposing AndAlso components IsNot Nothing Then
                components.Dispose()
            End If
        Finally
            MyBase.Dispose(disposing)
        End Try
    End Sub

    'Wird vom Windows Form-Designer benötigt.
    Private components As System.ComponentModel.IContainer

    'Hinweis: Die folgende Prozedur ist für den Windows Form-Designer erforderlich.
    'Das Bearbeiten ist mit dem Windows Form-Designer möglich.  
    'Das Bearbeiten mit dem Code-Editor ist nicht möglich.
    <System.Diagnostics.DebuggerStepThrough()>
    Private Sub InitializeComponent()
        Me.components = New System.ComponentModel.Container()
        Me.TabControlConfig = New System.Windows.Forms.TabControl()
        Me.TabPageProgram = New System.Windows.Forms.TabPage()
        Me.ButtonCheckUpdate = New System.Windows.Forms.Button()
        Me.ButtonBrowseUpdate = New System.Windows.Forms.Button()
        Me.TextBoxUpdatePath = New System.Windows.Forms.TextBox()
        Me.CheckBoxAutostart = New System.Windows.Forms.CheckBox()
        Me.NumericUpDownCheckInterval = New System.Windows.Forms.NumericUpDown()
        Me.LabelCheckInterval = New System.Windows.Forms.Label()
        Me.CheckBoxPasswordEnabled = New System.Windows.Forms.CheckBox()
        Me.LabelPassword = New System.Windows.Forms.Label()
        Me.TextBoxPassword = New System.Windows.Forms.TextBox()
        Me.TextBoxMachineName = New System.Windows.Forms.TextBox()
        Me.LabelMachineName = New System.Windows.Forms.Label()
        Me.TabPageEmail = New System.Windows.Forms.TabPage()
        Me.ButtonTestMail = New System.Windows.Forms.Button()
        Me.ButtonPing = New System.Windows.Forms.Button()
        Me.TextBoxMail5 = New System.Windows.Forms.TextBox()
        Me.TextBoxMail4 = New System.Windows.Forms.TextBox()
        Me.TextBoxMail3 = New System.Windows.Forms.TextBox()
        Me.TextBoxMail2 = New System.Windows.Forms.TextBox()
        Me.TextBoxMail1 = New System.Windows.Forms.TextBox()
        Me.LabelMail5 = New System.Windows.Forms.Label()
        Me.LabelMail4 = New System.Windows.Forms.Label()
        Me.LabelMail3 = New System.Windows.Forms.Label()
        Me.LabelMail2 = New System.Windows.Forms.Label()
        Me.LabelMail1 = New System.Windows.Forms.Label()
        Me.NumericUpDownSMTPPort = New System.Windows.Forms.NumericUpDown()
        Me.TextBoxSMTPServer = New System.Windows.Forms.TextBox()
        Me.LabelSMTPPort = New System.Windows.Forms.Label()
        Me.LabelSMTPServer = New System.Windows.Forms.Label()
        Me.CheckBoxMailEnabled = New System.Windows.Forms.CheckBox()
        Me.TabPageSaveSettings = New System.Windows.Forms.TabPage()
        Me.GroupBoxStatistics = New System.Windows.Forms.GroupBox()
        Me.LabelCopyCount = New System.Windows.Forms.Label()
        Me.LabelCopyErrorCount = New System.Windows.Forms.Label()
        Me.LabelZipErrorCount = New System.Windows.Forms.Label()
        Me.LabelWatchCount = New System.Windows.Forms.Label()
        Me.LabelWatchErrorCount = New System.Windows.Forms.Label()
        Me.LabelZipCount = New System.Windows.Forms.Label()
        Me.LabelWatchDelay = New System.Windows.Forms.Label()
        Me.NumericUpDownWatchDelay = New System.Windows.Forms.NumericUpDown()
        Me.TextBoxBackupFolder = New System.Windows.Forms.TextBox()
        Me.LabelBackupFolder = New System.Windows.Forms.Label()
        Me.ButtonSaveSettings = New System.Windows.Forms.Button()
        Me.LabelInfoBar = New System.Windows.Forms.Label()
        Me.TimerInfoBar = New System.Windows.Forms.Timer(Me.components)
        Me.ButtonCancel = New System.Windows.Forms.Button()
        Me.DateTimePickerDailyMail = New System.Windows.Forms.DateTimePicker()
        Me.TabControlConfig.SuspendLayout()
        Me.TabPageProgram.SuspendLayout()
        CType(Me.NumericUpDownCheckInterval, System.ComponentModel.ISupportInitialize).BeginInit()
        Me.TabPageEmail.SuspendLayout()
        CType(Me.NumericUpDownSMTPPort, System.ComponentModel.ISupportInitialize).BeginInit()
        Me.TabPageSaveSettings.SuspendLayout()
        Me.GroupBoxStatistics.SuspendLayout()
        CType(Me.NumericUpDownWatchDelay, System.ComponentModel.ISupportInitialize).BeginInit()
        Me.SuspendLayout()
        '
        'TabControlConfig
        '
        Me.TabControlConfig.Controls.Add(Me.TabPageProgram)
        Me.TabControlConfig.Controls.Add(Me.TabPageEmail)
        Me.TabControlConfig.Controls.Add(Me.TabPageSaveSettings)
        Me.TabControlConfig.Location = New System.Drawing.Point(0, 0)
        Me.TabControlConfig.Margin = New System.Windows.Forms.Padding(2, 3, 2, 3)
        Me.TabControlConfig.Name = "TabControlConfig"
        Me.TabControlConfig.SelectedIndex = 0
        Me.TabControlConfig.Size = New System.Drawing.Size(308, 237)
        Me.TabControlConfig.TabIndex = 0
        '
        'TabPageProgram
        '
        Me.TabPageProgram.BackColor = System.Drawing.Color.Transparent
        Me.TabPageProgram.Controls.Add(Me.ButtonCheckUpdate)
        Me.TabPageProgram.Controls.Add(Me.ButtonBrowseUpdate)
        Me.TabPageProgram.Controls.Add(Me.TextBoxUpdatePath)
        Me.TabPageProgram.Controls.Add(Me.CheckBoxAutostart)
        Me.TabPageProgram.Controls.Add(Me.NumericUpDownCheckInterval)
        Me.TabPageProgram.Controls.Add(Me.LabelCheckInterval)
        Me.TabPageProgram.Controls.Add(Me.CheckBoxPasswordEnabled)
        Me.TabPageProgram.Controls.Add(Me.LabelPassword)
        Me.TabPageProgram.Controls.Add(Me.TextBoxPassword)
        Me.TabPageProgram.Controls.Add(Me.TextBoxMachineName)
        Me.TabPageProgram.Controls.Add(Me.LabelMachineName)
        Me.TabPageProgram.Location = New System.Drawing.Point(4, 22)
        Me.TabPageProgram.Margin = New System.Windows.Forms.Padding(2, 3, 2, 3)
        Me.TabPageProgram.Name = "TabPageProgram"
        Me.TabPageProgram.Padding = New System.Windows.Forms.Padding(2, 3, 2, 3)
        Me.TabPageProgram.Size = New System.Drawing.Size(300, 211)
        Me.TabPageProgram.TabIndex = 0
        Me.TabPageProgram.Text = "Program settings"
        '
        'ButtonCheckUpdate
        '
        Me.ButtonCheckUpdate.Location = New System.Drawing.Point(189, 132)
        Me.ButtonCheckUpdate.Name = "ButtonCheckUpdate"
        Me.ButtonCheckUpdate.Size = New System.Drawing.Size(101, 23)
        Me.ButtonCheckUpdate.TabIndex = 10
        Me.ButtonCheckUpdate.Text = "Check Update"
        Me.ButtonCheckUpdate.UseVisualStyleBackColor = True
        '
        'ButtonBrowseUpdate
        '
        Me.ButtonBrowseUpdate.Location = New System.Drawing.Point(189, 171)
        Me.ButtonBrowseUpdate.Name = "ButtonBrowseUpdate"
        Me.ButtonBrowseUpdate.Size = New System.Drawing.Size(75, 23)
        Me.ButtonBrowseUpdate.TabIndex = 9
        Me.ButtonBrowseUpdate.Text = "Browse..."
        Me.ButtonBrowseUpdate.UseVisualStyleBackColor = True
        '
        'TextBoxUpdatePath
        '
        Me.TextBoxUpdatePath.Location = New System.Drawing.Point(11, 171)
        Me.TextBoxUpdatePath.Name = "TextBoxUpdatePath"
        Me.TextBoxUpdatePath.Size = New System.Drawing.Size(158, 20)
        Me.TextBoxUpdatePath.TabIndex = 8
        '
        'CheckBoxAutostart
        '
        Me.CheckBoxAutostart.Location = New System.Drawing.Point(11, 134)
        Me.CheckBoxAutostart.Margin = New System.Windows.Forms.Padding(2, 3, 2, 3)
        Me.CheckBoxAutostart.Name = "CheckBoxAutostart"
        Me.CheckBoxAutostart.Size = New System.Drawing.Size(158, 20)
        Me.CheckBoxAutostart.TabIndex = 7
        Me.CheckBoxAutostart.Text = "Add to Windows Autostart"
        Me.CheckBoxAutostart.UseVisualStyleBackColor = True
        '
        'NumericUpDownCheckInterval
        '
        Me.NumericUpDownCheckInterval.Location = New System.Drawing.Point(114, 107)
        Me.NumericUpDownCheckInterval.Margin = New System.Windows.Forms.Padding(2, 3, 2, 3)
        Me.NumericUpDownCheckInterval.Name = "NumericUpDownCheckInterval"
        Me.NumericUpDownCheckInterval.Size = New System.Drawing.Size(55, 20)
        Me.NumericUpDownCheckInterval.TabIndex = 6
        '
        'LabelCheckInterval
        '
        Me.LabelCheckInterval.AutoSize = True
        Me.LabelCheckInterval.Location = New System.Drawing.Point(11, 114)
        Me.LabelCheckInterval.Margin = New System.Windows.Forms.Padding(2, 0, 2, 0)
        Me.LabelCheckInterval.Name = "LabelCheckInterval"
        Me.LabelCheckInterval.Size = New System.Drawing.Size(101, 13)
        Me.LabelCheckInterval.TabIndex = 5
        Me.LabelCheckInterval.Text = "Check Interval (min)"
        '
        'CheckBoxPasswordEnabled
        '
        Me.CheckBoxPasswordEnabled.Location = New System.Drawing.Point(11, 47)
        Me.CheckBoxPasswordEnabled.Margin = New System.Windows.Forms.Padding(2, 3, 2, 3)
        Me.CheckBoxPasswordEnabled.Name = "CheckBoxPasswordEnabled"
        Me.CheckBoxPasswordEnabled.Size = New System.Drawing.Size(104, 20)
        Me.CheckBoxPasswordEnabled.TabIndex = 4
        Me.CheckBoxPasswordEnabled.Text = "Password Enabled"
        Me.CheckBoxPasswordEnabled.UseVisualStyleBackColor = True
        '
        'LabelPassword
        '
        Me.LabelPassword.AutoSize = True
        Me.LabelPassword.Location = New System.Drawing.Point(11, 79)
        Me.LabelPassword.Margin = New System.Windows.Forms.Padding(2, 0, 2, 0)
        Me.LabelPassword.Name = "LabelPassword"
        Me.LabelPassword.Size = New System.Drawing.Size(53, 13)
        Me.LabelPassword.TabIndex = 3
        Me.LabelPassword.Text = "Password"
        '
        'TextBoxPassword
        '
        Me.TextBoxPassword.Location = New System.Drawing.Point(114, 72)
        Me.TextBoxPassword.Margin = New System.Windows.Forms.Padding(2, 3, 2, 3)
        Me.TextBoxPassword.Name = "TextBoxPassword"
        Me.TextBoxPassword.Size = New System.Drawing.Size(104, 20)
        Me.TextBoxPassword.TabIndex = 2
        '
        'TextBoxMachineName
        '
        Me.TextBoxMachineName.Location = New System.Drawing.Point(114, 16)
        Me.TextBoxMachineName.Margin = New System.Windows.Forms.Padding(2, 3, 2, 3)
        Me.TextBoxMachineName.Name = "TextBoxMachineName"
        Me.TextBoxMachineName.Size = New System.Drawing.Size(104, 20)
        Me.TextBoxMachineName.TabIndex = 1
        '
        'LabelMachineName
        '
        Me.LabelMachineName.AutoSize = True
        Me.LabelMachineName.Location = New System.Drawing.Point(11, 23)
        Me.LabelMachineName.Margin = New System.Windows.Forms.Padding(2, 0, 2, 0)
        Me.LabelMachineName.Name = "LabelMachineName"
        Me.LabelMachineName.Size = New System.Drawing.Size(79, 13)
        Me.LabelMachineName.TabIndex = 0
        Me.LabelMachineName.Text = "Machine Name"
        '
        'TabPageEmail
        '
        Me.TabPageEmail.Controls.Add(Me.DateTimePickerDailyMail)
        Me.TabPageEmail.Controls.Add(Me.ButtonTestMail)
        Me.TabPageEmail.Controls.Add(Me.ButtonPing)
        Me.TabPageEmail.Controls.Add(Me.TextBoxMail5)
        Me.TabPageEmail.Controls.Add(Me.TextBoxMail4)
        Me.TabPageEmail.Controls.Add(Me.TextBoxMail3)
        Me.TabPageEmail.Controls.Add(Me.TextBoxMail2)
        Me.TabPageEmail.Controls.Add(Me.TextBoxMail1)
        Me.TabPageEmail.Controls.Add(Me.LabelMail5)
        Me.TabPageEmail.Controls.Add(Me.LabelMail4)
        Me.TabPageEmail.Controls.Add(Me.LabelMail3)
        Me.TabPageEmail.Controls.Add(Me.LabelMail2)
        Me.TabPageEmail.Controls.Add(Me.LabelMail1)
        Me.TabPageEmail.Controls.Add(Me.NumericUpDownSMTPPort)
        Me.TabPageEmail.Controls.Add(Me.TextBoxSMTPServer)
        Me.TabPageEmail.Controls.Add(Me.LabelSMTPPort)
        Me.TabPageEmail.Controls.Add(Me.LabelSMTPServer)
        Me.TabPageEmail.Controls.Add(Me.CheckBoxMailEnabled)
        Me.TabPageEmail.Location = New System.Drawing.Point(4, 22)
        Me.TabPageEmail.Margin = New System.Windows.Forms.Padding(2, 3, 2, 3)
        Me.TabPageEmail.Name = "TabPageEmail"
        Me.TabPageEmail.Padding = New System.Windows.Forms.Padding(2, 3, 2, 3)
        Me.TabPageEmail.Size = New System.Drawing.Size(300, 211)
        Me.TabPageEmail.TabIndex = 1
        Me.TabPageEmail.Text = "Mail settings"
        Me.TabPageEmail.UseVisualStyleBackColor = True
        '
        'ButtonTestMail
        '
        Me.ButtonTestMail.Location = New System.Drawing.Point(228, 71)
        Me.ButtonTestMail.Margin = New System.Windows.Forms.Padding(2, 3, 2, 3)
        Me.ButtonTestMail.Name = "ButtonTestMail"
        Me.ButtonTestMail.Size = New System.Drawing.Size(64, 20)
        Me.ButtonTestMail.TabIndex = 16
        Me.ButtonTestMail.Text = "Test Mail"
        Me.ButtonTestMail.UseVisualStyleBackColor = True
        '
        'ButtonPing
        '
        Me.ButtonPing.Location = New System.Drawing.Point(228, 42)
        Me.ButtonPing.Margin = New System.Windows.Forms.Padding(2, 3, 2, 3)
        Me.ButtonPing.Name = "ButtonPing"
        Me.ButtonPing.Size = New System.Drawing.Size(64, 20)
        Me.ButtonPing.TabIndex = 15
        Me.ButtonPing.Text = "Ping"
        Me.ButtonPing.UseVisualStyleBackColor = True
        '
        'TextBoxMail5
        '
        Me.TextBoxMail5.Location = New System.Drawing.Point(116, 188)
        Me.TextBoxMail5.Margin = New System.Windows.Forms.Padding(2, 3, 2, 3)
        Me.TextBoxMail5.Name = "TextBoxMail5"
        Me.TextBoxMail5.Size = New System.Drawing.Size(176, 20)
        Me.TextBoxMail5.TabIndex = 14
        '
        'TextBoxMail4
        '
        Me.TextBoxMail4.Location = New System.Drawing.Point(116, 164)
        Me.TextBoxMail4.Margin = New System.Windows.Forms.Padding(2, 3, 2, 3)
        Me.TextBoxMail4.Name = "TextBoxMail4"
        Me.TextBoxMail4.Size = New System.Drawing.Size(176, 20)
        Me.TextBoxMail4.TabIndex = 13
        '
        'TextBoxMail3
        '
        Me.TextBoxMail3.Location = New System.Drawing.Point(116, 141)
        Me.TextBoxMail3.Margin = New System.Windows.Forms.Padding(2, 3, 2, 3)
        Me.TextBoxMail3.Name = "TextBoxMail3"
        Me.TextBoxMail3.Size = New System.Drawing.Size(176, 20)
        Me.TextBoxMail3.TabIndex = 12
        '
        'TextBoxMail2
        '
        Me.TextBoxMail2.Location = New System.Drawing.Point(116, 119)
        Me.TextBoxMail2.Margin = New System.Windows.Forms.Padding(2, 3, 2, 3)
        Me.TextBoxMail2.Name = "TextBoxMail2"
        Me.TextBoxMail2.Size = New System.Drawing.Size(176, 20)
        Me.TextBoxMail2.TabIndex = 11
        '
        'TextBoxMail1
        '
        Me.TextBoxMail1.Location = New System.Drawing.Point(116, 96)
        Me.TextBoxMail1.Margin = New System.Windows.Forms.Padding(2, 3, 2, 3)
        Me.TextBoxMail1.Name = "TextBoxMail1"
        Me.TextBoxMail1.Size = New System.Drawing.Size(176, 20)
        Me.TextBoxMail1.TabIndex = 10
        '
        'LabelMail5
        '
        Me.LabelMail5.AutoSize = True
        Me.LabelMail5.Location = New System.Drawing.Point(14, 195)
        Me.LabelMail5.Margin = New System.Windows.Forms.Padding(2, 0, 2, 0)
        Me.LabelMail5.Name = "LabelMail5"
        Me.LabelMail5.Size = New System.Drawing.Size(83, 13)
        Me.LabelMail5.TabIndex = 9
        Me.LabelMail5.Text = "Mail Recipient 5"
        '
        'LabelMail4
        '
        Me.LabelMail4.AutoSize = True
        Me.LabelMail4.Location = New System.Drawing.Point(14, 172)
        Me.LabelMail4.Margin = New System.Windows.Forms.Padding(2, 0, 2, 0)
        Me.LabelMail4.Name = "LabelMail4"
        Me.LabelMail4.Size = New System.Drawing.Size(83, 13)
        Me.LabelMail4.TabIndex = 8
        Me.LabelMail4.Text = "Mail Recipient 4"
        '
        'LabelMail3
        '
        Me.LabelMail3.AutoSize = True
        Me.LabelMail3.Location = New System.Drawing.Point(14, 148)
        Me.LabelMail3.Margin = New System.Windows.Forms.Padding(2, 0, 2, 0)
        Me.LabelMail3.Name = "LabelMail3"
        Me.LabelMail3.Size = New System.Drawing.Size(83, 13)
        Me.LabelMail3.TabIndex = 7
        Me.LabelMail3.Text = "Mail Recipient 3"
        '
        'LabelMail2
        '
        Me.LabelMail2.AutoSize = True
        Me.LabelMail2.Location = New System.Drawing.Point(14, 125)
        Me.LabelMail2.Margin = New System.Windows.Forms.Padding(2, 0, 2, 0)
        Me.LabelMail2.Name = "LabelMail2"
        Me.LabelMail2.Size = New System.Drawing.Size(83, 13)
        Me.LabelMail2.TabIndex = 6
        Me.LabelMail2.Text = "Mail Recipient 2"
        '
        'LabelMail1
        '
        Me.LabelMail1.AutoSize = True
        Me.LabelMail1.Location = New System.Drawing.Point(14, 103)
        Me.LabelMail1.Margin = New System.Windows.Forms.Padding(2, 0, 2, 0)
        Me.LabelMail1.Name = "LabelMail1"
        Me.LabelMail1.Size = New System.Drawing.Size(83, 13)
        Me.LabelMail1.TabIndex = 5
        Me.LabelMail1.Text = "Mail Recipient 1"
        '
        'NumericUpDownSMTPPort
        '
        Me.NumericUpDownSMTPPort.Location = New System.Drawing.Point(116, 68)
        Me.NumericUpDownSMTPPort.Margin = New System.Windows.Forms.Padding(2, 3, 2, 3)
        Me.NumericUpDownSMTPPort.Name = "NumericUpDownSMTPPort"
        Me.NumericUpDownSMTPPort.Size = New System.Drawing.Size(52, 20)
        Me.NumericUpDownSMTPPort.TabIndex = 4
        '
        'TextBoxSMTPServer
        '
        Me.TextBoxSMTPServer.Location = New System.Drawing.Point(116, 42)
        Me.TextBoxSMTPServer.Margin = New System.Windows.Forms.Padding(2, 3, 2, 3)
        Me.TextBoxSMTPServer.Name = "TextBoxSMTPServer"
        Me.TextBoxSMTPServer.Size = New System.Drawing.Size(86, 20)
        Me.TextBoxSMTPServer.TabIndex = 3
        '
        'LabelSMTPPort
        '
        Me.LabelSMTPPort.AutoSize = True
        Me.LabelSMTPPort.Location = New System.Drawing.Point(14, 75)
        Me.LabelSMTPPort.Margin = New System.Windows.Forms.Padding(2, 0, 2, 0)
        Me.LabelSMTPPort.Name = "LabelSMTPPort"
        Me.LabelSMTPPort.Size = New System.Drawing.Size(59, 13)
        Me.LabelSMTPPort.TabIndex = 2
        Me.LabelSMTPPort.Text = "SMTP Port"
        '
        'LabelSMTPServer
        '
        Me.LabelSMTPServer.AutoSize = True
        Me.LabelSMTPServer.Location = New System.Drawing.Point(14, 49)
        Me.LabelSMTPServer.Margin = New System.Windows.Forms.Padding(2, 0, 2, 0)
        Me.LabelSMTPServer.Name = "LabelSMTPServer"
        Me.LabelSMTPServer.Size = New System.Drawing.Size(71, 13)
        Me.LabelSMTPServer.TabIndex = 1
        Me.LabelSMTPServer.Text = "SMTP Server"
        '
        'CheckBoxMailEnabled
        '
        Me.CheckBoxMailEnabled.AutoSize = True
        Me.CheckBoxMailEnabled.Location = New System.Drawing.Point(14, 18)
        Me.CheckBoxMailEnabled.Margin = New System.Windows.Forms.Padding(2, 3, 2, 3)
        Me.CheckBoxMailEnabled.Name = "CheckBoxMailEnabled"
        Me.CheckBoxMailEnabled.Size = New System.Drawing.Size(113, 17)
        Me.CheckBoxMailEnabled.TabIndex = 0
        Me.CheckBoxMailEnabled.Text = "Daily Mail Enabled"
        Me.CheckBoxMailEnabled.UseVisualStyleBackColor = True
        '
        'TabPageSaveSettings
        '
        Me.TabPageSaveSettings.Controls.Add(Me.GroupBoxStatistics)
        Me.TabPageSaveSettings.Controls.Add(Me.LabelWatchDelay)
        Me.TabPageSaveSettings.Controls.Add(Me.NumericUpDownWatchDelay)
        Me.TabPageSaveSettings.Controls.Add(Me.TextBoxBackupFolder)
        Me.TabPageSaveSettings.Controls.Add(Me.LabelBackupFolder)
        Me.TabPageSaveSettings.Location = New System.Drawing.Point(4, 22)
        Me.TabPageSaveSettings.Margin = New System.Windows.Forms.Padding(2, 3, 2, 3)
        Me.TabPageSaveSettings.Name = "TabPageSaveSettings"
        Me.TabPageSaveSettings.Size = New System.Drawing.Size(300, 211)
        Me.TabPageSaveSettings.TabIndex = 2
        Me.TabPageSaveSettings.Text = "Save settings"
        Me.TabPageSaveSettings.UseVisualStyleBackColor = True
        '
        'GroupBoxStatistics
        '
        Me.GroupBoxStatistics.BackColor = System.Drawing.Color.Cornsilk
        Me.GroupBoxStatistics.Controls.Add(Me.LabelCopyCount)
        Me.GroupBoxStatistics.Controls.Add(Me.LabelCopyErrorCount)
        Me.GroupBoxStatistics.Controls.Add(Me.LabelZipErrorCount)
        Me.GroupBoxStatistics.Controls.Add(Me.LabelWatchCount)
        Me.GroupBoxStatistics.Controls.Add(Me.LabelWatchErrorCount)
        Me.GroupBoxStatistics.Controls.Add(Me.LabelZipCount)
        Me.GroupBoxStatistics.Location = New System.Drawing.Point(188, 116)
        Me.GroupBoxStatistics.Margin = New System.Windows.Forms.Padding(2)
        Me.GroupBoxStatistics.Name = "GroupBoxStatistics"
        Me.GroupBoxStatistics.Padding = New System.Windows.Forms.Padding(2)
        Me.GroupBoxStatistics.Size = New System.Drawing.Size(106, 96)
        Me.GroupBoxStatistics.TabIndex = 4
        Me.GroupBoxStatistics.TabStop = False
        Me.GroupBoxStatistics.Text = "Today's Statistics"
        '
        'LabelCopyCount
        '
        Me.LabelCopyCount.AutoSize = True
        Me.LabelCopyCount.Location = New System.Drawing.Point(0, 28)
        Me.LabelCopyCount.Margin = New System.Windows.Forms.Padding(2, 0, 2, 0)
        Me.LabelCopyCount.Name = "LabelCopyCount"
        Me.LabelCopyCount.Size = New System.Drawing.Size(48, 13)
        Me.LabelCopyCount.TabIndex = 5
        Me.LabelCopyCount.Text = "COPY: 0"
        '
        'LabelCopyErrorCount
        '
        Me.LabelCopyErrorCount.AutoSize = True
        Me.LabelCopyErrorCount.Location = New System.Drawing.Point(0, 67)
        Me.LabelCopyErrorCount.Margin = New System.Windows.Forms.Padding(2, 0, 2, 0)
        Me.LabelCopyErrorCount.Name = "LabelCopyErrorCount"
        Me.LabelCopyErrorCount.Size = New System.Drawing.Size(74, 13)
        Me.LabelCopyErrorCount.TabIndex = 4
        Me.LabelCopyErrorCount.Text = "COPY ERR: 0"
        '
        'LabelZipErrorCount
        '
        Me.LabelZipErrorCount.AutoSize = True
        Me.LabelZipErrorCount.Location = New System.Drawing.Point(0, 54)
        Me.LabelZipErrorCount.Margin = New System.Windows.Forms.Padding(2, 0, 2, 0)
        Me.LabelZipErrorCount.Name = "LabelZipErrorCount"
        Me.LabelZipErrorCount.Size = New System.Drawing.Size(62, 13)
        Me.LabelZipErrorCount.TabIndex = 3
        Me.LabelZipErrorCount.Text = "ZIP ERR: 0"
        '
        'LabelWatchCount
        '
        Me.LabelWatchCount.AutoSize = True
        Me.LabelWatchCount.Location = New System.Drawing.Point(0, 41)
        Me.LabelWatchCount.Margin = New System.Windows.Forms.Padding(2, 0, 2, 0)
        Me.LabelWatchCount.Name = "LabelWatchCount"
        Me.LabelWatchCount.Size = New System.Drawing.Size(59, 13)
        Me.LabelWatchCount.TabIndex = 2
        Me.LabelWatchCount.Text = "WATCH: 0"
        '
        'LabelWatchErrorCount
        '
        Me.LabelWatchErrorCount.AutoSize = True
        Me.LabelWatchErrorCount.Location = New System.Drawing.Point(0, 80)
        Me.LabelWatchErrorCount.Margin = New System.Windows.Forms.Padding(2, 0, 2, 0)
        Me.LabelWatchErrorCount.Name = "LabelWatchErrorCount"
        Me.LabelWatchErrorCount.Size = New System.Drawing.Size(85, 13)
        Me.LabelWatchErrorCount.TabIndex = 1
        Me.LabelWatchErrorCount.Text = "WATCH ERR: 0"
        '
        'LabelZipCount
        '
        Me.LabelZipCount.AutoSize = True
        Me.LabelZipCount.Location = New System.Drawing.Point(0, 15)
        Me.LabelZipCount.Margin = New System.Windows.Forms.Padding(2, 0, 2, 0)
        Me.LabelZipCount.Name = "LabelZipCount"
        Me.LabelZipCount.Size = New System.Drawing.Size(36, 13)
        Me.LabelZipCount.TabIndex = 0
        Me.LabelZipCount.Text = "ZIP: 0"
        '
        'LabelWatchDelay
        '
        Me.LabelWatchDelay.AutoSize = True
        Me.LabelWatchDelay.Location = New System.Drawing.Point(10, 60)
        Me.LabelWatchDelay.Margin = New System.Windows.Forms.Padding(2, 0, 2, 0)
        Me.LabelWatchDelay.Name = "LabelWatchDelay"
        Me.LabelWatchDelay.Size = New System.Drawing.Size(69, 13)
        Me.LabelWatchDelay.TabIndex = 3
        Me.LabelWatchDelay.Text = "Watch Delay"
        '
        'NumericUpDownWatchDelay
        '
        Me.NumericUpDownWatchDelay.Location = New System.Drawing.Point(90, 54)
        Me.NumericUpDownWatchDelay.Margin = New System.Windows.Forms.Padding(2, 3, 2, 3)
        Me.NumericUpDownWatchDelay.Maximum = New Decimal(New Integer() {60, 0, 0, 0})
        Me.NumericUpDownWatchDelay.Minimum = New Decimal(New Integer() {5, 0, 0, 0})
        Me.NumericUpDownWatchDelay.Name = "NumericUpDownWatchDelay"
        Me.NumericUpDownWatchDelay.Size = New System.Drawing.Size(49, 20)
        Me.NumericUpDownWatchDelay.TabIndex = 2
        Me.NumericUpDownWatchDelay.Value = New Decimal(New Integer() {5, 0, 0, 0})
        '
        'TextBoxBackupFolder
        '
        Me.TextBoxBackupFolder.Location = New System.Drawing.Point(90, 13)
        Me.TextBoxBackupFolder.Margin = New System.Windows.Forms.Padding(2, 3, 2, 3)
        Me.TextBoxBackupFolder.Name = "TextBoxBackupFolder"
        Me.TextBoxBackupFolder.Size = New System.Drawing.Size(170, 20)
        Me.TextBoxBackupFolder.TabIndex = 1
        '
        'LabelBackupFolder
        '
        Me.LabelBackupFolder.AutoSize = True
        Me.LabelBackupFolder.Location = New System.Drawing.Point(10, 20)
        Me.LabelBackupFolder.Margin = New System.Windows.Forms.Padding(2, 0, 2, 0)
        Me.LabelBackupFolder.Name = "LabelBackupFolder"
        Me.LabelBackupFolder.Size = New System.Drawing.Size(76, 13)
        Me.LabelBackupFolder.TabIndex = 0
        Me.LabelBackupFolder.Text = "Backup Folder"
        '
        'ButtonSaveSettings
        '
        Me.ButtonSaveSettings.Location = New System.Drawing.Point(158, 240)
        Me.ButtonSaveSettings.Margin = New System.Windows.Forms.Padding(2, 3, 2, 3)
        Me.ButtonSaveSettings.Name = "ButtonSaveSettings"
        Me.ButtonSaveSettings.Size = New System.Drawing.Size(70, 26)
        Me.ButtonSaveSettings.TabIndex = 1
        Me.ButtonSaveSettings.Text = "Save"
        Me.ButtonSaveSettings.UseVisualStyleBackColor = True
        '
        'LabelInfoBar
        '
        Me.LabelInfoBar.AutoSize = True
        Me.LabelInfoBar.Location = New System.Drawing.Point(4, 255)
        Me.LabelInfoBar.Margin = New System.Windows.Forms.Padding(2, 0, 2, 0)
        Me.LabelInfoBar.Name = "LabelInfoBar"
        Me.LabelInfoBar.Size = New System.Drawing.Size(0, 13)
        Me.LabelInfoBar.TabIndex = 2
        Me.LabelInfoBar.Visible = False
        '
        'TimerInfoBar
        '
        Me.TimerInfoBar.Interval = 5000
        '
        'ButtonCancel
        '
        Me.ButtonCancel.Location = New System.Drawing.Point(233, 240)
        Me.ButtonCancel.Margin = New System.Windows.Forms.Padding(2, 3, 2, 3)
        Me.ButtonCancel.Name = "ButtonCancel"
        Me.ButtonCancel.Size = New System.Drawing.Size(70, 26)
        Me.ButtonCancel.TabIndex = 3
        Me.ButtonCancel.Text = "Cancel"
        Me.ButtonCancel.UseVisualStyleBackColor = True
        '
        'DateTimePickerDailyMail
        '
        Me.DateTimePickerDailyMail.CustomFormat = "HH:mm"
        Me.DateTimePickerDailyMail.Format = System.Windows.Forms.DateTimePickerFormat.Custom
        Me.DateTimePickerDailyMail.Location = New System.Drawing.Point(229, 13)
        Me.DateTimePickerDailyMail.Name = "DateTimePickerDailyMail"
        Me.DateTimePickerDailyMail.ShowUpDown = True
        Me.DateTimePickerDailyMail.Size = New System.Drawing.Size(56, 20)
        Me.DateTimePickerDailyMail.TabIndex = 17
        '
        'Configuration
        '
        Me.AutoScaleDimensions = New System.Drawing.SizeF(6.0!, 13.0!)
        Me.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font
        Me.ClientSize = New System.Drawing.Size(306, 280)
        Me.ControlBox = False
        Me.Controls.Add(Me.ButtonCancel)
        Me.Controls.Add(Me.LabelInfoBar)
        Me.Controls.Add(Me.ButtonSaveSettings)
        Me.Controls.Add(Me.TabControlConfig)
        Me.Margin = New System.Windows.Forms.Padding(2, 3, 2, 3)
        Me.Name = "Configuration"
        Me.Text = "Automatic Backup Maker Configuration"
        Me.TabControlConfig.ResumeLayout(False)
        Me.TabPageProgram.ResumeLayout(False)
        Me.TabPageProgram.PerformLayout()
        CType(Me.NumericUpDownCheckInterval, System.ComponentModel.ISupportInitialize).EndInit()
        Me.TabPageEmail.ResumeLayout(False)
        Me.TabPageEmail.PerformLayout()
        CType(Me.NumericUpDownSMTPPort, System.ComponentModel.ISupportInitialize).EndInit()
        Me.TabPageSaveSettings.ResumeLayout(False)
        Me.TabPageSaveSettings.PerformLayout()
        Me.GroupBoxStatistics.ResumeLayout(False)
        Me.GroupBoxStatistics.PerformLayout()
        CType(Me.NumericUpDownWatchDelay, System.ComponentModel.ISupportInitialize).EndInit()
        Me.ResumeLayout(False)
        Me.PerformLayout()

    End Sub

    Friend WithEvents TabControlConfig As TabControl
    Friend WithEvents TabPageProgram As TabPage
    Friend WithEvents TabPageEmail As TabPage
    Friend WithEvents TabPageSaveSettings As TabPage
    Friend WithEvents LabelPassword As Label
    Friend WithEvents TextBoxPassword As TextBox
    Friend WithEvents TextBoxMachineName As TextBox
    Friend WithEvents LabelMachineName As Label
    Friend WithEvents LabelCheckInterval As Label
    Friend WithEvents CheckBoxPasswordEnabled As CheckBox
    Friend WithEvents CheckBoxAutostart As CheckBox
    Friend WithEvents NumericUpDownCheckInterval As NumericUpDown
    Friend WithEvents LabelSMTPPort As Label
    Friend WithEvents LabelSMTPServer As Label
    Friend WithEvents CheckBoxMailEnabled As CheckBox
    Friend WithEvents LabelMail4 As Label
    Friend WithEvents LabelMail3 As Label
    Friend WithEvents LabelMail2 As Label
    Friend WithEvents LabelMail1 As Label
    Friend WithEvents NumericUpDownSMTPPort As NumericUpDown
    Friend WithEvents TextBoxSMTPServer As TextBox
    Friend WithEvents LabelMail5 As Label
    Friend WithEvents TextBoxMail1 As TextBox
    Friend WithEvents TextBoxMail5 As TextBox
    Friend WithEvents TextBoxMail4 As TextBox
    Friend WithEvents TextBoxMail3 As TextBox
    Friend WithEvents TextBoxMail2 As TextBox
    Friend WithEvents ButtonPing As Button
    Friend WithEvents ButtonTestMail As Button
    Friend WithEvents LabelBackupFolder As Label
    Friend WithEvents TextBoxBackupFolder As TextBox
    Friend WithEvents ButtonSaveSettings As Button
    Friend WithEvents LabelInfoBar As Label
    Friend WithEvents TimerInfoBar As Timer
    Friend WithEvents ButtonCancel As Button
    Friend WithEvents LabelWatchDelay As Label
    Friend WithEvents NumericUpDownWatchDelay As NumericUpDown
    Friend WithEvents GroupBoxStatistics As GroupBox
    Friend WithEvents LabelZipCount As Label
    Friend WithEvents LabelCopyCount As Label
    Friend WithEvents LabelCopyErrorCount As Label
    Friend WithEvents LabelZipErrorCount As Label
    Friend WithEvents LabelWatchCount As Label
    Friend WithEvents LabelWatchErrorCount As Label
    Friend WithEvents ButtonBrowseUpdate As Button
    Friend WithEvents TextBoxUpdatePath As TextBox
    Friend WithEvents ButtonCheckUpdate As Button
    Friend WithEvents DateTimePickerDailyMail As DateTimePicker
End Class
