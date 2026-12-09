using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using MemoJ.Models;
using MemoJ.Services;

namespace MemoJ.Views;

public partial class StickyNoteWindow : Window
{
    private readonly Note _note;
    private readonly NoteManager _mgr;
    private readonly DispatcherTimer _saveTimer;
    private readonly DispatcherTimer _retryTimer;
    private bool _loading;
    private bool _silentClose;
    // 확장 크기는 '100% 기준(논리) 크기' — 실제 창 크기 = 논리 크기 × UiScale.Value. 저장(W/H)도 논리 크기로 한다
    private double _expandedHeight = 240;
    private double _expandedWidth = 260;
    private bool _darkBg;
    private Color _cardColor = Colors.White;   // 현재 카드(메모) 배경색 — 축소 시 헤더합성색 계산에 사용

    private const double SnapDistance = 22;
    // 축소 시 헤더(XAML Header Height=34)만 노출 — 그림자 제거로 외곽 여백 0이라 헤더 높이와 동일.
    // (이전 54는 그림자 여백 상4+하16=20을 포함한 값이었음)
    private const double CollapsedHeight = 34;
    // 최소 크기(100% 기준). XAML MinWidth/MinHeight와 같은 값 — 실제 적용은 배율을 곱해 코드에서
    private const double BaseMinWidth = 255, BaseMinHeight = 120;
    private static double S => UiScale.Value;   // 앱 전용 화면 배율
    // 그림자 제거(2026-06-18)로 외곽 여백 0 — Window 경계 = 카드 경계(스냅/겹침 계산 기준)
    private const double MarginL = 0, MarginT = 0, MarginR = 0, MarginB = 0;

    internal static readonly (string name, string hex)[] Palette =
    {
        ("그레이", "#E4E4E4"),
        ("다크", "#464646"),
        ("노랑", "#FFF6A5"),
        ("핑크", "#FFD1DC"),
        ("블루", "#BFE3FF"),
        ("그린", "#C8F0C8"),
        ("퍼플", "#E3D1FF"),
        ("화이트", "#FFFFFF"),
    };

    public StickyNoteWindow(Note note, NoteManager mgr, bool activate = true)
    {
        InitializeComponent();
        _note = note;
        _mgr = mgr;

        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
        _saveTimer.Tick += (_, _) => { _saveTimer.Stop(); Persist(); };
        // 저장 실패(파일 잠금·폴더 이동 등) 시 5초 뒤 재시도 — 실패를 조용히 버려 변경분이 남지 않던 문제 보완
        _retryTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        _retryTimer.Tick += (_, _) => { _retryTimer.Stop(); if (!_silentClose) Persist(); };

        ApplyNote();

        ShowActivated = activate;   // 시작 복원(activate=false)은 포커스를 가져가지 않음
        if (activate)
            Loaded += (_, _) => { Activate(); FocusEditor(); };
        else
            EnterView();            // 시작 복원 메모는 마크다운 보기로 시작(설정이 켜져 있고 텍스트 메모일 때)
        Deactivated += (_, _) => { FlushSave(); EnterView(); };   // 편집을 떠나면 보기 모드로
        LocationChanged += (_, _) => ScheduleSave();
        SizeChanged += (_, _) => ScheduleSave();
        PreviewKeyDown += Window_PreviewKeyDown;
        Body.PreviewMouseLeftButtonDown += Body_MouseDown;
        Body.MouseMove += Body_MouseMove;
        Body.PreviewMouseWheel += Body_MouseWheel;
        Activated += (_, _) => _mgr.NotifyActivated(this);
    }

    public Note Note => _note;

    private void ApplyNote()
    {
        _loading = true;

        _expandedHeight = _note.H > 120 ? _note.H : 240;
        _expandedWidth = _note.W > 0 ? _note.W : 260;
        MinWidth = BaseMinWidth * S;
        MinHeight = BaseMinHeight * S;
        Width = _expandedWidth * S;
        Height = _expandedHeight * S;

        // 현재 모니터 구성에 저장된 위치가 있으면 우선 사용(A안: 마지막에 이 구성에서 둔 자리)
        double sx = _note.X, sy = _note.Y;
        if (_note.ScreenPositions.TryGetValue(MemoJ.App.DisplaySignature(), out var spos) && TryParseXY(spos, out double px, out double py))
        { sx = px; sy = py; }
        var (x, y) = ClampToVisible(sx, sy);
        Left = x;
        Top = y;

        Topmost = _note.AlwaysOnTop;
        Opacity = _note.Opacity is > 0 and <= 1 ? _note.Opacity : 1.0;

        Body.Text = _note.Content ?? "";
        if (_note.Type == NoteType.Checklist)
            LoadChecklist(_note.Content, plainAsItem: false);   // 로드: 마커 없는 줄은 텍스트 줄
        ApplyTypeUI();
        Body.FontSize = Math.Max(9, Math.Min(40, _note.FontSize));

        ApplyColor(_note.Color);   // 배경색 + 밝기에 따른 글자색/핀색 적용
        UpdateHeaderPreview();
        RefreshChips();
        UpdateColorBarClip();

        if (_note.Collapsed)
            SetCollapsed(true, save: false);

        _loading = false;
    }

    private void FocusEditor()
    {
        if (_note.Type == NoteType.Checklist)
            FirstItemTextBox()?.Focus();
        else
            Body.Focus();
    }

    private void ApplyColor(string hex)
    {
        try
        {
            var c = (Color)ColorConverter.ConvertFromString(hex);
            _cardColor = c;
            Root.Background = new SolidColorBrush(_note.Collapsed ? HeaderBlend(c) : c);
            _darkBg = (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) < 128;  // 배경이 어두운가
        }
        catch
        {
            _darkBg = false;
        }

        var fg = _darkBg ? Color.FromRgb(0xEC, 0xEC, 0xEC) : Color.FromRgb(0x22, 0x22, 0x22);
        Body.Foreground = new SolidColorBrush(fg);
        Body.CaretBrush = new SolidColorBrush(fg);
        View.Foreground = Body.Foreground;
        HeaderPreview.Foreground = new SolidColorBrush(_darkBg ? Color.FromRgb(0xDD, 0xDD, 0xDD) : Color.FromRgb(0x44, 0x44, 0x44));

        // v1.1: 카드색보다 한 톤 진한(어두운 카드는 밝은) 1px 테두리 + 칩 글자색
        Outline.BorderBrush = new SolidColorBrush(_darkBg
            ? Color.FromArgb(0x55, 0xFF, 0xFF, 0xFF)
            : Color.FromRgb((byte)(_cardColor.R * 0.80), (byte)(_cardColor.G * 0.80), (byte)(_cardColor.B * 0.80)));
        ColorBar.Background = new SolidColorBrush(BarColor(_cardColor, _darkBg));
        var chipFg = new SolidColorBrush(_darkBg ? Color.FromRgb(0xCC, 0xCC, 0xCC) : Color.FromRgb(0x55, 0x55, 0x55));
        var chipBg = new SolidColorBrush(_darkBg ? Color.FromArgb(0x22, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x14, 0, 0, 0));
        ReminderChipText.Foreground = chipFg; ProgressChipText.Foreground = chipFg;
        ReminderChip.Background = chipBg; ProgressChip.Background = chipBg;
        if (_viewing) RenderView();

        // 체크리스트 항목 글자색도 배경 밝기에 맞게
        foreach (var dp in CheckList.Children.OfType<DockPanel>())
            ApplyStrike(RowBox(dp), dp.Children.OfType<CheckBox>().FirstOrDefault()?.IsChecked == true);

        UpdateTopButton();  // 핀 색도 배경 밝기에 맞춤
    }

