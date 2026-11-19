using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using MemoJ.Models;

namespace MemoJ.Services;

/// <summary>
/// 메모를 .md 파일(YAML frontmatter + 본문)로 읽고 쓴다.
/// frontmatter는 단순 key: value 형식이라 외부 YAML 라이브러리 없이 직접 파싱한다.
/// </summary>
public class NoteStore
{
    private readonly string _notesDir;

    public NoteStore()
    {
        _notesDir = AppPaths.NotesDir;
        Directory.CreateDirectory(_notesDir);
        RecoverTempFiles();
    }

    public string NotesDir => _notesDir;

    private string PathFor(Note n) => Path.Combine(_notesDir, SafeId(n.Id) + ".md");

    private static bool IsSafeIdChar(char c) => char.IsLetterOrDigit(c) || c is '-' or '_';
    private static bool IsSafeId(string s) => s.Length > 0 && s.All(IsSafeIdChar);

    // 파일명에 안전한 문자만 허용 — .md의 id 필드가 손상/조작돼도(예: "../")
    // notes 폴더 밖으로 경로가 탈출하거나 잘못된 파일명으로 저장이 실패하는 것을 방지.
    // (Id는 LoadAll에서 이미 안전한 값으로 정규화되므로 여기의 무작위 폴백은 방어용일 뿐이다)
    private static string SafeId(string? id)
    {
        var cleaned = new string((id ?? "").Where(IsSafeIdChar).ToArray());
        return cleaned.Length > 0 ? cleaned : Guid.NewGuid().ToString("N")[..8];
    }

    public IReadOnlyList<Note> LoadAll()
    {
        var list = new List<Note>();
        if (!Directory.Exists(_notesDir)) return list;   // 폴더가 옮겨진 순간 등 — 예외 대신 빈 목록(다음 저장 때 재생성)
        foreach (var file in Directory.EnumerateFiles(_notesDir, "*.md"))
        {
            try
            {
                var n = Parse(File.ReadAllText(file, Encoding.UTF8));
                // Id 정규화: 파일명이 곧 저장 위치이므로 파일명(안전한 경우)을 Id로 쓴다.
                // → id 필드가 손상·조작됐거나 파일 이름이 바뀌어도 저장/삭제가 '같은 파일'을 가리킨다
                //   (이전엔 id가 비정상이면 저장할 때마다 새 무작위 파일이 생기고 삭제는 헛돌았다).
                var stem = Path.GetFileNameWithoutExtension(file);
                n.Id = IsSafeId(stem) ? stem : SafeId(n.Id);
                list.Add(n);
            }
            catch
            {
                // 손상된 파일은 건너뛴다.
            }
        }
        return list;
    }

    /// <summary>저장 도중 끊겨 남은 {id}.md.tmp 정리(시작 시 1회).
    /// 빈 파일은 삭제, .md보다 새롭고 형식이 온전하면 그 내용으로 승격(마지막 저장 의도 반영), 아니면 삭제.</summary>
    private void RecoverTempFiles()
    {
        try
        {
            foreach (var tmp in Directory.EnumerateFiles(_notesDir, "*.md.tmp").ToList())
            {
                try
                {
                    var target = tmp[..^4];   // ".tmp" 제거
                    var ti = new FileInfo(tmp);
                    bool usable = ti.Length > 0 && File.ReadAllText(tmp, Encoding.UTF8).Replace("\r\n", "\n").StartsWith("---\n");
                    bool newer = !File.Exists(target) || ti.LastWriteTimeUtc > File.GetLastWriteTimeUtc(target);
                    if (usable && newer) File.Move(tmp, target, overwrite: true);
                    else File.Delete(tmp);
                }
                catch { /* 개별 파일 실패는 무시(다음 시작 때 재시도) */ }
            }
        }
        catch { /* 폴더 열거 실패 무시 */ }
    }

    /// <summary>저장. 성공하면 true — 실패 시 호출 측이 재시도한다(이전엔 실패를 조용히 버렸다).</summary>
    public bool Save(Note n)
    {
        n.UpdatedAt = DateTime.Now;
        var text = Serialize(n);
        var path = PathFor(n);
        var tmp = path + ".tmp";
        var enc = new UTF8Encoding(false);

        // 폴더가 옮겨지거나 지워진 경우(2026-07-27 실제 발생) 다시 만들어 저장 유실을 막는다.
        try { Directory.CreateDirectory(_notesDir); } catch { /* 아래에서 실패 처리 */ }

        // 임시파일 → 교체. 파일 잠금(중복 인스턴스·백신 스캔 등) 시 재시도 후 직접 쓰기로 폴백.
        for (int attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                File.WriteAllText(tmp, text, enc);
                File.Move(tmp, path, overwrite: true);
                return true;
            }
            catch (IOException) { Thread.Sleep(40); }
            catch (UnauthorizedAccessException) { Thread.Sleep(40); }
        }

