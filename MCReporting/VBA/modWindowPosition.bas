Attribute VB_Name = "modWindowPosition"
' Authors: Bent, with Claude Opus 5.5 (Anthropic)
'
' Remembers where this workbook's window was, and puts it back there on the next open. The same file is in
' GitHubDownloads\VBA and MCReporting\VBA: keep the two alike. After a change, remove the module in the VBA
' editor and import this file again.
'
' Excel itself cannot do this when more than one workbook is open: a new Excel process places its window
' where the last Excel window was closed, and one process shared with a window on a monitor of another
' scaling restores the size saved in the file scaled wrong. So the position is kept per user in the registry,
' under HKCU\Software\VB and VBA Program Settings\<workbook name>\Window, never in the file: a saved or
' released workbook carries nobody's screen layout, and moving the window does not mark the workbook changed.
' Windows' own window placement is used, in pixels, so Excel's conversion to points plays no part.
Option Explicit

Private Const SECTION_NAME As String = "Window"
Private Const SW_SHOWNORMAL As Long = 1
Private Const SW_SHOWMINIMIZED As Long = 2
Private Const MONITOR_DEFAULTTONULL As Long = 0

Private Type POINTAPI
    X As Long
    Y As Long
End Type

Private Type RECT
    Left As Long
    Top As Long
    Right As Long
    Bottom As Long
End Type

Private Type WINDOWPLACEMENT
    Length As Long
    Flags As Long
    ShowCmd As Long
    MinPosition As POINTAPI
    MaxPosition As POINTAPI
    NormalPosition As RECT
End Type

Private Declare PtrSafe Function GetWindowPlacement Lib "user32" (ByVal hWnd As LongPtr, ByRef lpwndpl As WINDOWPLACEMENT) As Long
Private Declare PtrSafe Function SetWindowPlacement Lib "user32" (ByVal hWnd As LongPtr, ByRef lpwndpl As WINDOWPLACEMENT) As Long
Private Declare PtrSafe Function MonitorFromRect Lib "user32" (ByRef lprc As RECT, ByVal dwFlags As Long) As LongPtr


' Called from Workbook_BeforeClose. Never stops the close: anything that fails just leaves the old position.
Public Sub RememberWindow()
    Dim wp As WINDOWPLACEMENT, app As String

    On Error GoTo Done
    wp.Length = LenB(wp)
    If GetWindowPlacement(ThisWorkbook.Windows(1).Hwnd, wp) = 0 Then Exit Sub

    app = AppName()
    ' The normal position is kept also while maximized: it is where the window goes back to, and its monitor
    ' is where it is maximized
    SaveSetting app, SECTION_NAME, "ShowCmd", CStr(IIf(wp.ShowCmd = SW_SHOWMINIMIZED, SW_SHOWNORMAL, wp.ShowCmd))
    SaveSetting app, SECTION_NAME, "Left", CStr(wp.NormalPosition.Left)
    SaveSetting app, SECTION_NAME, "Top", CStr(wp.NormalPosition.Top)
    SaveSetting app, SECTION_NAME, "Right", CStr(wp.NormalPosition.Right)
    SaveSetting app, SECTION_NAME, "Bottom", CStr(wp.NormalPosition.Bottom)
Done:
End Sub


' Called first in Workbook_Open. Does nothing the first time, or if the position is on no monitor any more,
' such as after a monitor was removed: then the window stays where Excel put it.
Public Sub RestoreWindow()
    Dim wp As WINDOWPLACEMENT, app As String, hWnd As LongPtr

    On Error GoTo Done
    app = AppName()
    If Len(GetSetting(app, SECTION_NAME, "Right", "")) = 0 Then Exit Sub

    wp.Length = LenB(wp)
    hWnd = ThisWorkbook.Windows(1).Hwnd
    If GetWindowPlacement(hWnd, wp) = 0 Then Exit Sub
    wp.ShowCmd = CLng(GetSetting(app, SECTION_NAME, "ShowCmd", CStr(SW_SHOWNORMAL)))
    wp.NormalPosition.Left = CLng(GetSetting(app, SECTION_NAME, "Left"))
    wp.NormalPosition.Top = CLng(GetSetting(app, SECTION_NAME, "Top"))
    wp.NormalPosition.Right = CLng(GetSetting(app, SECTION_NAME, "Right"))
    wp.NormalPosition.Bottom = CLng(GetSetting(app, SECTION_NAME, "Bottom"))
    If wp.NormalPosition.Right <= wp.NormalPosition.Left Or wp.NormalPosition.Bottom <= wp.NormalPosition.Top Then Exit Sub
    If MonitorFromRect(wp.NormalPosition, MONITOR_DEFAULTTONULL) = 0 Then Exit Sub

    ' Twice: moving to a monitor of another scaling makes Windows rescale the window on arrival, and the
    ' second call sets the size again, now in that monitor's scaling
    SetWindowPlacement hWnd, wp
    SetWindowPlacement hWnd, wp
Done:
End Sub


' The workbook's name without its extension, such as MCReporting: one registry key per workbook.
Private Function AppName() As String
    Dim dot As Long

    AppName = ThisWorkbook.Name
    dot = InStrRev(AppName, ".")
    If dot > 1 Then AppName = Left$(AppName, dot - 1)
End Function
