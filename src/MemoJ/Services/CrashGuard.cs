using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace MemoJ.Services;

/// <summary>
/// 크래시 가드 — 앱 인스턴스마다 같은 exe를 '--guard' 모드로 하나 띄워, 앱이 '크래시로' 끝나면 다시 띄운다.
///
/// 왜 필요한가: WPF 자체 버그(dotnet/wpf #11460)로 한글 입력기(TSF)가 FailFast 크래시를 일으킨다.
/// WER 재시작(RegisterApplicationRestart)은 '60초 이상 실행된 프로세스'만 되살리므로,
/// 재시작 직후 다시 죽으면(2026-08-13: 재시작 3초 만에 재크래시) 그대로 꺼진 채 남았다.
/// 가드는 60초 제한 없이 되살리되, 10분 안에 5회까지만(간격 2→5→10→20→30초) 재시작해 무한 루프를 막는다.
///
/// 정상 종료(코드 0)·작업관리자 끝내기(1)·강제 종료(Stop-Process, -1)·Windows 종료/재시작(0x40010004 또는 종료 진행 중)은 재시작하지 않는다.
/// 가드 모드는 WPF 형식을 전혀 로드하지 않아 메모리가 작다(Program.Main에서 분기).
/// </summary>
public static class CrashGuard
{
    public const string GuardArg = "--guard";
    public const string RestartedArg = "--restarted";

    private const int MaxRestarts = 5;
    private static readonly TimeSpan BudgetWindow = TimeSpan.FromMinutes(10);
    private static readonly int[] DelaysMs = { 2000, 5000, 10000, 20000, 30000 };

    /// <summary>앱 인스턴스(단일 인스턴스 확보 후)가 호출 — 자기 PID를 감시하는 가드를 띄운다.</summary>
    public static void StartGuardFor(string[] appArgs)
    {
        try
        {
            var exe = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exe)) return;
            var (count, since) = ParseRestartState(appArgs);

            var psi = NewStartInfo(exe);
            psi.ArgumentList.Add(GuardArg);
            psi.ArgumentList.Add(Environment.ProcessId.ToString(CultureInfo.InvariantCulture));
            psi.ArgumentList.Add(count.ToString(CultureInfo.InvariantCulture));
            psi.ArgumentList.Add(since.ToString(CultureInfo.InvariantCulture));
            Process.Start(psi)?.Dispose();
        }
        catch (Exception ex) { AppLog.Write("[guard] 가드 시작 실패: " + ex.Message); }
    }

    /// <summary>가드 모드 본체: --guard &lt;pid&gt; &lt;재시작횟수&gt; &lt;첫재시작UTC ticks&gt;</summary>
    public static int Run(string[] args)
    {
        var inv = CultureInfo.InvariantCulture;
        if (args.Length < 4
            || !int.TryParse(args[1], NumberStyles.Integer, inv, out int pid)
            || !int.TryParse(args[2], NumberStyles.Integer, inv, out int count)
            || !long.TryParse(args[3], NumberStyles.Integer, inv, out long since))
            return 0;

        // 부모가 살아 있을 때 바로 핸들을 잡아야 종료 코드를 확실히 읽을 수 있다(PID 재사용 방지).
        IntPtr h = OpenProcess(SYNCHRONIZE | PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (h == IntPtr.Zero) return 0;
        uint code;
        try
        {
            WaitForSingleObject(h, INFINITE);
            if (!GetExitCodeProcess(h, out code)) return 0;
        }
        finally { CloseHandle(h); }

        if (!IsCrashExit(code) || SystemShuttingDown()) return 0;

        long now = DateTime.UtcNow.Ticks;
        if (count <= 0 || now - since > BudgetWindow.Ticks) { count = 0; since = now; }   // 예산 창 갱신
        if (count >= MaxRestarts)
        {
            AppLog.Write($"[guard] 크래시(0x{code:X8}) — {BudgetWindow.TotalMinutes:0}분 내 재시작 {MaxRestarts}회 초과, 자동 재시작 중단");
            return 0;
        }

        Thread.Sleep(DelaysMs[Math.Min(count, DelaysMs.Length - 1)]);
        if (SystemShuttingDown()) return 0;   // 대기 중에 종료가 시작된 경우

        try
        {
            var exe = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exe)) return 0;
            var psi = NewStartInfo(exe);
            psi.ArgumentList.Add(RestartedArg);
            psi.ArgumentList.Add((count + 1).ToString(inv));
            psi.ArgumentList.Add(since.ToString(inv));
            Process.Start(psi)?.Dispose();
            AppLog.Write($"[guard] 크래시(0x{code:X8}) 감지 → 자동 재시작 #{count + 1}");
        }
        catch (Exception ex) { AppLog.Write("[guard] 재시작 실패: " + ex.Message); }
        return 0;
    }

    /// <summary>
    /// 0=정상 종료, 1=작업관리자 끝내기, 0xFFFFFFFF=강제 종료(Stop-Process/Kill), 259=STILL_ACTIVE,
    /// 0x40010004=DBG_TERMINATE_PROCESS(Windows 종료·재시작·로그오프 때 남은 프로세스를 끝내는 코드) → 재시작 안 함.
    /// 2026-11-23~12-07 PC 재부팅 7건이 이 코드로 끝나 '크래시'로 오인·재시작 시도됐다.
    /// </summary>
    private static bool IsCrashExit(uint code) => code is not (0u or 1u or 0xFFFFFFFFu or 259u or 0x40010004u);

    /// <summary>Windows가 종료(재시작·로그오프 포함) 중이면 재시작하지 않는다 — 종료 코드가 무엇이든 보조 확인.</summary>
    private static bool SystemShuttingDown()
    {
        try { return GetSystemMetrics(SM_SHUTTINGDOWN) != 0; } catch { return false; }
    }

    private static (int count, long since) ParseRestartState(string[] args)
    {
        var inv = CultureInfo.InvariantCulture;
        int i = Array.IndexOf(args, RestartedArg);
        if (i >= 0 && i + 2 < args.Length
            && int.TryParse(args[i + 1], NumberStyles.Integer, inv, out int c)
            && long.TryParse(args[i + 2], NumberStyles.Integer, inv, out long s))
            return (c, s);
        return (0, 0);
    }

    private static ProcessStartInfo NewStartInfo(string exe) => new(exe)
    {
        UseShellExecute = false,
        CreateNoWindow = true,
        WorkingDirectory = Path.GetDirectoryName(exe) ?? ""
    };

    private const uint SYNCHRONIZE = 0x00100000;
    private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
    private const uint INFINITE = 0xFFFFFFFF;
    private const int SM_SHUTTINGDOWN = 0x2000;

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint WaitForSingleObject(IntPtr handle, uint ms);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetExitCodeProcess(IntPtr handle, out uint code);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr handle);
}
