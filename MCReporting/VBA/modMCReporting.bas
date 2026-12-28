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

Private Declare PtrSafe Sub Sleep Lib "kernel32" (ByVal milliseconds As Long)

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
' The Help buttons' page; each sheet opens its own section (HelpAddress)
Private Const HELP_URL As String = "https://github.com/hardolf/JRiver.MediaCenter/wiki/MCReporting-User-Manual"
Private Const CHECKBOX_INCLUDE_PRICES As String = "chkIncludePrices"
Private Const CHECKBOX_INCLUDE_NOTES As String = "chkIncludeNotes"
Private Const HEADER_ROW As Long = 5 ' Below the three heading rows and the collection value in row 4
Private Const VALUE_ROW As Long = 4 ' The collection value, on Albums, Summary and Prices
Private Const START_FIRST_ROW As Long = 5 ' Start has no value row: its buttons go right below the heading
Private Const SUMMARY_SITE_ROW As Long = 6 ' Media, Albums and the sites, below Price Span [<home currency>] in HEADER_ROW
Private Const SUMMARY_FIRST_ROW As Long = 7 ' Below the Media/Albums heading in SUMMARY_SITE_ROW
Private Const SUMMARY_COLUMNS As Long = 5 ' Media, Albums, and the span on each site in SUMMARY_SITES
Private Const SUMMARY_SITES As String = "Discogs,Tradera,eBay" ' Columns C on; a site not built yet stays empty
Private Const SUMMARY_HIDDEN_SITES As String = "eBay" ' Its column is kept, but hidden: not in 1.1.0
Private Const PRICES_SITE_ROW As Long = 5 ' The site names, each over its pair of columns
Private Const PRICES_HEADER_ROW As Long = 6 ' Artist ... [EUR] [<home currency>] ... Issues
Private Const PRICES_FIXED_COLUMNS As Long = 4 ' Artist, Album, Year, Media
Private Const PRICES_COLUMNS_PER_SITE As Long = 4 ' From MCR_GetPriceTable: span, span in the home currency, address, ScreenTip
Private Const PRICES_LAST_COLUMNS As Long = 2 ' Notes and Issues, right of the sites
Private Const PRICES_HEADING_SIZE As Long = 14 ' Points, of a new heading
Private Const MASTER_FIRST_ROW As Long = 5
' The price span heading on Albums and Summary is followed by the home currency, such as "Price Span [DKK]"
Private Const PRICE_SPAN_HEADING As String = "Price Span"
' Found in the add-in's note on the headings marked *, so SetHeadingNote knows the note as its own
Private Const HOME_NOTE_SIGN As String = "has no exchange rate from the European Central Bank"
' The notes on the price span headings start with this, which tells them from a note of the user's own
Private Const SPAN_NOTE_SIGN As String = "Price Span: "
Private Const SPAN_NOTE_ALBUMS As String = "the lowest and highest price found for the album on all price sites, in your own currency. " & _
    "Discogs: price suggestions for the releases priced. Tradera: the low and high quartile of what copies sold for, " & _
    "or the lowest and highest with fewer than four sales."
Private Const SPAN_NOTE_SUMMARY As String = "the sum of the albums' lowest prices and the sum of their highest prices, per media and site. " & _
    "A set of discs counts once, and albums without a price are left out."
Private Const PRICES_RUNNING As String = "Get Prices is in progress. The prices shown are updated when it ends..." ' Also true while paused
Private Const NO_PRICE As String = "-" ' Shown, as a link to the site, where an album was found but has no price
Private Const NOT_PRICED As String = "n/a" ' Shown where the site does not price such an album, or it is excluded
Private Const BUTTON_WIDTH As Single = 110 ' Every button, so they line up; fits the longest caption
Private Const BUTTON_HEIGHT As Single = 28
Private Const CHECKBOX_WIDTH As Single = 160 ' Fits the longest caption
Private Const SHAPE_GET_PRICES As String = "btnGetPrices"
Private Const PRICES_CAPTION As String = "Get Prices"
Private Const COLOR_BUTTON As Long = &HF0F0F0 ' The grey of a form button, Windows' button face
Private Const COLOR_BUTTON_LINE As Long = &HA0A0A0
Private Const COLOR_BUTTON_SHADOW As Long = &H696969
Private Const COLOR_PROGRESS As Long = &H50D092 ' Green, RGB(146, 208, 80)
Private Const COLOR_BAND As Long = &HD9D9D9 ' The grey rows of Albums' table style, TableStyleLight1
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
    FillData True
    SelectTopCells
    StartUp = True
End Function


' Selects A1 on every sheet, scrolled to the top, and shows Start: how the workbook is handed to the user.
Private Sub SelectTopCells()
    Dim sheetName As Variant

    Application.ScreenUpdating = False
    For Each sheetName In Array(SHEET_ALBUMS, SHEET_PRICES, SHEET_SUMMARY, SHEET_MASTER, SHEET_START)
        Application.Goto Reference:=ThisWorkbook.Worksheets(sheetName).Range("A1"), Scroll:=True
        ActiveWindow.ScrollRow = 1 ' Below frozen headings: their first row of data
    Next sheetName
    Application.ScreenUpdating = True
End Sub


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


' The Get Prices buttons on Start and Prices: starts fetching prices in the background and shows Prices, or,
' while it runs, asks whether to pause, resume or stop it. PriceJobProgress gets the progress.
Public Sub GetPrices()
    Dim msg As String, starting As Boolean

    ShowPriceButtonPressed
    If Not LoadAddIn() Then Exit Sub
    If m_Refreshing Then
        MsgBox "Get Prices is unavailable while Refresh Data runs. Wait for it to finish.", vbInformation, ADDIN_NAME
        Exit Sub
    End If

    starting = (Len(CStr(Application.Run("MCR_GetPriceJobState"))) = 0)
    msg = CStr(Application.Run("MCR_GetPrices", "'" & ThisWorkbook.Name & "'!PriceJobProgress"))
    If Len(msg) = 0 Then m_PriceJobActive = True ' Started, or the dialog was shown for the running one
    If starting And (Len(msg) = 0) Then ' Not if it could not start
        ShowPricesRunning
        ThisWorkbook.Worksheets(SHEET_PRICES).Activate
    End If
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


