Attribute VB_Name = "modMCReporting"
' Authors: Bent, with Claude Opus 5.5 (Anthropic)
'
' MCReporting - the thin VBA layer. All logic lives in the MCReporting add-in (.xll),
' called through Application.Run. See docs\MCReporting-design.md.
'
' Hard rule: no MC data is ever saved in this workbook. Every cell filled from the database or
' the INI file is either in the table tblAlbums or in a named range starting with "data_".
' ClearData empties exactly those before each save; FillData refills them after.
Option Explicit

Private Const ADDIN_NAME As String = "MCReporting"
Private Const ERROR_PREFIX As String = "Error: "
Private Const SHEET_ALBUMS As String = "Albums"
Private Const SHEET_SUMMARY As String = "Summary"
Private Const SHEET_START As String = "Start"
Private Const CHART_MEDIA As String = "chtMedia"
Private Const TABLE_ALBUMS As String = "tblAlbums"
Private Const HEADING_1 As String = "JRiver MediaCenter Music and Video Collection"
Private Const HEADER_ROW As Long = 4
Private Const SUMMARY_FIRST_ROW As Long = 5 ' Below the Media/Albums heading in HEADER_ROW

Private m_AddInLoaded As Boolean
Private m_Step As String ' What FillData/ClearData was doing; added to their error messages
Private m_SortColumn As Long ' Column last sorted by double-clicking its heading, and in which order
Private m_SortAscending As Boolean


' Called from Workbook_Open. Returns False if the workbook must close.
Public Function StartUp() As Boolean
    Dim msg As String

    If Not LoadAddIn() Then Exit Function

    msg = Application.Run("MCR_CheckSettings")
    If Len(msg) > 0 Then
        MsgBox msg, IIf(Left$(msg, Len(ERROR_PREFIX)) = ERROR_PREFIX, vbCritical, vbInformation), ADDIN_NAME
        Exit Function
    End If

    EnsureLayout
    FillData
    ThisWorkbook.Worksheets(SHEET_START).Activate
    StartUp = True
End Function


' The Refresh Data buttons on Start and Albums: Media Center -> database -> sheets.
Public Sub RefreshData()
    Dim msg As String, origin As Object

    If Not LoadAddIn() Then Exit Sub

    Set origin = ActiveSheet ' The sheet whose button was clicked

    Application.Cursor = xlWait
    Application.StatusBar = "Reading JRiver Media Center..."
    On Error GoTo Finally
    msg = Application.Run("MCR_RefreshData")
    FillData
Finally:
    Application.StatusBar = False
    Application.Cursor = xlDefault
    If Err.Number <> 0 Then msg = ERROR_PREFIX & Err.Description
    origin.Activate ' Stay where the button was clicked; every sheet's status line shows the result
    MsgBox msg, IIf(Left$(msg, Len(ERROR_PREFIX)) = ERROR_PREFIX, vbCritical, vbInformation), ADDIN_NAME
End Sub


' The Print Complete button: Start, Albums and Summary in their tab order, as one print job.
Public Sub PrintComplete()
    PrintReport False
End Sub


' The Print Pretty button: the same without the Issues column and the red marking.
Public Sub PrintPretty()
    PrintReport True
End Sub


' Shows the classic Print Preview of the three sheets, grouped so the page numbers run on across them.
' It waits until the preview closes, which the File > Print page does not, so a pretty print can hide
' Issues and the red marking and always put them back, also on cancel or error.
Private Sub PrintReport(ByVal pretty As Boolean)
    Dim lo As ListObject, ws As Worksheet, sheetNames() As String, n As Long
    Dim errNumber As Long, errDescription As String

    Set lo = ThisWorkbook.Worksheets(SHEET_ALBUMS).ListObjects(TABLE_ALBUMS)
    For Each ws In ThisWorkbook.Worksheets
        Select Case ws.Name
            Case SHEET_START, SHEET_ALBUMS, SHEET_SUMMARY
                ReDim Preserve sheetNames(n)
                sheetNames(n) = ws.Name
                n = n + 1
        End Select
    Next ws

    On Error GoTo Finally
    If pretty Then
        m_Step = "hiding the Issues column"
        SetProtection False
        lo.ListColumns("Issues").Range.EntireColumn.Hidden = True
        If Not lo.DataBodyRange Is Nothing Then lo.DataBodyRange.FormatConditions.Delete
    End If
    m_Step = "printing"
    ThisWorkbook.Worksheets(sheetNames).Select
    ActiveWindow.SelectedSheets.PrintPreview
