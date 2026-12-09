using MemoJ.Models;
using MemoJ.Views;

namespace MemoJ.Services;

/// <summary>
/// 열려 있는 메모 창들을 생성/추적/복원한다. 메모 1개 = 창 1개.
/// </summary>
public class NoteManager
{
    private readonly NoteStore _store;
    private readonly SettingsStore _settings;
    private readonly Dictionary<string, StickyNoteWindow> _open = new();
    private int _createdCount;

    public NoteManager(NoteStore store, SettingsStore settings)
    {
        _store = store;
        _settings = settings;
        LastColor = settings.Current.DefaultColor;
        // 화면 배율 변경 → 열린 메모 창(숨김 포함) 크기를 새 배율에 맞춤
        MemoJ.Views.UiScale.Changed += (o, n) =>
        {
            foreach (var w in _open.Values.ToList()) w.ApplyScaleChange(o, n);
        };
    }

    public NoteStore Store => _store;
    public SettingsStore Settings => _settings;

    /// <summary>새 메모에 적용할 색(가장 최근 생성/사용한 색).</summary>
    public string LastColor { get; set; }

    private StickyNoteWindow? _lastWindow;

    public void NotifyActivated(StickyNoteWindow win) => _lastWindow = win;

    public void RestoreAll()
    {
        var notes = _store.LoadAll()
            .Where(n => n.TrashedAt is null && !n.Archived)
            .OrderBy(n => n.CreatedAt)
            .ToList();

        if (notes.Count == 0)
        {
            CreateNew();
            return;
        }

        LastColor = notes[^1].Color;  // 가장 최근 생성 메모 색을 기본으로
        // 시작 복원 시에는 창을 활성화·포커스하지 않는다(activate:false).
        // ① 로그온 직후 메모가 포커스를 빼앗지 않게 ② 포커스된 TextBox가 없으면 한글 입력기(TSF)가 시작 직후
        //    캐럿 좌표를 묻지 않아, WPF FailFast 크래시(#11460)가 재시작 직후 곧바로 재발하던 경로를 줄인다.
        foreach (var n in notes)
            if (!n.Hidden) Open(n, activate: false);   // 숨김 메모는 시작 시 창을 만들지 않음(메모 관리에서 다시 표시)
    }

    public StickyNoteWindow CreateNew()
    {
        var (x, y) = NextNotePosition();
        var note = new Note
        {
            Type = NoteType.Text,
            Content = "",
            Color = LastColor,
            Opacity = _settings.Current.DefaultOpacity,
            AlwaysOnTop = _settings.Current.DefaultAlwaysOnTop,
            X = x,
            Y = y,
            W = 260,
            H = 240,
            CreatedAt = DateTime.Now,
            UpdatedAt = DateTime.Now
        };
        // 빈 메모는 파일을 만들지 않음(내용 입력 시 첫 저장). Open만.
        return Open(note);
    }

    public StickyNoteWindow Open(Note note, bool activate = true)
    {
        if (_open.TryGetValue(note.Id, out var existing))
        {
            existing.Show();
            if (activate) existing.Activate();
            return existing;
        }

        var win = new StickyNoteWindow(note, this, activate);
        _open[note.Id] = win;
        win.Closed += (_, _) => _open.Remove(note.Id);
        win.Show();
        return win;
    }

    public void ShowAll()
    {
        // '보이기 상태'(숨김 아님) 메모만 화면에 표시. 숨김(X) 메모는 그대로 둠(숨김 해제 아님).
        foreach (var w in _open.Values.ToList())
            if (!w.Note.Hidden) { w.Show(); w.Activate(); }
    }

    public void HideAll()
    {
        // 보이기 상태 메모만 일시적으로 숨김(영속 숨김 아님 — 재시작 시 다시 표시).
        // 영속 숨김은 X 또는 메모 관리 '숨기기'에서만.
        foreach (var w in _open.Values.ToList())
            if (!w.Note.Hidden) w.Hide();
    }

    public void DeleteToTrash(Note note)
    {
        if (_open.TryGetValue(note.Id, out var w))
        {
            _open.Remove(note.Id);
            w.FlushAndTrash();   // 내용 + trashedAt 저장 후 닫기(확실히 휴지통 이동)
        }
        else
        {
            note.TrashedAt = DateTime.Now;
            _store.Save(note);
        }
    }

    public IReadOnlyList<Note> LoadActive()
        => _store.LoadAll().Where(n => n.TrashedAt is null && !n.Archived)
                 .OrderBy(n => n.CreatedAt).ToList();   // 생성 시간 오름차순(오래된 것 먼저)

    public IReadOnlyList<Note> LoadTrash()
        => _store.LoadAll().Where(n => n.TrashedAt is not null)
                 .OrderByDescending(n => n.TrashedAt).ToList();

    public void Restore(Note note)
    {
        note.TrashedAt = null;
        note.Hidden = false;   // 휴지통에서 복구하면 다시 표시
        _store.Save(note);
        Open(note);
    }

    public void PurgeForever(Note note)
    {
        if (_open.TryGetValue(note.Id, out var w))
        {
            _open.Remove(note.Id);
            w.CloseSilently();   // 저장 없이 닫고
        }
        _store.Delete(note);     // 파일 삭제
    }

