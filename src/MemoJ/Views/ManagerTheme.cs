using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace MemoJ.Views;

/// <summary>
/// v1.1 관리 창 테마 — Windows '앱 모드'(라이트/다크) 설정을 따라 색 리소스를 넣는다.
/// 메모 위젯은 메모 고유색을 쓰므로 대상이 아니다. 색은 단색 브러시뿐이라 메모리 영향 없음.
/// </summary>
internal static class ManagerTheme
{
    /// <summary>설정의 테마 선택을 따른다. "system"이면 Windows 앱 모드(라이트/다크)를 따른다.</summary>
    public static bool IsDark()
    {
        var t = MemoJ.App.Settings?.Current.Theme ?? "system";
        if (t == "dark") return true;
        if (t == "light") return false;
        return SystemIsDark();
    }

    private static bool SystemIsDark()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return k?.GetValue("AppsUseLightTheme") is int v && v == 0;
        }
        catch { return false; }
    }

    public static void Apply(FrameworkElement root)
    {
        bool dark = IsDark();
        var r = root.Resources;
        void Set(string key, string hex) => r[key] = Frozen(hex);

        if (dark)
        {
            Set("Bg", "#202020"); Set("Nav", "#1A1A1A"); Set("Panel", "#2B2B2B"); Set("Field", "#262626");
            Set("Line", "#3A3A3A"); Set("LineStrong", "#5A5A5A"); Set("Fg", "#EDEDED"); Set("FgSub", "#A3A3A3");
            Set("Hover", "#14FFFFFF"); Set("Sel", "#22FFFFFF"); Set("Accent", "#4C8DF6"); Set("OnAccent", "#FFFFFF");
        }
        else
        {
            Set("Bg", "#F7F7F7"); Set("Nav", "#EFEFEF"); Set("Panel", "#FFFFFF"); Set("Field", "#FFFFFF");
            Set("Line", "#E1E1E1"); Set("LineStrong", "#B8B8B8"); Set("Fg", "#1F1F1F"); Set("FgSub", "#6B6B6B");
            Set("Hover", "#0C000000"); Set("Sel", "#16000000"); Set("Accent", "#2F6FDF"); Set("OnAccent", "#FFFFFF");
        }
    }

    /// <summary>메모 ⋯ 메뉴 색(App 리소스) — 시스템 라이트/다크에 맞춤.</summary>
    public static void ApplyMenu(ResourceDictionary r)
    {
        bool dark = IsDark();
        r["MenuBg"] = Frozen(dark ? "#2C2C2C" : "#FFFFFF");
        r["MenuLine"] = Frozen(dark ? "#424242" : "#DDDDDD");
        r["MenuHover"] = Frozen(dark ? "#3A3A3A" : "#F0F0F0");
        r["MenuFg"] = Frozen(dark ? "#EDEDED" : "#1F1F1F");
    }

    /// <summary>제목 표시줄도 테마에 맞춤(Win10 20H1+/Win11). 테마를 바꿀 때도 다시 호출(라이트로 되돌리기 포함).</summary>
    public static void ApplyTitleBar(Window w)
    {
        try
        {
            var hwnd = new WindowInteropHelper(w).Handle;
            if (hwnd == IntPtr.Zero) return;
            int on = IsDark() ? 1 : 0;
            DwmSetWindowAttribute(hwnd, 20 /* DWMWA_USE_IMMERSIVE_DARK_MODE */, ref on, sizeof(int));
        }
        catch { /* 미지원 OS 무시 */ }
    }

    private static SolidColorBrush Frozen(string hex)
    {
        var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        b.Freeze();
        return b;
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
}

/// <summary>메모 색 하나에서 카드용 배경·테두리·글자색을 만든다(위젯과 같은 밝기 규칙).</summary>
internal static class NoteBrushes
{
    public sealed record Set(Brush Bg, Brush Edge, Brush Fg, Brush FgSub);

    private static readonly Dictionary<string, Set> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static Set For(string? hex)
    {
        hex ??= "#FFF6A5";
        if (Cache.TryGetValue(hex, out var s)) return s;
        Color c;
        try { c = (Color)ColorConverter.ConvertFromString(hex); }
        catch { c = Color.FromRgb(0xFF, 0xF6, 0xA5); }
        bool dark = (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) < 128;
        s = new Set(
            F(new SolidColorBrush(c)),
            F(new SolidColorBrush(dark ? Color.FromArgb(0x55, 0xFF, 0xFF, 0xFF)
                                       : Color.FromRgb((byte)(c.R * 0.80), (byte)(c.G * 0.80), (byte)(c.B * 0.80)))),
            F(new SolidColorBrush(dark ? Color.FromRgb(0xEC, 0xEC, 0xEC) : Color.FromRgb(0x22, 0x22, 0x22))),
            F(new SolidColorBrush(dark ? Color.FromRgb(0xB5, 0xB5, 0xB5) : Color.FromRgb(0x5E, 0x5E, 0x5E))));
        Cache[hex] = s;
        return s;
    }

    private static Brush F(SolidColorBrush b) { b.Freeze(); return b; }
}
