Attribute VB_Name = "modGitHubDownloads"
' Authors: Bent, with Claude Opus 5.5 (Anthropic)
'
' GitHubDownloads - shows the download counts of every product's release assets on the sheet Downloads.
' The source of the module in GitHubDownloads.xlsm: after a change here, remove the module in the VBA
' editor and import this file again.
'
' The code owns only the range named DataArea, which each refresh empties and writes again, and the text
' in the cell named Status. All looks except the frames come from the cell styles made by EnsureStyles:
' edit those in Home > Cell Styles, as formatting set directly on cells in DataArea is lost. Everything
' else on the sheet is free to change.
Option Explicit

Private Const API_URL As String = "https://api.github.com"
Private Const OWNER_NAME As String = "hardolf"
' Each public repository named PRODUCT_PREFIX + product is a product, so a new one appears by itself
Private Const PRODUCT_PREFIX As String = "JRiver.MediaCenter-"
Private Const FIRST_PRODUCTS As String = "LyricsFinder,MCReporting,Visualizations" ' Shown first, in this order
' The root repository has the releases from before the products got their own: all are LyricsFinder's,
' and the first one holds the visualizations too, in the same file
Private Const ROOT_REPO As String = "JRiver.MediaCenter"
Private Const ROOT_PRODUCT As String = "LyricsFinder"
Private Const SHARED_TAG As String = "v1.0.0"
Private Const SHARED_PRODUCT As String = "Visualizations"
Private Const NOT_COUNTED As String = "ReleaseNotes" ' Assets starting with this are shown, but not in the totals

Private Const PAGE_SIZE As Long = 100 ' GitHub's maximum
Private Const BLOCK_COLUMNS As Long = 3 ' Asset, downloads and an empty column
Private Const ASSET_WIDTH As Double = 32
Private Const DOWNLOADS_WIDTH As Double = 12
Private Const GAP_WIDTH As Double = 3
Private Const FRAME_COLOR As Long = &H808080

Private Const NAME_DATA As String = "DataArea"
Private Const NAME_STATUS As String = "Status"
Private Const STATUS_OK As String = "Data from GitHub, read "
Private Const ERROR_SOURCE As String = "GitHubDownloads"

Private m_Json As String ' The text being parsed, and the position reached
Private m_Pos As Long


' The Refresh Data button. Everything is read before the sheet is touched, so if GitHub cannot be
' read, the old numbers stay.
Public Sub RefreshData()
    Dim products As Object, problem As String

    On Error GoTo Failed
    Application.Cursor = xlWait
    Application.StatusBar = "Reading GitHub..."
    Set products = ReadProducts()
    Application.ScreenUpdating = False
    WriteProducts products
    NamedRange(NAME_STATUS).Cells(1, 1).Value = STATUS_OK & Format$(Now, "yyyy-mm-dd hh:nn")

Finish:
    Application.ScreenUpdating = True
    Application.StatusBar = False
    Application.Cursor = xlDefault
    If Len(problem) > 0 Then ShowProblem problem
    Exit Sub

Failed:
    problem = Err.Description
    Resume Finish
End Sub


' Puts the problem in the status line, above the line telling when the numbers shown were read.
Private Sub ShowProblem(ByVal problem As String)
    Dim cell As Range, pos As Long, lastRead As String

    On Error GoTo NoStatus
    Set cell = NamedRange(NAME_STATUS).Cells(1, 1)
    pos = InStr(CStr(cell.Value), STATUS_OK)
    problem = Trim$(Replace(Replace(problem, vbCr, ""), vbLf, " ")) ' Windows ends its messages with a line break
    If pos > 0 Then lastRead = vbLf & Mid$(CStr(cell.Value), pos)
    cell.Value = "Refresh failed " & Format$(Now, "yyyy-mm-dd hh:nn") & ": " & problem & lastRead
    Exit Sub

NoStatus:
    MsgBox problem, vbExclamation, ERROR_SOURCE
End Sub


' ---------- Reading GitHub ----------

