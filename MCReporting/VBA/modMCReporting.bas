Attribute VB_Name = "modMCReporting"
' Authors: Bent, with Claude Opus 5.5 (Anthropic)
'
' MCReporting - the thin VBA layer. All logic lives in the MCReporting add-in (.xll),
' called through Application.Run. See docs\MCReporting-design.md.
'
' Hard rule: no MC data is ever saved in this workbook. Every cell filled from the database or
' the INI file is either in the table tblAlbums or in a named range starting with "data_".
' ClearData empties exactly those before each save, hyperlinks included; FillData refills them after.
' The title in A1 and the Title property are the exception: ClearData puts the default title back.
Option Explicit

Private Const ADDIN_NAME As String = "MCReporting"
Private Const ERROR_PREFIX As String = "Error: "
Private Const SHEET_ALBUMS As String = "Albums"
Private Const SHEET_SUMMARY As String = "Summary"
Private Const SHEET_START As String = "Start"
Private Const SHEET_PRICES As String = "Prices"
Private Const SHEET_MASTER As String = "Master Data"
Private Const NAME_MASTER As String = "MasterData" ' Its prefix in data_ names, which cannot hold a space
Private Const CHART_MEDIA As String = "chtMedia"
Private Const TABLE_ALBUMS As String = "tblAlbums"
' The default title: Heading 1 and the Title property, unless [Owner] Title sets another. Every save puts it
' back, since a user's title may hold names; the pre-commit hook rejects a workbook with any other.
Private Const HEADING_1 As String = "JRiver Media Center Music and Video Collection"
Private Const DOC_TAGS As String = "JRiver; Media Center; MCReporting; music collection; albums; prices"
Private Const DOC_CATEGORY As String = "Report"
' The Help buttons' page; each sheet gets its own once the wiki is written (HelpAddress)
Private Const HELP_URL As String = "https://github.com/hardolf/JRiver.MediaCenter/wiki/MCReporting-User-Manual"
Private Const CHECKBOX_INCLUDE_PRICES As String = "chkIncludePrices"
Private Const HEADER_ROW As Long = 5 ' Below the three heading rows and the collection value in row 4
Private Const VALUE_ROW As Long = 4 ' The collection value, on Albums, Summary and Prices
Private Const START_FIRST_ROW As Long = 5 ' Start has no value row: its buttons go right below the heading
Private Const SUMMARY_FIRST_ROW As Long = 6 ' Below the Media/Albums heading in HEADER_ROW
Private Const SUMMARY_COLUMNS As Long = 3 ' Media, Albums, Price Span [DKK]
Private Const PRICES_SITE_ROW As Long = 5 ' The site names, each over its pair of columns
Private Const PRICES_HEADER_ROW As Long = 6 ' Artist ... [EUR] [DKK] ... Issues
Private Const PRICES_FIXED_COLUMNS As Long = 4 ' Artist, Album, Year, Media
Private Const PRICES_COLUMNS_PER_SITE As Long = 4 ' From MCR_GetPriceTable: span, span in DKK, address, ScreenTip
Private Const PRICES_LAST_COLUMNS As Long = 2 ' Notes and Issues, right of the sites
Private Const MASTER_FIRST_ROW As Long = 5
Private Const PRICE_SPAN_HEADING As String = "Price Span [DKK]"
Private Const NO_PRICE As String = "-" ' Shown, as a link to the site, where an album was found but has no price
Private Const BUTTON_WIDTH As Single = 110 ' Every button, so they line up; fits the longest caption
Private Const BUTTON_HEIGHT As Single = 28
Private Const SHAPE_GET_PRICES As String = "btnGetPrices"
Private Const PRICES_CAPTION As String = "Get Prices"
Private Const COLOR_BUTTON As Long = &HF0F0F0 ' The grey of a form button, Windows' button face
Private Const COLOR_BUTTON_LINE As Long = &HA0A0A0
Private Const COLOR_BUTTON_SHADOW As Long = &H696969
Private Const COLOR_PROGRESS As Long = &H50D092 ' Green, RGB(146, 208, 80)
' data_ names whose rows are deleted, not emptied, before a save: their size changes with the data
Private Const ROW_NAMES As String = "data_Prices,data_MasterData"

Private m_AddInLoaded As Boolean
Private m_Refreshing As Boolean ' Refresh Data is running: Get Prices must wait
Private m_PriceJobActive As Boolean ' Get Prices started a job whose end PriceJobProgress has not handled yet
Private m_Step As String ' What FillData/ClearData was doing; added to their error messages
Private m_SortColumn As Long ' Column last sorted by double-clicking its heading, and in which order
Private m_SortAscending As Boolean
' The filter criteria on Prices, kept from emptying to filling: its rows are deleted, and the filter with them
Private m_PricesFilters As Collection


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
    SetDocumentProperties
    ShowPriceProgress PRICES_CAPTION, 0 ' In case it was saved while a job ran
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
    m_Refreshing = True
    On Error GoTo Finally
    msg = Application.Run("MCR_RefreshData")
    FillData
Finally:
    m_Refreshing = False
    Application.StatusBar = False
    Application.Cursor = xlDefault
    If Err.Number <> 0 Then msg = ERROR_PREFIX & Err.Description
    origin.Activate ' Stay where the button was clicked; every sheet's status line shows the result
    MsgBox msg, IIf(Left$(msg, Len(ERROR_PREFIX)) = ERROR_PREFIX, vbCritical, vbInformation), ADDIN_NAME
End Sub


' The Get Prices buttons on Start and Prices: starts fetching prices in the background, or, while it
' runs, asks whether to pause, resume or stop it. PriceJobProgress gets the progress.
Public Sub GetPrices()
    Dim msg As String

    If Not LoadAddIn() Then Exit Sub
    If m_Refreshing Then
        MsgBox "Get Prices is unavailable while Refresh Data runs. Wait for it to finish.", vbInformation, ADDIN_NAME
        Exit Sub
    End If

    msg = CStr(Application.Run("MCR_GetPrices", "'" & ThisWorkbook.Name & "'!PriceJobProgress"))
    If Len(msg) = 0 Then m_PriceJobActive = True ' Started, or the dialog was shown for the running one
    If Len(msg) > 0 Then MsgBox msg, IIf(Left$(msg, Len(ERROR_PREFIX)) = ERROR_PREFIX, vbCritical, vbInformation), ADDIN_NAME
End Sub


' The Help buttons: opens the sheet's page of the user manual in the default browser.
Public Sub ShowHelp()
    On Error GoTo Failed
    ThisWorkbook.FollowHyperlink Address:=HelpAddress(ActiveSheet.Name), NewWindow:=True
    Exit Sub
Failed:
    MsgBox ERROR_PREFIX & Err.Description & vbNewLine & vbNewLine & "(While opening " & HelpAddress(ActiveSheet.Name) & ".)", vbCritical, ADDIN_NAME
End Sub