' The user manual's section about a sheet; GitHub names it after the heading: #start, #master-data.
Private Function HelpAddress(ByVal sheetName As String) As String
    Select Case sheetName
        Case SHEET_START, SHEET_ALBUMS, SHEET_PRICES, SHEET_SUMMARY, SHEET_MASTER
            HelpAddress = HELP_URL & "#" & Replace(LCase$(sheetName), " ", "-")
        Case Else
            HelpAddress = HELP_URL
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


' The Print Report button: Start, Albums and Summary in their tab order, and Prices if Include Prices is
' checked, as one print job. Unchecked, no prices are printed at all: the Price Span columns and the collection
' value on Albums and Summary are left out too. Include Notes and Issues unchecked leaves out the Issues
' columns, the Notes column and the red marking.
' Shows the classic Print Preview of the sheets, grouped so the page numbers run on across them. It waits until
' the preview closes, which the File > Print page does not, so what was hidden is always put back, also on
' cancel or error.
Public Sub PrintComplete()
    Dim lo As ListObject, ws As Worksheet, summary As Worksheet, sheetNames() As String, n As Long
    Dim withPrices As Boolean, withNotes As Boolean, leftOut As New Collection, part As Variant, heading As Variant
    Dim errNumber As Long, errDescription As String, c As Long, wasSaved As Boolean

    wasSaved = ThisWorkbook.Saved
    Set lo = ThisWorkbook.Worksheets(SHEET_ALBUMS).ListObjects(TABLE_ALBUMS)
    Set summary = ThisWorkbook.Worksheets(SHEET_SUMMARY)
    withPrices = IsChecked(CHECKBOX_INCLUDE_PRICES)
    withNotes = IsChecked(CHECKBOX_INCLUDE_NOTES)

    ' The columns and rows left out, each with its state before, so it is put back as the user left it
    If Not withPrices Then
        AddLeftOut leftOut, PriceSpanColumn(lo).Range.EntireColumn
        For c = 3 To SUMMARY_COLUMNS
            AddLeftOut leftOut, summary.Columns(c)
        Next c
        AddLeftOut leftOut, lo.Parent.Rows(VALUE_ROW)
        AddLeftOut leftOut, summary.Rows(VALUE_ROW)
    End If
    If Not withNotes Then
        AddLeftOut leftOut, lo.ListColumns("Issues").Range.EntireColumn
        If withPrices Then
            Set ws = ThisWorkbook.Worksheets(SHEET_PRICES)
            For Each heading In Array("Notes", "Issues")
                c = HeadingColumn(ws, PRICES_HEADER_ROW, CStr(heading))
                If c > 0 Then AddLeftOut leftOut, ws.Columns(c)
            Next heading
        End If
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
    If leftOut.Count > 0 Then
        m_Step = "hiding what is not printed"
        Application.ScreenUpdating = False
        SetProtection False
        For Each part In leftOut
            part(0).Worksheet.Activate
            part(0).Hidden = True
        Next part
        If (Not withNotes) And (Not lo.DataBodyRange Is Nothing) Then lo.DataBodyRange.FormatConditions.Delete
    End If
    m_Step = "printing"
    Application.ScreenUpdating = True
    ThisWorkbook.Worksheets(sheetNames).Select
    ActiveWindow.SelectedSheets.PrintPreview
Finally:
    ' Saved first, since On Error Resume Next clears it
    errNumber = Err.Number: errDescription = Err.Description
    On Error Resume Next
    ' Each sheet is changed while it is the active one, then Start is shown: changing a sheet behind another
    ' made Excel draw that sheet's buttons on Start and leave out Start's own buttons and chart
    Application.ScreenUpdating = False
    ThisWorkbook.Worksheets(SHEET_ALBUMS).Select ' Also ungroups the sheets
    If leftOut.Count > 0 Then
        SetProtection False
        For Each part In leftOut
            part(0).Worksheet.Activate
            part(0).Hidden = part(1)
        Next part
        lo.Parent.Activate
        If Not withNotes Then AddRedMarking lo
        SetProtection True
    End If
    ThisWorkbook.Worksheets(SHEET_START).Select
    Application.ScreenUpdating = True
    ThisWorkbook.Saved = wasSaved ' Everything is put back
    On Error GoTo 0
    If errNumber <> 0 Then MsgBox ERROR_PREFIX & errDescription & vbNewLine & vbNewLine & "(While " & m_Step & ".)", vbCritical, ADDIN_NAME
End Sub


' Adds an entire column or row to those left out of a print, as Array(range, hidden before).
Private Sub AddLeftOut(ByVal leftOut As Collection, ByVal rng As Range)
    leftOut.Add Array(rng, rng.Hidden)
End Sub


' True if the checkbox on Start is checked.
Private Function IsChecked(ByVal checkBoxName As String) As Boolean
    On Error Resume Next ' Missing until EnsureLayout has run
    IsChecked = (ThisWorkbook.Worksheets(SHEET_START).CheckBoxes(checkBoxName).Value = xlOn)
End Function


' The column of a heading in a row of a sheet, or 0 if it is not there.
Private Function HeadingColumn(ws As Worksheet, ByVal row As Long, ByVal heading As String) As Long
    Dim found As Range

    ' xlFormulas, since xlValues skips hidden columns, and the headings are plain text
    Set found = ws.Rows(row).Find(What:=heading, LookIn:=xlFormulas, LookAt:=xlWhole, MatchCase:=False)
    If Not found Is Nothing Then HeadingColumn = found.Column
End Function


' Database and INI file -> sheets. The data is never saved, so filling it is no change to the workbook: it stays
' marked as it was, and Excel asks to save it on closing only if the user changed something. unchanged tells that
' there is nothing to save, at the start and right after a save, whatever the workbook is marked as.
Public Sub FillData(Optional ByVal unchanged As Boolean = False)
    Dim ws As Worksheet, lo As ListObject, data As Variant, refreshed As String, rows As Long
    Dim owner As String, status As String, prefix As Variant, filters As Collection, unused As String
    Dim totals As String, title As String, version As String, wasSaved As Boolean

    wasSaved = unchanged Or ThisWorkbook.Saved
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
    m_Step = "filling the currency headings": SetPriceSpanHeadings HomeCurrencyCode(), HomeCurrencyNote()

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
    If IsArray(data) Then
        SetDataName "data_Status", status & vbLf & "Double-click a heading to sort."
        FormatStatusRow "data_Status" ' Again, for the line just added
    End If
    If m_PriceJobActive Then ShowPricesRunning ' Saved while Get Prices runs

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
Finally:
    ReraiseAfterProtect
    Application.ScreenUpdating = True
    ThisWorkbook.Saved = wasSaved ' Last, since protecting a sheet marks the workbook as changed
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
' and after a print without Notes and Issues, which takes it off.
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
' af is a table's or a sheet's AutoFilter, or Nothing.
Private Function LiftFilters(ByVal af As AutoFilter) As Collection
    Set LiftFilters = FilterCriteria(af)
    If af Is Nothing Then Exit Function
    If af.FilterMode Then af.ShowAllData
