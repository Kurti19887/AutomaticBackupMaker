Imports System
Imports System.Globalization
Imports System.IO

Friend NotInheritable Class DailyMailSchedule
    Private lastSentDate As DateTime = DateTime.MinValue
    Private lastSentUtc As DateTime = DateTime.MinValue
    Private lastEmptySlot As DateTime = DateTime.MinValue
    Private retryAfterUtc As DateTime = DateTime.MinValue

    Public Sub LoadCheckpoint(checkpointPath As String)
        If Not File.Exists(checkpointPath) Then Return
        Dim saved As DateTime
        If DateTime.TryParseExact(File.ReadAllText(checkpointPath).Trim(), "O", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, saved) AndAlso
           saved.Kind = DateTimeKind.Utc AndAlso saved <= DateTime.UtcNow Then
            lastSentUtc = saved
            lastSentDate = saved.ToLocalTime().Date
        End If
    End Sub

    Public Shared Sub SaveCheckpoint(checkpointPath As String, reportEnd As DateTime)
        Dim temporary As String = checkpointPath & "." & Guid.NewGuid().ToString("N") & ".tmp"
        Try
            File.WriteAllText(temporary, reportEnd.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture))
            If File.Exists(checkpointPath) Then
                File.Replace(temporary, checkpointPath, Nothing)
            Else
                File.Move(temporary, checkpointPath)
            End If
        Finally
            If File.Exists(temporary) Then File.Delete(temporary)
        End Try
    End Sub

    Public Function PeriodStartUtc(reportEnd As DateTime) As DateTime
        Dim endUtc As DateTime = reportEnd.ToUniversalTime()
        If lastSentUtc = DateTime.MinValue OrElse lastSentUtc > endUtc Then Return endUtc.AddHours(-24)
        Return lastSentUtc
    End Function

    Private Shared Function ScheduledSlot(now As DateTime, configuredTime As String) As DateTime
        Dim mailTime As TimeSpan
        If Not TimeSpan.TryParseExact(If(configuredTime, String.Empty).Trim(), "hh\:mm", CultureInfo.InvariantCulture, mailTime) Then
            mailTime = TimeSpan.FromHours(6)
        End If
        Return now.Date.Add(mailTime)
    End Function

    Public Function IsDue(now As DateTime, configuredTime As String) As Boolean
        Return lastSentDate <> now.Date AndAlso now >= ScheduledSlot(now, configuredTime) AndAlso now.ToUniversalTime() >= retryAfterUtc
    End Function

    Public Sub CheckDue(now As DateTime, configuredTime As String, hasEvents As Boolean,
                        send As Func(Of Boolean), logWaiting As Action(Of String))
        If Not IsDue(now, configuredTime) Then Return

        If Not hasEvents Then
            Dim slot As DateTime = ScheduledSlot(now, configuredTime)
            If lastEmptySlot <> slot Then
                lastEmptySlot = slot
                logWaiting("Daily mail due at " & slot.ToString("HH:mm", CultureInfo.InvariantCulture) &
                           ": Waiting for a backup or error to report.")
            End If
            Return
        End If

        Dim nowUtc As DateTime = now.ToUniversalTime()
        retryAfterUtc = nowUtc.AddMinutes(5)
        If send() Then
            lastSentDate = now.Date
            lastSentUtc = nowUtc
        End If
    End Sub
End Class