' A Dictionary of the products: name -> Dictionary of releases as GitHub gives them, keyed 0, 1, ...
Private Function ReadProducts() As Object
    Dim products As Object, product As Variant, repo As Variant, release As Variant, repoName As String

    Set products = CreateObject("Scripting.Dictionary")
    products.CompareMode = vbTextCompare
    For Each product In Split(FIRST_PRODUCTS, ",")
        products.Add product, CreateObject("Scripting.Dictionary")
    Next product

    For Each release In ReadPages("/repos/" & OWNER_NAME & "/" & ROOT_REPO & "/releases").Items
        AddRelease products(ROOT_PRODUCT), release
        If release("tag_name") = SHARED_TAG Then AddRelease products(SHARED_PRODUCT), release
    Next release

    For Each repo In ReadPages("/users/" & OWNER_NAME & "/repos").Items ' Sorted by name
        repoName = repo("name")
        If StrComp(Left$(repoName, Len(PRODUCT_PREFIX)), PRODUCT_PREFIX, vbTextCompare) = 0 Then
            product = Mid$(repoName, Len(PRODUCT_PREFIX) + 1)
            If Not products.Exists(product) Then products.Add product, CreateObject("Scripting.Dictionary")
            For Each release In ReadPages("/repos/" & OWNER_NAME & "/" & repoName & "/releases").Items
                AddRelease products(product), release
            Next release
        End If
    Next repo

    Set ReadProducts = products
End Function


' A release without assets has nothing to show, such as LyricsFinder 1.4.0 in the root repository,
' which only points to the one in LyricsFinder's own.
Private Sub AddRelease(ByVal releases As Object, ByVal release As Object)
    If release("assets").Count > 0 Then releases.Add releases.Count, release
End Sub


' All items of a GitHub list, which comes in pages.
Private Function ReadPages(ByVal path As String) As Object
    Dim all As Object, part As Object, item As Variant, page As Long

    Set all = CreateObject("Scripting.Dictionary")
    Do
        page = page + 1
        Set part = GetJson(path & "?per_page=" & PAGE_SIZE & "&page=" & page)
        For Each item In part.Items
            all.Add all.Count, item
        Next item
    Loop While part.Count = PAGE_SIZE
    Set ReadPages = all
End Function


Private Function GetJson(ByVal path As String) As Object
    Dim http As Object, result As Variant, problem As String

    Set http = CreateObject("MSXML2.ServerXMLHTTP.6.0")
    http.setTimeouts 10000, 10000, 30000, 30000
    http.Open "GET", API_URL & path, False
    http.setRequestHeader "User-Agent", "GitHubDownloads" ' GitHub rejects requests without one
    http.setRequestHeader "Accept", "application/vnd.github+json"
    http.send

    If http.Status <> 200 Then
        problem = "GitHub answered " & http.Status & " " & http.statusText & " to " & path
        If http.getResponseHeader("X-RateLimit-Remaining") = "0" Then
            problem = "GitHub's limit of requests per hour is used up. Try again later."
        End If
        Err.Raise vbObjectError + 1, ERROR_SOURCE, problem
    End If

    m_Json = http.responseText
    m_Pos = 1
    ParseValue result
    Set GetJson = result
End Function


' ---------- JSON ----------