End Function


' The criteria of every filtered column, the filter left as it is. Each item is
' Array(field, Criteria1, Operator, Criteria2); Criteria1 is Empty if it cannot be saved.
Private Function FilterCriteria(ByVal af As AutoFilter) As Collection
    Dim saved As New Collection, i As Long, f As Excel.Filter, crit1 As Variant, crit2 As Variant

    Set FilterCriteria = saved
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
End Function


' The active filter as one text, such as "Media: 7 =CD =Vinyl", to tell whether two sheets have the same one;
' empty without a filter. By heading, since the columns of Albums and Prices differ.
Private Function FilterText(ByVal af As AutoFilter) As String
    Dim f As Variant, crit As Variant

    For Each f In FilterCriteria(af)
        FilterText = FilterText & af.Range.Cells(1, f(0)).Value & ": " & f(2)
        If IsArray(f(1)) Then ' Several values ticked in the list
            For Each crit In f(1)
                FilterText = FilterText & " " & crit
            Next crit
        Else
            FilterText = FilterText & " " & f(1)
        End If
        FilterText = FilterText & " " & f(3) & vbLf
    Next f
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
    Dim spans As Object, siteColumn As Object, c As Long, j As Long, heads As Variant, notes As Object

    Set ws = ThisWorkbook.Worksheets(SHEET_SUMMARY)
    Set media = CreateObject("Scripting.Dictionary")
    Set spans = CreateObject("Scripting.Dictionary") ' Media & "|" & site -> price span; media "" is the total
    Set siteColumn = CreateObject("Scripting.Dictionary") ' Site -> its column of the data, from the first row

    ' The first row names the sites; each column of the sheet takes the span of the site in its heading
    data = As2D(Application.Run("MCR_GetPriceSpansByMedia"))
    If IsArray(data) Then
        For j = LBound(data, 2) + 1 To UBound(data, 2)
            siteColumn(LCase$(CStr(data(LBound(data, 1), j)))) = j
        Next j
        For i = LBound(data, 1) + 1 To UBound(data, 1)
            For j = LBound(data, 2) + 1 To UBound(data, 2)
                spans(CStr(data(i, LBound(data, 2))) & "|" & LCase$(CStr(data(LBound(data, 1), j)))) = CStr(data(i, j))
            Next j
        Next i
    End If

    ' The note on each site heading, as on Prices; a site not shown there loses the note it had
    Set notes = CreateObject("Scripting.Dictionary")
    heads = As2D(Application.Run("MCR_GetPriceHeadings"))
    If IsArray(heads) Then
        For i = LBound(heads, 1) To UBound(heads, 1)
            notes(LCase$(CStr(heads(i, LBound(heads, 2))))) = CStr(heads(i, LBound(heads, 2) + 2))
        Next i
    End If
    For c = 3 To SUMMARY_COLUMNS
        SetSiteNote ws.Cells(SUMMARY_SITE_ROW, c), CStr(notes(LCase$(CStr(ws.Cells(SUMMARY_SITE_ROW, c).Value))))
    Next c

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
    ws.Cells(SUMMARY_SITE_ROW, 1).Value = IIf(mediaUsed, "Media", "")

    ' The Total row comes right below the media; its look moves with it before anything is written
    oldTotal = SummaryTotalRow()
    MoveTotalFormat ws, oldTotal, SUMMARY_FIRST_ROW + media.Count

    r = SUMMARY_FIRST_ROW
    For Each key In SortedKeys(media)
        ws.Cells(r, 1).Value = key
        ws.Cells(r, 2).Formula = "=COUNTIF(" & TABLE_ALBUMS & "[Media],A" & r & ")"
        FillSummarySpans ws, r, CStr(key), spans
        r = r + 1
    Next key
    ws.Cells(r, 1).Value = "Total"
    ws.Cells(r, 2).Formula = "=COUNTA(" & TABLE_ALBUMS & "[Artist])"
    FillSummarySpans ws, r, "", spans
    If oldTotal = 0 Then ws.Range(ws.Cells(r, 1), ws.Cells(r, SUMMARY_COLUMNS)).Font.Bold = True ' First fill: a default look

    ThisWorkbook.Names.Add Name:="data_Summary", RefersTo:="='" & SHEET_SUMMARY & "'!$A$" & SUMMARY_FIRST_ROW & ":$" & Split(ws.Cells(1, SUMMARY_COLUMNS).Address, "$")(1) & "$" & r

    ' The media only: Total keeps its own look
    m_Step = "banding the Summary sheet"
    BandRows ws, "bandSummary", SUMMARY_SITE_ROW, r - 1, SUMMARY_COLUMNS, 1

    m_Step = "drawing the chart"
    FillChart ws, SUMMARY_FIRST_ROW, r - 1
End Sub


' One row of Summary: the price span on each site, by the site in the heading of the column; "" for the total.
Private Sub FillSummarySpans(ws As Worksheet, ByVal r As Long, ByVal media As String, spans As Object)
    Dim c As Long

    For c = 3 To SUMMARY_COLUMNS
        ws.Cells(r, c).NumberFormat = "@"
        ws.Cells(r, c).Value = spans(media & "|" & LCase$(CStr(ws.Cells(SUMMARY_SITE_ROW, c).Value)))
    Next c
End Sub