' The page of the user manual for a sheet. Until the wiki is written, every sheet has the manual itself.
Private Function HelpAddress(ByVal sheetName As String) As String
    Select Case sheetName
        Case Else: HelpAddress = HELP_URL
    End Select
End Function


' Called from Workbook_BeforeClose: stops a running price job. What it fetched is kept.
Public Sub StopPrices()
    If Not m_AddInLoaded Then Exit Sub
    On Error Resume Next ' Closing must never fail
    Application.Run "MCR_StopPrices"
End Sub


' Run by the add-in, without arguments, after each album and on every change of state: shows the progress on
' the Get Prices buttons, and once the job has ended, fills the sheets with the new prices and tells how it went.
' MCR_GetPriceProgress gives the state (Running, Paused, Finished, Stopped or Failed), the text, such as
' "Discogs 312 / 850 (36 %)" with "Paused - " in front while paused, the share done from 0 to 1, and the summary.
Public Sub PriceJobProgress()
    Dim p As Variant, c As Long, state As String, caption As String, pos As Long

    On Error GoTo Failed
    p = As2D(Application.Run("MCR_GetPriceProgress"))
    If Not IsArray(p) Then Exit Sub
    c = LBound(p, 2)
    state = CStr(p(LBound(p, 1), c))
    Select Case state
        Case "Running", "Paused"
            ' The button is too narrow for the site's name, and with several sites its fill is the whole job
            caption = CStr(p(LBound(p, 1), c + 1))
            If Left$(caption, 9) = "Paused - " Then caption = Mid$(caption, 10)
            pos = InStr(caption, " ")
            If pos > 0 Then caption = Mid$(caption, pos + 1)
            ' Two lines, such as "Running (6 %)" over "62 / 963"
            caption = state & " " & Mid$(caption, InStr(caption, "(")) & vbLf & Trim$(Left$(caption, InStr(caption, "(") - 1))
            ShowPriceProgress caption, CDbl(p(LBound(p, 1), c + 2))
        Case Else
            ' Calls queued before the end read the end as well: only the first one acts on it
            If Not m_PriceJobActive Then Exit Sub
            m_PriceJobActive = False
            ShowPriceProgress PRICES_CAPTION, 0
            PriceJobEnded state, CStr(p(LBound(p, 1), c + 3))
    End Select
    Exit Sub
Failed:
    MsgBox ERROR_PREFIX & Err.Description & vbNewLine & vbNewLine & "(While showing the progress of Get Prices.)", vbCritical, ADDIN_NAME
End Sub


' The job has ended: fills the sheets with the new prices and tells how it went.
Private Sub PriceJobEnded(state As String, message As String)
    Dim origin As Object

    Set origin = ActiveSheet
    On Error GoTo Failed
    FillData
    origin.Activate
    If Len(message) > 0 Then MsgBox message, IIf(state = "Failed", vbCritical, vbInformation), ADDIN_NAME
    Exit Sub
Failed:
    MsgBox ERROR_PREFIX & Err.Description & vbNewLine & vbNewLine & "(Get Prices ended: " & message & ")", vbCritical, ADDIN_NAME
End Sub


' The Print Complete button: Start, Albums and Summary in their tab order, and Prices if Include Prices
' is checked, as one print job. Unchecked, the Price Span columns and the collection value on Albums and
' Summary are left out too.
Public Sub PrintComplete()
    PrintReport False
End Sub


' The Print Pretty button: the same without the Issues columns, the Notes column and the red marking.
Public Sub PrintPretty()
    PrintReport True
End Sub


' Shows the classic Print Preview of the sheets, grouped so the page numbers run on across them.
' It waits until the preview closes, which the File > Print page does not, so a pretty print can hide
' Issues, Notes and the red marking and always put them back, also on cancel or error. Without Include
' Prices it hides every price the same way: the Price Span columns and the collection value rows.
Private Sub PrintReport(ByVal pretty As Boolean)
    Dim lo As ListObject, ws As Worksheet, sheetNames() As String, n As Long, withPrices As Boolean
    Dim errNumber As Long, errDescription As String, priceParts As New Collection, part As Variant

    Set lo = ThisWorkbook.Worksheets(SHEET_ALBUMS).ListObjects(TABLE_ALBUMS)
    withPrices = IncludePrices()
    If Not withPrices Then
        ' Each with its state before, so it is put back as the user left it
        For Each part In Array(lo.ListColumns(PRICE_SPAN_HEADING).Range.EntireColumn, _
                ThisWorkbook.Worksheets(SHEET_SUMMARY).Columns(SUMMARY_COLUMNS), _
                lo.Parent.Rows(VALUE_ROW), _
                ThisWorkbook.Worksheets(SHEET_SUMMARY).Rows(VALUE_ROW))
            priceParts.Add Array(part, part.Hidden)
        Next part
    End If
    For Each ws In ThisWorkbook.Worksheets
        If IsListed(SHEET_START & "," & SHEET_ALBUMS & "," & SHEET_SUMMARY, ws.Name) _
                Or (withPrices And (ws.Name = SHEET_PRICES)) Then
            ReDim Preserve sheetNames(n)
            sheetNames(n) = ws.Name
            n = n + 1
        End If
    Next ws

    On Error GoTo Finally
    ' Without Include Prices, no prices on Albums and Summary either
    If Not withPrices Then
        m_Step = "hiding the prices"
        SetProtection False
        For Each part In priceParts
            part(0).Hidden = True
        Next part
    End If
    If pretty Then
        m_Step = "hiding the Issues column"
        SetProtection False
        lo.ListColumns("Issues").Range.EntireColumn.Hidden = True
        If Not lo.DataBodyRange Is Nothing Then lo.DataBodyRange.FormatConditions.Delete
        If withPrices Then HidePricesNotes True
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
    If pretty Or Not withPrices Then
        SetProtection False
        For Each part In priceParts
            part(0).Hidden = part(1)
        Next part
        If pretty Then
            lo.ListColumns("Issues").Range.EntireColumn.Hidden = False
            AddRedMarking lo
            If withPrices Then HidePricesNotes False
        End If
        SetProtection True
    End If
    ThisWorkbook.Worksheets(SHEET_START).Select
    Application.ScreenUpdating = True
    On Error GoTo 0
    If errNumber <> 0 Then MsgBox ERROR_PREFIX & errDescription & vbNewLine & vbNewLine & "(While " & m_Step & ".)", vbCritical, ADDIN_NAME
End Sub


' True if the Include Prices checkbox on Start is checked.
Private Function IncludePrices() As Boolean
    On Error Resume Next ' Missing until EnsureLayout has run
    IncludePrices = (ThisWorkbook.Worksheets(SHEET_START).CheckBoxes(CHECKBOX_INCLUDE_PRICES).Value = xlOn)
End Function


' Hides or shows the Notes and Issues columns of Prices, for a pretty print. The caller unprotects the sheets.
Private Sub HidePricesNotes(ByVal hide As Boolean)
    Dim ws As Worksheet, heading As Variant, c As Long

    Set ws = ThisWorkbook.Worksheets(SHEET_PRICES)
    For Each heading In Array("Notes", "Issues")
        c = HeadingColumn(ws, PRICES_HEADER_ROW, CStr(heading))
        If c > 0 Then ws.Columns(c).Hidden = hide
    Next heading