' Reads the value at m_Pos: an object as a Dictionary, an array as a Dictionary keyed 0, 1, ...
Private Sub ParseValue(ByRef result As Variant)
    SkipSpace
    Select Case Mid$(m_Json, m_Pos, 1)
        Case "{": Set result = ParseGroup("}")
        Case "[": Set result = ParseGroup("]")
        Case """": result = ParseString()
        Case "t": result = True: m_Pos = m_Pos + 4
        Case "f": result = False: m_Pos = m_Pos + 5
        Case "n": result = Null: m_Pos = m_Pos + 4
        Case Else: result = ParseNumber()
    End Select
End Sub


Private Function ParseGroup(ByVal closing As String) As Object
    Dim group As Object, key As Variant, value As Variant, ch As String

    Set group = CreateObject("Scripting.Dictionary")
    m_Pos = m_Pos + 1
    SkipSpace
    If Mid$(m_Json, m_Pos, 1) = closing Then
        m_Pos = m_Pos + 1
    Else
        Do
            key = group.Count
            If closing = "}" Then
                SkipSpace
                key = ParseString()
                SkipSpace
                m_Pos = m_Pos + 1 ' The colon
            End If
            value = Empty
            ParseValue value
            group.Add key, value
            SkipSpace
            ch = Mid$(m_Json, m_Pos, 1)
            m_Pos = m_Pos + 1
            If (ch <> ",") And (ch <> closing) Then FailParsing
        Loop While ch = ","
    End If
    Set ParseGroup = group
End Function


Private Function ParseString() As String
    Dim first As Long, last As Long, slashes As Long

    If Mid$(m_Json, m_Pos, 1) <> """" Then FailParsing
    first = m_Pos + 1
    last = m_Pos
    Do ' To the first quote that is not escaped, i.e. with an even number of backslashes before it
        last = InStr(last + 1, m_Json, """")
        If last = 0 Then FailParsing
        slashes = 0
        Do While Mid$(m_Json, last - 1 - slashes, 1) = "\"
            slashes = slashes + 1
        Loop
    Loop While slashes Mod 2 = 1
    m_Pos = last + 1
    ParseString = Unescape(Mid$(m_Json, first, last - first))
End Function


Private Function Unescape(ByVal text As String) As String
    Dim pos As Long, start As Long, ch As String, result As String

    start = 1
    pos = InStr(text, "\")
    Do While pos > 0
        result = result & Mid$(text, start, pos - start)
        ch = Mid$(text, pos + 1, 1)
        start = pos + 2
        Select Case ch
            Case "n": result = result & vbLf
            Case "r": result = result & vbCr
            Case "t": result = result & vbTab
            Case "b", "f": ' Dropped
            Case "u"
                result = result & ChrW(CLng("&H" & Mid$(text, pos + 2, 4)))
                start = pos + 6
            Case Else: result = result & ch
        End Select
        pos = InStr(start, text, "\")
    Loop
    Unescape = result & Mid$(text, start)
End Function


Private Function ParseNumber() As Double
    Dim first As Long

    first = m_Pos
    Do While (m_Pos <= Len(m_Json)) And (InStr("+-.0123456789eE", Mid$(m_Json & " ", m_Pos, 1)) > 0)
        m_Pos = m_Pos + 1
    Loop
    If m_Pos = first Then FailParsing
    ParseNumber = Val(Mid$(m_Json, first, m_Pos - first))
End Function


Private Sub SkipSpace()
    Do While (m_Pos <= Len(m_Json)) And (InStr(" " & vbTab & vbCr & vbLf, Mid$(m_Json, m_Pos, 1)) > 0)
        m_Pos = m_Pos + 1
    Loop
End Sub


Private Sub FailParsing()
    Err.Raise vbObjectError + 2, ERROR_SOURCE, "GitHub's answer could not be understood, at character " & m_Pos
End Sub


' ---------- Writing the sheet ----------

Private Sub WriteProducts(ByVal products As Object)
    Dim area As Range, start As Range, product As Variant, col As Long, c As Long
    Dim oldColumns As Long, rowCount As Long, rows As Long

    EnsureStyles
    Set area = NamedRange(NAME_DATA)
    oldColumns = area.Columns.Count
    Set start = area.Cells(1, 1)
    area.ClearContents
    area.Style = "Normal" ' Takes the frames away too

    For Each product In products.Keys
        For c = col To col + BLOCK_COLUMNS - 1 ' Only a new product's columns: the widths are the user's
            If c >= oldColumns Then start.Offset(0, c).ColumnWidth = BlockColumnWidth(c - col)
        Next c
        rows = WriteProduct(start.Offset(0, col), CStr(product), products(product))
        If rows > rowCount Then rowCount = rows
        col = col + BLOCK_COLUMNS
    Next product

    start.Worksheet.Parent.Names(NAME_DATA).RefersTo = _
        "='" & start.Worksheet.Name & "'!" & start.Resize(rowCount, col).Address
End Sub


Private Function BlockColumnWidth(ByVal index As Long) As Double
    Select Case index
        Case 0: BlockColumnWidth = ASSET_WIDTH
        Case 1: BlockColumnWidth = DOWNLOADS_WIDTH
        Case Else: BlockColumnWidth = GAP_WIDTH
    End Select
End Function


' Writes one product from the cell top: its name and total, and a frame for each release, the newest
' first. Returns the number of rows used.
Private Function WriteProduct(ByVal top As Range, ByVal productName As String, ByVal releases As Object) As Long
    Dim release As Variant, asset As Variant, r As Long, firstRow As Long, total As Double, counted As Boolean

    r = 2 ' Below the name and an empty row
    For Each release In NewestFirst(releases)
        firstRow = r
        SetCell top.Offset(r, 0), release("tag_name"), "Release"
        SetCell top.Offset(r, 1), ReleaseDate(release), "Release Date"
        r = r + 1
        For Each asset In release("assets").Items
            counted = (StrComp(Left$(asset("name"), Len(NOT_COUNTED)), NOT_COUNTED, vbTextCompare) <> 0)
            If counted Then
                total = total + asset("download_count")
                SetCell top.Offset(r, 0), asset("name"), "Asset"
                SetCell top.Offset(r, 1), asset("download_count"), "Downloads"
            Else
                SetCell top.Offset(r, 0), asset("name"), "Not Counted"
                SetCell top.Offset(r, 1), asset("download_count"), "Not Counted"
            End If
            r = r + 1
        Next asset
        top.Offset(firstRow, 0).Resize(r - firstRow, 2).BorderAround xlContinuous, xlThin, , FRAME_COLOR
        r = r + 1 ' An empty row between the frames
    Next release

    If releases.Count = 0 Then
        SetCell top.Offset(r, 0), "No releases yet", "Not Counted"
        r = r + 1
    End If
    SetCell top, productName, "Product"
    SetCell top.Offset(0, 1), total, "Product Total"
    WriteProduct = r
End Function


Private Sub SetCell(ByVal cell As Range, ByVal value As Variant, ByVal styleName As String)
    cell.Style = styleName ' First, as its number format decides how the value is read
    cell.Value = value
End Sub


' The releases as an array, sorted by date; GitHub's dates, such as 2026-12-12T11:58:36Z, sort as text.
Private Function NewestFirst(ByVal releases As Object) As Variant
    Dim sorted As Variant, i As Long, j As Long, tmp As Object

    sorted = releases.Items
    For i = 0 To UBound(sorted) - 1
        For j = i + 1 To UBound(sorted)
            If sorted(j)("published_at") > sorted(i)("published_at") Then
                Set tmp = sorted(i)
                Set sorted(i) = sorted(j)
                Set sorted(j) = tmp
            End If
        Next j
    Next i
    NewestFirst = sorted
End Function


Private Function ReleaseDate(ByVal release As Object) As Date
    Dim text As String

    text = release("published_at")
    ReleaseDate = DateSerial(CInt(Left$(text, 4)), CInt(Mid$(text, 6, 2)), CInt(Mid$(text, 9, 2)))
End Function


' Adds the cell styles that are missing; one that exists is the user's and is left alone.
Private Sub EnsureStyles()
    EnsureStyle "Product", 13, True, 0, "@"
    EnsureStyle "Product Total", 13, True, 0, "#,##0"
    EnsureStyle "Release", 11, True, 0, "@"
    EnsureStyle "Release Date", 11, False, &H808080, "yyyy-mm-dd"
    EnsureStyle "Asset", 11, False, 0, "@"
    EnsureStyle "Downloads", 11, False, 0, "#,##0"
    EnsureStyle "Not Counted", 11, False, &H808080, "#,##0"
End Sub


Private Sub EnsureStyle(ByVal styleName As String, ByVal fontSize As Long, ByVal isBold As Boolean, _
        ByVal fontColor As Long, ByVal numberFormat As String)
    Dim st As Object

    For Each st In ThisWorkbook.Styles
        If st.Name = styleName Then Exit Sub
    Next st
    Set st = ThisWorkbook.Styles.Add(styleName)
    st.IncludeBorder = False ' The frames are drawn by WriteProduct
    st.IncludePatterns = False ' The fill is Normal's, so the sheet's background shows through
    st.Font.Size = fontSize
    st.Font.Bold = isBold
    st.Font.Color = fontColor
    st.NumberFormat = numberFormat
End Sub


Private Function NamedRange(ByVal nameText As String) As Range
    Dim found As Range

    On Error Resume Next
    Set found = ThisWorkbook.Names(nameText).RefersToRange
    On Error GoTo 0
    If found Is Nothing Then
        Err.Raise vbObjectError + 3, ERROR_SOURCE, "The name " & nameText & _
            " is missing or points nowhere. Define it again in Formulas > Name Manager."
    End If
    Set NamedRange = found
End Function