    /// <summary>컬러 바 색: 메모색과 같은 색상(H)에 채도는 최대 0.7, 밝기 0.58로 맞춰 '진한 같은 색'을 만든다.
    /// 무채색(그레이·화이트)은 중간 회색, 다크 메모는 밝은 회색.</summary>
    private static Color BarColor(Color c, bool dark)
    {
        double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
        double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
        double l = (max + min) / 2, d = max - min, h = 0, s = 0;
        if (d > 0.0001)
        {
            s = l > 0.5 ? d / (2 - max - min) : d / (max + min);
            h = max == r ? (g - b) / d + (g < b ? 6 : 0) : max == g ? (b - r) / d + 2 : (r - g) / d + 4;
            h *= 60;
        }
        s = Math.Min(s, 0.75);
        // 파스텔 배경과 확실히 구분되도록 진하게(5px라 옅으면 안 보임). 노랑 계열은 본래 밝은 색이라 더 낮춤
        l = dark ? 0.72 : (s > 0.05 && h is >= 35 and <= 90) ? 0.42 : 0.52;
        double cc = (1 - Math.Abs(2 * l - 1)) * s, x = cc * (1 - Math.Abs(h / 60 % 2 - 1)), m = l - cc / 2;
        (double r1, double g1, double b1) = h switch
        {
            < 60 => (cc, x, 0.0), < 120 => (x, cc, 0.0), < 180 => (0.0, cc, x),
            < 240 => (0.0, x, cc), < 300 => (x, 0.0, cc), _ => (cc, 0.0, x)
        };
        return Color.FromRgb((byte)Math.Round((r1 + m) * 255), (byte)Math.Round((g1 + m) * 255), (byte)Math.Round((b1 + m) * 255));
    }

    /// <summary>컬러 바를 메모의 둥근 모서리(8px)대로 잘라냄 — 축소 시 위·아래 왼쪽 모서리, 확장 시 위 왼쪽만.</summary>
    private void UpdateColorBarClip()
        => ColorBar.Clip = new RectangleGeometry(new Rect(0, 0, 40, _note.Collapsed ? 34 : 80), 8, 8);

    // 헤더 오버레이(#14000000 = 검정 약 8%)가 카드색 위에 합성된 최종색.
    // 축소 시 Root를 이 색으로 칠해, 하단에 Root가 1px 비쳐도 헤더와 같은 색이라 경계가 안 보이게 한다.
    private static Color HeaderBlend(Color c)
        => Color.FromRgb((byte)(c.R * 0.922), (byte)(c.G * 0.922), (byte)(c.B * 0.922));

    // 인라인 체크박스: "[ ]"/"[]"→☐, "[x]"/"[X]"→☑
    private static readonly Regex CheckboxBracket = new(@"\[[ xX]?\]");

    private bool _converting;