    public void OpenManager(int tab = 0)
    {
        var existing = System.Windows.Application.Current.Windows
            .OfType<ManagerWindow>()
            .FirstOrDefault();
        if (existing is not null)
        {
            existing.SelectTab(tab);
            existing.Refresh();
            existing.Activate();
            return;
        }
        var w = new ManagerWindow(this);
        w.SelectTab(tab);
        w.Show();
    }

    public bool IsShown(string id) => _open.TryGetValue(id, out var w) && w.IsVisible;

    public void ShowNote(Note note)
    {
        var w = Open(note);
        w.ShowWidget();   // 숨김 해제 + 표시 + 저장
    }

    public void HideNote(string id)
    {
        if (_open.TryGetValue(id, out var w)) w.HideWidget();
    }

    /// <summary>스냅 계산용: self를 제외한 '화면에 보이는' 메모 창들(숨김·일시숨김 메모는 제외).</summary>
    public IEnumerable<StickyNoteWindow> OpenWindowsExcept(StickyNoteWindow self)
        => _open.Values.Where(w => w != self && w.IsVisible);   // 안 보이는 메모에 스냅·밀림 방지

    /// <summary>모니터 구성 변경 시: 각 메모를 이 구성에 저장된 자리로 '정확히' 복원한다(자동 재정렬 없음 — 고정).
    /// 저장된 자리가 없거나 화면 밖이라 헤더를 못 잡는 메모만 최소 이동으로 화면 안에 들여온다.
    /// 한 번 정해진 자리는 구성별로 그대로 유지된다(노트북↔멀티모니터 각각 고정).</summary>
    public void ApplyDisplayLayout()
    {
        string sig = MemoJ.App.DisplaySignature();
        foreach (var w in _open.Values.ToList())
            if (w.IsVisible) w.RestoreForDisplay(sig);
    }

    /// <summary>열린 모든 메모를 디스크에 저장(백업 직전 호출).</summary>
    public void FlushAllOpen()
    {
        foreach (var w in _open.Values.ToList()) w.Flush();
    }

    /// <summary>열린 모든 메모 창을 저장 없이 닫음(복원 직전, 파일 핸들 해제용).</summary>
    public void CloseAllOpenSilently()
    {
        foreach (var w in _open.Values.ToList()) w.CloseSilently();
        _open.Clear();
    }

    // ---- 알림(리마인더) ----
    public event Action<Note>? ReminderFired;

    /// <summary>만료된 알림을 띄우고, 반복이면 다음 시각으로 진행한다(타이머에서 주기적으로 호출).</summary>
    public void CheckReminders()
    {
        var now = DateTime.Now;
        foreach (var loaded in _store.LoadAll())
        {
            if (loaded.TrashedAt is not null) continue;
            if (loaded.ReminderAt is not DateTime due || due > now) continue;

            // 열린 창이 있으면 그 인스턴스를 기준으로(최신 상태 반영)
            var n = _open.TryGetValue(loaded.Id, out var w) ? w.Note : loaded;
            if (n.ReminderAt is not DateTime due2 || due2 > now) continue;

            ShowNote(n);                // 숨김이어도 띄우고 활성화
            ReminderFired?.Invoke(n);   // 트레이 알림(App에서 처리)

            n.ReminderAt = NextReminder(due2, n.ReminderRepeat);
            _store.Save(n);
            if (_open.TryGetValue(n.Id, out var ww)) ww.RefreshChips();   // 1회성 알림이 끝나면 종 칩 제거
        }
    }

    /// <summary>마크다운 보기 설정 변경을 열린 모든 메모에 적용.</summary>
    public void ApplyViewSettingAll()
    {
        foreach (var w in _open.Values.ToList()) w.ApplyViewSetting();
    }

    private static DateTime? NextReminder(DateTime from, string repeat)
    {
        Func<DateTime, DateTime>? step = repeat switch
        {
            "daily" => d => d.AddDays(1),
            "weekly" => d => d.AddDays(7),
            "monthly" => d => d.AddMonths(1),
            _ => null
        };
        if (step is null) return null;          // 반복 없음 → 1회성
        var now = DateTime.Now;
        var next = from;
        for (int i = 0; next <= now && i < 5000; i++) next = step(next);   // 놓친 알림은 미래로 진행
        return next;
    }

    private (double x, double y) NextNotePosition()
    {
        // 최근 활성 메모가 있으면 그 바로 아래에 생성
        if (_lastWindow is not null && _lastWindow.IsVisible)
        {
            var wa = System.Windows.SystemParameters.WorkArea;
            double nx = _lastWindow.Left;
            double ny = _lastWindow.Top + _lastWindow.ActualHeight + 8;
            if (ny + 120 <= wa.Bottom)
                return (nx, ny);
        }
        return NextCascadePosition();
    }

    private (double x, double y) NextCascadePosition()
    {
        var wa = System.Windows.SystemParameters.WorkArea;
        double offset = (_createdCount++ % 12) * 28;
        return (wa.Left + 80 + offset, wa.Top + 80 + offset);
    }
}