' Every other row grey, from the first one below the heading row, as in the table on Albums. It counts the
' visible rows, so the bands stay alternate when a filter hides some. countColumn must have a value in every row.
' A conditional format, so the user's own formatting stays. Its formula is in a name in R1C1, so it does not depend
' on which cell is active, as a relative reference in FormatConditions.Add does.
Private Sub BandRows(ws As Worksheet, ByVal nameText As String, ByVal headRow As Long, ByVal lastRow As Long, ByVal cols As Long, ByVal countColumn As Long)
    Dim i As Long, cell As Range, look As Variant, formulaLocal As String

    ' The bands of the last fill; any other conditional format is the user's
    For i = ws.Cells.FormatConditions.Count To 1 Step -1
        If ws.Cells.FormatConditions(i).Type = xlExpression Then
            If ws.Cells.FormatConditions(i).Formula1 = "=" & nameText Then ws.Cells.FormatConditions(i).Delete
        End If
    Next i
    If lastRow <= headRow Then Exit Sub

    ' 103 counts the visible cells with a value, from the heading, which is never hidden, down to this row
    ' Names.Add takes the list separator of the user's Excel, such as ; in Denmark, even in RefersToR1C1. A cell takes
    ' the formula in English and gives it back as that Excel writes it: the one right of the headings, emptied again.
    Set cell = ws.Cells(headRow, cols + 2)
    look = cell.NumberFormat
    cell.NumberFormat = "General" ' In a text cell it would not be a formula
    cell.FormulaR1C1 = "=MOD(SUBTOTAL(103,'" & ws.Name & "'!R" & headRow & "C" & countColumn & ":RC" & countColumn & "),2)=0"
    formulaLocal = cell.FormulaR1C1Local
    cell.ClearContents
    cell.NumberFormat = look
    ThisWorkbook.Names.Add Name:=nameText, RefersToR1C1Local:=formulaLocal
    With ws.Range(ws.Cells(headRow + 1, 1), ws.Cells(lastRow, cols)).FormatConditions.Add(Type:=xlExpression, Formula1:="=" & nameText)
        .Interior.Color = COLOR_BAND
        .StopIfTrue = False
    End With
End Sub


' The first of the columns that has a value in every one of the rows, for BandRows to count; column 1 if none has.
Private Function FullColumn(ws As Worksheet, ByVal firstRow As Long, ByVal lastRow As Long, ByVal cols As Long) As Long
    Dim c As Long

    FullColumn = 1
    For c = 1 To cols
        If Application.WorksheetFunction.CountBlank(ws.Range(ws.Cells(firstRow, c), ws.Cells(lastRow, c))) = 0 Then
            FullColumn = c
            Exit Function
        End If
    Next c
End Function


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


' The Prices sheet: per album the span on each site, in the site's currency and in the home currency, each a link
' to the album on the site with a ScreenTip telling when the prices were fetched; then the notes and the
' issues. A plain range, not a table, since every site repeats the headings, such as [EUR] and [DKK]; it gets a
' sheet filter of its own, with the criteria LiftPricesFilter kept.
Private Sub FillPrices()
    Dim ws As Worksheet, heads As Variant, data As Variant, sites As Long, rows As Long, cols As Long
    Dim out() As Variant, r As Long, s As Long, c As Long, src As Long, h0 As Long, d0 As Long, d1 As Long
    Dim cell As Range, text As String, url As String, tip As String, notesCol As Long, issuesCol As Long, isNew As Boolean
    Dim home As String, homeNote As String

    Set ws = ThisWorkbook.Worksheets(SHEET_PRICES)
    home = HomeCurrencyCode()
    homeNote = HomeCurrencyNote()
    heads = As2D(Application.Run("MCR_GetPriceHeadings"))
    If Not IsArray(heads) Then Err.Raise vbObjectError + 1, ADDIN_NAME, CStr(heads)
    h0 = LBound(heads, 1)
    sites = UBound(heads, 1) - h0 + 1
    cols = PRICES_FIXED_COLUMNS + 2 * sites + PRICES_LAST_COLUMNS
    notesCol = cols - 1
    issuesCol = cols

    ' Headings: the text on every fill, since a site's currency comes from its prices; the look only when a
    ' heading is new, as later formatting is the user's
    isNew = (Len(ws.Cells(PRICES_HEADER_ROW, 1).Value) = 0)
    ws.Cells(PRICES_HEADER_ROW, 1).Resize(1, PRICES_FIXED_COLUMNS).Value = Array("Artist", "Album", "Year", "Media")
    For s = 0 To sites - 1
        c = PRICES_FIXED_COLUMNS + 1 + 2 * s
        If Len(ws.Cells(PRICES_SITE_ROW, c).Value) = 0 Then
            With ws.Range(ws.Cells(PRICES_SITE_ROW, c), ws.Cells(PRICES_SITE_ROW, c + 1))
                .Merge
                .Font.Bold = True
                .Font.Size = PRICES_HEADING_SIZE
            End With
            ' Centred, as a filter button would hide the end of a right-aligned currency
            ws.Range(ws.Cells(PRICES_SITE_ROW, c), ws.Cells(PRICES_HEADER_ROW, c + 1)).HorizontalAlignment = xlCenter
        End If
        ws.Cells(PRICES_SITE_ROW, c).Value = heads(h0 + s, LBound(heads, 2))
        SetSiteNote ws.Cells(PRICES_SITE_ROW, c), CStr(heads(h0 + s, LBound(heads, 2) + 2))
        ws.Cells(PRICES_HEADER_ROW, c).Value = "[" & heads(h0 + s, LBound(heads, 2) + 1) & "]"
        ws.Cells(PRICES_HEADER_ROW, c + 1).Value = "[" & home & "]"
        SetHeadingNote ws.Cells(PRICES_HEADER_ROW, c + 1), homeNote
    Next s
    ws.Cells(PRICES_HEADER_ROW, notesCol).Value = "Notes"
    ws.Cells(PRICES_HEADER_ROW, issuesCol).Value = "Issues"
    If isNew Then
        With ws.Range(ws.Cells(PRICES_HEADER_ROW, 1), ws.Cells(PRICES_HEADER_ROW, cols))
            .Font.Bold = True
            .Font.Size = PRICES_HEADING_SIZE
            .Borders(xlEdgeBottom).LineStyle = xlContinuous
        End With
    End If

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
            ElseIf Len(tip) > 0 Then
                ' Not priced: the cells link to themselves, only for the ScreenTip that tells why. They need a text,
                ' as Excel shows the ScreenTip over the text only.
                For c = 0 To 1
                    Set cell = ws.Cells(PRICES_HEADER_ROW + r, PRICES_FIXED_COLUMNS + 1 + 2 * s + c)
                    ws.Hyperlinks.Add Anchor:=cell, Address:="", SubAddress:="'" & SHEET_PRICES & "'!" & cell.Address(False, False), ScreenTip:=tip, TextToDisplay:=NOT_PRICED
                Next c
            End If
        Next s
    Next r
    ws.Range(ws.Cells(PRICES_HEADER_ROW + 1, PRICES_FIXED_COLUMNS + 1), ws.Cells(PRICES_HEADER_ROW + rows, notesCol - 1)).HorizontalAlignment = xlRight

    m_Step = "banding the Prices sheet"
    BandRows ws, "bandPrices", PRICES_HEADER_ROW, PRICES_HEADER_ROW + rows, cols, _
        FullColumn(ws, PRICES_HEADER_ROW + 1, PRICES_HEADER_ROW + rows, PRICES_FIXED_COLUMNS)

    ' Last, the filter over the heading row and the data rows, with the criteria it had before they were deleted
    m_Step = "filtering the Prices sheet"
    If ws.AutoFilterMode Then ws.AutoFilterMode = False
    With ws.Range(ws.Cells(PRICES_HEADER_ROW, 1), ws.Cells(PRICES_HEADER_ROW + rows, cols))
        .AutoFilter
        RestoreFilters .Cells, m_PricesFilters
    End With