    private void Body_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_loading || _converting) return;
        string text = Body.Text;   // TextBox.Text getter는 전체 문자열을 새로 복사하므로 키 입력당 1회만 읽어 재사용
        // 본문에 입력한 대괄호 표기를 체크박스 기호로 자동 변환(텍스트와 혼합 가능).
        // 실행 취소/다시 실행으로 생긴 변경은 변환하지 않는다(되돌린 "[ ]"가 즉시 다시 바뀌지 않게).
        if (e.UndoAction is not (UndoAction.Undo or UndoAction.Redo)
            && text.IndexOf('[') >= 0)
        {
            var matches = CheckboxBracket.Matches(text);
            if (matches.Count > 0)
            {
                // v1.1: 본문 전체 교체(Body.Text=) 대신 '바뀐 부분만' 교체 → 스크롤 위치 유지·전체 재레이아웃 없음.
                // BeginChange/EndChange로 묶어 실행 취소 한 번에 되돌아가게 한다.
                int caret = Body.CaretIndex, adjust = 0;
                _converting = true;
                Body.BeginChange();
                try
                {
                    for (int k = matches.Count - 1; k >= 0; k--)   // 뒤에서부터 바꿔 앞쪽 인덱스 보존
                    {
                        var m = matches[k];
                        if (m.Index < caret) adjust += m.Length - 1;   // 기호 1글자로 줄어든 만큼 커서 보정
                        char inner = m.Length == 3 ? m.Value[1] : ' ';
                        Body.Select(m.Index, m.Length);
                        Body.SelectedText = (inner == 'x' || inner == 'X') ? "☑" : "☐";
                    }
                }
                finally
                {
                    Body.EndChange();
                    _converting = false;
                }
                Body.CaretIndex = Math.Max(0, caret - adjust);
                text = Body.Text;
            }
        }
        ScheduleSave();
        HeaderPreview.Text = DevPrefix + PreviewFromText(text);   // 이미 읽은 text 재사용(Split/전체복사 없이 첫 줄만)
        UpdateProgressChip(text);
        if (_viewing) RenderView();
    }

    /// <summary>본문의 [start, start+length) 구간만 교체(전체 교체 대신 — 스크롤 유지·실행 취소 단위 보존).</summary>
    private void ReplaceRange(int start, int length, string text)
    {
        Body.Select(start, length);
        Body.SelectedText = text;
    }

    // ---- 마크다운 목록 보조 ----
    // 레벨별 글머리 기호: 0=-, 1=*, 2=+ (이후 순환). 들여쓰기와 함께 레벨을 시각적으로 구분.
    private static readonly string[] BulletLevels = { "-", "*", "+" };
    private static string BulletForLevel(int level) => BulletLevels[level % BulletLevels.Length];

    private void Body_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Return && Keyboard.Modifiers == ModifierKeys.None)
            HandleListEnter(e);
        else if (e.Key == Key.Tab)
            HandleListTab(e);
        else if (e.Key == Key.B && Keyboard.Modifiers == ModifierKeys.Control)
            HandleBold(e);
        else if (Keyboard.Modifiers == ModifierKeys.Control && (e.Key == Key.OemPlus || e.Key == Key.Add))
            { SetFontSize(_note.FontSize + 1); e.Handled = true; }
        else if (Keyboard.Modifiers == ModifierKeys.Control && (e.Key == Key.OemMinus || e.Key == Key.Subtract))
            { SetFontSize(_note.FontSize - 1); e.Handled = true; }
        else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.D0)
            { SetFontSize(14); e.Handled = true; }   // 기본 크기
    }

    // ---- 본문 글자 크기(Ctrl+휠 / Ctrl +,-,0) ----
    private void Body_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Control)
        {
            SetFontSize(_note.FontSize + (e.Delta > 0 ? 1 : -1));   // Ctrl+휠 = 글자 크기
            e.Handled = true;
            return;
        }
        // 휠 한 칸당 한 줄씩 스크롤(기본 3줄 → 1줄)
        int notches = Math.Max(1, Math.Abs(e.Delta) / 120);
        for (int i = 0; i < notches; i++)
        {
            if (e.Delta > 0) Body.LineUp(); else Body.LineDown();
        }
        e.Handled = true;
    }

    private void SetFontSize(double size)
    {
        size = Math.Max(9, Math.Min(40, size));
        _note.FontSize = size;
        Body.FontSize = size;
        View.FontSize = size;
        foreach (var dp in CheckList.Children.OfType<DockPanel>())
            (RowBox(dp)).FontSize = size;   // 체크리스트 항목도 함께
        if (_viewing) RenderView();          // 제목 크기는 본문 크기 비례라 다시 그림
        ScheduleSave();
    }

    // ---- 볼드(Ctrl+B): 선택 영역을 마크다운 **..** 로 감싸기/해제(토글) ----
    private void HandleBold(KeyEventArgs e)
    {
        e.Handled = true;
        string text = Body.Text;
        int start = Body.SelectionStart;
        int len = Body.SelectionLength;

        // v1.1: 전체 교체 대신 해당 구간만 교체(스크롤 유지)
        if (len == 0)
        {
            ReplaceRange(start, 0, "****");
            Body.CaretIndex = start + 2;   // **|**
            ScheduleSave();
            return;
        }

        string sel = text.Substring(start, len);
        if (sel.Length >= 4 && sel.StartsWith("**") && sel.EndsWith("**"))
        {
            // 선택이 **...** 를 포함 → 해제
            string inner = sel.Substring(2, sel.Length - 4);
            ReplaceRange(start, len, inner);
            Body.Select(start, inner.Length);
        }
        else if (start >= 2 && start + len + 2 <= text.Length
                 && text.Substring(start - 2, 2) == "**" && text.Substring(start + len, 2) == "**")
        {
            // 선택 바깥을 **...** 가 감쌈 → 해제
            ReplaceRange(start - 2, len + 4, sel);
            Body.Select(start - 2, len);
        }
        else
        {
            // 감싸기
            ReplaceRange(start, len, "**" + sel + "**");
            Body.Select(start + 2, len);
        }
        ScheduleSave();
    }

    private void HandleListEnter(KeyEventArgs e)
    {
        int caret = Body.CaretIndex;
        string text = Body.Text;
        int lineStart = caret > 0 ? text.LastIndexOf('\n', caret - 1) + 1 : 0;
        int lineEnd = text.IndexOf('\n', caret);
        if (lineEnd < 0) lineEnd = text.Length;
        string line = text.Substring(lineStart, lineEnd - lineStart);

        var m = Regex.Match(line, @"^(\s*)([-*+]|\d+\.)\s+(.*)$");
        if (!m.Success) return;

        string indent = m.Groups[1].Value;
        string marker = m.Groups[2].Value;
        string content = m.Groups[3].Value;

        e.Handled = true;
        if (content.Trim().Length == 0)
        {
            Body.Select(lineStart, lineEnd - lineStart);
            Body.SelectedText = "";
            Body.CaretIndex = lineStart;
        }
        else
        {
            string nextMarker = marker;
            var num = Regex.Match(marker, @"^(\d+)\.$");
            if (num.Success && int.TryParse(num.Groups[1].Value, out int v))
                nextMarker = (v + 1) + ".";
            string insert = "\n" + indent + nextMarker + " ";
            ReplaceRange(caret, 0, insert);   // v1.1: 커서 위치에만 삽입(전체 교체 없음)
            Body.CaretIndex = caret + insert.Length;
        }
        ScheduleSave();
    }

    private void HandleListTab(KeyEventArgs e)
    {
        int caret = Body.CaretIndex;
        string text = Body.Text;
        int lineStart = caret > 0 ? text.LastIndexOf('\n', caret - 1) + 1 : 0;
        int lineEnd = text.IndexOf('\n', caret);
        if (lineEnd < 0) lineEnd = text.Length;
        string line = text.Substring(lineStart, lineEnd - lineStart);

        var m = Regex.Match(line, @"^(\s*)([-*+]|\d+\.)(\s+)(.*)$");
        if (!m.Success) return;

        e.Handled = true;
        string indent = m.Groups[1].Value;
        string marker = m.Groups[2].Value;
        string sp = m.Groups[3].Value;
        string content = m.Groups[4].Value;
        const string unit = "  ";
        bool shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;

        if (shift)
        {
            if (indent.StartsWith(unit)) indent = indent.Substring(unit.Length);
            else if (indent.Length > 0) indent = indent.Substring(1);
        }
        else
        {
            indent += unit;
        }

        // 레벨이 바뀌면 마커 갱신: 숫자 목록은 1부터, 글머리 기호는 레벨별 구분자(-, *, +)
        if (Regex.IsMatch(marker, @"^\d+\.$")) marker = "1.";
        else marker = BulletForLevel(indent.Length / unit.Length);

        string newLine = indent + marker + sp + content;
        int delta = newLine.Length - (lineEnd - lineStart);
        int newCaret = Math.Max(lineStart, Math.Min(caret + delta, lineStart + newLine.Length));
        Body.Select(lineStart, lineEnd - lineStart);
        Body.SelectedText = newLine;
        Body.CaretIndex = newCaret;   // 원래 커서 위치 유지(줄 끝/다음 줄로 점프 방지)
        ScheduleSave();
    }

    private void ScheduleSave()
    {
        if (_loading) return;
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    private void FlushSave()
    {
        if (_loading) return;
        _saveTimer.Stop();
        Persist();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        // 메모는 바탕화면 위젯 → Alt+Tab·작업표시줄에서 제외(ToolWindow 확장 스타일).
        // 여러 메모가 Alt+Tab을 도배하지 않게 하고, 위젯답게 화면에만 상주.
        var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
        const int GWL_EXSTYLE = -20, WS_EX_TOOLWINDOW = 0x80;
        SetWindowLong(hwnd, GWL_EXSTYLE, GetWindowLong(hwnd, GWL_EXSTYLE) | WS_EX_TOOLWINDOW);
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hwnd, int index);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hwnd, int index, int newStyle);

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        if (!_silentClose) FlushSave();
        base.OnClosing(e);
    }

    /// <summary>본문/체크리스트가 모두 비었는지.</summary>
    private bool IsEmpty()
    {
        if (_note.Type == NoteType.Checklist)
            return CheckList.Children.OfType<DockPanel>()
                .All(dp => (RowBox(dp)).Text.Trim().Length == 0);
        return string.IsNullOrWhiteSpace(Body.Text);
    }

    private void Persist()
    {
        // 빈 메모는 저장하지 않고 기존 파일도 제거(단, 알림이 걸린 메모는 보존)
        if (IsEmpty() && _note.ReminderAt is null)
        {
            try { _mgr.Store.Delete(_note); } catch (Exception ex) { AppLog.Write(ex); }
            return;
        }

        _note.Content = _note.Type == NoteType.Checklist ? SerializeChecklist() : Body.Text;
        // X/Y는 축소·확장 무관 '실제 창 위치(raw Left/Top)'로 저장 — screenpos와 기준을 맞춰야 복원 시 위치가 안 어긋남
        // (구버전은 축소 시 '확장 기준 Left'를 저장해 screenpos(raw Left)와 어긋났고, 이게 축소 메모 재시작 드리프트의 원인)
        _note.X = Left;
        _note.Y = Top;
        _note.W = _note.Collapsed ? _expandedWidth : Logical(Width);
        _note.H = _note.Collapsed ? _expandedHeight : Logical(Height);
        _note.AlwaysOnTop = Topmost;
        _note.Opacity = Opacity;
        RememberPositionForCurrentDisplay();   // 현재 모니터 구성에서의 위치 기억(A안)
        if (_mgr.Store.Save(_note)) _retryTimer.Stop();
        else if (!_retryTimer.IsEnabled) _retryTimer.Start();   // 실패 → 5초 뒤 재시도
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            ToggleCollapse();
            return;
        }

        if (e.ButtonState == MouseButtonState.Pressed)
        {
            double bx = Left, by = Top;
            try { DragMove(); } catch { /* 드래그 중 예외 무시 */ }
            // 실제로 이동했을 때만 스냅·저장(클릭/더블클릭으로 위치가 바뀌지 않도록)
            if (Math.Abs(Left - bx) > 2 || Math.Abs(Top - by) > 2)
            {
                ApplySnap();
                ScheduleSave();
            }
        }
    }

    private void ToggleCollapse() => SetCollapsed(!_note.Collapsed, save: true);

    /// <summary>실제 창 크기 → 100% 기준 크기(저장용). 소수 1자리로 반올림해 배율 왕복 오차가 파일에 쌓이지 않게 한다.</summary>
    private static double Logical(double actual) => Math.Round(actual / S, 1);

    /// <summary>
    /// 화면 배율이 바뀌었을 때(설정에서 변경) 창 크기를 새 배율에 맞춘다. 내용은 공유 변환이 이미 바꿨다.
    /// 확장 메모 = 왼쪽 위 고정, 축소 메모 = 오른쪽 가장자리 고정(축소·확장 동작과 같은 기준). 저장 크기(100% 기준)는 그대로.
    /// </summary>
    public void ApplyScaleChange(double oldScale, double newScale)
    {
        bool wasLoading = _loading;
        _loading = true;   // 크기 변경 중 자동 저장·확장크기 갱신 억제
        try
        {
            MinHeight = 0;
            if (_note.Collapsed)
            {
                double right = Left + Width;
                MinWidth = BaseMinWidth * newScale;
                Width = MinWidth;
                Height = CollapsedHeight * newScale;
                Left = right - Width;
            }
            else
            {
                double lw = Width / oldScale, lh = Height / oldScale;   // 현재 크기를 100% 기준으로
                MinWidth = BaseMinWidth * newScale;
                Width = lw * newScale;
                Height = lh * newScale;
                MinHeight = BaseMinHeight * newScale;
                _expandedWidth = Math.Round(lw, 1);
                _expandedHeight = Math.Round(lh, 1);
            }
        }
        finally { _loading = wasLoading; }
        ScheduleSave();   // 위치(축소 메모의 Left)가 바뀔 수 있어 저장
    }

    private void SetCollapsed(bool collapsed, bool save)
    {
        _note.Collapsed = collapsed;

        if (collapsed)
        {
            if (!_loading) { _expandedHeight = Logical(Height); _expandedWidth = Logical(Width); }
            HeaderBg.CornerRadius = new CornerRadius(8);    // 축소: 헤더 박스 네 모서리 모두 둥글게(카드 모양)
            HeaderBg.Visibility = Visibility.Collapsed;      // 헤더 오버레이 숨김 → Root가 헤더합성색을 직접 칠해 하단 1px 경계 제거
            Root.Background = new SolidColorBrush(HeaderBlend(_cardColor));
            BodyArea.Visibility = Visibility.Collapsed;
            MinHeight = 0;
            Height = CollapsedHeight * S;
            if (_loading)
            {
                // 복원(초기 로드) 시: Left는 이미 저장된 '축소 위치'(screenpos/X)로 세팅돼 있고,
                // Width는 아직 '확장 폭'이다. 이 상태에서 확장 폭 기준으로 우측을 고정하면
                // 매 재시작마다 (확장폭 - 최소폭)만큼 오른쪽으로 밀린다(축소 메모 위치 드리프트).
                // 폭만 최소폭으로 맞추고 Left는 그대로 유지해 드리프트를 막는다.
                Width = MinWidth;
            }
            else
            {
                double right = Left + Width;   // 라이브 토글: 우측 가장자리 고정
                Width = MinWidth;              // 최소 폭으로 통일
                Left = right - Width;          // 오른쪽 기준으로 축소(왼쪽 떠다님 방지)
            }
            Focus();   // 축소 상태에서도 ESC(확장)를 받도록 창에 포커스
        }
        else
        {
            HeaderBg.CornerRadius = new CornerRadius(8, 8, 0, 0);     // 확장: 상단만 둥글게(본문과 자연스럽게 이어짐)
            HeaderBg.Visibility = Visibility.Visible;                  // 확장: 헤더 오버레이 복원, Root는 본래 카드색
            Root.Background = new SolidColorBrush(_cardColor);
            BodyArea.Visibility = Visibility.Visible;
            MinHeight = BaseMinHeight * S;
            Height = (_expandedHeight > 120 ? _expandedHeight : 240) * S;
            double right = Left + Width;   // 우측 가장자리 고정
            Width = (_expandedWidth > 0 ? _expandedWidth : 260) * S;   // 원래 폭 복원
            Left = right - Width;          // 오른쪽 기준으로 확장(왼쪽으로 늘어남)
            if (!_loading) FocusEditor();
        }

        UpdateHeaderPreview();
        UpdateColorBarClip();
        if (save) ScheduleSave();
    }

    // 개발 빌드 표시: 실사용 메모와 헷갈리지 않게 타이틀 앞에 [DEV]
