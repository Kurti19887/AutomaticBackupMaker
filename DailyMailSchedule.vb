Imports System
Imports System.Globalization

Friend NotInheritable Class DailyMailSchedule
    Private lastSentDate As DateTime = DateTime.MinValue
    Private lastEmptySlot As DateTime = DateTime.MinValue
    Private retryAfterUtc As DateTime = DateTime.MinValue

    Public Sub CheckDue(now As DateTime, configuredTime As String, hasEvents As Boolean,
                        send As Func(Of Boolean), logWaiting As Action(Of String))
        If lastSentDate = now.Date Then Return

        Dim mailTime As TimeSpan
        If Not TimeSpan.TryParseExact(If(configuredTime, String.Empty).Trim(), "hh\:mm", CultureInfo.InvariantCulture, mailTime) Then
            mailTime = TimeSpan.FromHours(6)
        End If
        Dim slot As DateTime = now.Date.Add(mailTime)
        If now < slot Then Return

        If Not hasEvents Then
            If lastEmptySlot <> slot Then
                lastEmptySlot = slot
                logWaiting("Daily mail due at " & slot.ToString("HH:mm", CultureInfo.InvariantCulture) &
                           ": Waiting for a backup or error to report.")
            End If
            Return
        End If

        Dim nowUtc As DateTime = now.ToUniversalTime()
        If nowUtc < retryAfterUtc Then Return
        retryAfterUtc = nowUtc.AddMinutes(5)
        If send() Then lastSentDate = now.Date
    End Sub
End Class
