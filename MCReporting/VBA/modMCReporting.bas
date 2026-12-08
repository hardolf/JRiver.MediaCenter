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
Private Const TABLE_ALBUMS As String = "tblAlbums"
Private Const HEADING_1 As String = "JRiver MediaCenter Music and Video Collection"
Private Const HEADER_ROW As Long = 4
Private Const SUMMARY_FIRST_ROW As Long = 4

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
    StartUp = True
End Function


' The Refresh Data button: Media Center -> database -> sheets.
Public Sub RefreshData()
    Dim msg As String

    If Not LoadAddIn() Then Exit Sub

    Application.Cursor = xlWait
    Application.StatusBar = "Reading JRiver Media Center..."
    On Error GoTo Finally
    msg = Application.Run("MCR_RefreshData")
    FillData
Finally:
    Application.StatusBar = False
    Application.Cursor = xlDefault
    If Err.Number <> 0 Then msg = ERROR_PREFIX & Err.Description
    MsgBox msg, IIf(Left$(msg, Len(ERROR_PREFIX)) = ERROR_PREFIX, vbCritical, vbInformation), ADDIN_NAME
End Sub


' Database and INI file -> sheets. Leaves the workbook marked as unchanged.
Public Sub FillData()
    Dim ws As Worksheet, lo As ListObject, data As Variant, refreshed As String, rows As Long

    If Not LayoutExists() Then Exit Sub ' Not started yet, e.g. saved right after importing this module
    If Not LoadAddIn() Then Exit Sub
    Set ws = ThisWorkbook.Worksheets(SHEET_ALBUMS)
    Set lo = ws.ListObjects(TABLE_ALBUMS)

    Application.ScreenUpdating = False
    On Error GoTo Finally
    m_Step = "unprotecting the sheets": SetProtection False
    EmptyData

    m_Step = "filling the owner's name"
    SetDataName "data_OwnerName", CStr(Application.Run("MCR_GetOwnerName"))

    m_Step = "reading the albums from the add-in"
    data = Application.Run("MCR_GetAlbums")
    If IsArray(data) Then
        rows = UBound(data, 1) - LBound(data, 1) + 1
        m_Step = "resizing the table to " & rows & " rows"
        lo.Resize lo.HeaderRowRange.Resize(rows + 1)
        ' Text columns as text, so a title such as "3/4" or "=1" is never turned into a date or formula
        m_Step = "formatting the table"
        lo.DataBodyRange.NumberFormat = "@"
        lo.ListColumns("Year").DataBodyRange.NumberFormat = "General"
        m_Step = "writing the albums"
        lo.DataBodyRange.Value = data
        ' Rows with consistency problems are red. Re-added on every fill, since emptying the table removes it.
        m_Step = "adding the red marking"
        With lo.DataBodyRange
            .FormatConditions.Delete
            With .FormatConditions.Add(Type:=xlExpression, Formula1:="=$F" & .Row & "<>""""")
                .Interior.Color = RGB(255, 199, 206)
                .Font.Color = RGB(156, 0, 6)
            End With
        End With
        refreshed = CStr(Application.Run("MCR_GetRefreshed"))
        SetDataName "data_Status", "Data from Media Center, read " & refreshed
    ElseIf Left$(CStr(data), Len(ERROR_PREFIX)) = ERROR_PREFIX Then
        SetDataName "data_Status", CStr(data)
    Else
        SetDataName "data_Status", "No data yet. Click Refresh Data."
    End If

    m_Step = "filling the Summary sheet"
    FillSummary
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
    Dim lo As ListObject, nm As Name, rng As Range, cell As Range

    Set lo = ThisWorkbook.Worksheets(SHEET_ALBUMS).ListObjects(TABLE_ALBUMS)
    m_Step = "emptying the table (sheet protected: " & lo.Parent.ProtectContents & ")"
    If Not lo.DataBodyRange Is Nothing Then lo.DataBodyRange.Delete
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


' Protects or unprotects both sheets. Every write goes between SetProtection False and SetProtection True.
Private Sub SetProtection(locked As Boolean)
    Dim sheetName As Variant, ws As Worksheet

    For Each sheetName In Array(SHEET_ALBUMS, SHEET_SUMMARY)
        Set ws = Nothing
        On Error Resume Next
        Set ws = ThisWorkbook.Worksheets(sheetName)
        On Error GoTo 0
        If Not ws Is Nothing Then
            If locked Then ProtectSheet ws Else ws.Unprotect
        End If
    Next sheetName
End Sub


' Media names come from the data, so only media that have albums are listed (the same goes for
' the Media filter of the table). The counts cover the whole collection, whatever the filter shows.
Private Sub FillSummary()
    Dim ws As Worksheet, media As Object, data As Variant, i As Long, r As Long, key As Variant

    Set ws = ThisWorkbook.Worksheets(SHEET_SUMMARY)
    Set media = CreateObject("Scripting.Dictionary")

    With ThisWorkbook.Worksheets(SHEET_ALBUMS).ListObjects(TABLE_ALBUMS)
        If Not .DataBodyRange Is Nothing Then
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

    r = SUMMARY_FIRST_ROW
    For Each key In SortedKeys(media)
        ws.Cells(r, 1).Value = key
        ws.Cells(r, 2).Formula = "=COUNTIF(" & TABLE_ALBUMS & "[Media],A" & r & ")"
        r = r + 1
    Next key
    ws.Cells(r, 1).Value = "Total"
    ws.Cells(r, 1).Font.Bold = True
    ws.Cells(r, 2).Formula = "=COUNTA(" & TABLE_ALBUMS & "[Artist])"
    ws.Cells(r, 2).Font.Bold = True

    ThisWorkbook.Names.Add Name:="data_Summary", RefersTo:="='" & SHEET_SUMMARY & "'!$A$" & SUMMARY_FIRST_ROW & ":$B$" & r
End Sub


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
    Dim ws As Worksheet, lo As ListObject, cols As Variant, i As Long, btn As Object

    Set ws = GetOrAddSheet(SHEET_ALBUMS)
    ws.Unprotect

    If ws.ListObjects.Count = 0 Then
        ws.Range("A1").Value = HEADING_1
        ws.Range("A1").Font.Size = 14
        ws.Range("A1").Font.Bold = True
        ws.Range("A2").Font.Size = 12
        ws.Range("A3").Font.Italic = True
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
        Set btn = ws.Buttons.Add(ws.Range("H1").Left, ws.Range("H1").Top, 110, 28)
        btn.Caption = "Refresh Data"
        btn.OnAction = "RefreshData"
        btn.PrintObject = False
    End If

    AddNameIfMissing "data_OwnerName", "='" & SHEET_ALBUMS & "'!$A$2"
    AddNameIfMissing "data_Status", "='" & SHEET_ALBUMS & "'!$A$3"
    SetPageSetup ws, "$1:$" & HEADER_ROW

    Set ws = GetOrAddSheet(SHEET_SUMMARY)
    ws.Unprotect
    If Len(ws.Range("A1").Value) = 0 Then
        ws.Range("A1").Value = "Summary"
        ws.Range("A1").Font.Size = 14
        ws.Range("A1").Font.Bold = True
        ws.Range("A3").Value = "Media"
        ws.Range("B3").Value = "Albums"
        ws.Range("A3:B3").Font.Bold = True
        ws.Columns("A").ColumnWidth = 20
        ws.Columns("B").ColumnWidth = 10
    End If
    SetPageSetup ws, ""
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
    Dim candidates As Variant, path As Variant, file As String

    If m_AddInLoaded Then LoadAddIn = True: Exit Function

#If Win64 Then
    file = ADDIN_NAME & "64.xll"
#Else
    file = ADDIN_NAME & ".xll"
#End If

    ' Next to the workbook when installed; the build output when developing
    candidates = Array(ThisWorkbook.Path, _
        ThisWorkbook.Path & "\MCReporting.AddIn\bin\Release\net48\publish", _
        ThisWorkbook.Path & "\MCReporting.AddIn\bin\Debug\net48\publish")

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


Private Sub SetDataName(nameText As String, value As String)
    ThisWorkbook.Names(nameText).RefersToRange.Value = value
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
