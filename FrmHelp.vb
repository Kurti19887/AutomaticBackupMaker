Imports System.IO

Public Class FrmHelp

    Private prepared As Boolean = False

    Public Sub PrepareForFirstDisplay(targetSize As Size)
        If prepared OrElse Me.IsDisposed Then Return
        Me.ClientSize = targetSize
        IndustrialTheme.ApplyHelp(Me)
        Me.CreateControl()
        RichTextBoxHelp.CreateControl()
        prepared = True
    End Sub

    Private Sub FrmHelp_Load(sender As Object, e As EventArgs) Handles MyBase.Load
        Me.Text = "Automatic Backup Maker - Help"
        PrepareForFirstDisplay(Me.ClientSize)
        RefreshHelpContent()
    End Sub

    Public Sub RefreshHelpContent()
        If Me.IsDisposed Then Return
        Dim helpFile As String = Path.Combine(Application.StartupPath, "Help.txt")
        If File.Exists(helpFile) Then
            RichTextBoxHelp.Text = File.ReadAllText(helpFile)
        Else
            RichTextBoxHelp.Text = "Help.txt wurde nicht gefunden." & Environment.NewLine & Environment.NewLine & helpFile
        End If
        RichTextBoxHelp.SelectionStart = 0
        RichTextBoxHelp.SelectionLength = 0
        RichTextBoxHelp.HideSelection = True
    End Sub

    Private Sub ButtonClose_Click(sender As Object, e As EventArgs) Handles ButtonClose.Click
        Me.DialogResult = DialogResult.Cancel
    End Sub

End Class
