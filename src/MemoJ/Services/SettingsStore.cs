using System.IO;
using System.Text.Json;

namespace MemoJ.Services;

public class AppSettings
{
    public bool StartWithWindows { get; set; } = false;
    public bool DefaultAlwaysOnTop { get; set; } = true;
    public string DefaultColor { get; set; } = "#FFF6A5";
    public double DefaultOpacity { get; set; } = 1.0;

    /// <summary>v1.1: 편집 중이 아닐 때 마크다운 서식으로 보기(제목·굵게·체크·링크).</summary>
    public bool MarkdownView { get; set; } = true;

    /// <summary>v1.1: 관리 창 메모·휴지통을 목록으로 볼지(false = 카드).</summary>
    public bool ManagerListView { get; set; }

    /// <summary>v1.1: 관리 창·메뉴 테마 — "system"(Windows 앱 모드 따름) / "light" / "dark".</summary>
    public string Theme { get; set; } = "system";

    /// <summary>12/09: 앱 전용 화면 배율(1.0 = 100%). Windows 배율과 별개로 MemoJ 화면만 키운다.</summary>
    public double UiScale { get; set; } = 1.0;

    // 사용자가 등록한 전역 단축키(없으면 null)
    public HotkeyBinding? HkNewNote { get; set; }
    public HotkeyBinding? HkShowAll { get; set; }
    public HotkeyBinding? HkHideAll { get; set; }
    public HotkeyBinding? HkOpenManager { get; set; }
}

public class SettingsStore
{
    private readonly string _path;

    public AppSettings Current { get; private set; } = new();

    public SettingsStore()
    {
        Directory.CreateDirectory(AppPaths.DataDir);
        _path = AppPaths.SettingsFile;
    }

    public void Load()
    {
        try
        {
            if (File.Exists(_path))
                Current = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_path)) ?? new AppSettings();
        }
        catch
        {
            Current = new AppSettings();
        }
    }

    public void Save()
    {
        try
        {
            var json = JsonSerializer.Serialize(Current, new JsonSerializerOptions { WriteIndented = true });
            // 임시파일 → 교체(원자적). 쓰다 끊겨 settings.json이 깨지면 기본값으로 초기화되며
            // 자동 실행·단축키 설정까지 사라지던 위험 방지.
            var tmp = _path + ".tmp";
            File.WriteAllText(tmp, json);
            File.Move(tmp, _path, overwrite: true);
        }
        catch
        {
            // 저장 실패는 조용히 무시(다음 변경 때 재시도).
        }
    }
}
