using System.IO;

namespace MemoJ.Services;

/// <summary>data/error.log 기록. 크기 상한(1MB)을 넘으면 error.log.1로 한 번 돌려 무한 증가를 막는다.
/// WPF 형식을 쓰지 않으므로 크래시 가드 프로세스에서도 안전하게 호출할 수 있다.</summary>
public static class AppLog
{
    private const long MaxBytes = 1024 * 1024;
    private static readonly object Gate = new();

    public static void Write(string message)
    {
        try
        {
            lock (Gate)
            {
                var path = Path.Combine(AppPaths.DataDir, "error.log");
                Directory.CreateDirectory(AppPaths.DataDir);
                var fi = new FileInfo(path);
                if (fi.Exists && fi.Length > MaxBytes)
                    File.Move(path, path + ".1", overwrite: true);
                File.AppendAllText(path, $"[{DateTime.Now:o}] {message}\n\n");
            }
        }
        catch { /* 로깅 실패는 무시 */ }
    }

    public static void Write(Exception? ex)
    {
        if (ex is not null) Write(ex.ToString());
    }
}