End Sub


' The Master Data sheet: the price settings in effect, the price sources, the price issues and notes, the
' currencies, the condition scale and the notices, each from the add-in. Laid out anew on every fill; never printed.
Private Sub FillMasterData()
    Dim ws As Worksheet, r As Long, home As String

    Set ws = ThisWorkbook.Worksheets(SHEET_MASTER)
    r = MASTER_FIRST_ROW
    r = WriteMasterTable(ws, r, "Price settings, from MCReporting.ini", Array("Setting", "Value"), "Settings")
    r = WriteMasterTable(ws, r, "Price sources", Array("Site", "Address", "Currency", "Condition", "Calls per minute", "Releases per album", "Albums priced", "Not found", "Last fetch"), "Sources")
    r = WriteMasterTable(ws, r, "Price issues and notes (the albums: filter Issues or Notes on Prices)", Array("Cause", "Site", "Type", "Albums", "Albums per media"), "PriceIssues")
    home = HomeCurrencyCode()
    ClearHeadingNotes ws
    SetHeadingNote ws.Cells(r + 1, 3), HomeCurrencyNote() ' The "per unit" heading WriteMasterTable puts in row r + 1
    r = WriteMasterTable(ws, r, "Currencies", Array("Code", "Name", IIf(Len(home) > 0, home & " per unit", "Per unit"), "Rate date", "Source"), "Currencies")
    r = WriteMasterTable(ws, r, "Condition scale (Discogs; Tradera's prices are for any condition)", Array("Code", "Discogs", "Used"), "Conditions")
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


' Called from Workbook_SheetBeforeDoubleClick. On Albums a heading sorts, and any other cell of the table jumps
' to the album on Prices; on Prices an Artist or Album cell jumps back. cancel keeps Excel from editing the cell.
Public Sub SheetDoubleClick(ByVal sh As Object, ByVal target As Range, ByRef cancel As Boolean)
    Dim lo As ListObject

    If (sh.Name <> SHEET_ALBUMS) And (sh.Name <> SHEET_PRICES) Then Exit Sub
    If target.Cells.CountLarge <> 1 Then Exit Sub
    If Not LayoutExists() Then Exit Sub
    If Not LayoutIsCurrent() Then Exit Sub

    If sh.Name = SHEET_ALBUMS Then
        Set lo = sh.ListObjects(TABLE_ALBUMS)
        If Not Intersect(target, lo.HeaderRowRange) Is Nothing Then
            cancel = True
            SortByHeading lo, target.Column - lo.Range.Column + 1
        ElseIf Not lo.DataBodyRange Is Nothing Then
            If Intersect(target, lo.DataBodyRange) Is Nothing Then Exit Sub
            cancel = True
            JumpToAlbum AlbumCells(SHEET_ALBUMS), target.Row, SHEET_PRICES
        End If
    ElseIf HasDataRows("data_Prices") Then
        ' Artist and Album only: the price cells are links
        If Intersect(target, AlbumCells(SHEET_PRICES).Resize(, 2)) Is Nothing Then Exit Sub
        cancel = True
        JumpToAlbum AlbumCells(SHEET_PRICES), target.Row, SHEET_ALBUMS
    End If
End Sub


' The Artist, Album, Year and Media cells of every album on Albums or Prices: the first four columns of
' both. Nothing if the sheet has no rows.
Private Function AlbumCells(ByVal sheetName As String) As Range
    Dim rng As Range

    If sheetName = SHEET_ALBUMS Then
        Set rng = ThisWorkbook.Worksheets(SHEET_ALBUMS).ListObjects(TABLE_ALBUMS).DataBodyRange
    ElseIf HasDataRows("data_Prices") Then
        Set rng = ThisWorkbook.Names("data_Prices").RefersToRange
    End If
    If Not rng Is Nothing Then Set AlbumCells = rng.Resize(, PRICES_FIXED_COLUMNS)
End Function


' Shows the album of a row on the other sheet and selects its cells there. Only if neither sheet has a filter or
' both have the same one; otherwise a message tells why not. Two copies of an album can be alike
' in all four columns, when the Media column is not used: the second one then jumps to the second one.
Private Sub JumpToAlbum(ByVal fromCells As Range, ByVal sourceRow As Long, ByVal targetSheet As String)
    Dim toCells As Range, data As Variant, key As String, r As Long, n As Long

    If FilterText(ThisWorkbook.Worksheets(SHEET_ALBUMS).ListObjects(TABLE_ALBUMS).AutoFilter) _
            <> FilterText(ThisWorkbook.Worksheets(SHEET_PRICES).AutoFilter) Then
        MsgBox "Albums and Prices do not have the same filter." & vbNewLine & vbNewLine _
            & "Clear the filter on both sheets, or set the same one on both, to jump between them.", vbInformation, ADDIN_NAME
        Exit Sub
    End If

    data = fromCells.Value ' Always an array: four columns
    key = AlbumText(data, sourceRow - fromCells.Row + 1)
    For r = 1 To sourceRow - fromCells.Row + 1
        If AlbumText(data, r) = key Then n = n + 1
    Next r

    Set toCells = AlbumCells(targetSheet)
    If Not toCells Is Nothing Then
        data = toCells.Value
        For r = 1 To UBound(data, 1)
            If AlbumText(data, r) = key Then n = n - 1
            If n = 0 Then Exit For
        Next r
    End If
    If n > 0 Then
        MsgBox "The album is not on " & targetSheet & ".", vbInformation, ADDIN_NAME
    ElseIf toCells.Rows(r).EntireRow.Hidden Then
        MsgBox "The album is hidden by the filter on " & targetSheet & ".", vbInformation, ADDIN_NAME
    Else
        toCells.Worksheet.Activate
        toCells.Rows(r).Select ' Scrolls it into view
    End If
