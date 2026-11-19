using System.Diagnostics;
using Microsoft.Win32;

namespace MemoJ.Services;

/// <summary>
/// 윈도우 시작 시 자동 실행 토글. HKCU\...\Run 값 등록 + StartupApproved에 '사용' 승인 기록.
/// (관리자 권한 불필요)
///
/// Windows 11 일부 환경은 Run 값만으로는 로그온 시 실행하지 않고,
/// StartupApproved\Run 의 '사용(0x02)' 승인 레코드가 있어야 탐색기가 실행한다.
/// (작업관리자/설정의 시작 앱 사용·사용안함 상태가 여기에 저장됨)
/// 그래서 Run 값과 승인 레코드를 함께 다룬다.
/// </summary>
public static class StartupManager
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    private const string ValueName = "MemoJ";

    // StartupApproved 값: 첫 바이트 0x02=사용, 0x03=사용 안 함. 나머지 8바이트는 토글 시각(0으로 둠).
    private static readonly byte[] ApprovedEnabled = { 0x02, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 };

    private static string ExePath =>
        Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule!.FileName;

    /// <summary>Run 값이 등록돼 있는지(= 자동 실행 의도).</summary>
    public static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: false);
        return key?.GetValue(ValueName) is string v && !string.IsNullOrWhiteSpace(v);
    }

    /// <summary>사용자가 작업관리자/설정에서 '사용 안 함'으로 끈 경우 true.</summary>
    public static bool IsDisabledByUser()
    {
        using var ak = Registry.CurrentUser.OpenSubKey(ApprovedKey, writable: false);
        return ak?.GetValue(ValueName) is byte[] b && b.Length > 0 && (b[0] & 1) == 1;
    }

    public static void Enable()
    {
        using (var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true)
                         ?? Registry.CurrentUser.CreateSubKey(RunKey))
            key.SetValue(ValueName, $"\"{ExePath}\"");

        // 로그온 시 실제 실행되도록 '사용' 승인 레코드를 명시(Win11 환경 대응)
        try
        {
            using var ak = Registry.CurrentUser.OpenSubKey(ApprovedKey, writable: true)
                           ?? Registry.CurrentUser.CreateSubKey(ApprovedKey);
            ak.SetValue(ValueName, ApprovedEnabled, RegistryValueKind.Binary);
        }
        catch { /* StartupApproved 미지원/접근 불가 환경은 Run 값만으로 진행 */ }
    }

    public static void Disable()
    {
        using (var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true))
            key?.DeleteValue(ValueName, throwOnMissingValue: false);
        try
        {
            using var ak = Registry.CurrentUser.OpenSubKey(ApprovedKey, writable: true);
            ak?.DeleteValue(ValueName, throwOnMissingValue: false);
        }
        catch { /* 무시 */ }
    }

    public static void Apply(bool enabled)
    {
        if (enabled) Enable();
        else Disable();
    }

    /// <summary>자가 복구: 자동 실행 의도가 켜져 있고 사용자가 명시적으로 끄지 않았다면 등록·승인을 보장한다. (앱 시작 시 호출)
    /// 단, Run 값이 '실존하는 다른 exe'를 가리키면 덮어쓰지 않는다 — 개발용 Debug 빌드나 dist 사본을
    /// 한 번 실행했다고 자동 실행이 그 경로(다른 data 폴더)로 넘어가 버리던 문제 방지.
    /// Run 값이 없거나 가리키는 exe가 사라졌을 때(앱 폴더 이동)만 현재 exe로 다시 연결한다.</summary>
    public static void EnsureEnabled()
    {
        if (IsDisabledByUser()) return;   // 작업관리자 '사용 안 함'은 존중

        string? registered = RegisteredExePath();
        bool pointsElsewhere = registered is not null
            && !string.Equals(registered, ExePath, StringComparison.OrdinalIgnoreCase)
            && System.IO.File.Exists(registered);
        if (pointsElsewhere) return;
        Enable();
    }

    /// <summary>Run 값에 등록된 exe 경로(따옴표·인자 제거). 없으면 null.</summary>
    private static string? RegisteredExePath()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: false);
        if (key?.GetValue(ValueName) is not string v || string.IsNullOrWhiteSpace(v)) return null;
        v = v.Trim();
        if (v.StartsWith('"'))
        {
            int close = v.IndexOf('"', 1);
            return close > 1 ? v.Substring(1, close - 1) : v.Trim('"');
        }
        int sp = v.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        return sp >= 0 ? v.Substring(0, sp + 4) : v;
    }
}
