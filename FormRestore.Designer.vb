<Global.Microsoft.VisualBasic.CompilerServices.DesignerGenerated()> _
Partial Class FormRestore
    Inherits System.Windows.Forms.Form

    'Das Formular überschreibt den Löschvorgang, um die Komponentenliste zu bereinigen.
    <System.Diagnostics.DebuggerNonUserCode()> _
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
    <System.Diagnostics.DebuggerStepThrough()> _
    Private Sub InitializeComponent()
        Me.LabelProject = New System.Windows.Forms.Label()
        Me.ComboBoxProject = New System.Windows.Forms.ComboBox()
        Me.ButtonLoadBackups = New System.Windows.Forms.Button()
        Me.DataGridViewBackups = New System.Windows.Forms.DataGridView()
        Me.ColumnBackupDate = New System.Windows.Forms.DataGridViewTextBoxColumn()
        Me.ColumnBackupName = New System.Windows.Forms.DataGridViewTextBoxColumn()
        Me.ColumnBackupSize = New System.Windows.Forms.DataGridViewTextBoxColumn()
        Me.GroupBoxRestoreTarget = New System.Windows.Forms.GroupBox()
        Me.ButtonBrowseRestore = New System.Windows.Forms.Button()
        Me.TextBoxRestorePath = New System.Windows.Forms.TextBox()
        Me.RadioButtonCustom = New System.Windows.Forms.RadioButton()
        Me.RadioButtonOriginal = New System.Windows.Forms.RadioButton()
        Me.ButtonStartRestore = New System.Windows.Forms.Button()
        Me.ButtonCloseRestore = New System.Windows.Forms.Button()
        CType(Me.DataGridViewBackups, System.ComponentModel.ISupportInitialize).BeginInit()
        Me.GroupBoxRestoreTarget.SuspendLayout()
        Me.SuspendLayout()
        '
        'LabelProject
        '
        Me.LabelProject.AutoSize = True
        Me.LabelProject.Location = New System.Drawing.Point(27, 26)
        Me.LabelProject.Name = "LabelProject"
        Me.LabelProject.Size = New System.Drawing.Size(97, 13)
        Me.LabelProject.TabIndex = 0
        Me.LabelProject.Text = "Projekt auswählen:"
        '
        'ComboBoxProject
        '
        Me.ComboBoxProject.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList
        Me.ComboBoxProject.FormattingEnabled = True
        Me.ComboBoxProject.Location = New System.Drawing.Point(30, 55)
        Me.ComboBoxProject.Name = "ComboBoxProject"
        Me.ComboBoxProject.Size = New System.Drawing.Size(277, 21)
        Me.ComboBoxProject.TabIndex = 1
        '
        'ButtonLoadBackups
        '
        Me.ButtonLoadBackups.Location = New System.Drawing.Point(357, 55)
        Me.ButtonLoadBackups.Name = "ButtonLoadBackups"
        Me.ButtonLoadBackups.Size = New System.Drawing.Size(132, 23)
        Me.ButtonLoadBackups.TabIndex = 2
        Me.ButtonLoadBackups.Text = "Sicherungen anzeigen"
        Me.ButtonLoadBackups.UseVisualStyleBackColor = True
        '
        'DataGridViewBackups
        '
        Me.DataGridViewBackups.AllowUserToAddRows = False
        Me.DataGridViewBackups.AllowUserToDeleteRows = False
        Me.DataGridViewBackups.AutoSizeColumnsMode = System.Windows.Forms.DataGridViewAutoSizeColumnsMode.Fill
        Me.DataGridViewBackups.BackgroundColor = System.Drawing.SystemColors.Control
        Me.DataGridViewBackups.ColumnHeadersHeightSizeMode = System.Windows.Forms.DataGridViewColumnHeadersHeightSizeMode.AutoSize
        Me.DataGridViewBackups.Columns.AddRange(New System.Windows.Forms.DataGridViewColumn() {Me.ColumnBackupDate, Me.ColumnBackupName, Me.ColumnBackupSize})
        Me.DataGridViewBackups.Location = New System.Drawing.Point(30, 144)
        Me.DataGridViewBackups.MultiSelect = False
        Me.DataGridViewBackups.Name = "DataGridViewBackups"
        Me.DataGridViewBackups.ReadOnly = True
        Me.DataGridViewBackups.RowHeadersVisible = False
        Me.DataGridViewBackups.SelectionMode = System.Windows.Forms.DataGridViewSelectionMode.FullRowSelect
        Me.DataGridViewBackups.Size = New System.Drawing.Size(676, 150)
        Me.DataGridViewBackups.TabIndex = 3
        '
        'ColumnBackupDate
        '
        Me.ColumnBackupDate.HeaderText = "Datum / Uhrzeit"
        Me.ColumnBackupDate.Name = "ColumnBackupDate"
        Me.ColumnBackupDate.ReadOnly = True
        '
        'ColumnBackupName
        '
        Me.ColumnBackupName.HeaderText = "Sicherungsdatei"
        Me.ColumnBackupName.Name = "ColumnBackupName"
        Me.ColumnBackupName.ReadOnly = True
        '
        'ColumnBackupSize
        '
        Me.ColumnBackupSize.HeaderText = "Größe"
        Me.ColumnBackupSize.Name = "ColumnBackupSize"
        Me.ColumnBackupSize.ReadOnly = True
        '
        'GroupBoxRestoreTarget
        '
        Me.GroupBoxRestoreTarget.Controls.Add(Me.ButtonBrowseRestore)
        Me.GroupBoxRestoreTarget.Controls.Add(Me.TextBoxRestorePath)
        Me.GroupBoxRestoreTarget.Controls.Add(Me.RadioButtonCustom)
        Me.GroupBoxRestoreTarget.Controls.Add(Me.RadioButtonOriginal)
        Me.GroupBoxRestoreTarget.Location = New System.Drawing.Point(30, 300)
        Me.GroupBoxRestoreTarget.Name = "GroupBoxRestoreTarget"
        Me.GroupBoxRestoreTarget.Size = New System.Drawing.Size(445, 107)
        Me.GroupBoxRestoreTarget.TabIndex = 4
        Me.GroupBoxRestoreTarget.TabStop = False
        Me.GroupBoxRestoreTarget.Text = "Wiederherstellungsziel"
        '
        'ButtonBrowseRestore
        '
        Me.ButtonBrowseRestore.Location = New System.Drawing.Point(339, 78)
        Me.ButtonBrowseRestore.Name = "ButtonBrowseRestore"
        Me.ButtonBrowseRestore.Size = New System.Drawing.Size(100, 23)
        Me.ButtonBrowseRestore.TabIndex = 3
        Me.ButtonBrowseRestore.Text = "Durchsuchen..."
        Me.ButtonBrowseRestore.UseVisualStyleBackColor = True
        '
        'TextBoxRestorePath
        '
        Me.TextBoxRestorePath.Location = New System.Drawing.Point(7, 81)
        Me.TextBoxRestorePath.Name = "TextBoxRestorePath"
        Me.TextBoxRestorePath.ReadOnly = True
        Me.TextBoxRestorePath.Size = New System.Drawing.Size(310, 20)
        Me.TextBoxRestorePath.TabIndex = 2
        Me.TextBoxRestorePath.Text = """"""
        '
        'RadioButtonCustom
        '
        Me.RadioButtonCustom.AutoSize = True
        Me.RadioButtonCustom.Checked = True
        Me.RadioButtonCustom.Location = New System.Drawing.Point(6, 54)
        Me.RadioButtonCustom.Name = "RadioButtonCustom"
        Me.RadioButtonCustom.Size = New System.Drawing.Size(229, 17)
        Me.RadioButtonCustom.TabIndex = 1
        Me.RadioButtonCustom.TabStop = True
        Me.RadioButtonCustom.Text = "In einem separaten Ordner wiederherstellen"
        Me.RadioButtonCustom.UseVisualStyleBackColor = True
        '
        'RadioButtonOriginal
        '
        Me.RadioButtonOriginal.AutoSize = True
        Me.RadioButtonOriginal.Location = New System.Drawing.Point(6, 31)
        Me.RadioButtonOriginal.Name = "RadioButtonOriginal"
        Me.RadioButtonOriginal.Size = New System.Drawing.Size(183, 17)
        Me.RadioButtonOriginal.TabIndex = 0
        Me.RadioButtonOriginal.Text = "Im Originalordner wiederherstellen"
        Me.RadioButtonOriginal.UseVisualStyleBackColor = True
        '
        'ButtonStartRestore
        '
        Me.ButtonStartRestore.Enabled = False
        Me.ButtonStartRestore.Location = New System.Drawing.Point(37, 435)
        Me.ButtonStartRestore.Name = "ButtonStartRestore"
        Me.ButtonStartRestore.Size = New System.Drawing.Size(160, 35)
        Me.ButtonStartRestore.TabIndex = 5
        Me.ButtonStartRestore.Text = "Wiederherstellen"
        Me.ButtonStartRestore.UseVisualStyleBackColor = True
        '
        'ButtonCloseRestore
        '
        Me.ButtonCloseRestore.Location = New System.Drawing.Point(606, 435)
        Me.ButtonCloseRestore.Name = "ButtonCloseRestore"
        Me.ButtonCloseRestore.Size = New System.Drawing.Size(100, 35)
        Me.ButtonCloseRestore.TabIndex = 6
        Me.ButtonCloseRestore.Text = "Schließen"
        Me.ButtonCloseRestore.UseVisualStyleBackColor = True
        '
        'FormRestore
        '
        Me.AutoScaleDimensions = New System.Drawing.SizeF(6.0!, 13.0!)
        Me.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font
        Me.BackColor = System.Drawing.SystemColors.ActiveCaption
        Me.ClientSize = New System.Drawing.Size(734, 481)
        Me.Controls.Add(Me.ButtonCloseRestore)
        Me.Controls.Add(Me.ButtonStartRestore)
        Me.Controls.Add(Me.GroupBoxRestoreTarget)
        Me.Controls.Add(Me.DataGridViewBackups)
        Me.Controls.Add(Me.ButtonLoadBackups)
        Me.Controls.Add(Me.ComboBoxProject)
        Me.Controls.Add(Me.LabelProject)
        Me.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedSingle
        Me.MaximizeBox = False
        Me.MinimizeBox = False
        Me.Name = "FormRestore"
        Me.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen
        Me.Text = "Automatic Backup Maker - Wiederherstellung"
        CType(Me.DataGridViewBackups, System.ComponentModel.ISupportInitialize).EndInit()
        Me.GroupBoxRestoreTarget.ResumeLayout(False)
        Me.GroupBoxRestoreTarget.PerformLayout()
        Me.ResumeLayout(False)
        Me.PerformLayout()

    End Sub

    Friend WithEvents LabelProject As Label
    Friend WithEvents ComboBoxProject As ComboBox
    Friend WithEvents ButtonLoadBackups As Button
    Friend WithEvents DataGridViewBackups As DataGridView
    Friend WithEvents ColumnBackupDate As DataGridViewTextBoxColumn
    Friend WithEvents ColumnBackupName As DataGridViewTextBoxColumn
    Friend WithEvents ColumnBackupSize As DataGridViewTextBoxColumn
    Friend WithEvents GroupBoxRestoreTarget As GroupBox
    Friend WithEvents RadioButtonCustom As RadioButton
    Friend WithEvents RadioButtonOriginal As RadioButton
    Friend WithEvents ButtonBrowseRestore As Button
    Friend WithEvents TextBoxRestorePath As TextBox
    Friend WithEvents ButtonStartRestore As Button
    Friend WithEvents ButtonCloseRestore As Button
End Class