End Sub


' The column of a heading in a row of a sheet, or 0 if it is not there.
Private Function HeadingColumn(ws As Worksheet, ByVal row As Long, ByVal heading As String) As Long
    Dim found As Range

    ' xlFormulas, since xlValues skips hidden columns, and the headings are plain text
    Set found = ws.Rows(row).Find(What:=heading, LookIn:=xlFormulas, LookAt:=xlWhole, MatchCase:=False)
    If Not found Is Nothing Then HeadingColumn = found.Column
End Function


' Database and INI file -> sheets. Leaves the workbook marked as unchanged.
Public Sub FillData()
    Dim ws As Worksheet, lo As ListObject, data As Variant, refreshed As String, rows As Long
    Dim owner As String, status As String, prefix As Variant, filters As Collection, unused As String
    Dim totals As String, title As String, version As String

    If Not LayoutExists() Then Exit Sub ' Not started yet, e.g. saved right after importing this module
    ' Saved right after importing a new version of this module: EnsureLayout brings the sheets up to date
    ' at the next start, and until then nothing is written into the old layout
    If Not LayoutIsCurrent() Then Exit Sub
    If Not LoadAddIn() Then Exit Sub
    Set ws = ThisWorkbook.Worksheets(SHEET_ALBUMS)
    Set lo = ws.ListObjects(TABLE_ALBUMS)

    Application.ScreenUpdating = False
    On Error GoTo Finally
    m_Step = "unprotecting the sheets": SetProtection False
    ' Lifted until the new rows are written: Excel writes only the visible rows of a filtered table
    m_Step = "lifting the filter": Set filters = LiftFilters(lo.AutoFilter)
    EmptyData

    m_Step = "filling the title"
    title = CStr(Application.Run("MCR_GetTitle"))
    If (Len(title) = 0) Or (Left$(title, Len(ERROR_PREFIX)) = ERROR_PREFIX) Then title = HEADING_1
    SetTitle title

    m_Step = "filling the owner's name"
    owner = CStr(Application.Run("MCR_GetOwnerName"))

    m_Step = "reading the albums from the add-in"
    data = As2D(Application.Run("MCR_GetAlbums"))
    If IsArray(data) Then
        rows = UBound(data, 1) - LBound(data, 1) + 1
        m_Step = "resizing the table to " & rows & " rows"
        lo.Resize lo.HeaderRowRange.Resize(rows + 1)
        ' All columns as text, so a title such as "3/4" or "=1" is never turned into a date or formula. Year too:
        ' it can be a range such as "1965-1978", and four-digit years sort correctly as text.
        m_Step = "formatting the table"
        lo.DataBodyRange.NumberFormat = "@"
        m_Step = "writing the albums"
        lo.DataBodyRange.Value = BlankEmptyText(data)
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
    ' The add-in's version on the first line of every sheet's status
    version = CStr(Application.Run("MCR_GetVersion"))
    If (Len(version) > 0) And (Left$(version, Len(ERROR_PREFIX)) <> ERROR_PREFIX) Then status = ADDIN_NAME & " v" & version & vbLf & status
    m_Step = "re-applying the filter": RestoreFilters lo.Range, filters

    ' Media and Borrowed are shown only if the last refresh had a source for them
    m_Step = "showing the optional columns"
    unused = CStr(Application.Run("MCR_GetUnusedColumns"))
    If Left$(unused, Len(ERROR_PREFIX)) = ERROR_PREFIX Then unused = ""
    ShowOptionalColumns lo, unused

    ' The same heading on every sheet; only Albums gets the sorting hint as a second line
    m_Step = "filling the headings"
    For Each prefix In Array("", SHEET_START, SHEET_SUMMARY, SHEET_PRICES, NAME_MASTER)
        SetDataName "data_" & prefix & "OwnerName", owner
        SetDataName "data_" & prefix & "Status", status
        FormatStatusRow "data_" & prefix & "Status"
    Next prefix
    If IsArray(data) Then SetDataName "data_Status", status & vbLf & "Double-click a heading to sort."

    ' The collection value, on every sheet but Start and Master Data
    m_Step = "reading the collection value"
    totals = CStr(Application.Run("MCR_GetPriceTotals"))
    For Each prefix In Array("", SHEET_SUMMARY, SHEET_PRICES)
        SetDataName "data_" & prefix & "Value", totals
        FormatValueRow "data_" & prefix & "Value"
    Next prefix

    m_Step = "filling the Summary sheet"
    FillSummary Not IsListed(unused, "Media")
    m_Step = "filling the Prices sheet": FillPrices
    m_Step = "filling the Master Data sheet": FillMasterData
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


' Application.Run hands a one-row 2-D array from the add-in to VBA as a 1-D array. This makes it a
' 1 x n 2-D array again, so callers can index (row, column) whatever the row count. Anything else is
' returned unchanged.
Private Function As2D(ByVal v As Variant) As Variant
    Dim ret() As Variant, c As Long, n As Long

    If Not IsArray(v) Then As2D = v: Exit Function
    On Error Resume Next
    n = LBound(v, 2) ' Error 9 if v has one dimension
    If Err.Number = 0 Then As2D = v: Exit Function
    On Error GoTo 0

    ReDim ret(1 To 1, 1 To UBound(v) - LBound(v) + 1)
    For c = LBound(v) To UBound(v)
        ret(1, c - LBound(v) + 1) = v(c)
    Next c
    As2D = ret
End Function


' The emptying itself. The caller unprotects the sheets first and protects them again after.
Private Sub EmptyData()
    Dim lo As ListObject, nm As Name, rng As Range, cell As Range, filters As Collection

    Set lo = ThisWorkbook.Worksheets(SHEET_ALBUMS).ListObjects(TABLE_ALBUMS)
    ' With a filter active, Excel deletes only the visible rows, and the hidden ones would be
    ' saved with the file. The criteria go back on the empty table, so they survive a save.
    m_Step = "lifting the filter": Set filters = LiftFilters(lo.AutoFilter)
    m_Step = "emptying the table (sheet protected: " & lo.Parent.ProtectContents & ")"
    ' Entire sheet rows: with filter buttons on, Excel can delete nothing less, and asks "Delete
    ' entire sheet row?" if told to delete only the table's cells. The rows below the header
    ' belong to the table, so nothing may be placed beside it.
    If Not lo.DataBodyRange Is Nothing Then lo.DataBodyRange.EntireRow.Delete
    m_Step = "re-applying the filter": RestoreFilters lo.Range, filters

    ' The filter on Prices goes with its rows; FillPrices puts its criteria back on the new ones
    m_Step = "lifting the filter on Prices": LiftPricesFilter

    ' A title from the INI file may hold names: the default goes back before every save
    m_Step = "resetting the title": SetTitle HEADING_1
    m_Step = "emptying the data_ cells"

    For Each nm In ThisWorkbook.Names
        If LCase$(Left$(nm.Name, 5)) = "data_" Then
            Set rng = Nothing
            On Error Resume Next
            Set rng = nm.RefersToRange
            On Error GoTo 0
            If Not rng Is Nothing Then
                ' A price link holds the album's address on the site: it goes too
                If rng.Hyperlinks.Count > 0 Then rng.Hyperlinks.Delete
                If IsListed(ROW_NAMES, nm.Name) Then
                    rng.EntireRow.Delete
                Else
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
        End If
    Next nm
