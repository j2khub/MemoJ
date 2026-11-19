using System.IO;
using System.Reflection;

namespace MemoJ.Services;

/// <summary>
/// 앱 데이터 경로.
/// - 개발(Debug): 프로젝트 루트\data (csproj에서 DevDataDir 주입). dotnet clean에도 안전.
/// - 배포(Release 단일 exe): exe 옆 data (포터블).
/// </summary>
public static class AppPaths
{
    public static string DataDir { get; } = ResolveDataDir();
    public static string NotesDir { get; } = Path.Combine(DataDir, "notes");
    public static string SettingsFile { get; } = Path.Combine(DataDir, "settings.json");

    static AppPaths()
    {
        Directory.CreateDirectory(NotesDir); // DataDir도 함께 생성됨
    }

    private static string ResolveDataDir()
    {
        var dev = Assembly.GetExecutingAssembly()
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(a => a.Key == "DevDataDir")?.Value;

        if (!string.IsNullOrWhiteSpace(dev))
        {
            try { return Path.GetFullPath(dev); }
            catch { /* 경로 정규화 실패 시 exe 옆으로 폴백 */ }
        }

        return Path.Combine(AppContext.BaseDirectory, "data");
    }
}