#if DEBUG
    private const string DevPrefix = "[DEV] ";
#else
    private const string DevPrefix = "";
#endif

    private void UpdateHeaderPreview() => HeaderPreview.Text = DevPrefix + FirstLinePreview();

    private string FirstLinePreview()
    {
        if (_note.Type == NoteType.Checklist)
        {
            string first = FirstItemTextBox()?.Text ?? "";
            return string.IsNullOrEmpty(first) ? "(빈 메모)" : first;
        }
        return PreviewFromText(Body.Text);
    }

    /// <summary>첫 비어있지 않은 줄을 Replace/Split 없이 단일 스캔으로 추출(키 입력마다 호출되는 핫패스).</summary>
    private static string PreviewFromText(string? text)
    {
        if (string.IsNullOrEmpty(text)) return "(빈 메모)";
        int i = 0, n = text.Length;
        while (i < n)
        {
            int nl = text.IndexOf('\n', i);
            int end = nl < 0 ? n : nl;
            string line = CleanPreview(text.Substring(i, end - i).Trim());   // \r 포함 앞뒤 공백 제거
            if (line.Length > 0) return line;
            if (nl < 0) break;
            i = nl + 1;
        }
        return "(빈 메모)";
    }

    /// <summary>v1.1: 타이틀에 마크다운 기호가 그대로 보이지 않게 정리("# 제목" → "제목", "**굵게**" → "굵게").</summary>
    private static string CleanPreview(string line)
    {
        if (line.Length == 0) return line;
        if (line[0] == '#') line = line.TrimStart('#').TrimStart();
        if (line.Contains("**")) line = line.Replace("**", "");
        if (line.Contains('`')) line = line.Replace("`", "");
        return line.Trim();
    }

    // ---- v1.1 하단 정보 칩 ----

    /// <summary>알림 칩(설정 여부만, 시각은 표시하지 않음)과 체크 진행 칩을 갱신.</summary>
    public void RefreshChips()
    {
        ReminderChip.Visibility = _note.ReminderAt is null ? Visibility.Collapsed : Visibility.Visible;
        ReminderChip.ToolTip = null;
        if (_note.Type == NoteType.Checklist)
        {
            var rows = CheckList.Children.OfType<DockPanel>().Select(dp => dp.Children.OfType<CheckBox>().FirstOrDefault()).Where(cb => cb is not null).ToList();
            SetProgress(rows.Count(cb => cb!.IsChecked == true), rows.Count);
        }
        else UpdateProgressChip(Body.Text);
    }

    /// <summary>본문의 ☐/☑ 개수로 진행 칩 갱신(키 입력마다 호출 — 단일 스캔).</summary>
    private void UpdateProgressChip(string text)
    {
        int done = 0, total = 0;
        foreach (char c in text)
        {
            if (c == '☐') total++;
            else if (c == '☑') { total++; done++; }
        }
        SetProgress(done, total);
    }

    private void SetProgress(int done, int total)
    {
        if (total > 0)
        {
            ProgressChipText.Text = $"{done}/{total}";
            ProgressChip.Visibility = Visibility.Visible;
        }
        else ProgressChip.Visibility = Visibility.Collapsed;

        bool any = ProgressChip.Visibility == Visibility.Visible || ReminderChip.Visibility == Visibility.Visible;
        var was = Chips.Visibility;
        Chips.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
        if (was != Chips.Visibility)
        {
            // 칩이 보이면 본문 아래 여백을 늘려 마지막 줄이 칩에 가리지 않게
            double bottom = any ? 24 : 14;
            Body.Margin = new Thickness(12, 6, 3, bottom);
            ViewHost.Margin = new Thickness(12, 6, 3, bottom);
            CheckHost.Margin = new Thickness(8, 4, 3, any ? 22 : 12);
        }
    }

    // ---- v1.1 마크다운 보기 모드 ----

    private bool _viewing;

    private bool CanView =>
        _mgr.Settings.Current.MarkdownView
        && _note.Type == NoteType.Text
        && !string.IsNullOrWhiteSpace(Body.Text);

    private void RenderView()
        => MarkdownLite.Render(View, Body.Text, Body.FontSize, _darkBg, OpenUrl);

    /// <summary>편집기를 숨기고 서식이 입혀진 보기로 전환(편집 중이 아닐 때). 조건이 안 되면 편집기 유지.</summary>
    public void EnterView()
    {
        if (!CanView) { ShowEditorVisual(); return; }
        double offset = Body.VerticalOffset;
        RenderView();
        Body.Visibility = Visibility.Collapsed;
        ViewHost.Visibility = Visibility.Visible;
        ViewHost.ScrollToVerticalOffset(offset);
        _viewing = true;
    }

    /// <summary>보기 → 편집기로 전환하고 커서를 지정 위치에 둔다.</summary>
    private void EnterEdit(int caret)
    {
        ShowEditorVisual();
        Activate();
        Dispatcher.BeginInvoke(() =>
        {
            Body.Focus();
            Body.CaretIndex = Math.Max(0, Math.Min(caret, Body.Text.Length));
        }, DispatcherPriority.Input);
    }

    private void ShowEditorVisual()
    {
        _viewing = false;
        ViewHost.Visibility = Visibility.Collapsed;
        if (_note.Type == NoteType.Text) Body.Visibility = Visibility.Visible;
    }

    /// <summary>설정 변경 시 호출: 보기 모드가 꺼지면 편집기로, 켜지면(편집 중이 아닌 창만) 보기로.</summary>
    public void ApplyViewSetting()
    {
        if (!_mgr.Settings.Current.MarkdownView) ShowEditorVisual();
        else if (!IsActive) EnterView();
    }

    private void View_MouseUp(object sender, MouseButtonEventArgs e)
    {
        // 스크롤바 조작은 무시
        for (var d = e.OriginalSource as DependencyObject; d is not null && d != ViewHost; d = ParentOf(d))
            if (d is ScrollBar) return;

        // 클릭 지점의 글자 → 감싼 인라인을 위로 훑어 링크/체크/줄 판정
        int caret = Body.Text.Length;   // 빈 곳 클릭이면 본문 끝
        var pos = View.GetPositionFromPoint(e.GetPosition(View), snapToText: false);
        for (DependencyObject? d = pos?.Parent; d is not null && d != View; d = ParentOf(d))
        {
            if (d is System.Windows.Documents.Hyperlink) return;   // 링크는 Hyperlink.Click이 처리
            if (d is FrameworkContentElement fce && fce.Tag is MarkdownLite.CheckTag ct)
            {
                ReplaceRange(ct.Index, ct.Length, ct.Replacement);   // 체크 토글(보기 상태 유지)
                e.Handled = true;
                return;
            }
            if (d is FrameworkContentElement f && f.Tag is MarkdownLite.LineTag lt) { caret = lt.End; break; }
        }

        // 그 외 클릭 = 편집 시작. 클릭한 줄의 끝에 커서를 둔다.
        e.Handled = true;
        EnterEdit(caret);
    }

    private void View_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Control)
        {
            SetFontSize(_note.FontSize + (e.Delta > 0 ? 1 : -1));
            e.Handled = true;
            return;
        }
        int notches = Math.Max(1, Math.Abs(e.Delta) / 120);
        for (int i = 0; i < notches; i++)
        {
            if (e.Delta > 0) ViewHost.LineUp(); else ViewHost.LineDown();
        }
        e.Handled = true;
    }

    private static DependencyObject? ParentOf(DependencyObject d) => d switch
    {
        FrameworkContentElement fce => fce.Parent,
        Visual v => VisualTreeHelper.GetParent(v),
        _ => LogicalTreeHelper.GetParent(d)
    };

    private static void OpenUrl(string url)
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); }
        catch { /* 실행 실패 무시 */ }
    }

    private void Add_Click(object sender, RoutedEventArgs e) => _mgr.CreateNew();

    private void TopMost_Click(object sender, RoutedEventArgs e)
    {
        Topmost = !Topmost;
        UpdateTopButton();
        ScheduleSave();
    }

    private void UpdateTopButton()
    {
        TopBtn.Content = ((char)(Topmost ? 0xE840 : 0xE718)).ToString();
        var onColor = _darkBg ? Color.FromRgb(0xEC, 0xEC, 0xEC) : Color.FromRgb(0x22, 0x22, 0x22);
        TopBtn.Foreground = new SolidColorBrush(Topmost ? onColor : Color.FromRgb(0x9A, 0x9A, 0x9A));
        TopBtn.ToolTip = Topmost ? "항상 위: 켜짐" : "항상 위: 꺼짐";
    }

    private void Close_Click(object sender, RoutedEventArgs e) => HideWidget();

    /// <summary>위젯 숨김(X): 숨김 상태를 저장하고 창을 숨긴다(재시작 시에도 숨김 유지). 삭제는 메모 관리에서만.</summary>
    public void HideWidget()
    {
        _note.Hidden = true;
        FlushSave();
        Hide();
    }

    /// <summary>위젯 표시: 숨김 해제를 저장하고 창을 보인다.</summary>
    public void ShowWidget()
    {
        bool wasHidden = _note.Hidden;
        _note.Hidden = false;
        Show();
        Activate();
        if (wasHidden) FlushSave();
    }

    private void Menu_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu();

        // 1) 알림
        var remItem = new MenuItem
        {
            Header = _note.ReminderAt is DateTime r ? $"알림: {r:MM/dd HH:mm}…" : "알림 설정…",
            Icon = MenuIcon("")
        };
        remItem.Click += (_, _) => OpenReminderDialog();
        menu.Items.Add(remItem);

        menu.Items.Add(new Separator());

        // 2) 체크리스트/텍스트 전환
        var typeItem = new MenuItem
        {
            Header = _note.Type == NoteType.Checklist ? "텍스트로 전환" : "체크리스트로 전환",
            Icon = MenuIcon(_note.Type == NoteType.Checklist ? "" : "")
        };
        typeItem.Click += (_, _) =>
            ConvertTo(_note.Type == NoteType.Checklist ? NoteType.Text : NoteType.Checklist);
        menu.Items.Add(typeItem);

        menu.Items.Add(new Separator());

        // 3) 투명도 슬라이더(25% 단위)
        var opacityPanel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 4, 0) };
        opacityPanel.Children.Add(new TextBlock
        {
            Text = "투명도",
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0)
        });
        var slider = new Slider
        {
            Minimum = 0.25,
            Maximum = 1.0,
            Value = Math.Clamp(Opacity, 0.25, 1.0),
            Width = 110,
            VerticalAlignment = VerticalAlignment.Center,
            TickFrequency = 0.25,
            IsSnapToTickEnabled = true,
            LargeChange = 0.25,
            SmallChange = 0.25
        };
        slider.ValueChanged += (_, ev) =>
        {
            Opacity = ev.NewValue;
            _note.Opacity = ev.NewValue;
            ScheduleSave();
        };
        opacityPanel.Children.Add(slider);
        menu.Items.Add(new MenuItem { Header = opacityPanel, StaysOpenOnClick = true, Icon = MenuIcon("") });

        menu.Items.Add(new Separator());

        // 4) 색상 팔레트(그레이·다크 먼저, 이후 기존 순서)
        foreach (var (name, hex) in Palette)
        {
            var captured = hex;
            var item = new MenuItem
            {
                Header = name,
                Icon = new System.Windows.Shapes.Rectangle
                {
                    Width = 12, Height = 12, RadiusX = 2, RadiusY = 2, Fill = ToBrush(hex)
                }
            };
            item.Click += (_, _) =>
            {
                _note.Color = captured;
                _mgr.LastColor = captured;
                ApplyColor(captured);
                ScheduleSave();
            };
            menu.Items.Add(item);
        }

        menu.Items.Add(new Separator());
        var trashItem = new MenuItem { Header = "삭제(휴지통)", Icon = MenuIcon("") };
        trashItem.Click += (_, _) => _mgr.DeleteToTrash(_note);   // 휴지통 이동(복구 가능)
        menu.Items.Add(trashItem);

        menu.PlacementTarget = (UIElement)sender;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    private static TextBlock MenuIcon(string glyph) => new()
    {
        Text = glyph,
        FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
        FontSize = 13,
        VerticalAlignment = VerticalAlignment.Center
    };

    private void OpenReminderDialog()
    {
        var dlg = new ReminderDialog(_note.ReminderAt, _note.ReminderRepeat) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        if (dlg.Cleared) { _note.ReminderAt = null; _note.ReminderRepeat = "none"; }
        else { _note.ReminderAt = dlg.ResultAt; _note.ReminderRepeat = dlg.ResultRepeat; }
        FlushSave();   // 즉시 저장(타이머가 디스크에서 읽음)
        UpdateHeaderPreview();
        RefreshChips();
    }

    private static Brush ToBrush(string hex)
    {
        try { return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)); }
        catch { return Brushes.Transparent; }
    }

    private void ResizeGrip_DragDelta(object sender, DragDeltaEventArgs e)
    {
        // Thumb 이동량은 배율 적용 전(내용 좌표) 값 → 창 좌표로 환산
        var newW = Width + e.HorizontalChange * S;
        var newH = Height + e.VerticalChange * S;
        if (newW >= MinWidth) Width = newW;
        if (newH >= MinHeight) Height = newH;
    }

    private void ResizeGripLeft_DragDelta(object sender, DragDeltaEventArgs e)
    {
        // 왼쪽 가장자리를 끌어 폭 조절(왼쪽으로 끌면 넓어짐): Left 이동 + Width 반대
        double dx = e.HorizontalChange * S;   // 내용 좌표 → 창 좌표
        var newW = Width - dx;
        var newH = Height + e.VerticalChange * S;
        if (newW >= MinWidth)
        {
            Left += dx;
            Width = newW;
        }
        if (newH >= MinHeight) Height = newH;
    }

    /// <summary>저장 없이 창만 닫음(완전 삭제 시).</summary>
    public void CloseSilently()
    {
        _silentClose = true;
        Close();
    }

    /// <summary>현재 내용을 즉시 디스크에 반영(백업 직전 등).</summary>
    public void Flush() => FlushSave();

    /// <summary>현재 내용 + 휴지통 표시를 저장하고 창을 닫음.</summary>
    public void FlushAndTrash()
    {
        _note.TrashedAt = DateTime.Now;
        _note.Content = _note.Type == NoteType.Checklist ? SerializeChecklist() : Body.Text;
        // X/Y는 축소·확장 무관 '실제 창 위치(raw Left/Top)'로 저장 — screenpos와 기준을 맞춰야 복원 시 위치가 안 어긋남
        // (구버전은 축소 시 '확장 기준 Left'를 저장해 screenpos(raw Left)와 어긋났고, 이게 축소 메모 재시작 드리프트의 원인)
        _note.X = Left;
        _note.Y = Top;
        _note.W = _note.Collapsed ? _expandedWidth : Logical(Width);
        _note.H = _note.Collapsed ? _expandedHeight : Logical(Height);
        _note.AlwaysOnTop = Topmost;
        _note.Opacity = Opacity;
        _mgr.Store.Save(_note);   // 휴지통 메모는 빈 여부와 무관하게 기록
        _silentClose = true;
        Close();
    }

    // ---- 체크리스트 ----

    private void ConvertTo(NoteType type)
    {
        if (_note.Type == type) return;

        if (type == NoteType.Checklist)
        {
            LoadChecklist(Body.Text, plainAsItem: true);   // 변환: 모든 줄을 항목화(박스)
            _note.Type = NoteType.Checklist;
            _note.Content = SerializeChecklist();
        }
        else
        {
            _note.Content = SerializeChecklist();
            _note.Type = NoteType.Text;
            _loading = true;             // 변환 중 "[ ]"→☐ 자동변환 억제(체크리스트 마크다운 보존)
            Body.Text = _note.Content;
            _loading = false;
        }

        ApplyTypeUI();
        UpdateHeaderPreview();
        ScheduleSave();
        FocusEditor();
    }

    private void ApplyTypeUI()
    {
        bool checklist = _note.Type == NoteType.Checklist;
        Body.Visibility = checklist ? Visibility.Collapsed : Visibility.Visible;
        CheckHost.Visibility = checklist ? Visibility.Visible : Visibility.Collapsed;
        ViewHost.Visibility = Visibility.Collapsed;   // 종류 전환 시 보기 모드 해제(편집 상태로)
        _viewing = false;
    }

    private void LoadChecklist(string? content, bool plainAsItem)
    {
        CheckList.Children.Clear();
        foreach (var raw in (content ?? "").Replace("\r", "").Split('\n'))
        {
            var m = Regex.Match(raw, @"^\s*-\s*\[([ xX])\]\s?(.*)$");
            if (m.Success)
                AddItemRow(m.Groups[1].Value.Equals("x", StringComparison.OrdinalIgnoreCase), m.Groups[2].Value, hasBox: true);
            else if (raw.Trim().Length > 0)
                AddItemRow(false, raw.Trim(), hasBox: plainAsItem);   // 변환=항목화(박스) / 로드=텍스트 줄
        }
        if (CheckList.Children.Count == 0)
            AddItemRow(false, "", hasBox: true);
    }

    private DockPanel AddItemRow(bool done, string text, bool hasBox = true, DockPanel? after = null)
    {
        var dp = BuildRow(done, text, hasBox);
        int idx = after != null ? CheckList.Children.IndexOf(after) + 1 : CheckList.Children.Count;
        CheckList.Children.Insert(idx, dp);
        return dp;
    }

    /// <summary>체크리스트 행 구성. hasBox=false면 체크박스 없는 '텍스트 줄'.</summary>
    private DockPanel BuildRow(bool done, string text, bool hasBox)
    {
        var tb = new TextBox
        {
            Text = text,
            BorderThickness = new Thickness(0),
            Background = Brushes.Transparent,
            FontSize = Math.Max(9, Math.Min(40, _note.FontSize)),
            FontFamily = new FontFamily("Segoe UI, Malgun Gothic"),
            VerticalAlignment = VerticalAlignment.Center
        };
        ApplyStrike(tb, hasBox && done);

        var dp = new DockPanel { Margin = new Thickness(0, 1, 0, 1), LastChildFill = true };

        if (hasBox)
        {
            var cb = new CheckBox
            {
                IsChecked = done,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0)
            };
            cb.Click += (_, _) => { ApplyStrike(tb, cb.IsChecked == true); OnChecklistChanged(); };
            DockPanel.SetDock(cb, Dock.Left);
            dp.Children.Add(cb);
        }

        // 체크박스 추가/제거 토글(호버 시 표시): 박스 제거 시 그 줄은 텍스트로 남음
        var toggle = new Button
        {
            Content = hasBox ? "✕" : "☐",
            Width = 18, Height = 18, FontSize = hasBox ? 11 : 12,
            Padding = new Thickness(0), Margin = new Thickness(4, 0, 0, 0),
            Background = Brushes.Transparent, BorderThickness = new Thickness(0),
            Foreground = new SolidColorBrush(Color.FromRgb(0xAA, 0xAA, 0xAA)),
            Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center,
            Opacity = 0, ToolTip = hasBox ? "체크박스 제거(텍스트 줄로)" : "체크박스 추가"
        };
        toggle.Click += (_, _) => ToggleBox(dp);
        DockPanel.SetDock(toggle, Dock.Right);
        dp.Children.Add(toggle);

        dp.Children.Add(tb);   // 남은 공간 채움

        tb.TextChanged += (_, _) => OnChecklistChanged();
        tb.PreviewKeyDown += (_, e) => ChecklistKey(dp, tb, e);
        dp.MouseEnter += (_, _) => toggle.Opacity = 1;
        dp.MouseLeave += (_, _) => toggle.Opacity = 0;

        return dp;
    }

    // 행에서 항목 TextBox를 타입으로 찾음
    private static TextBox RowBox(DockPanel dp) => dp.Children.OfType<TextBox>().First();

    /// <summary>행의 체크박스를 추가/제거 토글. 박스를 제거해도 그 줄(텍스트)은 남는다(줄 삭제 아님).</summary>
    private void ToggleBox(DockPanel dp)
    {
        int i = CheckList.Children.IndexOf(dp);
        if (i < 0) return;
        bool hadBox = dp.Children.OfType<CheckBox>().Any();
        string text = RowBox(dp).Text;
        var nrow = BuildRow(false, text, !hadBox);
        CheckList.Children.RemoveAt(i);
        CheckList.Children.Insert(i, nrow);
        RowBox(nrow).Focus();
        OnChecklistChanged();
    }

    private void ApplyStrike(TextBox tb, bool done)
    {
        tb.TextDecorations = done
            ? System.Windows.TextDecorations.Strikethrough
            : new TextDecorationCollection();
        var baseFg = _darkBg ? Color.FromRgb(0xEC, 0xEC, 0xEC) : Color.FromRgb(0x22, 0x22, 0x22);
        var doneFg = _darkBg ? Color.FromRgb(0x88, 0x88, 0x88) : Color.FromRgb(0x99, 0x99, 0x99);
        tb.Foreground = new SolidColorBrush(done ? doneFg : baseFg);
    }

    private void ChecklistKey(DockPanel dp, TextBox tb, KeyEventArgs e)
    {
        int i = CheckList.Children.IndexOf(dp);
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            var row = AddItemRow(false, "", after: dp);
            RowBox(row).Focus();
            OnChecklistChanged();
        }
        else if (e.Key == Key.Back && tb.Text.Length == 0 && tb.CaretIndex == 0 && CheckList.Children.Count > 1)
        {
            e.Handled = true;
            CheckList.Children.Remove(dp);
            RowBox((DockPanel)CheckList.Children[Math.Max(0, i - 1)]).Focus();
            OnChecklistChanged();
        }
        else if (e.Key == Key.Up && i > 0)
        {
            e.Handled = true;
            FocusRow(i - 1, tb.CaretIndex);          // 위 행, 같은 열 유지
        }
        else if (e.Key == Key.Down && i < CheckList.Children.Count - 1)
        {
            e.Handled = true;
            FocusRow(i + 1, tb.CaretIndex);          // 아래 행
        }
        else if (e.Key == Key.Left && tb.CaretIndex == 0 && i > 0)
        {
            e.Handled = true;
            FocusRow(i - 1, int.MaxValue);           // 줄 처음에서 ← : 이전 행 끝
        }
        else if (e.Key == Key.Right && tb.CaretIndex == tb.Text.Length && i < CheckList.Children.Count - 1)
        {
            e.Handled = true;
            FocusRow(i + 1, 0);                       // 줄 끝에서 → : 다음 행 처음
        }
    }

    /// <summary>지정 인덱스 행의 텍스트박스로 포커스 이동(캐럿 위치 지정).</summary>
    private void FocusRow(int index, int caret)
    {
        if (index < 0 || index >= CheckList.Children.Count) return;
        if (CheckList.Children[index] is not DockPanel d) return;
        var t = RowBox(d);
        t.Focus();
        t.CaretIndex = Math.Min(Math.Max(0, caret), t.Text.Length);
    }

    private void OnChecklistChanged()
    {
        if (_loading) return;
        _note.Content = SerializeChecklist();
        ScheduleSave();
        UpdateHeaderPreview();
        RefreshChips();
    }

    private string SerializeChecklist()
    {
        var sb = new StringBuilder();
        foreach (var dp in CheckList.Children.OfType<DockPanel>())
        {
            var cb = dp.Children.OfType<CheckBox>().FirstOrDefault();
            var tb = RowBox(dp);
            if (cb is null)
                sb.Append(tb.Text).Append('\n');                                                      // 박스 없는 텍스트 줄
            else
                sb.Append("- [").Append(cb.IsChecked == true ? "x" : " ").Append("] ").Append(tb.Text).Append('\n');
        }
        return sb.ToString().TrimEnd('\n');
    }

    private TextBox? FirstItemTextBox()
    {
        var dp = CheckList.Children.OfType<DockPanel>().FirstOrDefault();
        return dp is null ? null : RowBox(dp);
    }

    // ---- 위치 스냅 (드롭 시): 화면 가장자리 + 메모끼리 겹치지 않게 인접 ----
    private const double SnapGap = 1;   // 메모 사이 간격(px)

    private void ApplySnap()
    {
        var (waLeft, waTop, waRight, waBottom) = CurrentMonitorWorkArea();
        double L = Left + MarginL, T = Top + MarginT, R = Left + Width - MarginR, B = Top + Height - MarginB;

        // 가장 가까운 스냅만 채택(축별). 후보 없으면 현재 위치 유지.
        double nl = Left, nt = Top, bx = SnapDistance + 0.01, by = SnapDistance + 0.01;
        void TryX(double moved) { if (Math.Abs(moved) < bx) { bx = Math.Abs(moved); nl = Left + moved; } }
        void TryY(double moved) { if (Math.Abs(moved) < by) { by = Math.Abs(moved); nt = Top + moved; } }

        // 1) 화면 가장자리(좌/우, 상/하 중 가까운 쪽)
        TryX(waLeft - L); TryX(waRight - R);
        TryY(waTop - T);  TryY(waBottom - B);

        // 2) 메모끼리: 세로로 겹치는 창엔 좌/우, 가로로 겹치는 창엔 상/하로만 '붙임'
        //    (다른 축으로 떨어진 창엔 스냅 안 함 → 멀리 있는 창에 끌려가던 오작동 제거)
        foreach (var o in _mgr.OpenWindowsExcept(this))
        {
            double oL = o.Left + MarginL, oT = o.Top + MarginT, oR = o.Left + o.Width - MarginR, oB = o.Top + o.Height - MarginB;
            if (T < oB && B > oT) { TryX((oR + SnapGap) - L); TryX((oL - SnapGap) - R); }  // 세로 겹침 → O 오른쪽/왼쪽 인접
            if (L < oR && R > oL)   // 가로 겹침 → O 아래/위 인접 + 좌/우 가장자리 정렬
            {
                TryY((oB + SnapGap) - T); TryY((oT - SnapGap) - B);
                TryX(oL - L);   // 왼쪽 가장자리 맞춤
                TryX(oR - R);   // 오른쪽 가장자리 맞춤
            }
        }

        Left = nl; Top = nt;

        // 3) 겹침 방지: 스냅 뒤에도(또는 스냅 없이 위에 떨군 경우) 겹치면 최소로 밀어 분리
        ResolveOverlap();

        // 4) 작업영역 밖으로 나가지 않도록 끌어들임(헤더를 항상 잡을 수 있게)
        ClampToWorkArea();
    }

    /// <summary>모니터 구성 변경 시: 이 구성에 저장된 위치가 있으면 정확히 그 자리로 복원한다(자동 재정렬 없음).
    /// 저장된 자리가 없거나 헤더가 화면 밖이라 잡을 수 없을 때만 '최소 이동'으로 화면 안에 들여온다.
    /// (겹침 강제분리·계단식 이동 없음 → 위로 잘리거나 한 곳에 몰리지 않음.) 한 번 정해진 자리는 구성별로 유지.</summary>
    public void RestoreForDisplay(string sig)
    {
        if (_note.ScreenPositions.TryGetValue(sig, out var pos) && TryParseXY(pos, out double x, out double y))
        { Left = x; Top = y; }            // 이 구성에서 마지막에 둔 자리로 정확히 복원
        NudgeOnScreenIfHeaderHidden();    // 헤더가 화면 밖일 때만 최소한 들여옴
        RememberPositionForCurrentDisplay();
        ScheduleSave();
    }

    /// <summary>헤더(상단 바)가 현재 모니터 작업영역에서 '잡을 수 없을' 때만, 최소 이동으로 화면 안에 들여온다.
    /// 겹침 분리·계단식 이동을 하지 않으므로 위로 잘리거나 한 곳에 뭉치지 않는다.</summary>
    private void NudgeOnScreenIfHeaderHidden()
    {
        var (waL, waT, waR, waB) = CurrentMonitorWorkArea();
        double headerH = CollapsedHeight * S; const double minGrab = 24;   // 헤더가 가로 24px 이상 보이면 '잡을 수 있음'으로 간주
        double ix = Math.Min(Left + Width, waR) - Math.Max(Left, waL);   // 헤더 가로 겹침 폭
        double iy = Math.Min(Top + headerH, waB) - Math.Max(Top, waT);   // 헤더 세로 겹침 폭
        if (ix >= minGrab && iy >= 10) return;                            // 충분히 보임 → 건드리지 않음(고정)

        double nx = Left, ny = Top;
        if (nx + Width > waR) nx = waR - Width;      // 오른쪽 밖 → 안으로
        if (nx < waL) nx = waL;                       // 왼쪽 밖 → 안으로
        if (ny + headerH > waB) ny = waB - headerH;   // 아래 밖 → 안으로
        if (ny < waT) ny = waT;                        // 위 밖 → 안으로(음수 Y 방지)
        Left = nx; Top = ny;
    }

    /// <summary>현재 창 위치를 '현재 모니터 구성' 키에 기록(A안).</summary>
    private void RememberPositionForCurrentDisplay()
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        // 구버전 형식(해상도 'x' 포함) 오염 키 정리 — 현재는 위치(X,Y)만 사용
        foreach (var k in _note.ScreenPositions.Keys.Where(k => k.Contains('x')).ToList())
            _note.ScreenPositions.Remove(k);
        _note.ScreenPositions[MemoJ.App.DisplaySignature()] = $"{Left.ToString(inv)},{Top.ToString(inv)}";
    }

    private static bool TryParseXY(string s, out double x, out double y)
    {
        x = y = 0;
        var p = s.Split(',');
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        return p.Length == 2
            && double.TryParse(p[0], System.Globalization.NumberStyles.Any, inv, out x)
            && double.TryParse(p[1], System.Globalization.NumberStyles.Any, inv, out y);
    }

    /// <summary>창이 현재 모니터 작업영역을 벗어나지 않도록 끌어들인다(좌상단=헤더 우선 노출).</summary>
    private void ClampToWorkArea()
    {
        var (waLeft, waTop, waRight, waBottom) = CurrentMonitorWorkArea();
        double R = Left + Width - MarginR, B = Top + Height - MarginB;
        if (R > waRight) Left -= (R - waRight);
        if (B > waBottom) Top -= (B - waBottom);
        if (Left + MarginL < waLeft) Left = waLeft - MarginL;
        if (Top + MarginT < waTop) Top = waTop - MarginT;
    }

    /// <summary>다른 메모와 겹치면 가장 적게 이동하는 방향(좌/우/상/하)으로 밀어 겹침을 없앤다.</summary>
    private void ResolveOverlap()
    {
        for (int iter = 0; iter < 6; iter++)
        {
            double L = Left + MarginL, T = Top + MarginT, R = Left + Width - MarginR, B = Top + Height - MarginB;
            bool moved = false;
            foreach (var o in _mgr.OpenWindowsExcept(this))
            {
                double oL = o.Left + MarginL, oT = o.Top + MarginT, oR = o.Left + o.Width - MarginR, oB = o.Top + o.Height - MarginB;
                if (L < oR && R > oL && T < oB && B > oT)   // 겹침
                {
                    double left = (oL - SnapGap) - R, right = (oR + SnapGap) - L;
                    double up = (oT - SnapGap) - B, down = (oB + SnapGap) - T;
                    double mx = Math.Abs(left) <= Math.Abs(right) ? left : right;
                    double my = Math.Abs(up) <= Math.Abs(down) ? up : down;
                    if (Math.Abs(mx) <= Math.Abs(my)) Left += mx; else Top += my;
                    moved = true;
                    break;   // 위치 바뀌었으니 처음부터 다시 검사
                }
            }
            if (!moved) break;
        }
    }

    private (double left, double top, double right, double bottom) CurrentMonitorWorkArea() => WorkAreaOf(this);

    /// <summary>창이 놓인 모니터의 작업 영역(WPF 단위). 관리 창의 화면 배율 맞춤에서도 쓴다.</summary>
    internal static (double left, double top, double right, double bottom) WorkAreaOf(Window win)
    {
        try
        {
            var hwnd = new System.Windows.Interop.WindowInteropHelper(win).EnsureHandle();
            var screen = System.Windows.Forms.Screen.FromHandle(hwnd);
            var wa = screen.WorkingArea;
            var src = PresentationSource.FromVisual(win);
            if (src?.CompositionTarget != null)
            {
                var m = src.CompositionTarget.TransformFromDevice;
                var tl = m.Transform(new System.Windows.Point(wa.Left, wa.Top));
                var br = m.Transform(new System.Windows.Point(wa.Right, wa.Bottom));
                return (tl.X, tl.Y, br.X, br.Y);
            }
        }
        catch
        {
            // 폴백: 주 모니터 작업영역
        }
        var w = SystemParameters.WorkArea;
        return (w.Left, w.Top, w.Right, w.Bottom);
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            ToggleCollapse();   // ESC: 축소 ↔ 확장 토글
            e.Handled = true;
            return;
        }
        // 보기 모드에서 글자를 치기 시작하면 편집기로 전환(본문 끝에 이어 쓰기)
        if (_viewing && !_note.Collapsed && Keyboard.Modifiers is ModifierKeys.None or ModifierKeys.Shift
            && e.Key is not (Key.LeftShift or Key.RightShift or Key.Tab or Key.System))
            EnterEdit(Body.Text.Length);
    }

    private void Body_MouseMove(object sender, MouseEventArgs e)
    {
        // Ctrl + URL 위에서 손가락 커서로 '클릭 가능' 표시
        if (Keyboard.Modifiers == ModifierKeys.Control)
        {
            int idx = Body.GetCharacterIndexFromPoint(e.GetPosition(Body), true);
            var url = idx >= 0 ? ExtractUrl(Body.Text, idx) : null;
            Body.Cursor = url is not null ? Cursors.Hand : Cursors.IBeam;
        }
        else if (Body.Cursor != Cursors.IBeam)
        {
            Body.Cursor = Cursors.IBeam;
        }
    }

    private void Body_MouseDown(object sender, MouseButtonEventArgs e)
    {
        var pos = e.GetPosition(Body);

        // 체크박스 기호를 직접 클릭하면 토글(수정자 없이). snapToText=false → 글자 위가 아니면 -1(빈 영역 오토글 방지).
        if (Keyboard.Modifiers == ModifierKeys.None)
        {
            int hit = Body.GetCharacterIndexFromPoint(pos, false);
            foreach (int i in new[] { hit, hit - 1 })
            {
                if (i < 0 || i >= Body.Text.Length) continue;
                char c = Body.Text[i];
                if (c == '☐' || c == '☑')
                {
                    ReplaceRange(i, 1, c == '☐' ? "☑" : "☐");   // v1.1: 해당 글자만 교체
                    Body.CaretIndex = i + 1;
                    e.Handled = true;
                    ScheduleSave();
                    return;
                }
            }
        }

        // URL: Ctrl+클릭
        if (Keyboard.Modifiers != ModifierKeys.Control) return;
        int idx = Body.GetCharacterIndexFromPoint(pos, true);
        if (idx < 0) return;
        var url = ExtractUrl(Body.Text, idx);
        if (url is null) return;
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); }
        catch { /* 실행 실패 무시 */ }
        e.Handled = true;
    }

    private static string? ExtractUrl(string text, int idx)
    {
        if (string.IsNullOrEmpty(text)) return null;
        if (idx >= text.Length) idx = text.Length - 1;
        if (idx < 0) return null;
        int start = idx, end = idx;
        while (start > 0 && !char.IsWhiteSpace(text[start - 1])) start--;
        while (end < text.Length && !char.IsWhiteSpace(text[end])) end++;
        var word = text.Substring(start, end - start).Trim();
        // 문장부호로 끝난 URL("…com," "(https://…)" 등)은 꼬리 부호 제거. 괄호는 짝이 없을 때만 제거.
        word = word.TrimEnd('.', ',', ';', '!', '?', '"', '\'', '>', '」', '』');
        if (word.EndsWith(')') && !word.Contains('(')) word = word.TrimEnd(')');

        // [보안] 셸 실행(ShellExecute)에 넘기기 전에 정식 http/https 절대 URI인지 검증하고,
        // 정규화된 AbsoluteUri만 넘긴다(다른 프로토콜 핸들러·로컬 파일 실행 차단).
        if (Uri.TryCreate(word, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            && !string.IsNullOrEmpty(uri.Host))
            return uri.AbsoluteUri;
        return null;
    }

    private static (double x, double y) ClampToVisible(double x, double y)
    {
        double minX = SystemParameters.VirtualScreenLeft;
        double minY = SystemParameters.VirtualScreenTop;
        double maxX = minX + SystemParameters.VirtualScreenWidth;
        double maxY = minY + SystemParameters.VirtualScreenHeight;

        if (double.IsNaN(x) || x < minX || x > maxX - 60) x = minX + 80;
        if (double.IsNaN(y) || y < minY || y > maxY - 60) y = minY + 80;
        return (x, y);
    }
}