End Sub


' The four cells of a row of AlbumCells as one text, to compare albums by.
Private Function AlbumText(ByRef data As Variant, ByVal r As Long) As String
    Dim c As Long

    For c = 1 To PRICES_FIXED_COLUMNS
        AlbumText = AlbumText & CStr(data(r, c)) & vbTab
    Next c
End Function


' Sorts the table by a column; the same column again reverses the order. Excel cannot sort locked cells on
' a protected sheet, not even with AllowSorting, so the sort menu of the filter buttons does not work.
Private Sub SortByHeading(ByVal lo As ListObject, ByVal col As Long)
    If lo.DataBodyRange Is Nothing Then Exit Sub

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
    Dim btn As Object, btnPrint As Object, btnPrices As Shape, created As Boolean
    Dim chk As Object, chkNotes As Object, issuesCol As Long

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
        cols = Array("Artist", "Album", "Year", "Media", "Borrowed", PRICE_SPAN_HEADING, "Issues") ' The currency follows at the first fill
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
    If PriceSpanColumn(lo) Is Nothing Then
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
    ' Layout of 1.1.0 before the sites: Media, Albums and Price Span in one heading row. Media and Albums move down to
    ' the new row of the sites, with their look; Price Span stays above the sites.
    If ws.Cells(HEADER_ROW, 2).Value = "Albums" Then
        ws.Rows(SUMMARY_SITE_ROW).Insert
        ws.Range(ws.Cells(HEADER_ROW, 1), ws.Cells(HEADER_ROW, 2)).Cut Destination:=ws.Cells(SUMMARY_SITE_ROW, 1)
        ' The look of Price Span for the sites, without its text and its note; PasteSpecial would need the sheet active
        ws.Cells(HEADER_ROW, 3).Copy Destination:=ws.Range(ws.Cells(SUMMARY_SITE_ROW, 3), ws.Cells(SUMMARY_SITE_ROW, SUMMARY_COLUMNS))
        ws.Range(ws.Cells(SUMMARY_SITE_ROW, 3), ws.Cells(SUMMARY_SITE_ROW, SUMMARY_COLUMNS)).ClearContents
        ws.Range(ws.Cells(SUMMARY_SITE_ROW, 3), ws.Cells(SUMMARY_SITE_ROW, SUMMARY_COLUMNS)).ClearComments
        For i = 4 To SUMMARY_COLUMNS
            ws.Columns(i).ColumnWidth = ws.Columns(3).ColumnWidth
            ws.Columns(i).HorizontalAlignment = ws.Columns(3).HorizontalAlignment
        Next i
    End If
    ' Albums marks a laid-out sheet: A6 is empty when the Media column is not used (FillSummary)
    If ws.Cells(SUMMARY_SITE_ROW, 2).Value <> "Albums" Then
        ws.Cells(SUMMARY_SITE_ROW, 1).Value = "Media"
        ws.Cells(SUMMARY_SITE_ROW, 2).Value = "Albums"
        ws.Range(ws.Cells(SUMMARY_SITE_ROW, 1), ws.Cells(SUMMARY_SITE_ROW, SUMMARY_COLUMNS)).Font.Bold = True
        ws.Columns("A").ColumnWidth = 20
        ws.Columns("B").ColumnWidth = 10
        ws.Range(ws.Columns(3), ws.Columns(SUMMARY_COLUMNS)).ColumnWidth = 16
        ws.Range(ws.Columns(3), ws.Columns(SUMMARY_COLUMNS)).HorizontalAlignment = xlRight
    End If
    If Not IsPriceSpanHeading(ws.Cells(HEADER_ROW, 3).Value) Then
        ws.Cells(HEADER_ROW, 3).Value = PRICE_SPAN_HEADING
        ws.Cells(HEADER_ROW, 3).Font.Bold = True
    End If
    ' Price Span over the sites; a site not there yet gets its column
    If Not ws.Cells(HEADER_ROW, 3).MergeCells Then
        With ws.Range(ws.Cells(HEADER_ROW, 3), ws.Cells(HEADER_ROW, SUMMARY_COLUMNS))
            .Merge
            .HorizontalAlignment = xlCenter
        End With
    End If
    For i = 0 To UBound(Split(SUMMARY_SITES, ","))
        If Len(ws.Cells(SUMMARY_SITE_ROW, 3 + i).Value) = 0 Then ws.Cells(SUMMARY_SITE_ROW, 3 + i).Value = Split(SUMMARY_SITES, ",")(i)
    Next i
    ' Before the Help button, which is placed by the width of the columns shown
    For i = 3 To SUMMARY_COLUMNS
        If IsListed(SUMMARY_HIDDEN_SITES, CStr(ws.Cells(SUMMARY_SITE_ROW, i).Value)) Then ws.Columns(i).Hidden = True
    Next i
    EnsureHelpButton ws, Nothing
    SetPageSetup ws, "$1:$" & SUMMARY_SITE_ROW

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
    Set btnPrint = EnsureButton(ws, "Print Report", "PrintComplete", created)
    btnPrint.Caption = "Print Report" ' It was Print Complete in 1.0.0
    btnPrint.Left = btnPrices.Left + btnPrices.Width + 8
    btnPrint.Top = btn.Top
    RemoveButton ws, "PrintPretty" ' Of 1.0.0: Include Notes and Issues has taken its place
    EnsureHelpButton ws, btnPrint

    ' The checkboxes under the print button; the chart moves down if it is in the way
    Set chk = EnsureCheckBox(ws, CHECKBOX_INCLUDE_PRICES, "Include Prices")
    chk.Left = btnPrint.Left
    chk.Top = btn.Top + btn.Height + 4
    Set chkNotes = EnsureCheckBox(ws, CHECKBOX_INCLUDE_NOTES, "Include Notes and Issues")
    chkNotes.Left = chk.Left
    chkNotes.Top = chk.Top + chk.Height + 2
    If co.Top < chkNotes.Top + chkNotes.Height + 8 Then co.Top = chkNotes.Top + chkNotes.Height + 8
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


