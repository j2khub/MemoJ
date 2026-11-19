using System.Runtime.CompilerServices;
using MemoJ.Services;

namespace MemoJ;

/// <summary>
/// 진입점. '--guard' 인자면 크래시 가드로만 동작하고(WPF 미로드 → 메모리 최소), 아니면 WPF 앱을 실행한다.
/// (csproj StartupObject = MemoJ.Program — WPF가 생성하는 App.Main 대신 사용)
/// </summary>
public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Length > 0 && args[0] == CrashGuard.GuardArg)
            return CrashGuard.Run(args);
        return RunApp();
    }

    // 별도 메서드 + NoInlining: Main을 JIT할 때 WPF 어셈블리가 로드되지 않도록 분리(가드 프로세스 경량 유지)
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int RunApp()
    {
        var app = new App();
        app.InitializeComponent();
        return app.Run();
    }
}
