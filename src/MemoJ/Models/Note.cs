namespace MemoJ.Models;

public enum NoteType
{
    Text,
    Checklist
}

/// <summary>
/// 메모 1개. 저장은 %APPDATA%/MemoJ/notes/{id}.md 의 YAML frontmatter + 마크다운 본문.
/// </summary>
public class Note
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public NoteType Type { get; set; } = NoteType.Text;

    /// <summary>본문(마크다운). 체크리스트는 "- [ ]" / "- [x]" 로 표현.</summary>
    public string Content { get; set; } = "";

    public string Color { get; set; } = "#FFF6A5";
    public double Opacity { get; set; } = 1.0;

    // 위치/크기(논리 좌표, DPI 독립)
    public double X { get; set; }
    public double Y { get; set; }
    public double W { get; set; } = 260;
    public double H { get; set; } = 240;

    public bool AlwaysOnTop { get; set; } = true;
    public bool Collapsed { get; set; }
    public bool Pinned { get; set; }
    public bool Archived { get; set; }

    /// <summary>위젯 숨김 상태(X로 숨김). true면 재시작 시 창을 표시하지 않음(메모는 보존).</summary>
    public bool Hidden { get; set; }

    /// <summary>본문 글자 크기(메모별, Ctrl+휠/Ctrl +,-).</summary>
    public double FontSize { get; set; } = 14;

    /// <summary>알림 시각. null이면 알림 없음.</summary>
    public DateTime? ReminderAt { get; set; }

    /// <summary>알림 반복: none / daily / weekly / monthly.</summary>
    public string ReminderRepeat { get; set; } = "none";

    /// <summary>휴지통 이동 시각. null이면 활성 메모.</summary>
    public DateTime? TrashedAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;

    /// <summary>모니터 구성별 마지막 위치(A안). 키=구성 시그니처(각 화면 bounds 조합), 값="x,y"(DIP).
    /// 구성이 바뀌면 그 구성에서 마지막에 둔 자리로 복원한다(노트북 1개 ↔ 외부 확장 등).</summary>
    public Dictionary<string, string> ScreenPositions { get; set; } = new();
}
