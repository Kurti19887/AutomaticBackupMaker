Imports System
Imports System.Collections.Generic
Imports System.Linq
Imports System.Net
Imports System.Text

Friend NotInheritable Class DailyMailLayout
    Private Const MaximumPlcDetailsPerBackup As Integer = 12
    Private Sub New()
    End Sub

    Public Shared Function Render(machineName As String,
                                  zipProjects As List(Of String), copyProjects As List(Of String), watchProjects As List(Of String),
                                  zipErrors As List(Of String), copyErrors As List(Of String), watchErrors As List(Of String),
                                  generatedAt As DateTime,
                                  Optional plcChanges As IReadOnlyList(Of PlcDailyMailEntry) = Nothing) As String
        Dim backupCount As Integer = zipProjects.Count + copyProjects.Count + watchProjects.Count
        Dim errorCount As Integer = zipErrors.Count + copyErrors.Count + watchErrors.Count
        Dim ok As Boolean = (errorCount = 0)
        Dim sb As New StringBuilder()
        sb.Append("<!DOCTYPE html><html><head><meta charset='utf-8'></head><body style='margin:0;padding:0;background:#f3f5f8;font-family:Segoe UI,Arial,sans-serif;color:#202c3a;'>")
        sb.Append("<table role='presentation' cellpadding='0' cellspacing='0' width='100%' style='background:#f3f5f8;'><tr><td align='center' style='padding:24px 12px;'>")
        sb.Append("<table role='presentation' cellpadding='0' cellspacing='0' width='720' style='width:100%;max-width:720px;background:white;border-collapse:collapse;border:1px solid #dce2ea;'>")
        sb.Append("<tr><td style='background:#1f2e43;padding:28px 30px;color:#ffffff;'>")
        sb.Append("<div style='font-size:12px;font-weight:bold;letter-spacing:2px;color:#c7d2df;'>BACKUPÜBERWACHUNG</div>")
        sb.Append("<div style='font-size:29px;font-weight:bold;padding:8px 0 6px;'>Täglicher Sicherungsbericht</div>")
        sb.Append("<div style='font-size:14px;color:#d7e1ec;'>Anlage / PC: ").Append(E(machineName)).Append(" &nbsp; | &nbsp; ").Append(E(generatedAt.ToString("dd.MM.yyyy · HH:mm"))).Append("</div></td></tr>")
        sb.Append("<tr><td style='padding:26px 30px;'>")
        If ok Then
            sb.Append("<div style='padding:13px 16px;border-left:4px solid #15803d;background:#f0fdf4;color:#166534;font-weight:bold;'>Sicherungen durchgeführt – keine Fehler registriert</div>")
        Else
            sb.Append("<div style='padding:13px 16px;border-left:4px solid #b91c1c;background:#fef2f2;color:#991b1b;font-weight:bold;'>Achtung: ").Append(errorCount).Append(" Fehlerereignis(se) registriert</div>")
        End If
        sb.Append("<div style='font-size:18px;font-weight:bold;padding:26px 0 12px;'>Tagesübersicht</div>")
        sb.Append("<table role='presentation' cellpadding='0' cellspacing='0' width='100%' style='width:100%;border-collapse:collapse;'><tr>")
        Metric(sb, "Sicherungen", backupCount.ToString(), "#1d4ed8")
        Metric(sb, "Fehler", errorCount.ToString(), If(ok, "#15803d", "#b91c1c"))
        sb.Append("</tr></table>")
        sb.Append("<div style='font-size:13px;color:#64748b;padding:10px 0 4px;'>Gezählte Sicherungsvorgänge und Fehlerereignisse seit dem letzten erfolgreichen Tagesbericht.</div>")
        sb.Append("<div style='font-size:18px;font-weight:bold;padding:24px 0 12px;'>Sicherungsarten</div>")
        sb.Append("<table role='presentation' cellpadding='0' cellspacing='0' width='100%' style='border-collapse:collapse;border:1px solid #e2e8f0;'>")
        TypeRow(sb, "ZIP", zipProjects.Count, zipErrors.Count)
        TypeRow(sb, "COPY", copyProjects.Count, copyErrors.Count)
        TypeRow(sb, "WATCH", watchProjects.Count, watchErrors.Count)
        sb.Append("</table>")
        sb.Append("<div style='font-size:18px;font-weight:bold;padding:25px 0 12px;'>Durchgeführte Sicherungen</div>")
        Section(sb, "ZIP-Backups", zipProjects, False)
        Section(sb, "COPY-Backups", copyProjects, False)
        Section(sb, "WATCH-Backups", watchProjects, False)
        PlcSection(sb, plcChanges)
        sb.Append("<div style='font-size:18px;font-weight:bold;padding:18px 0 12px;'>Fehlerübersicht</div>")
        Section(sb, "ZIP-Fehler", zipErrors, True)
        Section(sb, "COPY-Fehler", copyErrors, True)
        Section(sb, "WATCH-Fehler", watchErrors, True)
        sb.Append("<div style='margin-top:24px;padding:15px;background:#f1f5f9;border-left:4px solid #2563eb;font-size:13px;line-height:1.6;color:#475569;'>")
        sb.Append("Die vorhandenen Logdateien von heute und gestern sind, sofern verfügbar, als Anhang beigefügt. Bei Fehlern bitte die betreffenden Projekte und die Logeinträge prüfen.")
        sb.Append("</div></td></tr><tr><td style='background:#f8fafc;border-top:1px solid #e2e8f0;padding:17px 30px;color:#64748b;font-size:12px;'>")
        sb.Append("AUTOMATISCHER TAGESBERICHT &nbsp;·&nbsp; Backupüberwachung &nbsp;·&nbsp; Keine Antwort erforderlich")
        sb.Append("</td></tr></table></td></tr></table></body></html>")
        Return sb.ToString()
    End Function

    Private Shared Sub PlcSection(sb As StringBuilder, entries As IReadOnlyList(Of PlcDailyMailEntry))
        sb.Append("<div style='font-size:18px;font-weight:bold;padding:24px 0 12px;'>PLC Change Intelligence</div>")
        If entries Is Nothing OrElse entries.Count = 0 Then
            sb.Append("<div style='padding:12px 13px;background:#f8fafc;color:#64748b;font-size:13px;'>Keine PLC-Änderungen für diesen Bericht erfasst.</div>")
            Return
        End If

        For Each entry As PlcDailyMailEntry In entries.OrderBy(Function(item) item.ProjectName, StringComparer.OrdinalIgnoreCase).
                                                        ThenByDescending(Function(item) item.BackupTime)
            sb.Append("<table role='presentation' cellpadding='0' cellspacing='0' width='100%' style='border-collapse:collapse;margin-bottom:12px;border:1px solid #e2e8f0;'>")
            sb.Append("<tr><td style='padding:10px 13px;background:#eff6ff;color:#1f2e43;font-weight:bold;'>")
            sb.Append(E(entry.ProjectName)).Append(" &nbsp;|&nbsp; ").Append(E(entry.BackupTime.ToString("dd.MM.yyyy HH:mm:ss"))).Append("</td></tr>")
            sb.Append("<tr><td style='padding:10px 13px;color:#475569;font-size:13px;'>")
            If entry.IsBaseline Then
                sb.Append("Erste PLC-Sicherung als Referenz erfasst.</td></tr>")
            Else
                sb.Append("Dateien: ").Append(entry.ModifiedCount).Append(" geändert · ").Append(entry.AddedCount).
                    Append(" neu · ").Append(entry.DeletedCount).Append(" entfernt</td></tr>")
                For Each change As PlcReportChange In entry.Changes.Take(MaximumPlcDetailsPerBackup)
                    sb.Append("<tr><td style='padding:7px 13px;border-top:1px solid #edf0f4;font-size:13px;overflow-wrap:anywhere;'>")
                    sb.Append(E(PlcChangeLabel(change.Kind))).Append(" <strong>").Append(E(change.Name)).Append("</strong></td></tr>")
                Next
                If entry.Changes.Count > MaximumPlcDetailsPerBackup Then
                    sb.Append("<tr><td style='padding:8px 13px;color:#64748b;font-size:13px;'>Weitere Änderungen: ").
                        Append(entry.Changes.Count - MaximumPlcDetailsPerBackup).Append("</td></tr>")
                End If
            End If
            sb.Append("</table>")
        Next
    End Sub

    Private Shared Function PlcChangeLabel(kind As PlcReportChangeKind) As String
        Select Case kind
            Case PlcReportChangeKind.BlockAdded
                Return "Baustein hinzugefügt:"
            Case PlcReportChangeKind.BlockRemoved
                Return "Baustein entfernt:"
            Case PlcReportChangeKind.StructureAdded
                Return "Struktur hinzugefügt:"
            Case PlcReportChangeKind.StructureRemoved
                Return "Struktur entfernt:"
            Case PlcReportChangeKind.VariableAdded
                Return "Variable hinzugefügt:"
            Case PlcReportChangeKind.VariableRemoved
                Return "Variable entfernt:"
            Case PlcReportChangeKind.VariableTypeChanged
                Return "Variablentyp geändert:"
            Case PlcReportChangeKind.StructureChanged
                Return "Struktur geändert:"
            Case Else
                Return "Baustein geändert:"
        End Select
    End Function

    ' Separater Testbericht: verwendet nur die bestehenden Zaehler aus der Konfiguration.
    ' Weder ein Backup noch ein Zuruecksetzen der Zaehler wird ausgeloest.
    Public Shared Function RenderTest(machineName As String,
                                      zipCount As Integer, copyCount As Integer, watchCount As Integer,
                                      zipErrorCount As Integer, copyErrorCount As Integer, watchErrorCount As Integer,
                                      generatedAt As DateTime) As String
        Dim totalBackups As Integer = zipCount + copyCount + watchCount
        Dim totalErrors As Integer = zipErrorCount + copyErrorCount + watchErrorCount
        Dim sb As New StringBuilder()
        sb.Append("<!DOCTYPE html><html><head><meta charset='utf-8'></head><body style='margin:0;padding:0;background:#f3f5f8;font-family:Segoe UI,Arial,sans-serif;color:#202c3a;'>")
        sb.Append("<table role='presentation' cellpadding='0' cellspacing='0' width='100%' style='background:#f3f5f8;'><tr><td align='center' style='padding:24px 12px;'>")
        sb.Append("<table role='presentation' cellpadding='0' cellspacing='0' width='720' style='width:100%;max-width:720px;background:white;border-collapse:collapse;border:1px solid #dce2ea;'>")
        sb.Append("<tr><td style='background:#1f2e43;padding:28px 30px;color:#ffffff;'>")
        sb.Append("<div style='font-size:12px;font-weight:bold;letter-spacing:2px;color:#c7d2df;'>BACKUPÜBERWACHUNG</div>")
        sb.Append("<div style='font-size:29px;font-weight:bold;padding:8px 0 6px;'>Funktionsprüfung · Testmail</div>")
        sb.Append("<div style='font-size:14px;color:#d7e1ec;'>Anlage / PC: ").Append(E(machineName)).Append(" &nbsp; | &nbsp; ").Append(E(generatedAt.ToString("dd.MM.yyyy · HH:mm"))).Append("</div></td></tr>")
        sb.Append("<tr><td style='padding:26px 30px;'>")
        sb.Append("<div style='padding:13px 16px;border-left:4px solid #2563eb;background:#eff6ff;color:#1e40af;font-weight:bold;'>TESTMAIL – Keine Sicherung ausgelöst</div>")
        sb.Append("<p style='font-size:14px;line-height:1.6;color:#475569;'>Diese Nachricht prüft ausschließlich den Versand und das Layout des täglichen Sicherungsberichts. Die Werte zeigen den aktuellen Zählerstand der Anwendung und sind keine neu ausgeführten Backups.</p>")
        sb.Append("<div style='font-size:18px;font-weight:bold;padding:18px 0 12px;'>Aktuelle Übersicht</div>")
        sb.Append("<table role='presentation' cellpadding='0' cellspacing='0' width='100%' style='width:100%;border-collapse:collapse;'><tr>")
        Metric(sb, "Sicherungen", totalBackups.ToString(), "#1d4ed8")
        Metric(sb, "Fehler", totalErrors.ToString(), If(totalErrors = 0, "#15803d", "#b91c1c"))
        sb.Append("</tr></table>")
        sb.Append("<div style='font-size:18px;font-weight:bold;padding:24px 0 12px;'>Sicherungsarten</div>")
        sb.Append("<table role='presentation' cellpadding='0' cellspacing='0' width='100%' style='border-collapse:collapse;border:1px solid #e2e8f0;'>")
        TypeRow(sb, "ZIP", zipCount, zipErrorCount)
        TypeRow(sb, "COPY", copyCount, copyErrorCount)
        TypeRow(sb, "WATCH", watchCount, watchErrorCount)
        sb.Append("</table>")
        sb.Append("<div style='font-size:18px;font-weight:bold;padding:24px 0 12px;'>Fehlerübersicht</div>")
        If totalErrors = 0 Then
            sb.Append("<div style='padding:13px 16px;border-left:4px solid #15803d;background:#f0fdf4;color:#166534;font-weight:bold;'>Keine Fehler in den aktuellen Zählern registriert</div>")
        Else
            sb.Append("<div style='padding:13px 16px;border-left:4px solid #b91c1c;background:#fef2f2;color:#991b1b;font-weight:bold;'>")
            sb.Append(totalErrors).Append(" Fehler in den aktuellen Zählern registriert</div>")
        End If
        sb.Append("<div style='margin-top:24px;padding:15px;background:#f1f5f9;border-left:4px solid #2563eb;font-size:13px;line-height:1.6;color:#475569;'>")
        sb.Append("Dies ist nur eine Testmail. Die reguläre Daily-Mail enthält zusätzlich die tatsächlichen Projekt- und Fehlerlisten, sofern Ereignisse vorliegen.")
        sb.Append("</div></td></tr><tr><td style='background:#f8fafc;border-top:1px solid #e2e8f0;padding:17px 30px;color:#64748b;font-size:12px;'>")
        sb.Append("TESTMAIL &nbsp;·&nbsp; Backupüberwachung &nbsp;·&nbsp; Keine Antwort erforderlich")
        sb.Append("</td></tr></table></td></tr></table></body></html>")
        Return sb.ToString()
    End Function

    Private Shared Function E(value As String) As String
        Return WebUtility.HtmlEncode(If(value, String.Empty))
    End Function

    Private Shared Sub Metric(sb As StringBuilder, title As String, value As String, color As String)
        sb.Append("<td width='50%' style='padding:15px;border:1px solid #e2e8f0;background:#f8fafc;'>")
        sb.Append("<div style='font-size:13px;color:#64748b;'>").Append(E(title)).Append("</div>")
        sb.Append("<div style='font-size:32px;font-weight:bold;color:").Append(color).Append(";'>").Append(E(value)).Append("</div></td>")
    End Sub

    Private Shared Sub TypeRow(sb As StringBuilder, label As String, backups As Integer, errors As Integer)
        sb.Append("<tr><td style='padding:11px 13px;border-bottom:1px solid #e2e8f0;font-weight:bold;'>").Append(E(label)).Append("</td>")
        sb.Append("<td style='padding:11px 13px;border-bottom:1px solid #e2e8f0;color:#166534;'>").Append(backups).Append(" Sicherungen</td>")
        sb.Append("<td style='padding:11px 13px;border-bottom:1px solid #e2e8f0;color:").Append(If(errors > 0, "#b91c1c", "#64748b")).Append(";'>").Append(errors).Append(" Fehler</td></tr>")
    End Sub

    Private Shared Sub Section(sb As StringBuilder, heading As String, items As List(Of String), isError As Boolean)
        sb.Append("<table role='presentation' cellpadding='0' cellspacing='0' width='100%' style='border-collapse:collapse;margin-bottom:12px;border:1px solid #e2e8f0;'>")
        sb.Append("<tr><td style='padding:10px 13px;background:").Append(If(isError AndAlso items.Count > 0, "#fef2f2", "#f8fafc")).Append(";font-weight:bold;color:").Append(If(isError AndAlso items.Count > 0, "#991b1b", "#27364c")).Append(";'>")
        sb.Append(E(heading)).Append(" <span style='font-weight:normal;color:#64748b;'>(").Append(items.Count).Append(")</span></td></tr>")
        If items.Count = 0 Then
            sb.Append("<tr><td style='padding:12px 13px;color:#64748b;font-size:13px;'>").Append(If(isError, "Keine Fehler registriert", "Keine Sicherungen in diesem Zeitraum")).Append("</td></tr>")
        Else
            For Each item As String In items
                sb.Append("<tr><td style='padding:9px 13px;border-top:1px solid #edf0f4;font-size:13px;line-height:1.5;overflow-wrap:anywhere;word-break:break-word;'>")
                sb.Append(If(isError, "<span style='color:#b91c1c;font-weight:bold;'>!</span> &nbsp;", "<span style='color:#15803d;font-weight:bold;'>&#10003;</span> &nbsp;"))
                sb.Append(E(item)).Append("</td></tr>")
            Next
        End If
        sb.Append("</table>")
    End Sub
