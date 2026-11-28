<Global.Microsoft.VisualBasic.CompilerServices.DesignerGenerated()>
Partial Class Form1
    Inherits System.Windows.Forms.Form

    'Form overrides dispose to clean up the component list.
    <System.Diagnostics.DebuggerNonUserCode()>
    Protected Overrides Sub Dispose(disposing As Boolean)
        Try
            If disposing AndAlso components IsNot Nothing Then
                components.Dispose()
            End If
        Finally
            MyBase.Dispose(disposing)
        End Try
    End Sub

    'Required by the Windows Form Designer
    Private components As System.ComponentModel.IContainer

    'NOTE: The following procedure is required by the Windows Form Designer
    'It can be modified using the Windows Form Designer.
    'Do not modify it using the code editor.
    <System.Diagnostics.DebuggerStepThrough()>
    Private Sub InitializeComponent()
        Me.components = New System.ComponentModel.Container()
        Dim resources As System.ComponentModel.ComponentResourceManager = New System.ComponentModel.ComponentResourceManager(GetType(Form1))
        Me.Button1 = New System.Windows.Forms.Button()
        Me.Button2 = New System.Windows.Forms.Button()
        Me.DataGridView1 = New System.Windows.Forms.DataGridView()
        Me.Button3 = New System.Windows.Forms.Button()
        Me.Button4 = New System.Windows.Forms.Button()
        Me.TextBoxPassword = New System.Windows.Forms.TextBox()
        Me.ProgressBarTime = New System.Windows.Forms.ProgressBar()
        Me.Timer1 = New System.Windows.Forms.Timer(Me.components)
        Me.LabelTime = New System.Windows.Forms.Label()
        Me.Timer2 = New System.Windows.Forms.Timer(Me.components)
        Me.Button5 = New System.Windows.Forms.Button()
        Me.LabelSaveStatus = New System.Windows.Forms.Label()
        Me.ButtonOKDelete = New System.Windows.Forms.Button()
        Me.LabelInfoBar = New System.Windows.Forms.Label()
        Me.NotifyIcon1 = New System.Windows.Forms.NotifyIcon(Me.components)
        Me.ContextMenuStrip1 = New System.Windows.Forms.ContextMenuStrip(Me.components)
        Me.ToolStripMenuItemOpen = New System.Windows.Forms.ToolStripMenuItem()
        Me.ToolStripMenuItemExit = New System.Windows.Forms.ToolStripMenuItem()
        Me.ToolStripMenuISettings = New System.Windows.Forms.ToolStripMenuItem()
        Me.ToolStripMenuItemClose = New System.Windows.Forms.ToolStripMenuItem()
        Me.ButtonBackupFolder = New System.Windows.Forms.Button()
        Me.ButtonLogbook = New System.Windows.Forms.Button()
        Me.ButtonHelp = New System.Windows.Forms.Button()
        Me.ButtonRestore = New System.Windows.Forms.Button()
        CType(Me.DataGridView1, System.ComponentModel.ISupportInitialize).BeginInit()
        Me.ContextMenuStrip1.SuspendLayout()
        Me.SuspendLayout()
        '
        'Button1
        '
        Me.Button1.BackColor = System.Drawing.SystemColors.HighlightText
        Me.Button1.FlatStyle = System.Windows.Forms.FlatStyle.Flat
        Me.Button1.Font = New System.Drawing.Font("Segoe UI", 8.0!)
        Me.Button1.Location = New System.Drawing.Point(513, 108)
        Me.Button1.Margin = New System.Windows.Forms.Padding(4, 3, 4, 3)
        Me.Button1.Name = "Button1"
        Me.Button1.Size = New System.Drawing.Size(74, 32)
        Me.Button1.TabIndex = 0
        Me.Button1.Text = "minimize"
        Me.Button1.UseVisualStyleBackColor = False
        '
        'Button2
        '
        Me.Button2.BackColor = System.Drawing.SystemColors.HighlightText
        Me.Button2.Font = New System.Drawing.Font("Segoe UI", 12.0!)
        Me.Button2.Location = New System.Drawing.Point(18, 108)
        Me.Button2.Margin = New System.Windows.Forms.Padding(4, 3, 4, 3)
        Me.Button2.Name = "Button2"
        Me.Button2.Size = New System.Drawing.Size(103, 42)
        Me.Button2.TabIndex = 1
        Me.Button2.Text = "Settings"
        Me.Button2.UseVisualStyleBackColor = False
        '
        'DataGridView1
        '
        Me.DataGridView1.AllowUserToAddRows = False
        Me.DataGridView1.AllowUserToDeleteRows = False
        Me.DataGridView1.ColumnHeadersHeightSizeMode = System.Windows.Forms.DataGridViewColumnHeadersHeightSizeMode.AutoSize
        Me.DataGridView1.Location = New System.Drawing.Point(12, 182)
        Me.DataGridView1.Margin = New System.Windows.Forms.Padding(4, 3, 4, 3)
        Me.DataGridView1.Name = "DataGridView1"
        Me.DataGridView1.RowHeadersWidth = 51
        Me.DataGridView1.Size = New System.Drawing.Size(570, 32)
        Me.DataGridView1.TabIndex = 3
        '
        'Button3
        '
        Me.Button3.Location = New System.Drawing.Point(12, 247)
        Me.Button3.Margin = New System.Windows.Forms.Padding(4, 3, 4, 3)
        Me.Button3.Name = "Button3"
        Me.Button3.Size = New System.Drawing.Size(75, 23)
        Me.Button3.TabIndex = 4
        Me.Button3.Text = "Add"
        Me.Button3.UseVisualStyleBackColor = True
        '
        'Button4
        '
        Me.Button4.Location = New System.Drawing.Point(108, 247)
        Me.Button4.Margin = New System.Windows.Forms.Padding(4, 3, 4, 3)
        Me.Button4.Name = "Button4"
        Me.Button4.Size = New System.Drawing.Size(75, 23)
        Me.Button4.TabIndex = 5
        Me.Button4.Text = "Delete"
        Me.Button4.UseVisualStyleBackColor = True
        '
        'TextBoxPassword
        '
        Me.TextBoxPassword.BackColor = System.Drawing.SystemColors.Info
        Me.TextBoxPassword.Location = New System.Drawing.Point(471, 48)
        Me.TextBoxPassword.Margin = New System.Windows.Forms.Padding(4, 3, 4, 3)
        Me.TextBoxPassword.Name = "TextBoxPassword"
        Me.TextBoxPassword.Size = New System.Drawing.Size(116, 23)
        Me.TextBoxPassword.TabIndex = 6
        Me.TextBoxPassword.UseSystemPasswordChar = True
        '
        'ProgressBarTime
        '
        Me.ProgressBarTime.Location = New System.Drawing.Point(229, 2)
        Me.ProgressBarTime.Margin = New System.Windows.Forms.Padding(4, 3, 4, 3)
        Me.ProgressBarTime.Maximum = 1200
        Me.ProgressBarTime.Name = "ProgressBarTime"
        Me.ProgressBarTime.Size = New System.Drawing.Size(115, 23)
        Me.ProgressBarTime.TabIndex = 8
        Me.ProgressBarTime.Visible = False
        '
        'Timer1
        '
        Me.Timer1.Interval = 1000
        '
        'LabelTime
        '
        Me.LabelTime.AutoSize = True
        Me.LabelTime.Font = New System.Drawing.Font("Segoe UI", 9.75!)
        Me.LabelTime.Location = New System.Drawing.Point(461, 84)
        Me.LabelTime.Margin = New System.Windows.Forms.Padding(4, 0, 4, 0)
        Me.LabelTime.Name = "LabelTime"
        Me.LabelTime.Size = New System.Drawing.Size(0, 17)
        Me.LabelTime.TabIndex = 9
        '
        'Timer2
        '
        Me.Timer2.Interval = 1000
        '
        'Button5
        '
        Me.Button5.Location = New System.Drawing.Point(471, 245)
        Me.Button5.Margin = New System.Windows.Forms.Padding(4, 3, 4, 3)
        Me.Button5.Name = "Button5"
        Me.Button5.Size = New System.Drawing.Size(75, 23)
        Me.Button5.TabIndex = 10
        Me.Button5.Text = "Safe"
        Me.Button5.UseVisualStyleBackColor = True
        '
        'LabelSaveStatus
        '
        Me.LabelSaveStatus.AutoSize = True
        Me.LabelSaveStatus.Location = New System.Drawing.Point(418, 381)
        Me.LabelSaveStatus.Margin = New System.Windows.Forms.Padding(4, 0, 4, 0)
        Me.LabelSaveStatus.Name = "LabelSaveStatus"
        Me.LabelSaveStatus.Size = New System.Drawing.Size(0, 15)
        Me.LabelSaveStatus.TabIndex = 12
        '
        'ButtonOKDelete
        '
        Me.ButtonOKDelete.Location = New System.Drawing.Point(206, 247)
        Me.ButtonOKDelete.Margin = New System.Windows.Forms.Padding(4, 3, 4, 3)
        Me.ButtonOKDelete.Name = "ButtonOKDelete"
        Me.ButtonOKDelete.Size = New System.Drawing.Size(92, 25)
        Me.ButtonOKDelete.TabIndex = 13
        Me.ButtonOKDelete.Text = "OK"
        Me.ButtonOKDelete.UseVisualStyleBackColor = True
        Me.ButtonOKDelete.Visible = False
        '
        'LabelInfoBar
        '
        Me.LabelInfoBar.Anchor = System.Windows.Forms.AnchorStyles.None
        Me.LabelInfoBar.AutoSize = True
        Me.LabelInfoBar.Location = New System.Drawing.Point(348, 6)
        Me.LabelInfoBar.Margin = New System.Windows.Forms.Padding(4, 0, 4, 0)
        Me.LabelInfoBar.Name = "LabelInfoBar"
        Me.LabelInfoBar.Size = New System.Drawing.Size(41, 15)
        Me.LabelInfoBar.TabIndex = 14
        Me.LabelInfoBar.Text = "Label1"
        '
        'NotifyIcon1
        '
        Me.NotifyIcon1.ContextMenuStrip = Me.ContextMenuStrip1
        Me.NotifyIcon1.Icon = CType(resources.GetObject("NotifyIcon1.Icon"), System.Drawing.Icon)
        Me.NotifyIcon1.Text = "Mein Hintergrundprogramm"
        Me.NotifyIcon1.Visible = True
        '
        'ContextMenuStrip1
        '
        Me.ContextMenuStrip1.ImageScalingSize = New System.Drawing.Size(20, 20)
        Me.ContextMenuStrip1.Items.AddRange(New System.Windows.Forms.ToolStripItem() {Me.ToolStripMenuItemOpen, Me.ToolStripMenuItemExit, Me.ToolStripMenuISettings, Me.ToolStripMenuItemClose})
        Me.ContextMenuStrip1.Name = "ContextMenuStrip1"
        Me.ContextMenuStrip1.Size = New System.Drawing.Size(152, 92)
        '
        'ToolStripMenuItemOpen
        '
        Me.ToolStripMenuItemOpen.Name = "ToolStripMenuItemOpen"
        Me.ToolStripMenuItemOpen.Size = New System.Drawing.Size(151, 22)
        Me.ToolStripMenuItemOpen.Text = "show program"
        '
        'ToolStripMenuItemExit
        '
        Me.ToolStripMenuItemExit.Name = "ToolStripMenuItemExit"
        Me.ToolStripMenuItemExit.Size = New System.Drawing.Size(151, 22)
        Me.ToolStripMenuItemExit.Text = "minimize"
        '
        'ToolStripMenuISettings
        '
        Me.ToolStripMenuISettings.Name = "ToolStripMenuISettings"
        Me.ToolStripMenuISettings.Size = New System.Drawing.Size(151, 22)
        Me.ToolStripMenuISettings.Text = "configuration"
        '
        'ToolStripMenuItemClose
        '
        Me.ToolStripMenuItemClose.Name = "ToolStripMenuItemClose"
        Me.ToolStripMenuItemClose.Size = New System.Drawing.Size(151, 22)
        Me.ToolStripMenuItemClose.Text = "exit program"
        '
        'ButtonBackupFolder
        '
        Me.ButtonBackupFolder.BackColor = System.Drawing.SystemColors.HighlightText
        Me.ButtonBackupFolder.Font = New System.Drawing.Font("Segoe UI", 9.0!)
        Me.ButtonBackupFolder.Location = New System.Drawing.Point(219, 60)
        Me.ButtonBackupFolder.Margin = New System.Windows.Forms.Padding(4, 3, 4, 3)
        Me.ButtonBackupFolder.Name = "ButtonBackupFolder"
        Me.ButtonBackupFolder.Size = New System.Drawing.Size(75, 23)
        Me.ButtonBackupFolder.TabIndex = 19
        Me.ButtonBackupFolder.Text = "Backup´s"
        Me.ButtonBackupFolder.UseVisualStyleBackColor = False
        '
        'ButtonLogbook
        '
        Me.ButtonLogbook.Location = New System.Drawing.Point(219, 31)
        Me.ButtonLogbook.Margin = New System.Windows.Forms.Padding(4, 3, 4, 3)
        Me.ButtonLogbook.Name = "ButtonLogbook"
        Me.ButtonLogbook.Size = New System.Drawing.Size(75, 23)
        Me.ButtonLogbook.TabIndex = 20
        Me.ButtonLogbook.Text = "Logs"
        Me.ButtonLogbook.UseVisualStyleBackColor = True
        '
        'ButtonHelp
        '
        Me.ButtonHelp.Location = New System.Drawing.Point(219, 2)
        Me.ButtonHelp.Margin = New System.Windows.Forms.Padding(4, 3, 4, 3)
        Me.ButtonHelp.Name = "ButtonHelp"
        Me.ButtonHelp.Size = New System.Drawing.Size(75, 23)
        Me.ButtonHelp.TabIndex = 21
        Me.ButtonHelp.Text = "About"
        Me.ButtonHelp.UseVisualStyleBackColor = True
        '
        'ButtonRestore
        '
        Me.ButtonRestore.BackColor = System.Drawing.SystemColors.HighlightText
        Me.ButtonRestore.Font = New System.Drawing.Font("Segoe UI", 9.0!)
        Me.ButtonRestore.Location = New System.Drawing.Point(219, 89)
        Me.ButtonRestore.Margin = New System.Windows.Forms.Padding(4, 3, 4, 3)
        Me.ButtonRestore.Name = "ButtonRestore"
        Me.ButtonRestore.Size = New System.Drawing.Size(75, 23)
        Me.ButtonRestore.TabIndex = 22
        Me.ButtonRestore.Text = "Restore"
        Me.ButtonRestore.UseVisualStyleBackColor = False
        '
        'Form1
        '
        Me.AutoScaleDimensions = New System.Drawing.SizeF(7.0!, 15.0!)
        Me.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font
        Me.ClientSize = New System.Drawing.Size(1040, 410)
        Me.ControlBox = False
        Me.Controls.Add(Me.ButtonRestore)
        Me.Controls.Add(Me.ButtonHelp)
        Me.Controls.Add(Me.ButtonLogbook)
        Me.Controls.Add(Me.ButtonBackupFolder)
        Me.Controls.Add(Me.TextBoxPassword)
        Me.Controls.Add(Me.LabelInfoBar)
        Me.Controls.Add(Me.ButtonOKDelete)
        Me.Controls.Add(Me.LabelSaveStatus)
        Me.Controls.Add(Me.Button5)
        Me.Controls.Add(Me.LabelTime)
        Me.Controls.Add(Me.ProgressBarTime)
        Me.Controls.Add(Me.Button4)
        Me.Controls.Add(Me.Button3)
        Me.Controls.Add(Me.DataGridView1)
        Me.Controls.Add(Me.Button2)
        Me.Controls.Add(Me.Button1)
        Me.Font = New System.Drawing.Font("Segoe UI", 9.0!, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, CType(0, Byte))
        Me.HelpButton = True
        Me.Margin = New System.Windows.Forms.Padding(4, 3, 4, 3)
        Me.MinimumSize = New System.Drawing.Size(836, 450)
        Me.Name = "Form1"
        CType(Me.DataGridView1, System.ComponentModel.ISupportInitialize).EndInit()
        Me.ContextMenuStrip1.ResumeLayout(False)
        Me.ResumeLayout(False)
        Me.PerformLayout()

    End Sub

    Friend WithEvents Button1 As Button
    Friend WithEvents Button2 As Button
    Friend WithEvents DataGridView1 As DataGridView
    Friend WithEvents Button3 As Button
    Friend WithEvents Button4 As Button
    Friend WithEvents TextBoxPassword As TextBox
    Friend WithEvents ProgressBarTime As ProgressBar
    Friend WithEvents Timer1 As Timer
    Friend WithEvents LabelTime As Label
    Friend WithEvents Timer2 As Timer
    Friend WithEvents Button5 As Button
    Friend WithEvents LabelSaveStatus As Label
    Friend WithEvents ButtonOKDelete As Button
    Friend WithEvents LabelInfoBar As Label
    Friend WithEvents NotifyIcon1 As NotifyIcon
    Friend WithEvents ContextMenuStrip1 As ContextMenuStrip
    Friend WithEvents ToolStripMenuItemOpen As ToolStripMenuItem
    Friend WithEvents ToolStripMenuItemExit As ToolStripMenuItem
    Friend WithEvents ToolStripMenuItemClose As ToolStripMenuItem
    Friend WithEvents ToolStripMenuISettings As ToolStripMenuItem
    Friend WithEvents ButtonBackupFolder As Button
    Friend WithEvents ButtonLogbook As Button
    Friend WithEvents ButtonHelp As Button
    Friend WithEvents ButtonRestore As Button
End Class
