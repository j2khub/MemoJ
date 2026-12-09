using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using MemoJ.Models;
using MemoJ.Services;
using WinForms = System.Windows.Forms;

namespace MemoJ;

public partial class App : Application
{
    private WinForms.NotifyIcon? _tray;
    private static Mutex? _instanceMutex;
    private HotkeyManager? _hotkeys;
    private DispatcherTimer? _reminderTimer;
    private DispatcherTimer? _displayTimer;   // 모니터 전환 디바운스
    private Note? _lastReminder;

    public static NoteManager Notes { get; private set; } = null!;
    public static SettingsStore Settings { get; private set; } = null!;

    protected override void OnStartup(StartupEventArgs e)
    {
        // [메모리 핵심] WPF 하드웨어 가속(GPU)이 통합 GPU + 멀티모니터 환경에서 모니터마다 ~61MB
        // 렌더 버퍼를 프로세스 메모리에 매핑(창 수 무관·모니터 수 비례)해 메모리가 400MB+로 부풀던 문제.
        // 메모 위젯은 정적 UI(텍스트·버튼)라 소프트웨어 렌더링으로 충분 → GPU 버퍼 제거로 ~60MB대 유지.
        // (반드시 첫 Window/렌더 시작 전에 설정해야 적용됨)
        System.Windows.Media.RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;

        // 단일 인스턴스 보장 (중복 실행 시 같은 .md 파일 경쟁 → 저장 충돌 방지)
        // Debug(개발 데이터) 빌드는 별도 뮤텍스 → 실사용 앱을 끄지 않고 나란히 테스트(실메모가 화면에서 사라지지 않게)
#if DEBUG
        const string MutexName = @"Local\MemoJ_SingleInstance_Dev";
#else
        const string MutexName = @"Local\MemoJ_SingleInstance";
#endif
        _instanceMutex = new Mutex(true, MutexName, out bool isNew);
        if (!isNew)
        {
            Shutdown();
            return;
        }

        // [크래시 자동 복구] WPF 자체 버그(dotnet/wpf #11460): 한글 입력기(TSF)가 캐럿 좌표를 물을 때
        // 백그라운드 텍스트 레이아웃이 미완이면 TextBoxView.GetFormattedLine이 Environment.FailFast로
        // 프로세스를 즉시 종료시킨다. FailFast는 전역 예외 핸들러를 우회하므로 앱 코드로 막을 수 없다
        // (업스트림 수정 PR #11461 미머지, .NET 8.0.28 최신에도 미반영).
        // → Windows(WER)가 크래시·행 시 앱을 자동으로 되살리게 등록. 메모는 자동저장이라 재시작 후 그대로 복원.
        // ※ WER은 60초 이상 실행된 프로세스만 재시작 → 재시작 직후 다시 죽으면(2026-08-13) 꺼진 채 남는다.
        //   그 공백은 크래시 가드(CrashGuard, 별도 경량 프로세스)가 메운다. WER은 가드가 없을 때의 보조 안전망
        //   (둘이 동시에 띄워도 단일 인스턴스 뮤텍스로 하나만 남는다).
        try { RegisterApplicationRestart(null, RESTART_NO_REBOOT); } catch { /* 미지원 환경 무시 */ }
        CrashGuard.StartGuardFor(e.Args);

        // 전역 예외 안전망 (저장 충돌 등으로 앱이 강제 종료되지 않도록)
        DispatcherUnhandledException += (_, ex) => { LogError(ex.Exception); ex.Handled = true; };
        AppDomain.CurrentDomain.UnhandledException += (_, ex) => LogError(ex.ExceptionObject as Exception);

        base.OnStartup(e);

        Settings = new SettingsStore();
        Settings.Load();
        MemoJ.Views.ManagerTheme.ApplyMenu(Resources);   // 메모 ⋯ 메뉴 라이트/다크
        MemoJ.Views.UiScale.Apply(Settings.Current.UiScale);   // 앱 전용 화면 배율(첫 창 생성 전)

        // 자동 실행이 켜져 있으면 현재 exe 경로로 Run 값 + '사용' 승인 레코드를 재동기화(자가 복구):
        // 앱 폴더 이동·Debug↔Release 전환·승인 레코드 누락 시에도 자동 복원(작업관리자 '사용 안 함'은 존중).
        if (Settings.Current.StartWithWindows)
        {
            try { StartupManager.EnsureEnabled(); } catch { /* 레지스트리 접근 실패 무시 */ }
        }

        var store = new NoteStore();
        Notes = new NoteManager(store, Settings);

        _hotkeys = new HotkeyManager();
        ApplyHotkeys();

        SetupTray();

        // 알림(리마인더) — 30초마다 만료 검사 후 메모 띄움 + 트레이 풍선
        Notes.ReminderFired += OnReminderFired;
        _reminderTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        _reminderTimer.Tick += (_, _) => { try { Notes.CheckReminders(); } catch (Exception ex) { LogError(ex); } };
        _reminderTimer.Start();

        // 모니터 구성 변경 시(A안): 전환은 이벤트를 여러 번 유발하므로 디바운스 후 1회만 재배치
        _displayTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
        _displayTimer.Tick += (_, _) => { _displayTimer!.Stop(); Notes.ApplyDisplayLayout(); };
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += OnDisplayChanged;

#if DEBUG
        // 개발 검증용: --no-notes = 메모 창을 띄우지 않음(실사용 메모 위에 개발 메모가 겹치지 않게), --manager = 관리 창 열기
        if (!e.Args.Contains("--no-notes")) Notes.RestoreAll();
        if (e.Args.Contains("--manager")) Notes.OpenManager(e.Args.Contains("--trash") ? 1 : 0);
#else
        // 저장된 메모 복원(없으면 새 메모 1개 생성)
        Notes.RestoreAll();
#endif
    }

