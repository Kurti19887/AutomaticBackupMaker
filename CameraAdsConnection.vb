Imports System
Imports System.IO
Imports System.Reflection
Imports System.Collections.Generic
Imports System.Text

' TwinCAT-2 ADS Verbindungstest ohne harte DLL-Referenz: Die Beckhoff
' TwinCAT.Ads.dll wird erst auf dem Zielrechner geladen. Keine SPS-Schreibzugriffe.
Friend NotInheritable Class CameraAdsConnection
    Private Sub New()
    End Sub

    Public Shared Function TestConnection(amsNetId As String, port As Integer, symbols As String()) As String
        If String.IsNullOrWhiteSpace(amsNetId) Then Return "Bitte AMS Net ID der Ziel-SPS eintragen."
        Dim parts As String() = amsNetId.Split("."c)
        If parts.Length <> 6 Then Return "Ungültige AMS Net ID: Erwartet werden sechs Zahlen (z. B. 5.23.40.10.1.1)."
        For Each part As String In parts
            Dim n As Integer
            If Not Integer.TryParse(part, n) OrElse n < 0 OrElse n > 255 Then Return "Ungültige AMS Net ID: Jede Zahl muss zwischen 0 und 255 liegen."
        Next
        If port < 1 OrElse port > 65535 Then Return "Ungültiger ADS-Port."

        Dim sb As New StringBuilder()
        sb.AppendLine("Ziel: " & amsNetId & ":" & port.ToString())
        Dim client As Object = Nothing
        Try
            Dim adsType As Type = FindAdsClientType()
            If adsType Is Nothing Then
                Return "TwinCAT ADS .NET-Bibliothek nicht gefunden." & vbCrLf &
                       "Benötigt: TwinCAT.Ads.dll (TwinCAT 2 ADS .NET API)." & vbCrLf &
                       "Bitte TwinCAT ADS .NET installieren bzw. DLL neben die EXE kopieren."
            End If
            client = Activator.CreateInstance(adsType)
            adsType.GetMethod("Connect", New Type() {GetType(String), GetType(Integer)}).Invoke(client, New Object() {amsNetId, port})
            sb.AppendLine("ADS-Verbindung: OK")

            Dim readOk As Integer = 0
            Dim errors As Integer = 0
            For i As Integer = 0 To 2
                Dim sym As String = If(i < symbols.Length, symbols(i), "")
                If String.IsNullOrWhiteSpace(sym) Then
                    sb.AppendLine("Variable " & (i + 1).ToString() & ": nicht eingetragen")
                    errors += 1
                    Continue For
                End If
                Dim handle As Integer = 0
                Try
                    handle = CInt(adsType.GetMethod("CreateVariableHandle", New Type() {GetType(String)}).Invoke(client, New Object() {sym}))
                    Dim value As Object
                    If i < 2 Then
                        Dim reader As MethodInfo = adsType.GetMethod("ReadAny", New Type() {GetType(Integer), GetType(Type)})
                        value = reader.Invoke(client, New Object() {handle, GetType(Boolean)})
                        If Not TypeOf value Is Boolean Then Throw New InvalidOperationException("Datentyp ist nicht BOOL")
                    Else
                        Dim reader As MethodInfo = adsType.GetMethod("ReadAny", New Type() {GetType(Integer), GetType(Type), GetType(Integer())})
                        If reader Is Nothing Then Throw New MissingMethodException("ReadAny für STRING[256] nicht vorhanden (ADS .NET-Bibliothek prüfen).")
                        value = reader.Invoke(client, New Object() {handle, GetType(String), New Integer() {256}})
                    End If
                    Dim label As String = If(i = 0, "Federlage", If(i = 1, "Zwangsverkettung", "Federident"))
                    sb.AppendLine(label & ": " & Convert.ToString(value))
                    readOk += 1
                Catch ex As Exception
                    errors += 1
                    sb.AppendLine("Variable " & (i + 1).ToString() & " FEHLER: " & GetRootMessage(ex))
                    sb.AppendLine("  Symbol: " & sym)
                Finally
                    If handle <> 0 Then
                        Try
                            adsType.GetMethod("DeleteVariableHandle", New Type() {GetType(Integer)}).Invoke(client, New Object() {handle})
                        Catch
                        End Try
                    End If
                End Try
            Next
            sb.AppendLine("Ergebnis: " & readOk.ToString() & "/3 Variablen gelesen" & If(errors = 0, " (OK)", " (Fehler prüfen)"))
        Catch ex As Exception
            sb.AppendLine("ADS-Verbindung FEHLER: " & GetRootMessage(ex))
            sb.AppendLine("Route, AMS Net ID, Runtime-Port und SPS-RUN prüfen.")
        Finally
            If client IsNot Nothing Then
                Try
                    CType(client, IDisposable).Dispose()
                Catch
                End Try
            End If
        End Try
        Return sb.ToString()
    End Function

    ' Echte Istwerte fuer den Hintergrundmonitor. Fehler werden bewusst nicht in FALSE umgewandelt.
    Public Shared Function ReadSnapshot(amsNetId As String, port As Integer, symbols As String()) As CameraSnapshot
        If String.IsNullOrWhiteSpace(amsNetId) OrElse symbols Is Nothing OrElse symbols.Length < 3 Then
            Throw New InvalidOperationException("ADS-Konfiguration unvollstaendig.")
        End If
        Dim adsType As Type = FindAdsClientType()
        If adsType Is Nothing Then Throw New InvalidOperationException("TwinCAT.Ads.dll nicht gefunden.")
        Dim client As Object = Nothing
        Try
            client = Activator.CreateInstance(adsType)
            adsType.GetMethod("Connect", New Type() {GetType(String), GetType(Integer)}).Invoke(client, New Object() {amsNetId, port})
            Dim values(2) As Object
            For i As Integer = 0 To 2
                If String.IsNullOrWhiteSpace(symbols(i)) Then Throw New InvalidOperationException("ADS-Symbol " & (i + 1).ToString() & " fehlt.")
                Dim handle As Integer = 0
                Try
                    handle = CInt(adsType.GetMethod("CreateVariableHandle", New Type() {GetType(String)}).Invoke(client, New Object() {symbols(i)}))
                    If i < 2 Then
                        values(i) = adsType.GetMethod("ReadAny", New Type() {GetType(Integer), GetType(Type)}).Invoke(client, New Object() {handle, GetType(Boolean)})
                    Else
                        values(i) = adsType.GetMethod("ReadAny", New Type() {GetType(Integer), GetType(Type), GetType(Integer())}).Invoke(client, New Object() {handle, GetType(String), New Integer() {256}})
                    End If
                Finally
                    If handle <> 0 Then
                        Try
                            adsType.GetMethod("DeleteVariableHandle", New Type() {GetType(Integer)}).Invoke(client, New Object() {handle})
                        Catch
                        End Try
                    End If
                End Try
            Next
            Return New CameraSnapshot With {
                .Federlage = CBool(values(0)),
                .ZwangsverkettungAus = CBool(values(1)),
                .Federident = If(TryCast(values(2), String), String.Empty).Trim(ChrW(0)).Trim()
            }
        Catch ex As Exception
            Throw New InvalidOperationException("ADS-Lesen: " & GetRootMessage(ex), ex)
        Finally
            If client IsNot Nothing Then
                Try
                    CType(client, IDisposable).Dispose()
                Catch
                End Try
            End If
        End Try
    End Function

    Private Shared Function FindAdsClientType() As Type
        For Each candidate As String In New String() {"TwinCAT.Ads", "TwinCAT.Ads, Version=2.0.0.0, Culture=neutral, PublicKeyToken=180016cd49e5e8c3"}
            Try
                Dim asm As Assembly = Assembly.Load(candidate)
                Dim t As Type = asm.GetType("TwinCAT.Ads.TcAdsClient", False)
                If t IsNot Nothing Then Return t
            Catch
            End Try
        Next
        Dim candidates As New List(Of String) From {
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "TwinCAT.Ads.dll"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "TwinCAT\Ads Api\.NET\TwinCAT.Ads.dll"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "TwinCAT\Ads Api\.NET\TwinCAT.Ads.dll")
        }
        For Each dllPath As String In candidates
            If System.IO.File.Exists(dllPath) Then
                Try
                    Dim t As Type = Assembly.LoadFrom(dllPath).GetType("TwinCAT.Ads.TcAdsClient", False)
                    If t IsNot Nothing Then Return t
                Catch
                End Try
            End If
        Next
        Return Nothing
    End Function

    Private Shared Function GetRootMessage(ex As Exception) As String
        While TypeOf ex Is TargetInvocationException AndAlso ex.InnerException IsNot Nothing
            ex = ex.InnerException
        End While
        Return ex.Message
    End Function
End Class

Friend Class CameraSnapshot
    Public Property Federlage As Boolean
    Public Property ZwangsverkettungAus As Boolean
    Public Property Federident As String
End Class
