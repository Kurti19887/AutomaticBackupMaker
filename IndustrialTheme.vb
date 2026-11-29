Imports System.Drawing
Imports System.Windows.Forms
Imports System.Reflection
Imports System.IO

' WinForms .NET Framework 4.7.2 - einheitliches Industrial-Design ohne Aenderung der Fachlogik.
Public NotInheritable Class IndustrialTheme
    Private Sub New()
    End Sub

    Private Shared cachedLogoPath As String = String.Empty
    Private Shared cachedLogoWriteTime As DateTime = DateTime.MinValue
    Private Shared cachedLogoImage As Image = Nothing
    Private Shared ReadOnly doubleBufferedProperty As PropertyInfo =
        GetType(Control).GetProperty("DoubleBuffered", BindingFlags.Instance Or BindingFlags.NonPublic)

    Public Shared ReadOnly Navy As Color = Color.FromArgb(20, 43, 69)       ' #142B45
    Public Shared ReadOnly Blue As Color = Color.FromArgb(32, 61, 91)       ' #203D5B
    Public Shared ReadOnly BlueHover As Color = Color.FromArgb(43, 78, 113)
    Public Shared ReadOnly Canvas As Color = Color.FromArgb(234, 240, 245)  ' #EAF0F5
    Public Shared ReadOnly Paper As Color = Color.White
    Public Shared ReadOnly Ink As Color = Color.FromArgb(29, 48, 68)
    Public Shared ReadOnly Muted As Color = Color.FromArgb(103, 120, 139)
    Public Shared ReadOnly Border As Color = Color.FromArgb(214, 224, 233)
    Public Shared ReadOnly Success As Color = Color.FromArgb(35, 139, 91)
    Public Shared ReadOnly Danger As Color = Color.FromArgb(185, 55, 55)
    Public Shared ReadOnly Warning As Color = Color.FromArgb(190, 126, 35)

    Private Shared Sub BaseForm(f As Form, Optional styleChildControls As Boolean = True)
        f.Font = New Font("Segoe UI", 9.0F, FontStyle.Regular)
        f.BackColor = Canvas
        f.ForeColor = Ink
        f.StartPosition = FormStartPosition.CenterParent
        f.AutoScaleMode = AutoScaleMode.Font
        EnableDoubleBuffering(f)
        If styleChildControls Then StyleChildren(f)
    End Sub

    Public Shared Sub EnableDoubleBuffering(control As Control)
        If control Is Nothing Then Return
        Try
            If doubleBufferedProperty IsNot Nothing AndAlso doubleBufferedProperty.CanWrite Then
                doubleBufferedProperty.SetValue(control, True, Nothing)
            End If
        Catch
            ' Double buffering is an optimization only; a restricted runtime must still work.
        End Try
    End Sub

    Private Shared Sub StyleChildren(parent As Control)
        EnableDoubleBuffering(parent)
        For Each c As Control In parent.Controls
            EnableDoubleBuffering(c)
            If TypeOf c Is Button Then
                Dim b As Button = DirectCast(c, Button)
                b.FlatStyle = FlatStyle.Flat
                b.FlatAppearance.BorderSize = 1
                b.FlatAppearance.BorderColor = Border
                b.BackColor = Paper
                b.ForeColor = Ink
                b.Font = New Font("Segoe UI", 9.0F, FontStyle.Bold)
                b.Cursor = Cursors.Hand
                b.UseVisualStyleBackColor = False
            ElseIf TypeOf c Is DataGridView Then
                Dim g As DataGridView = DirectCast(c, DataGridView)
                g.BackgroundColor = Paper
                g.BorderStyle = BorderStyle.None
                g.GridColor = Border
                g.EnableHeadersVisualStyles = False
                g.ColumnHeadersDefaultCellStyle.BackColor = Navy
                g.ColumnHeadersDefaultCellStyle.ForeColor = Paper
                g.ColumnHeadersDefaultCellStyle.Font = New Font("Segoe UI", 9.0F, FontStyle.Bold)
                g.DefaultCellStyle.BackColor = Paper
                g.DefaultCellStyle.ForeColor = Ink
                g.DefaultCellStyle.SelectionBackColor = Color.FromArgb(214, 229, 243)
                g.DefaultCellStyle.SelectionForeColor = Navy
                g.ColumnHeadersDefaultCellStyle.SelectionBackColor = Navy
                g.ColumnHeadersDefaultCellStyle.SelectionForeColor = Paper
                g.RowHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249)
                g.RowHeadersDefaultCellStyle.SelectionBackColor = Color.FromArgb(214, 229, 243)
                g.RowHeadersDefaultCellStyle.SelectionForeColor = Navy
                g.RowsDefaultCellStyle.SelectionBackColor = Color.FromArgb(214, 229, 243)
                g.RowsDefaultCellStyle.SelectionForeColor = Navy
                g.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(246, 249, 252)
                g.RowTemplate.Height = 30
                g.ColumnHeadersHeight = 36
                g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing
            ElseIf TypeOf c Is RichTextBox Then
                Dim r As RichTextBox = DirectCast(c, RichTextBox)
                r.BackColor = Paper
                r.ForeColor = Ink
                r.BorderStyle = BorderStyle.FixedSingle
                r.Font = New Font("Segoe UI", 9.0F)
            ElseIf TypeOf c Is TabControl Then
                Dim t As TabControl = DirectCast(c, TabControl)
                t.Font = New Font("Segoe UI", 9.0F, FontStyle.Bold)
            ElseIf TypeOf c Is TabPage Then
                c.BackColor = Canvas
            ElseIf TypeOf c Is GroupBox Then
                c.ForeColor = Blue
                c.Font = New Font("Segoe UI", 9.0F, FontStyle.Bold)
            ElseIf TypeOf c Is TextBox OrElse TypeOf c Is ComboBox OrElse TypeOf c Is NumericUpDown Then
                c.BackColor = Paper
                c.ForeColor = Ink
            ElseIf TypeOf c Is Label Then
                Select Case c.Name
                    Case "DashboardTitle", "SecondaryHeaderTitle"
                        c.ForeColor = Color.White
                    Case "DashboardSubtitle", "SecondaryHeaderSubtitle"
                        c.ForeColor = Color.FromArgb(190, 207, 224)
                    Case "SecondaryPageTitle"
                        c.ForeColor = Color.White
                    Case "DashboardSectionTitle"
                        c.ForeColor = Navy
                    Case "DashboardFooter", "DashboardCardTitle", "DashboardCardDescription"
                        c.ForeColor = Muted
                    Case "DashboardCardValue"
                        c.ForeColor = Navy
                    Case Else
                        c.ForeColor = Ink
                End Select
            End If
            If c.HasChildren Then StyleChildren(c)
        Next
    End Sub

    Friend Shared Function CreateLanguageButton(code As String, languageName As String, english As Boolean, onSelect As Action(Of String)) As Button
        Dim flag As Bitmap = CreateLanguageFlag(english)
        Dim button As New Button With {
            .Name = "ButtonLanguage" & code,
            .Text = code,
            .AccessibleName = languageName,
            .Image = flag,
            .TextImageRelation = TextImageRelation.ImageBeforeText,
            .FlatStyle = FlatStyle.Flat,
            .Font = New Font("Segoe UI", 8.0F, FontStyle.Bold),
            .Cursor = Cursors.Hand,
            .UseVisualStyleBackColor = False
        }
        AddHandler button.Click, Sub() onSelect(code)
        AddHandler button.Disposed, Sub() flag.Dispose()
        Return button
    End Function

    Private Shared Function CreateLanguageFlag(english As Boolean) As Bitmap
        Dim flag As New Bitmap(24, 15)
        Using drawing As Graphics = Graphics.FromImage(flag)
            If english Then
                drawing.Clear(Color.FromArgb(1, 33, 105))
                Using outline As New Pen(Color.White, 4), stripe As New Pen(Color.FromArgb(200, 16, 46), 2)
                    drawing.DrawLine(outline, 0, 0, 24, 15)
                    drawing.DrawLine(outline, 0, 15, 24, 0)
                    drawing.DrawLine(stripe, 0, 1, 24, 16)
                    drawing.DrawLine(stripe, 0, 16, 24, 1)
                End Using
                drawing.FillRectangle(Brushes.White, 8, 0, 8, 15)
                drawing.FillRectangle(Brushes.White, 0, 4, 24, 7)
                Using red As New SolidBrush(Color.FromArgb(200, 16, 46))
                    drawing.FillRectangle(red, 10, 0, 4, 15)
                    drawing.FillRectangle(red, 0, 6, 24, 3)
                End Using
            Else
                drawing.FillRectangle(Brushes.Black, 0, 0, 24, 5)
                Using red As New SolidBrush(Color.FromArgb(221, 0, 0)), gold As New SolidBrush(Color.FromArgb(255, 206, 0))
                    drawing.FillRectangle(red, 0, 5, 24, 5)
                    drawing.FillRectangle(gold, 0, 10, 24, 5)
                End Using
            End If
        End Using
        Return flag
    End Function

    Friend Shared Sub StyleLanguageButton(button As Button, active As Boolean, english As Boolean)
        button.BackColor = If(active, Color.White, Blue)
        button.ForeColor = If(active, Navy, Color.White)
        button.FlatAppearance.BorderColor = If(active, Color.White, Muted)
        button.FlatAppearance.MouseOverBackColor = If(active, Canvas, BlueHover)
        button.AccessibleDescription = If(active, If(english, "Active language", "Aktive Sprache"), String.Empty)
    End Sub

    Friend Shared Sub Primary(b As Button)
        b.BackColor = Blue
        b.ForeColor = Paper
        b.FlatStyle = FlatStyle.Flat
        b.FlatAppearance.BorderSize = 1
        b.FlatAppearance.BorderColor = Blue
        b.FlatAppearance.MouseOverBackColor = BlueHover
        b.FlatAppearance.MouseDownBackColor = Navy
        b.Font = New Font("Segoe UI", 9.0F, FontStyle.Bold)
        b.Cursor = Cursors.Hand
        b.UseVisualStyleBackColor = False
    End Sub

    Public Shared Sub ApplySecondaryShell(f As Form, pageTitle As String, backAction As System.Action, Optional styleChildControls As Boolean = True)
        ' Sekundaermasken werden nur einmal gestylt. Die Konfiguration verwendet
        ' ihr eigenes, tab-spezifisches Styling und kann den allgemeinen Durchlauf ueberspringen.
        BaseForm(f, False)
        Dim existingHeader As Control = f.Controls("SecondaryHeader")
        Dim existingNavigation As Control = f.Controls("SecondaryNavigation")
        If existingHeader IsNot Nothing AndAlso existingNavigation IsNot Nothing Then
            Dim existingSize As Size = If(f.Owner IsNot Nothing, f.Owner.ClientSize, f.ClientSize)
            If existingSize.Width >= 836 AndAlso existingSize.Height >= 450 AndAlso f.ClientSize <> existingSize Then
                f.ClientSize = existingSize
            End If
            Return
        End If
        f.SuspendLayout()
        Try
            f.FormBorderStyle = FormBorderStyle.None
            f.ControlBox = False
            f.HelpButton = False
            f.MaximizeBox = False
            f.MinimizeBox = False
            f.ShowInTaskbar = False
            f.AutoSize = False
            f.MaximumSize = Size.Empty
            f.MinimumSize = New Size(836, 450)
            ' Die aufrufende Hauptmaske setzt vor ShowDialog bereits ihre exakte
            ' Fenster-/Clientgroesse. Diese Groesse fuer einen echten Maskenwechsel
            ' uebernehmen; Owner-Groesse nur als Rueckfall verwenden.
            Dim targetSize As Size = f.ClientSize
            If f.Owner IsNot Nothing Then
                targetSize = f.Owner.ClientSize
            End If
            If targetSize.Width < 836 OrElse targetSize.Height < 450 Then
                targetSize = New Size(Math.Max(836, targetSize.Width), Math.Max(450, targetSize.Height))
            End If
            f.ClientSize = targetSize
            f.StartPosition = If(f.Owner IsNot Nothing, FormStartPosition.CenterParent, FormStartPosition.Manual)
            f.Text = "Automatic Backup Maker - " & pageTitle

            Dim header As New Panel With {
                .Name = "SecondaryHeader",
                .BackColor = Navy,
                .Location = New Point(0, 0),
                .Size = New Size(targetSize.Width, 116),
                .Anchor = AnchorStyles.Top Or AnchorStyles.Left Or AnchorStyles.Right
            }
            Dim navigation As New Panel With {
                .Name = "SecondaryNavigation",
                .BackColor = Navy,
                .Location = New Point(14, 128),
                .Size = New Size(targetSize.Width - 28, 58),
                .Anchor = AnchorStyles.Top Or AnchorStyles.Left Or AnchorStyles.Right
            }

            Dim logoPath As String = System.IO.Path.Combine(Application.StartupPath, "Resources\Unbenannt.png")
            If System.IO.File.Exists(logoPath) Then
                Try
                    Dim logo As New PictureBox With {
                        .Name = "SecondaryMubeaLogo",
                        .Location = New Point(18, 17),
                        .Size = New Size(210, 82),
                        .SizeMode = PictureBoxSizeMode.Zoom,
                        .BackColor = Color.White
                    }
                    logo.Image = GetCachedLogo(logoPath)
                    logo.BorderStyle = BorderStyle.FixedSingle
                    header.Controls.Add(logo)
                Catch
                    ' Das Logo ist optional; die Maske bleibt auch ohne Bild nutzbar.
                End Try
            End If

            Dim title As New Label With {
                .Name = "SecondaryHeaderTitle",
                .Text = "AUTOMATIC BACKUP MAKER",
                .Font = New Font("Segoe UI", 20.0F, FontStyle.Bold),
                .ForeColor = Color.White,
                .BackColor = Color.Transparent,
                .Location = New Point(250, 25),
                .Size = New Size(Math.Max(300, targetSize.Width - 500), 38),
                .TextAlign = ContentAlignment.MiddleLeft
            }
            Dim subtitle As New Label With {
                .Name = "SecondaryHeaderSubtitle",
                .Text = pageTitle.ToUpperInvariant() & "  |  BACKUP MANAGEMENT SYSTEM",
                .Font = New Font("Segoe UI", 8.5F, FontStyle.Bold),
                .ForeColor = Color.FromArgb(190, 207, 224),
                .BackColor = Color.Transparent,
                .Location = New Point(252, 64),
                .Size = New Size(Math.Max(300, targetSize.Width - 500), 22),
                .TextAlign = ContentAlignment.MiddleLeft
            }
            header.Controls.Add(title)
            header.Controls.Add(subtitle)

            Dim pageLabel As New Label With {
                .Name = "SecondaryPageTitle",
                .Text = pageTitle.ToUpperInvariant(),
                .Font = New Font("Segoe UI", 10.0F, FontStyle.Bold),
                .ForeColor = Color.White,
                .BackColor = Color.Transparent,
                .Location = New Point(20, 0),
                .Size = New Size(Math.Max(250, targetSize.Width - 240), 58),
                .TextAlign = ContentAlignment.MiddleLeft
            }
            Dim backButton As New Button With {
                .Name = "SecondaryBackButton",
                .Text = "BACK TO OVERVIEW",
                .Location = New Point(targetSize.Width - 206, 8),
                .Size = New Size(184, 42),
                .Anchor = AnchorStyles.Top Or AnchorStyles.Right,
                .TabStop = False
            }
            AddHandler backButton.Click, Sub(sender As Object, e As EventArgs)
                                             If backAction IsNot Nothing Then
                                                 backAction.Invoke()
                                             Else
                                                 f.Close()
                                             End If
                                         End Sub
            navigation.Controls.Add(pageLabel)
            navigation.Controls.Add(backButton)

            f.Controls.Add(header)
            f.Controls.Add(navigation)
            header.SendToBack()
            navigation.SendToBack()
            If styleChildControls Then StyleChildren(f)
            Primary(backButton)
            backButton.BringToFront()
        Finally
            f.ResumeLayout(True)
        End Try
    End Sub

    Private Shared Function GetCachedLogo(filePath As String) As Image
        Dim writeTime As DateTime = File.GetLastWriteTimeUtc(filePath)
        If cachedLogoImage Is Nothing OrElse
           Not String.Equals(cachedLogoPath, filePath, StringComparison.OrdinalIgnoreCase) OrElse
           cachedLogoWriteTime <> writeTime Then
            ' Vorherige Bildinstanzen nicht freigeben: Bereits geoeffnete, gecachte Masken
            ' koennen das bisherige Bild noch referenzieren.
            cachedLogoImage = CropLogoWhitespace(filePath)
            cachedLogoPath = filePath
            cachedLogoWriteTime = writeTime
        End If
        Return cachedLogoImage
    End Function

    Private Shared Function CropLogoWhitespace(filePath As String) As Image
        Using source As New Bitmap(filePath)
            Dim left As Integer = source.Width
            Dim top As Integer = source.Height
            Dim right As Integer = -1
            Dim bottom As Integer = -1
            Dim stepSize As Integer = Math.Max(1, Math.Min(source.Width, source.Height) \ 700)

            For y As Integer = 0 To source.Height - 1 Step stepSize
                For x As Integer = 0 To source.Width - 1 Step stepSize
                    Dim pixel As Color = source.GetPixel(x, y)
                    If pixel.A > 30 AndAlso (pixel.R < 225 OrElse pixel.G < 225 OrElse pixel.B < 225) Then
                        left = Math.Min(left, x)
                        right = Math.Max(right, x)
                        top = Math.Min(top, y)
                        bottom = Math.Max(bottom, y)
                    End If
                Next
            Next

            If right < left OrElse bottom < top Then Return New Bitmap(source)

            Dim padding As Integer = Math.Max(3, CInt(Math.Max(right - left, bottom - top) * 0.07))
            Dim cropLeft As Integer = Math.Max(0, left - padding)
            Dim cropTop As Integer = Math.Max(0, top - padding)
            Dim cropRight As Integer = Math.Min(source.Width - 1, right + padding)
            Dim cropBottom As Integer = Math.Min(source.Height - 1, bottom + padding)
            Dim cropRectangle As New Rectangle(cropLeft, cropTop, cropRight - cropLeft + 1, cropBottom - cropTop + 1)
            Return source.Clone(cropRectangle, source.PixelFormat)
        End Using
    End Function

    Public Shared Sub ApplyMain(f As Form1)
        BaseForm(f)
        f.FormBorderStyle = FormBorderStyle.None
        f.ControlBox = False
        f.HelpButton = False
        f.BackgroundImage = Nothing
        f.ClientSize = New Size(1040, 450)
        f.MinimumSize = New Size(836, 450)
        f.BackColor = Canvas
        f.Button1.Text = "Minimize"
        Dim navButtons As Button() = {f.ButtonHelp, f.ButtonLogbook, f.ButtonBackupFolder,
                                      f.ButtonRestore, f.Button2, f.Button1}
        For Each b As Button In navButtons
            Primary(b)
            b.Height = 42
            b.Font = New Font("Segoe UI", 9.0F, FontStyle.Bold)
        Next
        Primary(f.Button3)
        f.Button4.BackColor = Danger
        f.Button4.ForeColor = Paper
        f.Button4.FlatAppearance.BorderColor = Danger
        f.Button4.FlatAppearance.MouseOverBackColor = Color.FromArgb(153, 43, 43)
        f.Button5.BackColor = Success
        f.Button5.ForeColor = Paper
        f.Button5.FlatAppearance.BorderColor = Success
        f.ButtonOKDelete.BackColor = Warning
        f.ButtonOKDelete.ForeColor = Paper
        f.ButtonOKDelete.FlatAppearance.BorderColor = Warning
        f.LabelInfoBar.BackColor = Navy
        f.LabelInfoBar.ForeColor = Color.FromArgb(214, 226, 238)
        f.LabelInfoBar.Padding = New Padding(4, 2, 4, 2)
        f.TextBoxPassword.BackColor = Paper
        f.TextBoxPassword.ForeColor = Ink
        f.TextBoxPassword.BorderStyle = BorderStyle.FixedSingle
        f.LabelTime.BackColor = Blue
        f.LabelTime.ForeColor = Color.White
        f.LabelTime.BorderStyle = BorderStyle.FixedSingle
        f.LabelTime.Font = New Font("Segoe UI", 8.0F, FontStyle.Bold)
        f.LabelTime.Padding = New Padding(3, 0, 3, 0)
        f.LabelTime.TextAlign = ContentAlignment.MiddleCenter
        f.LabelTime.Visible = Not String.IsNullOrWhiteSpace(f.LabelTime.Text)
        f.MinimizeBox = False
        f.ControlBox = False
    End Sub

    Public Shared Sub ApplyConfiguration(f As Configuration)
        ApplySecondaryShell(f, "CONFIGURATION", Sub() f.DialogResult = DialogResult.Cancel, False)
        f.ButtonSaveSettings.BackColor = Success
        f.ButtonSaveSettings.ForeColor = Paper
        f.ButtonSaveSettings.FlatAppearance.BorderColor = Success
        f.ButtonSaveSettings.FlatAppearance.MouseOverBackColor = Color.FromArgb(27, 112, 73)
        Primary(f.ButtonCheckUpdate)
    End Sub

    Public Shared Sub ApplyRestore(f As FormRestore)
        ApplySecondaryShell(f, "RESTORE", Sub() f.DialogResult = DialogResult.Cancel)
        Dim w As Integer = f.ClientSize.Width
        Dim h As Integer = f.ClientSize.Height
        f.LabelProject.SetBounds(24, 202, 260, 22)
        f.ComboBoxProject.SetBounds(24, 224, 420, 26)
        f.ButtonLoadBackups.SetBounds(460, 222, 180, 30)
        f.DataGridViewBackups.SetBounds(24, 258, w - 48, 78)
        f.GroupBoxRestoreTarget.SetBounds(24, 342, w - 48, 66)
        f.RadioButtonOriginal.SetBounds(10, 18, 235, 22)
        f.RadioButtonCustom.SetBounds(255, 18, 290, 22)
        f.TextBoxRestorePath.SetBounds(10, 42, Math.Max(200, f.GroupBoxRestoreTarget.Width - 155), 22)
        f.ButtonBrowseRestore.SetBounds(f.GroupBoxRestoreTarget.Width - 135, 40, 122, 25)
        f.ButtonStartRestore.SetBounds(24, h - 38, 190, 30)
        f.ButtonCloseRestore.Visible = False
        Primary(f.ButtonStartRestore)
    End Sub

    Public Shared Sub ApplyHelp(f As FrmHelp)
        ApplySecondaryShell(f, "HELP", Sub() f.DialogResult = DialogResult.Cancel)
        Dim w As Integer = f.ClientSize.Width
        Dim h As Integer = f.ClientSize.Height
        f.RichTextBoxHelp.SetBounds(24, 202, w - 48, h - 258)
        f.RichTextBoxHelp.Anchor = AnchorStyles.Top Or AnchorStyles.Bottom Or AnchorStyles.Left Or AnchorStyles.Right
        f.ButtonClose.Visible = False
    End Sub

    Public Shared Sub ApplyLogbook(f As FrmLogbook)
        ApplySecondaryShell(f, "LOGBOOK", Sub() f.DialogResult = DialogResult.Cancel)
        Dim w As Integer = f.ClientSize.Width
        Dim h As Integer = f.ClientSize.Height
        f.RichTextBoxLog.SetBounds(24, 202, w - 48, h - 258)
        f.RichTextBoxLog.Anchor = AnchorStyles.Top Or AnchorStyles.Bottom Or AnchorStyles.Left Or AnchorStyles.Right
        f.ButtonRefresh.SetBounds(24, h - 40, 132, 30)
        f.ButtonRefresh.Anchor = AnchorStyles.Bottom Or AnchorStyles.Left
        f.ButtonClose.Visible = False
        Primary(f.ButtonRefresh)
    End Sub
End Class
