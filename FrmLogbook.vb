Imports System.IO
Imports System.Text

Public Class FrmLogbook
    Private prepared As Boolean = False
    Private refreshRunning As Integer = 0

    Public Sub PrepareForFirstDisplay(targetSize As Size)
        If prepared OrElse Me.IsDisposed Then Return
        Me.ClientSize = targetSize
        IndustrialTheme.ApplyLogbook(Me)
        Me.CreateControl()
        RichTextBoxLog.CreateControl()
        prepared = True
    End Sub

    Private Sub FrmLogbook_Load(sender As Object, e As EventArgs) Handles MyBase.Load
        PrepareForFirstDisplay(Me.ClientSize)
        RefreshLog()
    End Sub

    Public Sub RefreshLog()
        If Me.IsDisposed OrElse System.Threading.Interlocked.Exchange(refreshRunning, 1) <> 0 Then Return
        Dim logFolder As String = Path.Combine(Application.StartupPath, "Logs")
        System.Threading.Tasks.Task.Run(Function() BuildLogText(logFolder)).ContinueWith(
            Sub(task)
                If Me.IsDisposed OrElse Not Me.IsHandleCreated Then
                    System.Threading.Interlocked.Exchange(refreshRunning, 0)
                    Return
                End If
                Me.BeginInvoke(New MethodInvoker(Sub()
                    Try
                        If task.IsFaulted Then
                            RichTextBoxLog.Text = "Logdateien konnten nicht geladen werden: " & task.Exception.GetBaseException().Message
                        Else
                            RichTextBoxLog.SuspendLayout()
                            Try
                                RichTextBoxLog.Text = task.Result
                                RichTextBoxLog.SelectionStart = 0
                                RichTextBoxLog.SelectionLength = 0
                                RichTextBoxLog.ScrollToCaret()
                            Finally
                                RichTextBoxLog.ResumeLayout(False)
                            End Try
                        End If
                    Finally
                        System.Threading.Interlocked.Exchange(refreshRunning, 0)
                    End Try
                End Sub))
            End Sub)
    End Sub

    Private Shared Function BuildLogText(logFolder As String) As String
        If Not Directory.Exists(logFolder) Then Return "Keine Logdateien vorhanden."
        Dim files() As String = Directory.GetFiles(logFolder, "log_*.txt")
        Array.Sort(files, StringComparer.OrdinalIgnoreCase)
        Array.Reverse(files)
        Dim logText As New StringBuilder()
        For Each logFile As String In files
            logText.AppendLine("===== " & Path.GetFileName(logFile) & " =====")
            Dim entries() As String = File.ReadAllLines(logFile)
            Array.Reverse(entries)
            For Each entry As String In entries
                If Not String.IsNullOrWhiteSpace(entry) Then logText.AppendLine(entry)
            Next
            logText.AppendLine()
        Next
        Return logText.ToString()
    End Function

    Private Sub ButtonRefresh_Click(sender As Object, e As EventArgs) Handles ButtonRefresh.Click
        RefreshLog()
    End Sub

    Private Sub ButtonClose_Click(sender As Object, e As EventArgs) Handles ButtonClose.Click
        Me.DialogResult = DialogResult.Cancel
    End Sub
End Class
