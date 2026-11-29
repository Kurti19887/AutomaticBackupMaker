Imports System.Drawing
Imports System.Windows.Forms

<Global.Microsoft.VisualBasic.CompilerServices.DesignerGenerated()>
Partial Public Class FrmPlcChangeIntelligence
    Inherits Form

    Private lblProject As Label
    Private cmbProject As ComboBox
    Private lblPrevious As Label
    Private cmbPrevious As ComboBox
    Private lblCurrent As Label
    Private cmbCurrent As ComboBox
    Private btnCompare As Button
    Private btnRefresh As Button
    Private btnHistory As Button
    Private lblStatus As Label
    Private gridChanges As DataGridView
    Private lblDetails As Label
    Private btnShow As Button
    Private txtDetails As RichTextBox

    <Global.System.Diagnostics.DebuggerStepThrough()>
    Private Sub InitializeComponent()
        Me.SuspendLayout()

        Me.lblProject = New Label()
        Me.lblProject.Text = "PLC-PROJEKT"
        Me.lblProject.Location = New Point(22, 204)
        Me.lblProject.Size = New Size(190, 20)
        Me.lblProject.Font = New Font("Segoe UI", 8.5F, FontStyle.Bold)

        Me.cmbProject = New ComboBox()
        Me.cmbProject.Name = "ComboProject"
        Me.cmbProject.DropDownStyle = ComboBoxStyle.DropDownList
        Me.cmbProject.Location = New Point(22, 226)
        Me.cmbProject.Size = New Size(245, 30)
        Me.cmbProject.Anchor = AnchorStyles.Top Or AnchorStyles.Left

        Me.lblPrevious = New Label()
        Me.lblPrevious.Text = "VORHERIGE SICHERUNG"
        Me.lblPrevious.Location = New Point(282, 204)
        Me.lblPrevious.Size = New Size(245, 20)
        Me.lblPrevious.Font = New Font("Segoe UI", 8.5F, FontStyle.Bold)

        Me.cmbPrevious = New ComboBox()
        Me.cmbPrevious.Name = "ComboPrevious"
        Me.cmbPrevious.DropDownStyle = ComboBoxStyle.DropDownList
        Me.cmbPrevious.Location = New Point(282, 226)
        Me.cmbPrevious.Size = New Size(280, 30)
        Me.cmbPrevious.Anchor = AnchorStyles.Top Or AnchorStyles.Left

        Me.lblCurrent = New Label()
        Me.lblCurrent.Text = "AKTUELLE / ZU VERGLEICHENDE SICHERUNG"
        Me.lblCurrent.Location = New Point(578, 204)
        Me.lblCurrent.Size = New Size(310, 20)
        Me.lblCurrent.Font = New Font("Segoe UI", 8.5F, FontStyle.Bold)

        Me.cmbCurrent = New ComboBox()
        Me.cmbCurrent.Name = "ComboCurrent"
        Me.cmbCurrent.DropDownStyle = ComboBoxStyle.DropDownList
        Me.cmbCurrent.Location = New Point(578, 226)
        Me.cmbCurrent.Size = New Size(310, 30)
        Me.cmbCurrent.Anchor = AnchorStyles.Top Or AnchorStyles.Left Or AnchorStyles.Right

        Me.btnCompare = New Button()
        Me.btnCompare.Name = "ButtonCompare"
        Me.btnCompare.Text = "VERGLEICH STARTEN"
        Me.btnCompare.Location = New Point(904, 224)
        Me.btnCompare.Size = New Size(190, 34)
        Me.btnCompare.Anchor = AnchorStyles.Top Or AnchorStyles.Right

        Me.btnRefresh = New Button()
        Me.btnRefresh.Name = "ButtonRefresh"
        Me.btnRefresh.Text = "AKTUALISIEREN"
        Me.btnRefresh.Location = New Point(22, 268)
        Me.btnRefresh.Size = New Size(132, 30)

        Me.btnHistory = New Button()
        Me.btnHistory.Name = "ButtonHistory"
        Me.btnHistory.Text = "ÄNDERUNGSHISTORIE"
        Me.btnHistory.Location = New Point(916, 268)
        Me.btnHistory.Size = New Size(178, 30)
        Me.btnHistory.Anchor = AnchorStyles.Top Or AnchorStyles.Right
        Me.btnHistory.Enabled = False

        Me.lblStatus = New Label()
        Me.lblStatus.Name = "LabelStatus"
        Me.lblStatus.Text = "Lade Sicherungshistorie ..."
        Me.lblStatus.Location = New Point(170, 269)
        Me.lblStatus.Size = New Size(730, 28)
        Me.lblStatus.Anchor = AnchorStyles.Top Or AnchorStyles.Left Or AnchorStyles.Right
        Me.lblStatus.Font = New Font("Segoe UI", 9.0F, FontStyle.Bold)
        Me.lblStatus.TextAlign = ContentAlignment.MiddleLeft

        Me.gridChanges = New DataGridView()
        Me.gridChanges.Name = "GridChanges"
        Me.gridChanges.Location = New Point(22, 310)
        Me.gridChanges.Size = New Size(1072, 270)
        Me.gridChanges.Anchor = AnchorStyles.Top Or AnchorStyles.Bottom Or AnchorStyles.Left Or AnchorStyles.Right
        Me.gridChanges.AllowUserToAddRows = False
        Me.gridChanges.AllowUserToDeleteRows = False
        Me.gridChanges.AllowUserToResizeRows = False
        Me.gridChanges.ReadOnly = True
        Me.gridChanges.MultiSelect = False
        Me.gridChanges.SelectionMode = DataGridViewSelectionMode.FullRowSelect
        Me.gridChanges.RowHeadersVisible = False
        Me.gridChanges.AutoGenerateColumns = False
        Me.gridChanges.BackgroundColor = Color.White
        Me.gridChanges.BorderStyle = BorderStyle.FixedSingle
        Me.gridChanges.EnableHeadersVisualStyles = False

        Me.lblDetails = New Label()
        Me.lblDetails.Text = "DETAILS / VARIABLEN- UND CODEVERGLEICH"
        Me.lblDetails.Location = New Point(22, 592)
        Me.lblDetails.Size = New Size(500, 20)
        Me.lblDetails.Font = New Font("Segoe UI", 8.5F, FontStyle.Bold)
        Me.lblDetails.Anchor = AnchorStyles.Bottom Or AnchorStyles.Left

        Me.btnShow = New Button()
        Me.btnShow.Name = "ButtonShow"
        Me.btnShow.Text = "SHOW"
        Me.btnShow.AccessibleName = "Bausteinstände anzeigen"
        Me.btnShow.Location = New Point(990, 583)
        Me.btnShow.Size = New Size(104, 28)
        Me.btnShow.Anchor = AnchorStyles.Bottom Or AnchorStyles.Right
        Me.btnShow.Enabled = False

        Me.txtDetails = New RichTextBox()
        Me.txtDetails.Name = "TextDetails"
        Me.txtDetails.Location = New Point(22, 614)
        Me.txtDetails.Size = New Size(1072, 124)
        Me.txtDetails.Anchor = AnchorStyles.Bottom Or AnchorStyles.Left Or AnchorStyles.Right
        Me.txtDetails.ReadOnly = True
        Me.txtDetails.BorderStyle = BorderStyle.FixedSingle
        Me.txtDetails.BackColor = Color.White
        Me.txtDetails.Font = New Font("Consolas", 8.5F, FontStyle.Regular)
        Me.txtDetails.WordWrap = False
        Me.txtDetails.ScrollBars = RichTextBoxScrollBars.Both
        Me.txtDetails.DetectUrls = False


        Me.ClientSize = New Size(1120, 760)
        Me.StartPosition = FormStartPosition.CenterScreen
        Me.ShowInTaskbar = False
        Me.FormBorderStyle = FormBorderStyle.None
        Me.Name = "FrmPlcChangeIntelligence"
        Me.Text = "PLC Change Intelligence"
        Me.Controls.Add(lblProject)
        Me.Controls.Add(cmbProject)
        Me.Controls.Add(lblPrevious)
        Me.Controls.Add(cmbPrevious)
        Me.Controls.Add(lblCurrent)
        Me.Controls.Add(cmbCurrent)
        Me.Controls.Add(btnCompare)
        Me.Controls.Add(btnRefresh)
        Me.Controls.Add(btnHistory)
        Me.Controls.Add(lblStatus)
        Me.Controls.Add(gridChanges)
        Me.Controls.Add(lblDetails)
        Me.Controls.Add(btnShow)
        Me.Controls.Add(txtDetails)
        Me.ResumeLayout(False)
    End Sub
End Class
