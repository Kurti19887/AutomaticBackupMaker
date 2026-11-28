<Global.Microsoft.VisualBasic.CompilerServices.DesignerGenerated()> _
Partial Class FrmLogbook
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
        RichTextBoxLog = New RichTextBox()
        ButtonRefresh = New Button()
        ButtonClose = New Button()
        SuspendLayout()
        ' 
        ' RichTextBoxLog
        ' 
        RichTextBoxLog.BackColor = SystemColors.MenuHighlight
        RichTextBoxLog.Location = New Point(3, 0)
        RichTextBoxLog.Name = "RichTextBoxLog"
        RichTextBoxLog.Size = New Size(1009, 290)
        RichTextBoxLog.TabIndex = 0
        RichTextBoxLog.Text = ""
        ' 
        ' ButtonRefresh
        ' 
        ButtonRefresh.Location = New Point(6, 291)
        ButtonRefresh.Name = "ButtonRefresh"
        ButtonRefresh.Size = New Size(75, 23)
        ButtonRefresh.TabIndex = 1
        ButtonRefresh.Text = "Refresh"
        ButtonRefresh.UseVisualStyleBackColor = True
        ' 
        ' ButtonClose
        ' 
        ButtonClose.Location = New Point(932, 292)
        ButtonClose.Name = "ButtonClose"
        ButtonClose.Size = New Size(75, 23)
        ButtonClose.TabIndex = 2
        ButtonClose.Text = "Close"
        ButtonClose.UseVisualStyleBackColor = True
        ' 
        ' FrmLogbook
        ' 
        AutoScaleDimensions = New SizeF(7F, 15F)
        AutoScaleMode = AutoScaleMode.Font
        ClientSize = New Size(1013, 317)
        ControlBox = False
        Controls.Add(ButtonClose)
        Controls.Add(ButtonRefresh)
        Controls.Add(RichTextBoxLog)
        Name = "FrmLogbook"
        Text = "Logbook"
        ResumeLayout(False)
    End Sub

    Friend WithEvents RichTextBoxLog As RichTextBox
    Friend WithEvents ButtonRefresh As Button
    Friend WithEvents ButtonClose As Button
End Class