        // 최후 폴백: 임시파일 없이 직접 쓰기(잠금 충돌이 적음)
        try
        {
            File.WriteAllText(path, text, enc);
            try { File.Delete(tmp); } catch { /* 남은 tmp는 다음 시작 때 정리 */ }
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Write($"메모 저장 실패({Path.GetFileName(path)}): {ex.Message}");
            return false;
        }
    }

    public void Delete(Note n)
    {
        var path = PathFor(n);
        if (File.Exists(path)) File.Delete(path);
    }

    // ---- 직렬화 ----

    private static string Serialize(Note n)
    {
        var inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.Append("---\n");
        sb.Append($"id: {n.Id}\n");
        sb.Append($"type: {n.Type.ToString().ToLowerInvariant()}\n");
        sb.Append($"color: \"{n.Color}\"\n");
        sb.Append($"opacity: {n.Opacity.ToString(inv)}\n");
        sb.Append($"x: {n.X.ToString(inv)}\n");
        sb.Append($"y: {n.Y.ToString(inv)}\n");
        sb.Append($"w: {n.W.ToString(inv)}\n");
        sb.Append($"h: {n.H.ToString(inv)}\n");
        sb.Append($"alwaysOnTop: {Bool(n.AlwaysOnTop)}\n");
        sb.Append($"collapsed: {Bool(n.Collapsed)}\n");
        sb.Append($"pinned: {Bool(n.Pinned)}\n");
        sb.Append($"archived: {Bool(n.Archived)}\n");
        sb.Append($"hidden: {Bool(n.Hidden)}\n");
        sb.Append($"fontSize: {n.FontSize.ToString(inv)}\n");
        sb.Append($"reminderAt: {(n.ReminderAt.HasValue ? n.ReminderAt.Value.ToString("o", inv) : "null")}\n");
        sb.Append($"reminderRepeat: {n.ReminderRepeat}\n");
        sb.Append($"trashedAt: {(n.TrashedAt.HasValue ? n.TrashedAt.Value.ToString("o", inv) : "null")}\n");
        sb.Append($"createdAt: {n.CreatedAt.ToString("o", inv)}\n");
        sb.Append($"updatedAt: {n.UpdatedAt.ToString("o", inv)}\n");
        if (n.ScreenPositions.Count > 0)   // 모니터 구성별 위치(A안) — JSON 한 줄
            sb.Append($"screenpos: {System.Text.Json.JsonSerializer.Serialize(n.ScreenPositions)}\n");
        sb.Append("---\n");
        sb.Append(n.Content ?? "");
        return sb.ToString();
    }

    private static string Bool(bool b) => b ? "true" : "false";

    // ---- 파싱 ----

    private static Note Parse(string raw)
    {
        var n = new Note();
        var text = raw.Replace("\r\n", "\n").Replace("\r", "\n");

        if (!text.StartsWith("---\n"))
        {
            n.Content = raw;
            return n;
        }

        int close = text.IndexOf("\n---", 4, StringComparison.Ordinal);
        if (close < 0)
        {
            n.Content = raw;
            return n;
        }

        string front = text.Substring(4, close - 4);

        // 닫는 "---" 줄의 끝(개행) 다음부터 본문
        int afterClose = close + 4; // "\n---" 다음
        int nl = text.IndexOf('\n', afterClose);
        n.Content = nl >= 0 ? text.Substring(nl + 1) : "";

        foreach (var line in front.Split('\n'))
        {
            var t = line.Trim();
            if (t.Length == 0) continue;
            int colon = t.IndexOf(':');
            if (colon < 0) continue;
            var key = t.Substring(0, colon).Trim();
            var val = t.Substring(colon + 1).Trim().Trim('"');
            ApplyField(n, key, val);
        }
        return n;
    }

    private static void ApplyField(Note n, string key, string val)
    {
        var inv = CultureInfo.InvariantCulture;
        // frontmatter 키는 camelCase(trashedAt 등)로 저장되므로 소문자로 정규화해 비교
        switch (key.ToLowerInvariant())
        {
            case "id": if (val.Length > 0) n.Id = val; break;
            case "type": n.Type = val.Equals("checklist", StringComparison.OrdinalIgnoreCase) ? NoteType.Checklist : NoteType.Text; break;
            case "color": n.Color = val; break;
            case "opacity": if (double.TryParse(val, NumberStyles.Any, inv, out var op)) n.Opacity = op; break;
            case "x": if (double.TryParse(val, NumberStyles.Any, inv, out var x)) n.X = x; break;
            case "y": if (double.TryParse(val, NumberStyles.Any, inv, out var y)) n.Y = y; break;
            case "w": if (double.TryParse(val, NumberStyles.Any, inv, out var w)) n.W = w; break;
            case "h": if (double.TryParse(val, NumberStyles.Any, inv, out var h)) n.H = h; break;
            case "alwaysontop": n.AlwaysOnTop = val == "true"; break;
            case "collapsed": n.Collapsed = val == "true"; break;
            case "pinned": n.Pinned = val == "true"; break;
            case "archived": n.Archived = val == "true"; break;
            case "hidden": n.Hidden = val == "true"; break;
            case "fontsize": if (double.TryParse(val, NumberStyles.Any, inv, out var fsz) && fsz is >= 8 and <= 48) n.FontSize = fsz; break;
            case "reminderat":
                n.ReminderAt = (val == "null" || val.Length == 0)
                    ? null
                    : (DateTime.TryParse(val, inv, DateTimeStyles.RoundtripKind, out var ra) ? ra : null);
                break;
            case "reminderrepeat": if (val.Length > 0) n.ReminderRepeat = val; break;
            case "trashedat":
                n.TrashedAt = (val == "null" || val.Length == 0)
                    ? null
                    : (DateTime.TryParse(val, inv, DateTimeStyles.RoundtripKind, out var ta) ? ta : null);
                break;
            case "createdat": if (DateTime.TryParse(val, inv, DateTimeStyles.RoundtripKind, out var c)) n.CreatedAt = c; break;
            case "updatedat": if (DateTime.TryParse(val, inv, DateTimeStyles.RoundtripKind, out var u)) n.UpdatedAt = u; break;
            case "screenpos":
                try { n.ScreenPositions = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(val) ?? new(); }
                catch { /* 손상 시 빈 맵 유지 */ }
                break;
        }
    }
}