Finally:
    ' Saved first, since On Error Resume Next clears it
    errNumber = Err.Number: errDescription = Err.Description
    On Error Resume Next
    ' Albums is put back while it is the active sheet, then Start is shown: changing Albums behind
    ' Start made Excel draw Albums' button on Start and leave out Start's own buttons
    Application.ScreenUpdating = False
    ThisWorkbook.Worksheets(SHEET_ALBUMS).Select ' Also ungroups the sheets
    If pretty Then
        SetProtection False
        lo.ListColumns("Issues").Range.EntireColumn.Hidden = False
        AddRedMarking lo
        SetProtection True
    End If
    ThisWorkbook.Worksheets(SHEET_START).Select
    Application.ScreenUpdating = True
    On Error GoTo 0
    If errNumber <> 0 Then MsgBox ERROR_PREFIX & errDescription & vbNewLine & vbNewLine & "(While " & m_Step & ".)", vbCritical, ADDIN_NAME
End Sub


' Database and INI file -> sheets. Leaves the workbook marked as unchanged.
Public Sub FillData()
    Dim ws As Worksheet, lo As ListObject, data As Variant, refreshed As String, rows As Long
    Dim owner As String, status As String, prefix As Variant, filters As Collection, unused As String

    If Not LayoutExists() Then Exit Sub ' Not started yet, e.g. saved right after importing this module
    If Not LoadAddIn() Then Exit Sub
    Set ws = ThisWorkbook.Worksheets(SHEET_ALBUMS)
    Set lo = ws.ListObjects(TABLE_ALBUMS)

    Application.ScreenUpdating = False
    On Error GoTo Finally
    m_Step = "unprotecting the sheets": SetProtection False
    ' Lifted until the new rows are written: Excel writes only the visible rows of a filtered table
    m_Step = "lifting the filter": Set filters = LiftFilters(lo)
    EmptyData

    m_Step = "filling the owner's name"
    owner = CStr(Application.Run("MCR_GetOwnerName"))

    m_Step = "reading the albums from the add-in"
    data = Application.Run("MCR_GetAlbums")
    If IsArray(data) Then
        rows = UBound(data, 1) - LBound(data, 1) + 1
        m_Step = "resizing the table to " & rows & " rows"
        lo.Resize lo.HeaderRowRange.Resize(rows + 1)
        ' All columns as text, so a title such as "3/4" or "=1" is never turned into a date or formula. Year too:
        ' it can be a range such as "1965-1978", and four-digit years sort correctly as text.
        m_Step = "formatting the table"
        lo.DataBodyRange.NumberFormat = "@"
        m_Step = "writing the albums"
        lo.DataBodyRange.Value = data
        m_Step = "adding the red marking": AddRedMarking lo
        refreshed = CStr(Application.Run("MCR_GetRefreshed"))
        status = "Data from Media Center, read " & refreshed
        If CStr(Application.Run("MCR_GetColumnSourcesChanged")) = "1" Then
            status = status & vbLf & "Media or Borrowed settings changed since then. Click Refresh Data."
        End If
    ElseIf Left$(CStr(data), Len(ERROR_PREFIX)) = ERROR_PREFIX Then
        status = CStr(data)
    Else
        status = "No data yet. Click Refresh Data."
    End If
    m_Step = "re-applying the filter": RestoreFilters lo, filters

    ' Media and Borrowed are shown only if the last refresh had a source for them
    m_Step = "showing the optional columns"
    unused = CStr(Application.Run("MCR_GetUnusedColumns"))
    If Left$(unused, Len(ERROR_PREFIX)) = ERROR_PREFIX Then unused = ""
    ShowOptionalColumns lo, unused

    ' The same heading on every sheet; only Albums gets the sorting hint as a second line
    m_Step = "filling the headings"
    For Each prefix In Array("", SHEET_START, SHEET_SUMMARY)
        SetDataName "data_" & prefix & "OwnerName", owner
        SetDataName "data_" & prefix & "Status", status
        FormatStatusRow "data_" & prefix & "Status"
    Next prefix
    If IsArray(data) Then SetDataName "data_Status", status & vbLf & "Double-click a heading to sort."

    m_Step = "filling the Summary sheet"
    FillSummary Not IsListed(unused, "Media")
    ThisWorkbook.Saved = True
Finally:
    ReraiseAfterProtect
    Application.ScreenUpdating = True
End Sub


' Empties the table and every data_* cell, so nothing from MC reaches the file. Called before each save.
Public Sub ClearData()
    If Not LayoutExists() Then Exit Sub ' Nothing to empty before the first start

    On Error GoTo Finally
    m_Step = "unprotecting the sheets": SetProtection False
    EmptyData
