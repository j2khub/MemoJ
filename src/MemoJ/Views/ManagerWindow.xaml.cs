using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.IO.Compression;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MemoJ.Models;
using MemoJ.Services;

namespace MemoJ.Views;

public class NoteRow : System.ComponentModel.INotifyPropertyChanged
{
    private bool _checked;
    public bool Checked
    {
        get => _checked;
        set
        {
            if (_checked == value) return;
            _checked = value;
            PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(Checked)));
        }
    }
    public Note Note { get; init; } = null!;
    public string Title { get; init; } = "";
    public string Preview { get; init; } = "";
    public string StatusText { get; init; } = "";
    // v1.1 카드 색: 메모 색 그대로 + 밝기에 맞는 글자색·테두리
    public System.Windows.Media.Brush Bg { get; init; } = System.Windows.Media.Brushes.White;
    public System.Windows.Media.Brush Edge { get; init; } = System.Windows.Media.Brushes.LightGray;
    public System.Windows.Media.Brush Fg { get; init; } = System.Windows.Media.Brushes.Black;
    public System.Windows.Media.Brush FgSub { get; init; } = System.Windows.Media.Brushes.Gray;

    public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
}

public partial class ManagerWindow : Window
{
    private readonly NoteManager _mgr;
    private readonly SettingsStore _settings;
    private readonly ObservableCollection<NoteRow> _memoRows = new();
    private readonly ObservableCollection<NoteRow> _trashRows = new();

    private string? _colorFilter;   // null = 전체

    public ManagerWindow(NoteManager mgr)
    {
        InitializeComponent();
        _mgr = mgr;
        FitToScale(1.0, UiScale.Value);   // XAML 크기(100% 기준)에 화면 배율 적용
        UiScale.Changed += OnScaleChanged;
        Closed += (_, _) => UiScale.Changed -= OnScaleChanged;
        _settings = mgr.Settings;
        ManagerTheme.Apply(this);
        SourceInitialized += (_, _) => ManagerTheme.ApplyTitleBar(this);
        MemoList.ItemsSource = _memoRows;
        TrashList.ItemsSource = _trashRows;
        BuildColorFilter();
        ApplyListMode();
        InitSettingsTab();
        Nav.SelectedIndex = 0;
        Refresh();
    }

    /// <summary>0=메모, 1=휴지통, 2=단축키, 3=설정 (트레이 메뉴와 같은 번호)</summary>
    public void SelectTab(int index) => Nav.SelectedIndex = index;