' A checkbox on Start, added unchecked if missing. Unlocked, so it can be clicked on the protected sheet; its
' value is saved with the workbook.
Private Function EnsureCheckBox(ws As Worksheet, ByVal checkBoxName As String, ByVal caption As String) As Object
    On Error Resume Next
    Set EnsureCheckBox = ws.CheckBoxes(checkBoxName)
    On Error GoTo 0
    If EnsureCheckBox Is Nothing Then
        Set EnsureCheckBox = ws.CheckBoxes.Add(0, 0, CHECKBOX_WIDTH, 16)
        With EnsureCheckBox
            .Name = checkBoxName
            .Caption = caption
            .Value = xlOff
        End With
    End If
    With EnsureCheckBox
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


' Removes the sheet's button that runs the macro, if it is there: one an earlier version had.
Private Sub RemoveButton(ws As Worksheet, macro As String)
    Dim i As Long

    For i = ws.Buttons.Count To 1 Step -1
        If ws.Buttons(i).OnAction Like "*" & macro Then ws.Buttons(i).Delete
    Next i
End Sub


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
        ' Full from 99.9 %: the second stop below must not pass 1, as it did with one of more than 1,000 left
        If share <= 0 Or share >= 0.999 Then
            .Solid
            .ForeColor.RGB = IIf(share >= 0.999, COLOR_PROGRESS, COLOR_BUTTON)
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


' Shows the clicked Get Prices button pressed down for a moment, as Excel does with a form button but not a shape.
Private Sub ShowPriceButtonPressed()
    Dim btn As Shape, wasSaved As Boolean, x As Single, y As Single, lineColor As Long, lineWeight As Single

    wasSaved = ThisWorkbook.Saved
    On Error Resume Next ' Only for show: must never keep Get Prices from running
    Set btn = ActiveSheet.Shapes(SHAPE_GET_PRICES)
    If btn Is Nothing Then Exit Sub

    x = btn.Left: y = btn.Top
    lineColor = btn.Line.ForeColor.RGB: lineWeight = btn.Line.Weight
    btn.Shadow.Visible = msoFalse
    btn.Left = x + 2: btn.Top = y + 2
    btn.Line.ForeColor.RGB = vbBlack: btn.Line.Weight = 1.5
    Application.ScreenUpdating = True ' Draws it, together with DoEvents
    DoEvents
    Sleep 200
    btn.Left = x: btn.Top = y
    btn.Line.ForeColor.RGB = lineColor: btn.Line.Weight = lineWeight
    btn.Shadow.Visible = msoTrue
    ThisWorkbook.Saved = wasSaved
End Sub


' Shows the progress on the Get Prices buttons on Start and Prices.
Private Sub ShowPriceProgress(caption As String, ByVal share As Double)
    Dim sheetName As Variant, btn As Shape, wasSaved As Boolean

    wasSaved = ThisWorkbook.Saved
    For Each sheetName In Array(SHEET_START, SHEET_PRICES)
        Set btn = Nothing
        On Error Resume Next
        Set btn = ThisWorkbook.Worksheets(sheetName).Shapes(SHAPE_GET_PRICES)
        On Error GoTo 0
        If Not btn Is Nothing Then SetPriceButton btn, caption, share
    Next sheetName
    ThisWorkbook.Saved = wasSaved ' Progress is nothing to save
End Sub


' Adds a line to the status on the sheets with prices while Get Prices runs, as they show the new prices only
' when it ends; FillData then writes the status without it.
Private Sub ShowPricesRunning()
    Dim prefix As Variant, nameText As String, rng As Range, wasSaved As Boolean

    wasSaved = ThisWorkbook.Saved
    For Each prefix In Array("", SHEET_SUMMARY, SHEET_PRICES)
        nameText = "data_" & prefix & "Status"
        Set rng = Nothing
        On Error Resume Next
        Set rng = ThisWorkbook.Names(nameText).RefersToRange
        On Error GoTo 0
        If Not rng Is Nothing Then
            If InStr(CStr(rng.Cells(1).Value), PRICES_RUNNING) = 0 Then
                SetDataName nameText, CStr(rng.Cells(1).Value) & vbLf & PRICES_RUNNING
                FormatStatusRow nameText
            End If
        End If
    Next prefix
    ThisWorkbook.Saved = wasSaved ' Nothing to save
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
    ' Two lines for one; more when it wraps, such as with the reason for EUR *
    rng.EntireRow.RowHeight = RowHeightFor(rng, 2, 1)
End Sub


' The currency the prices are shown in, such as "DKK", from [Prices] HomeCurrency or Windows' region;
' "EUR *" in place of one the European Central Bank has no rate for; empty if the add-in cannot tell.
Private Function HomeCurrencyCode() As String
    Dim code As String

    On Error Resume Next
    code = CStr(Application.Run("MCR_GetHomeCurrency"))
    On Error GoTo 0
    If Left$(code, Len(ERROR_PREFIX)) = ERROR_PREFIX Then code = ""
    HomeCurrencyCode = code
End Function


' Why the headings marked * show EUR, for their note; empty if they are not marked.
Private Function HomeCurrencyNote() As String
    On Error Resume Next
    HomeCurrencyNote = CStr(Application.Run("MCR_GetHomeCurrencyNote"))
End Function


' Puts the note on a heading marked *, or takes it away when the mark is gone. A note of the user's own,
' on a heading without the mark, is left alone.
Private Sub SetHeadingNote(cell As Range, ByVal note As String)
    If Not cell.Comment Is Nothing Then
        If (InStr(cell.Comment.text, HOME_NOTE_SIGN) = 0) And (Len(note) = 0) Then Exit Sub
        cell.Comment.Delete
    End If
    If Len(note) = 0 Then Exit Sub
    cell.AddComment note
    ' Wide enough to read at a glance; high enough for the text at about 50 characters a line
    With cell.Comment.Shape
        .Width = 300
        .Height = 14 * (-Int(-Len(note) / 50)) + 10
    End With
End Sub