End Sub


' Rows with consistency problems are red. Re-added on every fill, since emptying the table removes it,
' and after a pretty print, which takes it off.
Private Sub AddRedMarking(ByVal lo As ListObject)
    Dim issues As String

    If lo.DataBodyRange Is Nothing Then Exit Sub
    issues = Split(lo.ListColumns("Issues").DataBodyRange.Cells(1, 1).Address, "$")(1) ' "$G$6" -> "G"

    With lo.DataBodyRange
        .FormatConditions.Delete
        With .FormatConditions.Add(Type:=xlExpression, Formula1:="=$" & issues & .Row & "<>""""")
            .Interior.Color = RGB(255, 199, 206)
            .Font.Color = RGB(156, 0, 6)
        End With
    End With
End Sub


' Saves the criteria of every filtered column and shows all rows. Excel deletes and writes only the
' visible rows of a filtered range, so the table is emptied and filled with the filter lifted.
' Each item is Array(field, Criteria1, Operator, Criteria2); Criteria1 is Empty if it cannot be saved.
' af is a table's or a sheet's AutoFilter, or Nothing.
Private Function LiftFilters(ByVal af As AutoFilter) As Collection
    Dim saved As New Collection, i As Long, f As Excel.Filter, crit1 As Variant, crit2 As Variant

    Set LiftFilters = saved
    If af Is Nothing Then Exit Function

    For i = 1 To af.Filters.Count
        Set f = af.Filters(i)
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

    If af.FilterMode Then af.ShowAllData
End Function


' Puts back the criteria saved by LiftFilters on the filtered range: a table's Range, or a sheet's filter range.
' A criterion Excel does not take back leaves its column unfiltered.
Private Sub RestoreFilters(ByVal rng As Range, ByVal saved As Collection)
    Dim s As Variant

    If saved Is Nothing Then Exit Sub

    For Each s In saved
        If Not IsEmpty(s(1)) Then
            On Error Resume Next
            Select Case s(2)
                Case 0: rng.AutoFilter Field:=s(0), Criteria1:=s(1)
                Case xlAnd, xlOr: rng.AutoFilter Field:=s(0), Criteria1:=s(1), Operator:=s(2), Criteria2:=s(3)
                Case Else: rng.AutoFilter Field:=s(0), Criteria1:=s(1), Operator:=s(2)
            End Select
            On Error GoTo 0
        End If
    Next s
End Sub


' Saves the criteria of the filter on Prices in m_PricesFilters and removes the filter, before its rows are
' deleted. Without rows - already emptied, as after a save - the criteria saved before are kept.
Private Sub LiftPricesFilter()
    Dim ws As Worksheet

    If Not HasDataRows("data_Prices") Then Exit Sub ' Also before EnsureLayout has made the sheet
    Set ws = ThisWorkbook.Worksheets(SHEET_PRICES)
    If ws.AutoFilterMode Then
        Set m_PricesFilters = LiftFilters(ws.AutoFilter)
        ws.AutoFilterMode = False
    Else
        Set m_PricesFilters = Nothing
    End If
End Sub


' True if the data_ name refers to cells; False if it is missing or its rows were deleted.
Private Function HasDataRows(ByVal nameText As String) As Boolean
    Dim rng As Range

    On Error Resume Next
    Set rng = ThisWorkbook.Names(nameText).RefersToRange
    On Error GoTo 0
    HasDataRows = Not rng Is Nothing
End Function


' Turns "" into Empty in a 2-D array, so a cell without a value is empty, not empty text, and End and
' Ctrl+Arrow stop at it. Anything that is not an array is returned unchanged.
Private Function BlankEmptyText(ByVal data As Variant) As Variant
    Dim r As Long, c As Long

    If IsArray(data) Then
        For r = LBound(data, 1) To UBound(data, 1)
            For c = LBound(data, 2) To UBound(data, 2)
                If VarType(data(r, c)) = vbString Then
                    If Len(data(r, c)) = 0 Then data(r, c) = Empty
                End If
            Next c
        Next r
    End If
    BlankEmptyText = data
End Function


' Writes the title in A1 of every sheet and in the workbook's Title property.
Private Sub SetTitle(ByVal title As String)
    Dim sheetName As Variant, ws As Worksheet

    For Each sheetName In Array(SHEET_START, SHEET_ALBUMS, SHEET_SUMMARY, SHEET_PRICES, SHEET_MASTER)
        Set ws = Nothing
        On Error Resume Next
        Set ws = ThisWorkbook.Worksheets(sheetName)
        On Error GoTo 0
        If Not ws Is Nothing Then ws.Range("A1").Value = title
    Next sheetName
    ThisWorkbook.BuiltinDocumentProperties("Title").Value = title
End Sub


' Tags and Categories, written only when empty, so the user's own values stay. Author is left alone.
Private Sub SetDocumentProperties()
    With ThisWorkbook.BuiltinDocumentProperties
        If Len(.Item("Keywords").Value) = 0 Then .Item("Keywords").Value = DOC_TAGS
        If Len(.Item("Category").Value) = 0 Then .Item("Category").Value = DOC_CATEGORY
    End With
End Sub


' Protects or unprotects every sheet. Every write goes between SetProtection False and SetProtection True.
Private Sub SetProtection(locked As Boolean)
    Dim sheetName As Variant, ws As Worksheet

    For Each sheetName In Array(SHEET_START, SHEET_ALBUMS, SHEET_SUMMARY, SHEET_PRICES, SHEET_MASTER)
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
    Dim spans As Object

    Set ws = ThisWorkbook.Worksheets(SHEET_SUMMARY)
    Set media = CreateObject("Scripting.Dictionary")
    Set spans = CreateObject("Scripting.Dictionary") ' Media -> price span; "" is the total

    data = As2D(Application.Run("MCR_GetPriceSpansByMedia"))
    If IsArray(data) Then
        For i = LBound(data, 1) To UBound(data, 1)
            spans(CStr(data(i, LBound(data, 2)))) = CStr(data(i, LBound(data, 2) + 1))
        Next i
    End If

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
        ws.Cells(r, 3).NumberFormat = "@"
        ws.Cells(r, 3).Value = spans(CStr(key))
        r = r + 1
    Next key
    ws.Cells(r, 1).Value = "Total"
    ws.Cells(r, 2).Formula = "=COUNTA(" & TABLE_ALBUMS & "[Artist])"
    ws.Cells(r, 3).NumberFormat = "@"
    ws.Cells(r, 3).Value = spans("")
    If oldTotal = 0 Then ws.Range(ws.Cells(r, 1), ws.Cells(r, SUMMARY_COLUMNS)).Font.Bold = True ' First fill: a default look

    ThisWorkbook.Names.Add Name:="data_Summary", RefersTo:="='" & SHEET_SUMMARY & "'!$A$" & SUMMARY_FIRST_ROW & ":$C$" & r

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

    ws.Range(ws.Cells(oldRow, 1), ws.Cells(oldRow, SUMMARY_COLUMNS)).Copy Destination:=ws.Range(ws.Cells(newRow, 1), ws.Cells(newRow, SUMMARY_COLUMNS))
    If oldRow > newRow Then
        ws.Range(ws.Cells(newRow + 1, 1), ws.Cells(oldRow, SUMMARY_COLUMNS)).ClearFormats
    ElseIf oldRow > SUMMARY_FIRST_ROW Then
        ws.Range(ws.Cells(SUMMARY_FIRST_ROW, 1), ws.Cells(SUMMARY_FIRST_ROW, SUMMARY_COLUMNS)).Copy Destination:=ws.Range(ws.Cells(oldRow, 1), ws.Cells(oldRow, SUMMARY_COLUMNS))
    Else
        ws.Range(ws.Cells(oldRow, 1), ws.Cells(oldRow, SUMMARY_COLUMNS)).ClearFormats
    End If
End Sub


' The Prices sheet: per album the span on each site, in the site's currency and in kroner, each a link
' to the album on the site with a ScreenTip telling when the prices were fetched; then the notes and the
' issues. A plain range, not a table, since every site repeats the headings [EUR] and [DKK]; it gets a
' sheet filter of its own, with the criteria LiftPricesFilter kept.
Private Sub FillPrices()
    Dim ws As Worksheet, heads As Variant, data As Variant, sites As Long, rows As Long, cols As Long
    Dim out() As Variant, r As Long, s As Long, c As Long, src As Long, h0 As Long, d0 As Long, d1 As Long
    Dim cell As Range, text As String, url As String, tip As String, notesCol As Long, issuesCol As Long

    Set ws = ThisWorkbook.Worksheets(SHEET_PRICES)
    heads = As2D(Application.Run("MCR_GetPriceHeadings"))
    If Not IsArray(heads) Then Err.Raise vbObjectError + 1, ADDIN_NAME, CStr(heads)
    h0 = LBound(heads, 1)
    sites = UBound(heads, 1) - h0 + 1
    cols = PRICES_FIXED_COLUMNS + 2 * sites + PRICES_LAST_COLUMNS
    notesCol = cols - 1
    issuesCol = cols

    ' Headings: written on every fill, since a site's currency comes from its prices
    ws.Rows(PRICES_SITE_ROW).UnMerge
    ws.Range(ws.Cells(PRICES_SITE_ROW, 1), ws.Cells(PRICES_HEADER_ROW, cols + 2 * sites)).ClearContents
    ws.Rows(PRICES_SITE_ROW).Borders(xlEdgeBottom).LineStyle = xlNone
    ws.Cells(PRICES_HEADER_ROW, 1).Resize(1, PRICES_FIXED_COLUMNS).Value = Array("Artist", "Album", "Year", "Media")
    For s = 0 To sites - 1
        c = PRICES_FIXED_COLUMNS + 1 + 2 * s
        With ws.Range(ws.Cells(PRICES_SITE_ROW, c), ws.Cells(PRICES_SITE_ROW, c + 1))
            .Merge
            .Value = heads(h0 + s, LBound(heads, 2))
            .HorizontalAlignment = xlCenter
            .Font.Bold = True
        End With
        ws.Cells(PRICES_HEADER_ROW, c).Value = "[" & heads(h0 + s, LBound(heads, 2) + 1) & "]"
        ws.Cells(PRICES_HEADER_ROW, c + 1).Value = "[DKK]"
        ws.Range(ws.Cells(PRICES_HEADER_ROW, c), ws.Cells(PRICES_HEADER_ROW, c + 1)).HorizontalAlignment = xlRight
    Next s
    ws.Cells(PRICES_HEADER_ROW, notesCol).Value = "Notes"
    ws.Cells(PRICES_HEADER_ROW, issuesCol).Value = "Issues"
    With ws.Range(ws.Cells(PRICES_HEADER_ROW, 1), ws.Cells(PRICES_HEADER_ROW, cols))
        .Font.Bold = True
        .Borders(xlEdgeBottom).LineStyle = xlContinuous
    End With

    data = As2D(Application.Run("MCR_GetPriceTable"))
    If Not IsArray(data) Then
        If Left$(CStr(data), Len(ERROR_PREFIX)) = ERROR_PREFIX Then Err.Raise vbObjectError + 1, ADDIN_NAME, CStr(data)
        Exit Sub ' No albums yet
    End If

    d0 = LBound(data, 1): d1 = LBound(data, 2)
    rows = UBound(data, 1) - d0 + 1
    ReDim out(1 To rows, 1 To cols)
    For r = 1 To rows
        For c = 1 To PRICES_FIXED_COLUMNS
            out(r, c) = data(d0 + r - 1, d1 + c - 1)
        Next c
        For s = 0 To sites - 1
            src = d1 + PRICES_FIXED_COLUMNS + PRICES_COLUMNS_PER_SITE * s
            out(r, PRICES_FIXED_COLUMNS + 1 + 2 * s) = data(d0 + r - 1, src)
            out(r, PRICES_FIXED_COLUMNS + 2 + 2 * s) = data(d0 + r - 1, src + 1)
        Next s
        src = d1 + PRICES_FIXED_COLUMNS + PRICES_COLUMNS_PER_SITE * sites
        out(r, notesCol) = data(d0 + r - 1, src)
        out(r, issuesCol) = data(d0 + r - 1, src + 1)
    Next r

    With ws.Range(ws.Cells(PRICES_HEADER_ROW + 1, 1), ws.Cells(PRICES_HEADER_ROW + rows, cols))
        .NumberFormat = "@" ' As on Albums: never a date or a formula
        .Value = BlankEmptyText(out)
        ThisWorkbook.Names.Add Name:="data_Prices", RefersTo:="='" & SHEET_PRICES & "'!" & .Address
    End With

    ' The links: one per price cell of an album found on the site
    For r = 1 To rows
        For s = 0 To sites - 1
            src = d1 + PRICES_FIXED_COLUMNS + PRICES_COLUMNS_PER_SITE * s
            url = CStr(data(d0 + r - 1, src + 2))
            tip = CStr(data(d0 + r - 1, src + 3))
            If Len(url) > 0 Then
                For c = 0 To 1
                    Set cell = ws.Cells(PRICES_HEADER_ROW + r, PRICES_FIXED_COLUMNS + 1 + 2 * s + c)
                    text = CStr(cell.Value)
                    If Len(text) = 0 Then text = NO_PRICE
                    ws.Hyperlinks.Add Anchor:=cell, Address:=url, ScreenTip:=tip, TextToDisplay:=text
                Next c
            End If
        Next s
    Next r
    ws.Range(ws.Cells(PRICES_HEADER_ROW + 1, PRICES_FIXED_COLUMNS + 1), ws.Cells(PRICES_HEADER_ROW + rows, notesCol - 1)).HorizontalAlignment = xlRight

    ' Last, the filter over the heading row and the data rows, with the criteria it had before they were deleted
    m_Step = "filtering the Prices sheet"
    If ws.AutoFilterMode Then ws.AutoFilterMode = False
    With ws.Range(ws.Cells(PRICES_HEADER_ROW, 1), ws.Cells(PRICES_HEADER_ROW + rows, cols))
        .AutoFilter
        RestoreFilters .Cells, m_PricesFilters
    End With
End Sub


' The Master Data sheet: the price settings in effect, the price sources, the currencies, the condition
' scale and the notices, each from the add-in. Laid out anew on every fill; never printed.
Private Sub FillMasterData()
    Dim ws As Worksheet, r As Long

    Set ws = ThisWorkbook.Worksheets(SHEET_MASTER)
    r = MASTER_FIRST_ROW
    r = WriteMasterTable(ws, r, "Price settings, from MCReporting.ini", Array("Setting", "Value"), "Settings")
    r = WriteMasterTable(ws, r, "Price sources", Array("Site", "Address", "Currency", "Condition", "Calls per minute", "Releases per album", "Albums priced", "Not found", "Last fetch"), "Sources")
    r = WriteMasterTable(ws, r, "Currencies", Array("Code", "Name", "DKK per unit", "Rate date", "Source"), "Currencies")
    r = WriteMasterTable(ws, r, "Condition scale (the Tradera conditions are an estimate)", Array("Code", "Discogs", "Tradera", "Used"), "Conditions")
    r = WriteMasterTable(ws, r, "Notices", Empty, "Notice")
    ThisWorkbook.Names.Add Name:="data_" & NAME_MASTER, RefersTo:="='" & SHEET_MASTER & "'!$A$" & MASTER_FIRST_ROW & ":$I$" & (r - 1)
End Sub


' Writes one Master Data table at row r: its title, its headings, and its rows. Returns the row after it and a blank row.
Private Function WriteMasterTable(ws As Worksheet, ByVal r As Long, title As String, headings As Variant, table As String) As Long
    Dim data As Variant, rows As Long, cols As Long

    ws.Cells(r, 1).Value = title
    ws.Cells(r, 1).Font.Bold = True
    ws.Cells(r, 1).Font.Size = 12
    r = r + 1
    If IsArray(headings) Then
        With ws.Cells(r, 1).Resize(1, UBound(headings) - LBound(headings) + 1)
            .Value = headings
            .Font.Bold = True
            .Borders(xlEdgeBottom).LineStyle = xlContinuous
        End With
        r = r + 1
    End If

    data = As2D(Application.Run("MCR_GetMasterData", table))
    If IsArray(data) Then
        rows = UBound(data, 1) - LBound(data, 1) + 1
        cols = UBound(data, 2) - LBound(data, 2) + 1
        With ws.Cells(r, 1).Resize(rows, cols)
            .Value = BlankEmptyText(data)
            .HorizontalAlignment = xlLeft
        End With
        r = r + rows
    Else
        ws.Cells(r, 1).Value = IIf(Len(CStr(data)) > 0, CStr(data), "None yet.")
        r = r + 1
    End If

    WriteMasterTable = r + 1
End Function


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
    Dim btn As Object, btnPrint As Object, btnPretty As Object, btnPrices As Shape, created As Boolean
    Dim chk As Object, issuesCol As Long

    ' Albums
    Set ws = GetOrAddSheet(SHEET_ALBUMS)
    ws.Unprotect
    EnsureHeading ws, ""

    ' Layout of 1.0.0: the table right below the heading rows. Room is made for the collection value.
    If ws.ListObjects.Count > 0 Then
        If ws.ListObjects(1).HeaderRowRange.Row = VALUE_ROW Then ws.Rows(VALUE_ROW).Insert
    End If
    EnsureValueRow ws, ""

    If ws.ListObjects.Count = 0 Then
        cols = Array("Artist", "Album", "Year", "Media", "Borrowed", PRICE_SPAN_HEADING, "Issues")
        For i = 0 To UBound(cols)
            ws.Cells(HEADER_ROW, i + 1).Value = cols(i)
        Next i
        Set lo = ws.ListObjects.Add(xlSrcRange, ws.Range(ws.Cells(HEADER_ROW, 1), ws.Cells(HEADER_ROW + 1, UBound(cols) + 1)), , xlYes)
        lo.Name = TABLE_ALBUMS
        lo.TableStyle = "TableStyleLight1"
        ws.Columns("A:B").ColumnWidth = 40
        ws.Columns("C:E").ColumnWidth = 10
        ws.Columns("F").ColumnWidth = 16
        ws.Columns("G").ColumnWidth = 50
        ws.Columns("E").HorizontalAlignment = xlCenter
        ws.Columns("F").HorizontalAlignment = xlRight
    End If

    ' Layout of 1.0.0: no price span yet. It goes just before Issues.
    Set lo = ws.ListObjects(TABLE_ALBUMS)
    If Not HasListColumn(lo, PRICE_SPAN_HEADING) Then
        With lo.ListColumns.Add(Position:=lo.ListColumns("Issues").Index)
            .Name = PRICE_SPAN_HEADING
            .Range.EntireColumn.ColumnWidth = 16
            .Range.HorizontalAlignment = xlRight
        End With
    End If

    ' A Refresh Data button of its own in G1, beside the frozen heading rows and outside the table
    Set btn = EnsureButton(ws, "Refresh Data", "RefreshData", created)
    If created Then
        btn.Left = ws.Range("G1").Left
        btn.Top = ws.Range("G1").Top
    End If
    EnsureHelpButton ws, btn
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
    ' Layout of 1.0.0: the Media/Albums heading right below the heading rows. Room is made for the collection value.
    If (ws.Cells(VALUE_ROW, 2).Value = "Albums") And (ws.Cells(HEADER_ROW, 2).Value <> "Albums") Then ws.Rows(VALUE_ROW).Insert
    EnsureValueRow ws, SHEET_SUMMARY
    ' Albums marks a laid-out sheet: A5 is empty when the Media column is not used (FillSummary)
    If ws.Cells(HEADER_ROW, 2).Value <> "Albums" Then
        ws.Cells(HEADER_ROW, 1).Value = "Media"
        ws.Cells(HEADER_ROW, 2).Value = "Albums"
        ws.Range(ws.Cells(HEADER_ROW, 1), ws.Cells(HEADER_ROW, 2)).Font.Bold = True
        ws.Columns("A").ColumnWidth = 20
        ws.Columns("B").ColumnWidth = 10
    End If
    If ws.Cells(HEADER_ROW, 3).Value <> PRICE_SPAN_HEADING Then
        ws.Cells(HEADER_ROW, 3).Value = PRICE_SPAN_HEADING
        ws.Cells(HEADER_ROW, 3).Font.Bold = True
        ws.Columns("C").ColumnWidth = 16
        ws.Columns("C").HorizontalAlignment = xlRight
    End If
    EnsureHelpButton ws, Nothing
    SetPageSetup ws, "$1:$" & HEADER_ROW

    ' Prices, before Summary: Summary shows the prices in brief. Moved only when new, so the user's order stays.
    Set ws = GetOrAddSheet(SHEET_PRICES)
    ws.Unprotect
    If Len(ws.Range("A1").Value) = 0 Then
        ws.Move Before:=ThisWorkbook.Worksheets(SHEET_SUMMARY)
        Set ws = ThisWorkbook.Worksheets(SHEET_PRICES)
        CopyHeadingLook ws, VALUE_ROW
        ws.Columns("A:B").ColumnWidth = 40
        ws.Columns("C:D").ColumnWidth = 10
        ws.Columns("E:F").ColumnWidth = 14
        With ws.Columns("G:H") ' Notes and Issues
            .ColumnWidth = 30
            .WrapText = True
        End With
        AlignTop ws
    End If
    ' Layout of 1.1.0 before Notes: it goes left of Issues, with Issues' formatting
    issuesCol = HeadingColumn(ws, PRICES_HEADER_ROW, "Issues")
    If (issuesCol > 0) And (HeadingColumn(ws, PRICES_HEADER_ROW, "Notes") = 0) Then
        ' The whole column, so it takes Issues' column format. Never copy cell by cell down the sheet:
        ' that gives every one of its million rows a cell of its own and bloats the file.
        ws.Columns(issuesCol).Insert Shift:=xlToRight, CopyOrigin:=xlFormatFromRightOrBelow
        ws.Columns(issuesCol).ColumnWidth = ws.Columns(issuesCol + 1).ColumnWidth
        ws.Cells(PRICES_HEADER_ROW, issuesCol).Value = "Notes"
    End If
    EnsureHeading ws, SHEET_PRICES
    EnsureValueRow ws, SHEET_PRICES
    SetPageSetup ws, "$1:$" & PRICES_HEADER_ROW
    ' A Get Prices button of its own in G1, as Refresh Data on Albums
    Set btnPrices = EnsurePriceButton(ws, ThisWorkbook.Worksheets(SHEET_ALBUMS).Buttons(1), created)
    If created Then
        btnPrices.Left = ws.Range("G1").Left
        btnPrices.Top = ws.Range("G1").Top
    End If
    EnsureHelpButton ws, btnPrices

    ' Master Data, last: never printed
    Set ws = GetOrAddSheet(SHEET_MASTER)
    ws.Unprotect
    If Len(ws.Range("A1").Value) = 0 Then
        CopyHeadingLook ws, 3
        ws.Columns("A").ColumnWidth = 32
        ws.Columns("B").ColumnWidth = 40
        ws.Columns("C:I").ColumnWidth = 14
        AlignTop ws
    End If
    EnsureHeading ws, NAME_MASTER
    EnsureHelpButton ws, Nothing
    If ws.Index <> ThisWorkbook.Worksheets.Count Then ws.Move After:=ThisWorkbook.Worksheets(ThisWorkbook.Worksheets.Count)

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
    If btn.Top < ws.Cells(START_FIRST_ROW, 1).Top Then
        btn.Left = ws.Cells(START_FIRST_ROW, 1).Left
        btn.Top = ws.Cells(START_FIRST_ROW, 1).Top
        co.Left = btn.Left
        co.Top = btn.Top + btn.Height + 12
    End If
    ' Get Prices and the print buttons always in the same row as Refresh Data, to its right
    Set btnPrices = EnsurePriceButton(ws, btn, created)
    btnPrices.Left = btn.Left + btn.Width + 8
    btnPrices.Top = btn.Top
    Set btnPrint = EnsureButton(ws, "Print Complete", "PrintComplete", created)
    btnPrint.Left = btnPrices.Left + btnPrices.Width + 8
    btnPrint.Top = btn.Top
    Set btnPretty = EnsureButton(ws, "Print Pretty", "PrintPretty", created)
    btnPretty.Left = btnPrint.Left + btnPrint.Width + 8
    btnPretty.Top = btn.Top
    EnsureHelpButton ws, btnPretty

    ' Include Prices under the print buttons; the chart moves down if it is in the way
    Set chk = EnsureIncludePrices(ws)
    chk.Left = btnPrint.Left
    chk.Top = btn.Top + btn.Height + 4
    If co.Top < chk.Top + chk.Height + 8 Then co.Top = chk.Top + chk.Height + 8
End Sub


' The sheet's Help button, always the rightmost: right of after, or on a sheet without other buttons
' (after is Nothing) right of the title in A1, which may be merged across several columns.
Private Sub EnsureHelpButton(ws As Worksheet, ByVal after As Object)
    Dim btn As Object, created As Boolean

    Set btn = EnsureButton(ws, "Help", "ShowHelp", created)
    If Not after Is Nothing Then
        btn.Left = after.Left + after.Width + 8
        btn.Top = after.Top
    Else
        With ws.Range("A1").MergeArea
            btn.Left = .Left + .Width + 8
            btn.Top = .Top
        End With
    End If
End Sub


' The Include Prices checkbox on Start, added unchecked if missing. Unlocked, so it can be clicked on the
' protected sheet; its value is saved with the workbook.
Private Function EnsureIncludePrices(ws As Worksheet) As Object
    On Error Resume Next
    Set EnsureIncludePrices = ws.CheckBoxes(CHECKBOX_INCLUDE_PRICES)
    On Error GoTo 0
    If EnsureIncludePrices Is Nothing Then
        Set EnsureIncludePrices = ws.CheckBoxes.Add(0, 0, BUTTON_WIDTH, 16)
        With EnsureIncludePrices
            .Name = CHECKBOX_INCLUDE_PRICES
            .Caption = "Include Prices"
            .Value = xlOff
        End With
    End If
    With EnsureIncludePrices
        .PrintObject = False
        .Placement = xlMove
        .Locked = False
    End With
End Function


' A new sheet's cells are aligned to the top, as wrapped Notes and Issues make rows high; the status
' line in row 3 stays in the middle. Row 4, the collection value, is set by FormatValueRow.
Private Sub AlignTop(ws As Worksheet)
    ws.Cells.VerticalAlignment = xlTop
    ws.Rows(3).VerticalAlignment = xlCenter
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

    Set EnsureButton = ws.Buttons.Add(0, 0, BUTTON_WIDTH, BUTTON_HEIGHT)
    With EnsureButton
        .Caption = caption
        .OnAction = macro
        .PrintObject = False
        .Placement = xlMove
    End With
    created = True
End Function


' Returns the sheet's Get Prices button, adding it if missing; created tells which. A shape, not a form
' button, since it fills green with the progress. It takes its font from look, a form button, and is
' otherwise drawn to resemble one.
Private Function EnsurePriceButton(ws As Worksheet, look As Object, ByRef created As Boolean) As Shape
    created = False
    On Error Resume Next
    Set EnsurePriceButton = ws.Shapes(SHAPE_GET_PRICES)
    On Error GoTo 0
    If EnsurePriceButton Is Nothing Then
        Set EnsurePriceButton = ws.Shapes.AddShape(msoShapeRectangle, 0, 0, BUTTON_WIDTH, BUTTON_HEIGHT)
        EnsurePriceButton.Name = SHAPE_GET_PRICES
        created = True
    End If

    ' The look on every start, so a button made by an earlier edition gets it too
    With EnsurePriceButton
        .OnAction = "GetPrices"
        .Placement = xlMove
        .DrawingObject.PrintObject = False
        .Line.ForeColor.RGB = COLOR_BUTTON_LINE
        .Line.Weight = 0.75
        ' The raised edge of a form button: a hard dark shadow to the lower right
        With .Shadow
            .Visible = msoTrue
            .ForeColor.RGB = COLOR_BUTTON_SHADOW
            .Transparency = 0
            .Blur = 0
            .Size = 100
            .OffsetX = 1
            .OffsetY = 1
        End With
        With .TextFrame2
            .WordWrap = msoFalse
            .AutoSize = msoAutoSizeNone
            .MarginLeft = 2: .MarginRight = 2
            .MarginTop = 0: .MarginBottom = 0 ' Room for the two lines of the progress
            .VerticalAnchor = msoAnchorMiddle
            .TextRange.ParagraphFormat.Alignment = msoAlignCenter
            .TextRange.Font.Name = look.Font.Name
            .TextRange.Font.Size = look.Font.Size
            .TextRange.Font.Fill.ForeColor.RGB = vbBlack
        End With
    End With
    If created Then SetPriceButton EnsurePriceButton, PRICES_CAPTION, 0
End Function


' Shows the progress on one Get Prices button: the caption, and the share done filled green from the left.
Private Sub SetPriceButton(btn As Shape, caption As String, ByVal share As Double)
    btn.TextFrame2.TextRange.Text = caption
    With btn.Fill
        If share <= 0 Or share >= 1 Then
            .Solid
            .ForeColor.RGB = IIf(share >= 1, COLOR_PROGRESS, COLOR_BUTTON)
        Else
            ' Two stops on top of each other give a sharp edge instead of a fade
            .ForeColor.RGB = COLOR_PROGRESS
            .BackColor.RGB = COLOR_BUTTON
            .TwoColorGradient msoGradientVertical, 1
            .GradientAngle = 0 ' Left to right
            .GradientStops.Insert COLOR_PROGRESS, share, 0, 2
            .GradientStops.Insert COLOR_BUTTON, share + 0.001, 0, 3
        End If
    End With
End Sub


' Shows the progress on the Get Prices buttons on Start and Prices.
Private Sub ShowPriceProgress(caption As String, ByVal share As Double)
    Dim sheetName As Variant, btn As Shape

    For Each sheetName In Array(SHEET_START, SHEET_PRICES)
        Set btn = Nothing
        On Error Resume Next
        Set btn = ThisWorkbook.Worksheets(sheetName).Shapes(SHAPE_GET_PRICES)
        On Error GoTo 0
        If Not btn Is Nothing Then SetPriceButton btn, caption, share
    Next sheetName
End Sub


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


' Row 4 of Albums, Summary and Prices: the collection value, as a data_ name. A new row gets the look
' of the status line above it once; later formatting is the user's.
Private Sub EnsureValueRow(ws As Worksheet, namePrefix As String)
    Dim nm As Name

    On Error Resume Next
    Set nm = ThisWorkbook.Names("data_" & namePrefix & "Value")
    On Error GoTo 0
    If Not nm Is Nothing Then Exit Sub

    ws.Rows(VALUE_ROW - 1).Copy Destination:=ws.Rows(VALUE_ROW)
    ws.Rows(VALUE_ROW).ClearContents
    ThisWorkbook.Names.Add Name:="data_" & namePrefix & "Value", RefersTo:="='" & ws.Name & "'!$A$" & VALUE_ROW
End Sub


' A new sheet gets the heading look of Albums: its first rows, A to F, with their heights. Only the
' look: the contents are emptied, and EnsureHeading writes the title.
Private Sub CopyHeadingLook(ws As Worksheet, ByVal lastRow As Long)
    Dim albums As Worksheet, r As Long

    Set albums = ThisWorkbook.Worksheets(SHEET_ALBUMS)
    albums.Range(albums.Cells(1, 1), albums.Cells(lastRow, 6)).Copy Destination:=ws.Range("A1")
    ws.Range(ws.Cells(1, 1), ws.Cells(lastRow, 6)).ClearContents
    For r = 1 To lastRow
        ws.Rows(r).RowHeight = albums.Rows(r).RowHeight
    Next r
End Sub


' The collection value is centred in a row two lines high, for air above and below. Skips a missing name.
Private Sub FormatValueRow(nameText As String)
    Dim rng As Range

    On Error Resume Next
    Set rng = ThisWorkbook.Names(nameText).RefersToRange
    On Error GoTo 0
    If rng Is Nothing Then Exit Sub

    With rng.MergeArea
        .WrapText = True
        .VerticalAlignment = xlCenter
    End With
    rng.EntireRow.RowHeight = 2 * rng.Worksheet.StandardHeight + 2
End Sub


Private Function HasListColumn(lo As ListObject, heading As String) As Boolean
    Dim col As ListColumn

    For Each col In lo.ListColumns
        If col.Name = heading Then HasListColumn = True: Exit Function
    Next col
End Function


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


' True if EnsureLayout has brought the workbook up to this version: the table below the collection
' value, with its price span, and the Prices and Master Data sheets, Prices with Notes left of Issues.
Private Function LayoutIsCurrent() As Boolean
    Dim lo As ListObject, ws As Worksheet, prices As Worksheet

    Set lo = ThisWorkbook.Worksheets(SHEET_ALBUMS).ListObjects(TABLE_ALBUMS)
    If lo.HeaderRowRange.Row <> HEADER_ROW Then Exit Function
    If Not HasListColumn(lo, PRICE_SPAN_HEADING) Then Exit Function
    On Error Resume Next
    Set prices = ThisWorkbook.Worksheets(SHEET_PRICES)
    Set ws = ThisWorkbook.Worksheets(SHEET_MASTER)
    On Error GoTo 0
    If (prices Is Nothing) Or (ws Is Nothing) Then Exit Function
    ' Before the first fill the headings are not written yet; after it, Notes must be there
    If (HeadingColumn(prices, PRICES_HEADER_ROW, "Issues") > 0) And (HeadingColumn(prices, PRICES_HEADER_ROW, "Notes") = 0) Then Exit Function
    LayoutIsCurrent = True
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