Finally:
    ReraiseAfterProtect
End Sub


' Protects the sheets again, then re-raises the pending error, if any. The error is saved first,
' because SetProtection's own On Error statements clear it.
Private Sub ReraiseAfterProtect()
    Dim errNumber As Long, errSource As String, errDescription As String

    errNumber = Err.Number: errSource = Err.Source: errDescription = Err.Description
    SetProtection True
    If errNumber <> 0 Then
        Application.ScreenUpdating = True
        Err.Raise errNumber, errSource, errDescription & vbNewLine & vbNewLine & "(While " & m_Step & ".)"
    End If
End Sub


' The emptying itself. The caller unprotects the sheets first and protects them again after.
Private Sub EmptyData()
    Dim lo As ListObject, nm As Name, rng As Range, cell As Range, filters As Collection

    Set lo = ThisWorkbook.Worksheets(SHEET_ALBUMS).ListObjects(TABLE_ALBUMS)
    ' With a filter active, Excel deletes only the visible rows, and the hidden ones would be
    ' saved with the file. The criteria go back on the empty table, so they survive a save.
    m_Step = "lifting the filter": Set filters = LiftFilters(lo)
    m_Step = "emptying the table (sheet protected: " & lo.Parent.ProtectContents & ")"
    ' Entire sheet rows: with filter buttons on, Excel can delete nothing less, and asks "Delete
    ' entire sheet row?" if told to delete only the table's cells. The rows below the header
    ' belong to the table, so nothing may be placed beside it.
    If Not lo.DataBodyRange Is Nothing Then lo.DataBodyRange.EntireRow.Delete
    m_Step = "re-applying the filter": RestoreFilters lo, filters
    m_Step = "emptying the data_ cells"

    For Each nm In ThisWorkbook.Names
        If LCase$(Left$(nm.Name, 5)) = "data_" Then
            Set rng = Nothing
            On Error Resume Next
            Set rng = nm.RefersToRange
            On Error GoTo 0
            If Not rng Is Nothing Then
                ' Cell by cell, so a data_ cell the user has merged with its neighbours is emptied too
                For Each cell In rng.Cells
                    If Not cell.MergeCells Then
                        cell.ClearContents
                    ElseIf cell.Address = cell.MergeArea.Cells(1, 1).Address Then
                        cell.MergeArea.ClearContents
                    End If
                Next cell
            End If
        End If
    Next nm
End Sub


