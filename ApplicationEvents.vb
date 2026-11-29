Imports Microsoft.VisualBasic.ApplicationServices

Namespace My

    Partial Friend Class MyApplication

        Private Sub MyApplication_StartupNextInstance(
            sender As Object,
            e As StartupNextInstanceEventArgs
        ) Handles Me.StartupNextInstance

            Dim frm As Form1 = TryCast(Me.MainForm, Form1)

            If frm Is Nothing Then Exit Sub

            ' Show the already running application, which starts transparent in the tray.
            frm.Opacity = 1
            frm.ShowInTaskbar = False
            frm.Show()
            frm.WindowState = FormWindowState.Normal

            frm.BringToFront()
            frm.Activate()

            e.BringToForeground = True

        End Sub

    End Class

End Namespace