'' Puts the add-in's note on a site's heading on Prices, such as "Discogs: 812 of 908 albums priced. ...", in place
' of its last one. The note starts with the site and a colon, which tells it from a note of the user's own, left alone.
Private Sub SetSiteNote(cell As Range, ByVal note As String)
    Dim mine As String

    mine = CStr(cell.Value) & ":"
    If Not cell.Comment Is Nothing Then
        If Left$(cell.Comment.text, Len(mine)) <> mine Then Exit Sub
        cell.Comment.Delete
    End If
    If Len(note) = 0 Then Exit Sub
    cell.AddComment note
    With cell.Comment.Shape
        .Width = 300
        .Height = 14 * (-Int(-Len(note) / 50)) + 10
    End With
End Sub


' Takes away the notes SetHeadingNote put on a sheet, as on Master Data, whose rows move with its tables.
Private Sub ClearHeadingNotes(ws As Worksheet)
    Dim i As Long

    For i = ws.Comments.Count To 1 Step -1
        If InStr(ws.Comments(i).text, HOME_NOTE_SIGN) > 0 Then ws.Comments(i).Delete
    Next i
End Sub


' True for the price span heading, with any currency or none: "Price Span", "Price Span [DKK]".
Private Function IsPriceSpanHeading(ByVal heading As Variant) As Boolean
    Dim text As String

    text = CStr(heading)
    IsPriceSpanHeading = (text = PRICE_SPAN_HEADING) Or (Left$(text, Len(PRICE_SPAN_HEADING) + 2) = PRICE_SPAN_HEADING & " [")
End Function


' The price span column of the Albums table, whatever its currency; Nothing if there is none.
Private Function PriceSpanColumn(lo As ListObject) As ListColumn
    Dim col As ListColumn

    For Each col In lo.ListColumns
        If IsPriceSpanHeading(col.Name) Then Set PriceSpanColumn = col: Exit Function
    Next col
End Function


' The note on a price span heading: how the span is worked out, then the reason for EUR * if there is one. A note
' of the user's own is left alone; the reason is then still at the end of the collection value.
Private Sub SetSpanNote(cell As Range, ByVal explanation As String, ByVal homeNote As String)
    If Not cell.Comment Is Nothing Then
        If (Left$(cell.Comment.text, Len(SPAN_NOTE_SIGN)) <> SPAN_NOTE_SIGN) And (InStr(cell.Comment.text, HOME_NOTE_SIGN) = 0) Then Exit Sub
    End If
    If Len(homeNote) > 0 Then explanation = explanation & vbLf & homeNote
    SetHeadingNote cell, SPAN_NOTE_SIGN & explanation
End Sub


' Puts the home currency into the price span headings of Albums and Summary, such as "Price Span [DKK]".
' Renamed in place, so the user's formatting and filters stay with the column.
Private Sub SetPriceSpanHeadings(ByVal code As String, ByVal note As String)
    Dim heading As String, col As ListColumn, cell As Range

    heading = PRICE_SPAN_HEADING
    If Len(code) > 0 Then heading = heading & " [" & code & "]"
    Set col = PriceSpanColumn(ThisWorkbook.Worksheets(SHEET_ALBUMS).ListObjects(TABLE_ALBUMS))
    If Not col Is Nothing Then
        If col.Name <> heading Then col.Name = heading
        SetSpanNote col.Range.Cells(1), SPAN_NOTE_ALBUMS, note
    End If
    Set cell = ThisWorkbook.Worksheets(SHEET_SUMMARY).Cells(HEADER_ROW, 3)
    If IsPriceSpanHeading(cell.Value) Then
        If cell.Value <> heading Then cell.Value = heading
        SetSpanNote cell, SPAN_NOTE_SUMMARY, note
    End If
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


' True if EnsureLayout has brought the workbook up to this version: the table below the collection
' value, with its price span, and the Prices and Master Data sheets, Prices with Notes left of Issues,
' and Summary with a row of the sites below Price Span.
Private Function LayoutIsCurrent() As Boolean
    Dim lo As ListObject, ws As Worksheet, prices As Worksheet

    Set lo = ThisWorkbook.Worksheets(SHEET_ALBUMS).ListObjects(TABLE_ALBUMS)
    If lo.HeaderRowRange.Row <> HEADER_ROW Then Exit Function
    If PriceSpanColumn(lo) Is Nothing Then Exit Function
    On Error Resume Next
    Set prices = ThisWorkbook.Worksheets(SHEET_PRICES)
    Set ws = ThisWorkbook.Worksheets(SHEET_MASTER)
    On Error GoTo 0
    If (prices Is Nothing) Or (ws Is Nothing) Then Exit Function
    ' Before the first fill the headings are not written yet; after it, Notes must be there
    If (HeadingColumn(prices, PRICES_HEADER_ROW, "Issues") > 0) And (HeadingColumn(prices, PRICES_HEADER_ROW, "Notes") = 0) Then Exit Function
    If ThisWorkbook.Worksheets(SHEET_SUMMARY).Cells(HEADER_ROW, 2).Value = "Albums" Then Exit Function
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
    ' At least four lines, as before; more when the text needs them, and then a line of air
    rng.EntireRow.RowHeight = RowHeightFor(rng, 4, 1)
End Sub


' The height of a row whose merged cell shows wrapped text: its lines, wrapped at the cell's width, plus
' the lines of air asked for, never below minLines, nor above Excel's largest row height.
Private Function RowHeightFor(rng As Range, ByVal minLines As Long, ByVal airLines As Long) As Double
    Dim lineHeight As Double, perLine As Long, lines As Long, part As Variant, size As Double

    size = 11
    On Error Resume Next
    size = CDbl(rng.Cells(1).Font.Size)
    On Error GoTo 0
    lineHeight = rng.Worksheet.StandardHeight * size / ThisWorkbook.Styles("Normal").Font.Size
    perLine = Int(rng.MergeArea.Width / (size * 0.5))
    If perLine < 10 Then perLine = 10
    For Each part In Split(CStr(rng.Cells(1).Value), vbLf)
        lines = lines + IIf(Len(part) = 0, 1, -Int(-Len(part) / perLine))
    Next part
    lines = lines + airLines
    If lines < minLines Then lines = minLines
    RowHeightFor = Application.WorksheetFunction.Min(409, lines * lineHeight + 2)
End Function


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