' Rows with consistency problems are red. Re-added on every fill, since emptying the table removes it,
' and after a pretty print, which takes it off.
Private Sub AddRedMarking(ByVal lo As ListObject)
    If lo.DataBodyRange Is Nothing Then Exit Sub

    With lo.DataBodyRange
        .FormatConditions.Delete
        With .FormatConditions.Add(Type:=xlExpression, Formula1:="=$F" & .Row & "<>""""")
            .Interior.Color = RGB(255, 199, 206)
            .Font.Color = RGB(156, 0, 6)
        End With
    End With
End Sub


' Saves the criteria of every filtered column and shows all rows. Excel deletes and writes only the
' visible rows of a filtered range, so the table is emptied and filled with the filter lifted.
' Each item is Array(field, Criteria1, Operator, Criteria2); Criteria1 is Empty if it cannot be saved.
Private Function LiftFilters(ByVal lo As ListObject) As Collection
    Dim saved As New Collection, i As Long, f As Excel.Filter, crit1 As Variant, crit2 As Variant

    Set LiftFilters = saved
    If lo.AutoFilter Is Nothing Then Exit Function

    For i = 1 To lo.AutoFilter.Filters.Count
        Set f = lo.AutoFilter.Filters(i)
        If f.On Then
            crit1 = Empty: crit2 = Empty
            On Error Resume Next ' An icon criterion is an object that cannot be kept; crit1 stays Empty
            If (f.Operator = xlFilterCellColor) Or (f.Operator = xlFilterFontColor) Then
                crit1 = f.Criteria1.Color
            Else
                crit1 = f.Criteria1
            End If
            If (f.Operator = xlAnd) Or (f.Operator = xlOr) Then crit2 = f.Criteria2
            On Error GoTo 0
            saved.Add Array(i, crit1, f.Operator, crit2)
        End If
    Next i

    If lo.AutoFilter.FilterMode Then lo.AutoFilter.ShowAllData
End Function


' Puts back the criteria saved by LiftFilters. A criterion Excel does not take back leaves its column unfiltered.
Private Sub RestoreFilters(ByVal lo As ListObject, ByVal saved As Collection)
    Dim s As Variant

    If saved Is Nothing Then Exit Sub

    For Each s In saved
        If Not IsEmpty(s(1)) Then
            On Error Resume Next
            Select Case s(2)
                Case 0: lo.Range.AutoFilter Field:=s(0), Criteria1:=s(1)
                Case xlAnd, xlOr: lo.Range.AutoFilter Field:=s(0), Criteria1:=s(1), Operator:=s(2), Criteria2:=s(3)
                Case Else: lo.Range.AutoFilter Field:=s(0), Criteria1:=s(1), Operator:=s(2)
            End Select
            On Error GoTo 0
        End If
    Next s
End Sub


' Protects or unprotects both sheets. Every write goes between SetProtection False and SetProtection True.
Private Sub SetProtection(locked As Boolean)
    Dim sheetName As Variant, ws As Worksheet

    For Each sheetName In Array(SHEET_START, SHEET_ALBUMS, SHEET_SUMMARY)
        Set ws = Nothing
        On Error Resume Next
        Set ws = ThisWorkbook.Worksheets(sheetName)
        On Error GoTo 0
        If Not ws Is Nothing Then
            If locked Then ProtectSheet ws Else ws.Unprotect
        End If
    Next sheetName
End Sub


' Hides the optional columns the last refresh had no source for, and shows the others. A filter on a
' column about to be hidden is removed first, or rows would be missing for a reason nobody can see.
Private Sub ShowOptionalColumns(ByVal lo As ListObject, ByVal unused As String)
    Dim heading As Variant, col As ListColumn, hide As Boolean

    For Each heading In Array("Media", "Borrowed")
        Set col = lo.ListColumns(heading)
        hide = IsListed(unused, CStr(heading))
        If hide And Not lo.AutoFilter Is Nothing Then
            If lo.AutoFilter.Filters(col.Index).On Then lo.Range.AutoFilter Field:=col.Index
        End If
        col.Range.EntireColumn.Hidden = hide
    Next heading
End Sub


' True if item is in the comma-separated list, ignoring case.
Private Function IsListed(ByVal list As String, ByVal item As String) As Boolean
    IsListed = InStr(1, "," & list & ",", "," & item & ",", vbTextCompare) > 0
End Function


' Media names come from the data, so only media that have albums are listed (the same goes for
' the Media filter of the table). The counts cover the whole collection, whatever the filter shows.
' Without the Media column only the total is shown, and FillChart hides the chart.
Private Sub FillSummary(ByVal mediaUsed As Boolean)
    Dim ws As Worksheet, media As Object, data As Variant, i As Long, r As Long, key As Variant, oldTotal As Long

    Set ws = ThisWorkbook.Worksheets(SHEET_SUMMARY)
    Set media = CreateObject("Scripting.Dictionary")

    With ThisWorkbook.Worksheets(SHEET_ALBUMS).ListObjects(TABLE_ALBUMS)
        If mediaUsed And Not .DataBodyRange Is Nothing Then
            data = .ListColumns("Media").DataBodyRange.Value
            If IsArray(data) Then
                For i = LBound(data, 1) To UBound(data, 1)
                    media(CStr(data(i, 1))) = True
                Next i
            Else
                media(CStr(data)) = True
            End If
        End If
    End With

    ' No "Media" heading above a column that holds only Total
    ws.Cells(HEADER_ROW, 1).Value = IIf(mediaUsed, "Media", "")

    ' The Total row comes right below the media; its look moves with it before anything is written
    oldTotal = SummaryTotalRow()
    MoveTotalFormat ws, oldTotal, SUMMARY_FIRST_ROW + media.Count

    r = SUMMARY_FIRST_ROW
    For Each key In SortedKeys(media)
        ws.Cells(r, 1).Value = key
        ws.Cells(r, 2).Formula = "=COUNTIF(" & TABLE_ALBUMS & "[Media],A" & r & ")"
        r = r + 1
    Next key
    ws.Cells(r, 1).Value = "Total"
    ws.Cells(r, 2).Formula = "=COUNTA(" & TABLE_ALBUMS & "[Artist])"
    If oldTotal = 0 Then ws.Range(ws.Cells(r, 1), ws.Cells(r, 2)).Font.Bold = True ' First fill: a default look

    ThisWorkbook.Names.Add Name:="data_Summary", RefersTo:="='" & SHEET_SUMMARY & "'!$A$" & SUMMARY_FIRST_ROW & ":$B$" & r

    m_Step = "drawing the chart"
    FillChart ws, SUMMARY_FIRST_ROW, r - 1
End Sub


' The row the last fill put Total in: the last row of data_Summary, or 0 before the first fill.
Private Function SummaryTotalRow() As Long
    Dim rng As Range

    On Error Resume Next
    Set rng = ThisWorkbook.Names("data_Summary").RefersToRange
    On Error GoTo 0
    If Not rng Is Nothing Then SummaryTotalRow = rng.Row + rng.Rows.Count - 1
End Function


' The Total row is formatted by the user, and the number of media decides where it goes: with
' fewer media than last time it moves up, with more it moves down. Its formatting is copied to the
' new row; rows left below it lose theirs, and a former Total row among the media gets the look of
' the first media row. The cells are empty here (EmptyData ran first), so only formats are moved.
Private Sub MoveTotalFormat(ws As Worksheet, ByVal oldRow As Long, ByVal newRow As Long)
    If (oldRow < SUMMARY_FIRST_ROW) Or (oldRow = newRow) Then Exit Sub

    ws.Range(ws.Cells(oldRow, 1), ws.Cells(oldRow, 2)).Copy Destination:=ws.Range(ws.Cells(newRow, 1), ws.Cells(newRow, 2))
    If oldRow > newRow Then
        ws.Range(ws.Cells(newRow + 1, 1), ws.Cells(oldRow, 2)).ClearFormats
    ElseIf oldRow > SUMMARY_FIRST_ROW Then
        ws.Range(ws.Cells(SUMMARY_FIRST_ROW, 1), ws.Cells(SUMMARY_FIRST_ROW, 2)).Copy Destination:=ws.Range(ws.Cells(oldRow, 1), ws.Cells(oldRow, 2))
    Else
        ws.Range(ws.Cells(oldRow, 1), ws.Cells(oldRow, 2)).ClearFormats
    End If
End Sub


' The pie chart on Start: one slice per media, labelled with media, percentage and count.
' It points at the Summary rows, so emptying them before a save empties the chart too.
Private Sub FillChart(summary As Worksheet, firstRow As Long, lastRow As Long)
    Dim co As ChartObject, s As Series, i As Long

    ' Missing until EnsureLayout has run, e.g. when saving right after importing a new version of this module
    On Error Resume Next
    Set co = ThisWorkbook.Worksheets(SHEET_START).ChartObjects(CHART_MEDIA)
    On Error GoTo 0
    If co Is Nothing Then Exit Sub

    With co.Chart
        Do While .SeriesCollection.Count > 0
            .SeriesCollection(1).Delete
        Loop

        co.Visible = (lastRow >= firstRow)
        If Not co.Visible Then Exit Sub

        Set s = .SeriesCollection.NewSeries
        .ChartType = xlPie
        .HasTitle = True
        .ChartTitle.Text = "Albums per media"
        .HasLegend = True
        .Legend.Position = xlLegendPositionBottom
        s.Name = "Albums"
        s.XValues = summary.Range(summary.Cells(firstRow, 1), summary.Cells(lastRow, 1))
        s.Values = summary.Range(summary.Cells(firstRow, 2), summary.Cells(lastRow, 2))
        s.HasDataLabels = True
        With s.DataLabels
            .ShowSeriesName = False
            .ShowCategoryName = True
            .ShowPercentage = True
            .ShowValue = True
            .Separator = vbLf
            .Position = xlLabelPositionBestFit ' Pulled out with a leader line when a slice is too small
        End With

        For i = 1 To s.Points.Count
            s.Points(i).Format.Fill.ForeColor.RGB = MediaColor(CStr(summary.Cells(firstRow + i - 1, 1).Value))
        Next i
    End With
End Sub


' The same media always gets the same colour. Media not listed here get a colour chosen from
' their name, so they are stable too.
Private Function MediaColor(media As String) As Long
    Dim spare As Variant, i As Long, h As Long

    Select Case LCase$(media)
        Case "cd": MediaColor = RGB(68, 114, 196)        ' Blue
        Case "vinyl": MediaColor = RGB(237, 125, 49)     ' Orange
        Case "mc": MediaColor = RGB(112, 173, 71)        ' Green
        Case "tape": MediaColor = RGB(255, 192, 0)       ' Yellow
        Case "78": MediaColor = RGB(158, 72, 14)         ' Brown
        Case "internet": MediaColor = RGB(112, 48, 160)  ' Purple
        Case "(none)": MediaColor = RGB(165, 165, 165)   ' Grey
        Case Else
            spare = Array(RGB(38, 68, 120), RGB(99, 99, 99), RGB(153, 115, 0), RGB(67, 104, 43), _
                RGB(255, 102, 153), RGB(0, 176, 240), RGB(192, 0, 0), RGB(0, 128, 128))
            For i = 1 To Len(media)
                h = (h * 31 + (AscW(Mid$(media, i, 1)) And &HFFFF&)) Mod 9973
            Next i
            MediaColor = spare(h Mod (UBound(spare) + 1))
    End Select
End Function


' Double-clicking a heading of the table sorts by that column; again reverses the order.
' Excel cannot sort locked cells on a protected sheet, not even with AllowSorting, so the
' sort menu of the filter buttons does not work. Called from Workbook_SheetBeforeDoubleClick.
Public Sub SortByHeading(ByVal sh As Object, ByVal target As Range, ByRef cancel As Boolean)
    Dim lo As ListObject, col As Long

    If sh.Name <> SHEET_ALBUMS Then Exit Sub
    If Not LayoutExists() Then Exit Sub
    Set lo = sh.ListObjects(TABLE_ALBUMS)
    If target.Cells.Count <> 1 Then Exit Sub
    If Intersect(target, lo.HeaderRowRange) Is Nothing Then Exit Sub

    cancel = True ' No cell editing
    If lo.DataBodyRange Is Nothing Then Exit Sub

    col = target.Column - lo.Range.Column + 1
    m_SortAscending = Not ((col = m_SortColumn) And m_SortAscending)
    m_SortColumn = col

    Application.ScreenUpdating = False
    On Error GoTo Finally
    m_Step = "unprotecting the sheets": SetProtection False
    m_Step = "sorting by " & lo.ListColumns(col).Name
    With lo.Sort
        .SortFields.Clear
        .SortFields.Add Key:=lo.ListColumns(col).DataBodyRange, SortOn:=xlSortOnValues, _
            Order:=IIf(m_SortAscending, xlAscending, xlDescending), DataOption:=xlSortNormal
        .Header = xlYes
        .Apply
    End With
Finally:
    ReraiseAfterProtect
    Application.ScreenUpdating = True
End Sub


' Creates the sheets, table, names, button and page setup if they are missing. Formatting only, no data.
Private Sub EnsureLayout()
    Dim ws As Worksheet, lo As ListObject, cols As Variant, i As Long, co As ChartObject
    Dim btn As Object, btnPrint As Object, btnPretty As Object, created As Boolean

    ' Albums
    Set ws = GetOrAddSheet(SHEET_ALBUMS)
    ws.Unprotect
    EnsureHeading ws, ""

    If ws.ListObjects.Count = 0 Then
        cols = Array("Artist", "Album", "Year", "Media", "Borrowed", "Issues")
        For i = 0 To UBound(cols)
            ws.Cells(HEADER_ROW, i + 1).Value = cols(i)
        Next i
        Set lo = ws.ListObjects.Add(xlSrcRange, ws.Range(ws.Cells(HEADER_ROW, 1), ws.Cells(HEADER_ROW + 1, UBound(cols) + 1)), , xlYes)
        lo.Name = TABLE_ALBUMS
        lo.TableStyle = "TableStyleLight1"
        ws.Columns("A:B").ColumnWidth = 40
        ws.Columns("C:E").ColumnWidth = 10
        ws.Columns("F").ColumnWidth = 50
        ws.Columns("E").HorizontalAlignment = xlCenter
    End If

    ' A Refresh Data button of its own in G1, beside the frozen heading rows and outside the table
    Set btn = EnsureButton(ws, "Refresh Data", "RefreshData", created)
    If created Then
        btn.Left = ws.Range("G1").Left
        btn.Top = ws.Range("G1").Top
    End If
    SetPageSetup ws, "$1:$" & HEADER_ROW

    ' Summary
    Set ws = GetOrAddSheet(SHEET_SUMMARY)
    ws.Unprotect
    If ws.Range("A3").Value = "Media" Then
        ' Layout of earlier versions, with one heading row: start over, and drop the old data range
        ws.Cells.Clear
        On Error Resume Next
        ThisWorkbook.Names("data_Summary").Delete
        On Error GoTo 0
    End If
    EnsureHeading ws, SHEET_SUMMARY
    ' Albums marks a laid-out sheet: A4 is empty when the Media column is not used (FillSummary)
    If ws.Cells(HEADER_ROW, 2).Value <> "Albums" Then
        ws.Cells(HEADER_ROW, 1).Value = "Media"
        ws.Cells(HEADER_ROW, 2).Value = "Albums"
        ws.Range(ws.Cells(HEADER_ROW, 1), ws.Cells(HEADER_ROW, 2)).Font.Bold = True
        ws.Columns("A").ColumnWidth = 20
        ws.Columns("B").ColumnWidth = 10
    End If
    SetPageSetup ws, "$1:$" & HEADER_ROW

    ' Start: the first sheet, with the Refresh Data and print buttons and the chart below them
    Set ws = GetOrAddSheet(SHEET_START)
    If ws.Index <> 1 Then ws.Move Before:=ThisWorkbook.Worksheets(1)
    ws.Unprotect
    EnsureHeading ws, SHEET_START
    SetPageSetup ws, ""
    Set btn = EnsureButton(ws, "Refresh Data", "RefreshData", created)
    On Error Resume Next
    Set co = ws.ChartObjects(CHART_MEDIA)
    On Error GoTo 0
    If co Is Nothing Then
        Set co = ws.ChartObjects.Add(0, 0, 480, 420)
        co.Name = CHART_MEDIA
        co.Visible = False ' FillChart styles it once it has data
    End If
    ' Below the heading rows; moved only if an earlier version put them inside them
    If btn.Top < ws.Cells(HEADER_ROW + 1, 1).Top Then
        btn.Left = ws.Cells(HEADER_ROW + 1, 1).Left
        btn.Top = ws.Cells(HEADER_ROW + 1, 1).Top
        co.Left = btn.Left
        co.Top = btn.Top + btn.Height + 12
    End If
    ' The print buttons always in the same row as Refresh Data, to its right
    Set btnPrint = EnsureButton(ws, "Print Complete", "PrintComplete", created)
    btnPrint.Left = btn.Left + btn.Width + 8
    btnPrint.Top = btn.Top
    Set btnPretty = EnsureButton(ws, "Print Pretty", "PrintPretty", created)
    btnPretty.Left = btnPrint.Left + btnPrint.Width + 8
    btnPretty.Top = btn.Top
End Sub


' Returns the sheet's button that runs the macro, adding it if missing; created tells which.
' Added buttons are not printed. Every button moves with the cells, so a heading row that grows
' takes them all down together, but keeps its size.
Private Function EnsureButton(ws As Worksheet, caption As String, macro As String, ByRef created As Boolean) As Object
    Dim i As Long

    created = False
    For i = 1 To ws.Buttons.Count
        If ws.Buttons(i).OnAction Like "*" & macro Then
            Set EnsureButton = ws.Buttons(i)
            EnsureButton.Placement = xlMove ' Earlier versions made them free-floating
            Exit Function
        End If
    Next i

    Set EnsureButton = ws.Buttons.Add(0, 0, 110, 28)
    With EnsureButton
        .Caption = caption
        .OnAction = macro
        .PrintObject = False
        .Placement = xlMove
    End With
    created = True
End Function


' The three heading rows every sheet has: the title, the owner's name, and the status line.
' Rows 2 and 3 are data_ names, emptied before every save. Albums keeps the names it always had.
Private Sub EnsureHeading(ws As Worksheet, namePrefix As String)
    Dim nm As Name

    If Len(ws.Range("A1").Value) = 0 Then
        ws.Range("A1").Value = HEADING_1
        ws.Range("A1").Font.Size = 14
        ws.Range("A1").Font.Bold = True
    End If
    On Error Resume Next
    Set nm = ThisWorkbook.Names("data_" & namePrefix & "Status")
    On Error GoTo 0
    If nm Is Nothing Then ' New heading rows: give them their default look once; later formatting is the user's
        ws.Range("A2").Font.Size = 12
        ws.Range("A3").Font.Italic = True
    End If
    AddNameIfMissing "data_" & namePrefix & "OwnerName", "='" & ws.Name & "'!$A$2"
    AddNameIfMissing "data_" & namePrefix & "Status", "='" & ws.Name & "'!$A$3"
End Sub


' The owner's name is in the top rows (repeated by Print Titles), never in the page header,
' because header text set through Page Setup is saved in the file.
Private Sub SetPageSetup(ws As Worksheet, titleRows As String)
    Application.PrintCommunication = False
    With ws.PageSetup
        .PrintTitleRows = titleRows
        .LeftHeader = "": .CenterHeader = "": .RightHeader = ""
        .LeftFooter = "&D": .CenterFooter = "": .RightFooter = "&P / &N"
        .Orientation = xlPortrait
        .Zoom = False
        .FitToPagesWide = 1
        .FitToPagesTall = False
    End With
    Application.PrintCommunication = True
End Sub


' The user can select and filter, nothing else; VBA can still write (UserInterfaceOnly).
' UserInterfaceOnly is not saved with the file, so this runs on every start.
Private Sub ProtectSheet(ws As Worksheet)
    ws.Protect DrawingObjects:=True, Contents:=True, UserInterfaceOnly:=True, _
        AllowFiltering:=True, AllowSorting:=True, AllowFormattingColumns:=True
    ws.EnableSelection = xlNoRestrictions
End Sub


Private Function LoadAddIn() As Boolean
    Dim candidates As Variant, path As Variant, file As String, release As String, debugBuild As String

    If m_AddInLoaded Then LoadAddIn = True: Exit Function

#If Win64 Then
    file = ADDIN_NAME & "64.xll"
#Else
    file = ADDIN_NAME & ".xll"
#End If

    ' Next to the workbook when installed; else the newest build output when developing, so an old
    ' Release build left over from packaging never hides a fresh Debug build, or the other way round
    release = ThisWorkbook.Path & "\MCReporting.AddIn\bin\Release\net48\publish"
    debugBuild = ThisWorkbook.Path & "\MCReporting.AddIn\bin\Debug\net48\publish"
    If FileTime(debugBuild & "\" & file) > FileTime(release & "\" & file) Then
        candidates = Array(ThisWorkbook.Path, debugBuild, release)
    Else
        candidates = Array(ThisWorkbook.Path, release, debugBuild)
    End If

    For Each path In candidates
        If Len(Dir$(path & "\" & file)) > 0 Then
            If Application.RegisterXLL(path & "\" & file) Then
                m_AddInLoaded = True
                LoadAddIn = True
                Exit Function
            End If
        End If
    Next path

    MsgBox "The MCReporting add-in (" & file & ") could not be loaded." & vbNewLine & vbNewLine _
        & "It must be in the same folder as this workbook:" & vbNewLine & ThisWorkbook.Path, vbCritical, ADDIN_NAME
End Function


' The file's last write time, or 0 if it does not exist.
Private Function FileTime(ByVal file As String) As Date
    If Len(Dir$(file)) > 0 Then FileTime = FileDateTime(file)
End Function


Private Function LayoutExists() As Boolean
    Dim lo As ListObject

    On Error Resume Next
    Set lo = ThisWorkbook.Worksheets(SHEET_ALBUMS).ListObjects(TABLE_ALBUMS)
    On Error GoTo 0
    LayoutExists = Not lo Is Nothing
End Function


Private Function GetOrAddSheet(sheetName As String) As Worksheet
    On Error Resume Next
    Set GetOrAddSheet = ThisWorkbook.Worksheets(sheetName)
    On Error GoTo 0
    If GetOrAddSheet Is Nothing Then
        Set GetOrAddSheet = ThisWorkbook.Worksheets.Add(After:=ThisWorkbook.Worksheets(ThisWorkbook.Worksheets.Count))
        GetOrAddSheet.Name = sheetName
    End If
End Function


Private Sub AddNameIfMissing(nameText As String, refersTo As String)
    Dim nm As Name

    On Error Resume Next
    Set nm = ThisWorkbook.Names(nameText)
    On Error GoTo 0
    If nm Is Nothing Then ThisWorkbook.Names.Add Name:=nameText, RefersTo:=refersTo
End Sub


' The status line is centred in a row four lines high, for air above and below; Albums' has two
' lines of text. A merged cell cannot auto-fit its height, so it is set here. Skips a missing name.
Private Sub FormatStatusRow(nameText As String)
    Dim rng As Range

    On Error Resume Next
    Set rng = ThisWorkbook.Names(nameText).RefersToRange
    On Error GoTo 0
    If rng Is Nothing Then Exit Sub

    With rng.MergeArea
        .WrapText = True
        .VerticalAlignment = xlCenter
    End With
    rng.EntireRow.RowHeight = 4 * rng.Worksheet.StandardHeight + 2
End Sub


' Skips a name that does not exist yet: EnsureLayout adds it at the next start.
Private Sub SetDataName(nameText As String, value As String)
    Dim rng As Range

    On Error Resume Next
    Set rng = ThisWorkbook.Names(nameText).RefersToRange
    On Error GoTo 0
    If Not rng Is Nothing Then rng.Value = value
End Sub


Private Function SortedKeys(dict As Object) As Variant
    Dim keys As Variant, i As Long, j As Long, tmp As Variant

    If dict.Count = 0 Then SortedKeys = Array(): Exit Function
    keys = dict.Keys
    For i = LBound(keys) To UBound(keys) - 1
        For j = i + 1 To UBound(keys)
            If StrComp(keys(j), keys(i), vbTextCompare) < 0 Then tmp = keys(i): keys(i) = keys(j): keys(j) = tmp
        Next j
    Next i
    SortedKeys = keys
End Function