    private void Nav_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        int i = Nav.SelectedIndex;
        MemoPanel.Visibility = i == 0 ? Visibility.Visible : Visibility.Collapsed;
        TrashPanel.Visibility = i == 1 ? Visibility.Visible : Visibility.Collapsed;
        HotkeyPanel.Visibility = i == 2 ? Visibility.Visible : Visibility.Collapsed;
        SettingsPanel.Visibility = i == 3 ? Visibility.Visible : Visibility.Collapsed;
    }

    public void Refresh()
    {
        LoadMemos();
        LoadTrash();
    }

    private void LoadMemos()
    {
        string q = (SearchBox.Text ?? "").Trim();
        SearchHint.Visibility = q.Length == 0 && SearchBox.Text?.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        _memoRows.Clear();
        foreach (var n in _mgr.LoadActive())
        {
            if (q.Length > 0 && !(n.Content ?? "").Contains(q, StringComparison.OrdinalIgnoreCase))
                continue;
            if (_colorFilter is not null && !string.Equals(n.Color, _colorFilter, StringComparison.OrdinalIgnoreCase))
                continue;
            _memoRows.Add(ToRow(n, active: true));
        }
        MemoEmpty.Visibility = _memoRows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    // ---- 색상 필터(메모 팔레트 + 전체) ----
    private void BuildColorFilter()
    {
        ColorFilter.Children.Clear();
        ColorFilter.Children.Add(MakeFilterDot(null, "전체"));
        foreach (var (name, hex) in StickyNoteWindow.Palette)
            ColorFilter.Children.Add(MakeFilterDot(hex, name));
        UpdateFilterDots();
    }

    private FrameworkElement MakeFilterDot(string? hex, string name)
    {
        var dot = new Border
        {
            Width = 18, Height = 18, CornerRadius = new CornerRadius(9), Margin = new Thickness(3, 0, 3, 0),
            Cursor = Cursors.Hand, ToolTip = name, Tag = hex, BorderThickness = new Thickness(1)
        };
        if (hex is null)
        {
            dot.Background = (System.Windows.Media.Brush)FindResource("Field");
            dot.Child = new TextBlock
            {
                Text = "", FontFamily = (System.Windows.Media.FontFamily)FindResource("Icons"), FontSize = 9,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                Foreground = (System.Windows.Media.Brush)FindResource("FgSub")
            };
        }
        else dot.Background = NoteBrushes.For(hex).Bg;
        dot.MouseLeftButtonDown += (_, _) => { _colorFilter = hex; UpdateFilterDots(); LoadMemos(); };
        return dot;
    }

    private void UpdateFilterDots()
    {
        foreach (var dot in ColorFilter.Children.OfType<Border>())
        {
            bool on = string.Equals(dot.Tag as string, _colorFilter, StringComparison.OrdinalIgnoreCase);
            dot.BorderBrush = on ? (System.Windows.Media.Brush)FindResource("Accent")
                                 : dot.Tag is string h ? NoteBrushes.For(h).Edge : (System.Windows.Media.Brush)FindResource("LineStrong");
            dot.BorderThickness = new Thickness(on ? 2 : 1);
        }
    }

    // 카드: 클릭 = 선택 토글, 더블클릭 = (메모 탭) 위젯 표시
    private void Card_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not NoteRow row) return;
        row.Checked = !row.Checked;
        if (e.ClickCount == 2)
        {
            row.Checked = !row.Checked;   // 더블클릭의 두 번 토글 상쇄
            if (_memoRows.Contains(row))
            {
                _mgr.ShowNote(row.Note);
                Refresh();
            }
        }
        e.Handled = true;
    }

    // ---- 테마 선택(시스템/라이트/다크) — 즉시 적용 ----
    private void Theme_Click(object sender, RoutedEventArgs e)
    {
        var t = (sender as FrameworkElement)?.Tag as string ?? "system";
        if (_settings.Current.Theme == t) return;
        _settings.Current.Theme = t;
        _settings.Save();
        ManagerTheme.Apply(this);                                   // 관리 창 색(DynamicResource라 바로 반영)
        ManagerTheme.ApplyMenu(System.Windows.Application.Current.Resources);   // 메모 ⋯ 메뉴
        ManagerTheme.ApplyTitleBar(this);
        BuildColorFilter();                                         // 코드에서 칠한 요소 다시 칠함
        ApplyListMode();
        // 제목 표시줄은 다시 그려져야 바뀌므로 크기를 1px 흔들어 갱신
        Width += 1; Width -= 1;
    }

    // ---- 카드 / 목록 보기 전환(메모·휴지통 공통, 설정에 기억) ----
    private void ViewMode_Click(object sender, RoutedEventArgs e)
    {
        bool list = (sender as FrameworkElement)?.Tag as string == "list";
        if (_settings.Current.ManagerListView == list) return;
        _settings.Current.ManagerListView = list;
        _settings.Save();
        ApplyListMode();
    }

    private void ApplyListMode()
    {
        bool list = _settings.Current.ManagerListView;
        foreach (var lb in new[] { MemoList, TrashList })
        {
            lb.ItemTemplate = (DataTemplate)FindResource(list ? "RowTemplate" : "CardTemplate");
            lb.ItemContainerStyle = (Style)FindResource(list ? "RowItem" : "CardItem");
            lb.ItemsPanel = (ItemsPanelTemplate)FindResource(list ? "StackItems" : "WrapItems");
        }
        var on = (System.Windows.Media.Brush)FindResource("Sel");
        var onFg = (System.Windows.Media.Brush)FindResource("Fg");
        var offFg = (System.Windows.Media.Brush)FindResource("FgSub");
        foreach (var (btn, isList) in new[] { (MemoCardBtn, false), (MemoListBtn, true), (TrashCardBtn, false), (TrashListBtn, true) })
        {
            bool active = isList == list;
            btn.Background = active ? on : System.Windows.Media.Brushes.Transparent;
            btn.Foreground = active ? onFg : offFg;
        }
    }

    // ---- 앱 전용 화면 배율 — 즉시 적용 ----
    private void Scale_Click(object sender, RoutedEventArgs e)
    {
        var tag = (sender as FrameworkElement)?.Tag as string ?? "1";
        double v = double.TryParse(tag, System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var d) ? d : 1.0;
        if (Math.Abs(_settings.Current.UiScale - v) < 0.001) return;
        _settings.Current.UiScale = v;
        _settings.Save();
        UiScale.Apply(v);   // 공유 변환 교체 → 열린 창 내용 즉시 확대, Changed로 창 크기 조정
    }

    private void OnScaleChanged(double oldScale, double newScale) => FitToScale(oldScale, newScale);

    /// <summary>창 크기를 배율에 맞춘다(현재 크기를 100% 기준으로 환산 후 새 배율 적용).
    /// 창이 놓인 모니터의 작업 영역보다 커지지 않게, 커지면서 그 모니터 밖으로 나가지 않게 한다(열기 전엔 주 모니터 기준).</summary>
    private void FitToScale(double oldScale, double newScale)
    {
        const double BaseMinW = 560, BaseMinH = 440;
        double waL, waT, waR, waB;
        if (IsLoaded) (waL, waT, waR, waB) = StickyNoteWindow.WorkAreaOf(this);
        else { var p = SystemParameters.WorkArea; (waL, waT, waR, waB) = (p.Left, p.Top, p.Right, p.Bottom); }
        double waW = waR - waL, waH = waB - waT;
        double w = Width / oldScale * newScale, h = Height / oldScale * newScale;
        MinWidth = Math.Min(BaseMinW * newScale, waW);
        MinHeight = Math.Min(BaseMinH * newScale, waH);
        Width = Math.Max(MinWidth, Math.Min(w, waW));
        Height = Math.Max(MinHeight, Math.Min(h, waH));
        if (IsLoaded)
        {
            if (Left + Width > waR) Left = Math.Max(waL, waR - Width);
            if (Top + Height > waB) Top = Math.Max(waT, waB - Height);
        }
    }

    private void Markdown_Click(object sender, RoutedEventArgs e)
    {
        _settings.Current.MarkdownView = MarkdownCheck.IsChecked == true;
        _settings.Save();
        _mgr.ApplyViewSettingAll();
    }

    private void LoadTrash()
    {
        _trashRows.Clear();
        foreach (var n in _mgr.LoadTrash())
            _trashRows.Add(ToRow(n, active: false));
        TrashEmpty.Visibility = _trashRows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private NoteRow ToRow(Note n, bool active)
    {
        // 제목 = 첫 줄(마크다운 기호 정리), 미리보기 = 나머지 줄
        var lines = (n.Content ?? "").Replace("\r", "").Split('\n')
            .Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
        string title = lines.Count > 0 ? CleanLine(lines[0]) : "(빈 메모)";
        string preview = string.Join(" · ", lines.Skip(1).Select(CleanLine));
        if (preview.Length > 80) preview = preview.Substring(0, 80) + "…";

        string kind = n.Type == NoteType.Checklist ? " · 체크리스트" : "";
        var b = NoteBrushes.For(n.Color);
        return new NoteRow
        {
            Note = n,
            Title = title,
            Preview = preview,
            StatusText = active
                ? (_mgr.IsShown(n.Id) ? "표시 중" : "숨김") + kind
                : "삭제 " + (n.TrashedAt?.ToString("MM/dd") ?? ""),
            Bg = b.Bg, Edge = b.Edge, Fg = b.Fg, FgSub = b.FgSub
        };
    }

    private static string CleanLine(string l)
    {
        l = l.TrimStart('#').Trim();
        if (l.StartsWith("- [ ]") || l.StartsWith("- [x]") || l.StartsWith("- [X]")) l = (l[3] == ' ' ? "☐" : "☑") + l[5..];
        return l.Replace("**", "").Replace("`", "");
    }

    private static List<Note> CheckedNotes(ObservableCollection<NoteRow> rows)
        => rows.Where(r => r.Checked).Select(r => r.Note).ToList();

    // 메모 탭 일괄 작업
    private void Show_Click(object sender, RoutedEventArgs e)
    {
        foreach (var n in CheckedNotes(_memoRows)) _mgr.ShowNote(n);
        Refresh();
    }

    private void Hide_Click(object sender, RoutedEventArgs e)
    {
        foreach (var n in CheckedNotes(_memoRows)) _mgr.HideNote(n.Id);
        Refresh();
    }

    private void ToTrash_Click(object sender, RoutedEventArgs e)
    {
        foreach (var n in CheckedNotes(_memoRows)) _mgr.DeleteToTrash(n);
        Refresh();
    }

    // 숨김 상태(표시 안 됨) 메모를 모두 휴지통으로 — 선택과 무관, 확인창
    private void HiddenToTrash_Click(object sender, RoutedEventArgs e)
    {
        var hidden = _mgr.LoadActive().Where(n => !_mgr.IsShown(n.Id)).ToList();
        if (hidden.Count == 0)
        {
            MessageBox.Show("숨김 상태인 메모가 없습니다.", "숨김 정리", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (MessageBox.Show($"숨김 상태 메모 {hidden.Count}개를 휴지통으로 보낼까요?\n(메모 관리 > 휴지통에서 복구할 수 있습니다.)",
                "숨김 정리", MessageBoxButton.OKCancel, MessageBoxImage.Warning) != MessageBoxResult.OK) return;
        foreach (var n in hidden) _mgr.DeleteToTrash(n);
        Refresh();
    }

    // 휴지통 탭 일괄 작업
    private void Restore_Click(object sender, RoutedEventArgs e)
    {
        foreach (var n in CheckedNotes(_trashRows)) _mgr.Restore(n);
        Refresh();
    }

    private void Purge_Click(object sender, RoutedEventArgs e)
    {
        var list = CheckedNotes(_trashRows);
        if (list.Count == 0) return;
        if (MessageBox.Show($"{list.Count}개 메모를 완전히 삭제할까요? 복구할 수 없습니다.",
                "완전 삭제", MessageBoxButton.OKCancel, MessageBoxImage.Warning) != MessageBoxResult.OK) return;
        foreach (var n in list) _mgr.PurgeForever(n);
        Refresh();
    }

    private void Search_TextChanged(object sender, TextChangedEventArgs e) => LoadMemos();

    private void Refresh_Click(object sender, RoutedEventArgs e) => Refresh();

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        try { System.Diagnostics.Process.Start("explorer.exe", $"\"{AppPaths.NotesDir}\""); }   // 공백 포함 경로 대비 인용
        catch { /* 탐색기 실행 실패 무시 */ }
    }

    // ---- 백업 / 복원 ----

    private void BackupExport_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Title = "백업 내보내기",
            FileName = $"MemoJ-backup-{DateTime.Now:yyyyMMdd-HHmm}.zip",
            Filter = "MemoJ 백업 (*.zip)|*.zip",
            DefaultExt = ".zip"
        };
        if (dlg.ShowDialog() != true) return;
        try
        {
            _mgr.FlushAllOpen();   // 열린 메모를 디스크에 먼저 반영
            if (File.Exists(dlg.FileName)) File.Delete(dlg.FileName);
            ZipFile.CreateFromDirectory(AppPaths.DataDir, dlg.FileName, CompressionLevel.Optimal, includeBaseDirectory: false);
            MessageBox.Show($"백업을 저장했습니다.\n{dlg.FileName}", "백업 완료", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"백업에 실패했습니다.\n{ex.Message}", "백업 실패", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void BackupRestore_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "복원할 백업 선택",
            Filter = "MemoJ 백업 (*.zip)|*.zip"
        };
        if (dlg.ShowDialog() != true) return;

        // 백업 검증: MemoJ 형식 + 모든 항목이 data 폴더 안에 머무는지(Zip Slip 차단). 데이터 비우기 전에 확인.
        bool valid;
        try { valid = IsSafeBackupZip(dlg.FileName, AppPaths.DataDir); }
        catch { valid = false; }
        if (!valid)
        {
            MessageBox.Show("MemoJ 백업 파일이 아니거나 안전하지 않은 항목이 포함돼 있습니다.", "복원", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (MessageBox.Show(
                "현재 메모와 설정을 이 백업 내용으로 덮어씁니다.\n(직전 상태는 임시 폴더에 자동 백업됩니다.)\n\n복원할까요?",
                "복원", MessageBoxButton.OKCancel, MessageBoxImage.Warning) != MessageBoxResult.OK) return;

        string auto = Path.Combine(Path.GetTempPath(), $"MemoJ-자동백업-{DateTime.Now:yyyyMMdd-HHmmss}.zip");
        try
        {
            // 1) 현재 상태 자동 백업(안전망)
            _mgr.FlushAllOpen();
            if (File.Exists(auto)) File.Delete(auto);
            ZipFile.CreateFromDirectory(AppPaths.DataDir, auto, CompressionLevel.Optimal, includeBaseDirectory: false);

            // 2) 열린 메모 모두 닫기(파일 핸들 해제) → 데이터 비우고 복원
            _mgr.CloseAllOpenSilently();
            ClearDataDir();
            ExtractBackup(dlg.FileName);

            // 3) 설정·단축키·메모 재적용
            _settings.Load();
            (System.Windows.Application.Current as MemoJ.App)?.ApplyHotkeys();
            Directory.CreateDirectory(AppPaths.NotesDir);
            _mgr.RestoreAll();
            InitSettingsTab();
            Refresh();

            MessageBox.Show($"복원을 완료했습니다.\n직전 상태 자동 백업: {auto}", "복원 완료", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"복원에 실패했습니다.\n{ex.Message}\n\n직전 상태 백업: {auto}", "복원 실패", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    // 복원 상한(백업 zip은 사용자가 고른 외부 파일 → 압축 폭탄·과대 항목 방어)
    private const long MaxEntryBytes = 10L * 1024 * 1024;     // 항목당 10MB
    private const long MaxTotalBytes = 200L * 1024 * 1024;    // 전체 200MB

    /// <summary>복원 대상 항목만 허용: settings.json, notes/{안전한 이름}.md (하위 폴더 없음).
    /// 그 외 항목(로그·이전 백업 폴더·임의 파일)은 복원하지 않는다.</summary>
    private static bool IsRestorableEntry(string name)
    {
        if (name.Equals("settings.json", StringComparison.OrdinalIgnoreCase)) return true;
        if (!name.StartsWith("notes/", StringComparison.OrdinalIgnoreCase)) return false;
        var file = name.Substring("notes/".Length);
        return file.EndsWith(".md", StringComparison.OrdinalIgnoreCase)
            && file.Length > 3
            && file[..^3].All(c => char.IsLetterOrDigit(c) || c is '-' or '_');
    }

    /// <summary>백업 zip이 MemoJ 형식이고 모든 항목이 data 폴더 밖으로 나가지 않으며 크기가 상한 이내인지 검사(Zip Slip·압축 폭탄 방어).</summary>
    private static bool IsSafeBackupZip(string zipPath, string destDir)
    {
        using var za = ZipFile.OpenRead(zipPath);
        string destFull = Path.GetFullPath(destDir);
        if (!destFull.EndsWith(Path.DirectorySeparatorChar)) destFull += Path.DirectorySeparatorChar;
        bool hasExpected = false;
        long total = 0;
        foreach (var en in za.Entries)
        {
            var name = en.FullName.Replace('\\', '/');
            if (name.Length == 0 || name.EndsWith("/")) continue;   // 디렉터리 항목
            var full = Path.GetFullPath(Path.Combine(destDir, name));
            if (!full.StartsWith(destFull, StringComparison.OrdinalIgnoreCase)) return false;   // 경로 탈출 차단
            if (!IsRestorableEntry(name)) continue;                                              // 복원 대상 아님(무시)
            if (en.Length > MaxEntryBytes || (total += en.Length) > MaxTotalBytes) return false;
            hasExpected = true;
        }
        return hasExpected;
    }

    /// <summary>검증된 백업에서 복원 대상 항목(settings.json, notes/*.md)만 꺼낸다.</summary>
    private static void ExtractBackup(string zipPath)
    {
        using var za = ZipFile.OpenRead(zipPath);
        Directory.CreateDirectory(AppPaths.NotesDir);
        foreach (var en in za.Entries)
        {
            var name = en.FullName.Replace('\\', '/');
            if (!IsRestorableEntry(name) || en.Length > MaxEntryBytes) continue;
            var dest = Path.Combine(AppPaths.DataDir, name.Replace('/', Path.DirectorySeparatorChar));
            en.ExtractToFile(dest, overwrite: true);
        }
    }

    private static void ClearDataDir()
    {
        // notes/*.md 와 settings.json 만 제거(자동백업·로그 등 그 외 파일은 보존)
        if (Directory.Exists(AppPaths.NotesDir))
            foreach (var f in Directory.EnumerateFiles(AppPaths.NotesDir, "*.md"))
                File.Delete(f);
        if (File.Exists(AppPaths.SettingsFile)) File.Delete(AppPaths.SettingsFile);
    }

    private void MemoSelectAll_Click(object sender, RoutedEventArgs e)
    {
        bool on = ((CheckBox)sender).IsChecked == true;
        foreach (var r in _memoRows) r.Checked = on;
    }

    private void TrashSelectAll_Click(object sender, RoutedEventArgs e)
    {
        bool on = ((CheckBox)sender).IsChecked == true;
        foreach (var r in _trashRows) r.Checked = on;
    }

    // ---- 설정 / 단축키 탭 ----

    private void InitSettingsTab()
    {
        StartupCheck.IsChecked = StartupManager.IsEnabled();
        TopmostCheck.IsChecked = _settings.Current.DefaultAlwaysOnTop;
        MarkdownCheck.IsChecked = _settings.Current.MarkdownView;
        ThemeSystem.IsChecked = _settings.Current.Theme is not ("light" or "dark");
        ThemeLight.IsChecked = _settings.Current.Theme == "light";
        ThemeDark.IsChecked = _settings.Current.Theme == "dark";
        double sc = UiScale.Value;
        Scale100.IsChecked = sc < 1.05;
        Scale110.IsChecked = sc is >= 1.05 and < 1.17;
        Scale125.IsChecked = sc is >= 1.17 and < 1.37;
        Scale150.IsChecked = sc >= 1.37;
        PathText.Text = AppPaths.NotesDir;
        HkNewNoteBox.Text = _settings.Current.HkNewNote?.Display ?? "(없음)";
        HkShowAllBox.Text = _settings.Current.HkShowAll?.Display ?? "(없음)";
        HkHideAllBox.Text = _settings.Current.HkHideAll?.Display ?? "(없음)";
        HkOpenManagerBox.Text = _settings.Current.HkOpenManager?.Display ?? "(없음)";

        var v = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
        string ver = v?.ToString(3) ?? "1.1.0";
        WhatsNewTitle.Text = $"v{ver} 새로워진 점";
        WhatsNew.Text =
            "· 마크다운 보기 모드 — 제목·굵게·체크·링크를 서식대로 보여 줘요\n" +
            "· 보기 모드에서 링크는 클릭 한 번, 체크(☐)도 클릭으로 바로 토글\n" +
            "· 메모 디자인 정리 — Fluent 아이콘, 테두리, 알림·체크 진행 표시\n" +
            "· 관리 창 개편 — 카드 목록, 색상 필터, 다크 모드\n" +
            "· 크래시 자동 복구 강화, 저장 실패 재시도";

        AboutText.Text = $"v{ver} · 만든사람 Jacob";
    }

    private void Startup_Click(object sender, RoutedEventArgs e)
    {
        bool on = StartupCheck.IsChecked == true;
        try
        {
            StartupManager.Apply(on);
            if (on && !StartupManager.IsEnabled())   // 적용 후 실제 등록됐는지 확인
                throw new Exception("레지스트리에 값이 등록되지 않았습니다.");
        }
        catch (Exception ex)
        {
            MessageBox.Show($"자동 실행 설정에 실패했습니다.\n{ex.Message}", "자동 실행",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            on = StartupManager.IsEnabled();          // 체크박스를 실제 상태로 복원
            StartupCheck.IsChecked = on;
        }
        _settings.Current.StartWithWindows = on;
        _settings.Save();
    }

    private void Topmost_Click(object sender, RoutedEventArgs e)
    {
        _settings.Current.DefaultAlwaysOnTop = TopmostCheck.IsChecked == true;
        _settings.Save();
    }

    private void Hotkey_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        e.Handled = true;
        var tb = (TextBox)sender;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;

        if (key == Key.Escape) return;                                  // 취소
        if (key == Key.Delete || key == Key.Back) { SetHotkey(tb, null); return; }  // 지움
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
                or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin) return;  // 수정자 단독 무시

        var mods = Keyboard.Modifiers;
        uint mod = 0;
        if (mods.HasFlag(ModifierKeys.Alt)) mod |= 1;
        if (mods.HasFlag(ModifierKeys.Control)) mod |= 2;
        if (mods.HasFlag(ModifierKeys.Shift)) mod |= 4;
        if (mods.HasFlag(ModifierKeys.Windows)) mod |= 8;
        if (mod == 0) return;  // 전역 단축키는 수정자 조합이 필요

        uint vk = (uint)KeyInterop.VirtualKeyFromKey(key);
        string display =
            (mods.HasFlag(ModifierKeys.Control) ? "Ctrl+" : "") +
            (mods.HasFlag(ModifierKeys.Alt) ? "Alt+" : "") +
            (mods.HasFlag(ModifierKeys.Shift) ? "Shift+" : "") +
            (mods.HasFlag(ModifierKeys.Windows) ? "Win+" : "") + key;
        SetHotkey(tb, new HotkeyBinding { Mod = mod, Vk = vk, Display = display });
    }

    private void SetHotkey(TextBox tb, HotkeyBinding? hb)
    {
        switch ((string)tb.Tag)
        {
            case "NewNote": _settings.Current.HkNewNote = hb; break;
            case "ShowAll": _settings.Current.HkShowAll = hb; break;
            case "HideAll": _settings.Current.HkHideAll = hb; break;
            case "OpenManager": _settings.Current.HkOpenManager = hb; break;
        }
        tb.Text = hb?.Display ?? "(없음)";
        _settings.Save();
        (System.Windows.Application.Current as MemoJ.App)?.ApplyHotkeys();
    }
}