End Class

Friend NotInheritable Class PlcDailyMailEntry
    Public ReadOnly Property ProjectName As String
    Public ReadOnly Property BackupTime As DateTime
    Public ReadOnly Property IsBaseline As Boolean
    Public ReadOnly Property ModifiedCount As Integer
    Public ReadOnly Property AddedCount As Integer
    Public ReadOnly Property DeletedCount As Integer
    Public ReadOnly Property Changes As IReadOnlyList(Of PlcReportChange)

    Private Sub New(comparison As PlcChangeComparison)
        ProjectName = comparison.ProjectName
        BackupTime = comparison.CurrentSnapshot.CreatedAt
        IsBaseline = comparison.IsBaseline
        ModifiedCount = comparison.ModifiedCount
        AddedCount = comparison.AddedCount
        DeletedCount = comparison.DeletedCount
        Changes = comparison.Changes.Where(Function(change) change.ReportChanges IsNot Nothing).
            SelectMany(Function(change) change.ReportChanges).
            GroupBy(Function(change) CInt(change.Kind).ToString() & "|" & change.Name, StringComparer.OrdinalIgnoreCase).
            Select(Function(group) group.First()).
            OrderBy(Function(change) change.Kind).
            ThenBy(Function(change) change.Name, StringComparer.OrdinalIgnoreCase).ToList()
    End Sub

    Public Shared Function Capture(comparison As PlcChangeComparison) As PlcDailyMailEntry
        If comparison Is Nothing OrElse comparison.CurrentSnapshot Is Nothing OrElse
           (Not comparison.IsBaseline AndAlso comparison.Changes.Count = 0) Then Return Nothing
        Return New PlcDailyMailEntry(comparison)
    End Function
End Class