    // 모니터 전환은 DisplaySettingsChanged를 여러 번(과도기 해상도 포함) 유발 → 디바운스로 안정화 후 1회만 처리.
    // SystemEvents 스레드에서 호출됨 → 동기 Invoke 대신 BeginInvoke(UI 스레드와의 상호 대기 방지)
    private void OnDisplayChanged(object? sender, EventArgs e)
        => Dispatcher.BeginInvoke(() => { _displayTimer?.Stop(); _displayTimer?.Start(); });

    /// <summary>현재 모니터 구성의 시그니처. '위치(X,Y)'만으로 식별 — 해상도/DPI 과도기 변동에 강건.</summary>
    public static string DisplaySignature()
    {
        try
        {
            var screens = WinForms.Screen.AllScreens
                .Select(s => $"{s.Bounds.X},{s.Bounds.Y}")
                .OrderBy(s => s, StringComparer.Ordinal);
            return string.Join("|", screens);
        }
        catch { return "default"; }
    }

    private void OnReminderFired(Note n)
    {
        _lastReminder = n;
        try { _tray?.ShowBalloonTip(8000, "MemoJ 알림", FirstLine(n.Content), WinForms.ToolTipIcon.Info); }
        catch { /* 풍선 알림 실패 무시 */ }
    }

    private static string FirstLine(string? content)
    {
        var line = (content ?? "").Replace("\r", "").Split('\n').FirstOrDefault(l => l.Trim().Length > 0)?.Trim() ?? "(메모)";
        return line.Length > 60 ? line.Substring(0, 60) + "…" : line;
    }

    private void SetupTray()
    {
        _tray = new WinForms.NotifyIcon
        {
            Icon = LoadTrayIcon(),
            Visible = true,
#if DEBUG
            Text = "MemoJ (DEV)"
#else
            Text = "MemoJ"
#endif
        };

        var menu = new WinForms.ContextMenuStrip();
        menu.Items.Add("새 메모", null, (_, _) => Notes.CreateNew());
        menu.Items.Add("메모 관리", null, (_, _) => Notes.OpenManager(0));
        menu.Items.Add("모든 메모 보이기", null, (_, _) => Notes.ShowAll());
        menu.Items.Add("모든 메모 숨기기", null, (_, _) => Notes.HideAll());
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add("휴지통", null, (_, _) => Notes.OpenManager(1));
        menu.Items.Add("설정", null, (_, _) => Notes.OpenManager(3));
        menu.Items.Add("종료", null, (_, _) => Shutdown());
        _tray.ContextMenuStrip = menu;

        // 트레이 더블클릭 = 새 메모
        _tray.DoubleClick += (_, _) => Notes.CreateNew();
        // 알림 풍선 클릭 = 해당 메모 보이기
        _tray.BalloonTipClicked += (_, _) => { if (_lastReminder is not null) Notes.ShowNote(_lastReminder); };
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
        _reminderTimer?.Stop();
        if (_tray is not null)
        {
            _tray.Visible = false;
            _tray.Dispose();
        }
        _hotkeys?.Dispose();
        try { _instanceMutex?.ReleaseMutex(); } catch { /* 미소유 시 무시 */ }
        _instanceMutex?.Dispose();
        base.OnExit(e);
    }

    /// <summary>설정의 단축키를 전역 등록(변경 시 재호출).</summary>
    public void ApplyHotkeys()
    {
        if (_hotkeys is null) return;
        _hotkeys.UnregisterAll();
        var s = Settings.Current;
        if (s.HkNewNote is not null) _hotkeys.Register(s.HkNewNote.Mod, s.HkNewNote.Vk, () => Notes.CreateNew());
        if (s.HkShowAll is not null) _hotkeys.Register(s.HkShowAll.Mod, s.HkShowAll.Vk, () => Notes.ShowAll());
        if (s.HkHideAll is not null) _hotkeys.Register(s.HkHideAll.Mod, s.HkHideAll.Vk, () => Notes.HideAll());
        if (s.HkOpenManager is not null) _hotkeys.Register(s.HkOpenManager.Mod, s.HkOpenManager.Vk, () => Notes.OpenManager(0));
    }

    // 크래시·행 발생 시 Windows(WER)가 앱을 자동 재시작하도록 등록. 반환 0(S_OK) = 성공.
    [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern int RegisterApplicationRestart(string? pwzCommandline, int dwFlags);

    /// <summary>재부팅 후 복원은 자동실행(HKCU\Run)이 담당하므로 WER 재시작 대상에서 제외 → 중복 실행 방지.</summary>
    private const int RESTART_NO_REBOOT = 8;

    private static void LogError(Exception? ex) => AppLog.Write(ex);   // 1MB 상한·회전

    private static System.Drawing.Icon LoadTrayIcon()
    {
        try
        {
            var info = GetResourceStream(new Uri("pack://application:,,,/Assets/MemoJ.ico"));
            if (info?.Stream is not null)
                return new System.Drawing.Icon(info.Stream, WinForms.SystemInformation.SmallIconSize);
        }
        catch { /* 리소스 로드 실패 시 기본 아이콘으로 폴백 */ }
        return System.Drawing.SystemIcons.Application;
    }
}
