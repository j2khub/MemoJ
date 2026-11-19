using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace MemoJ.Services;

public enum HotkeyAction { NewNote, ShowAll, HideAll }

public class HotkeyBinding
{
    public uint Mod { get; set; }   // MOD_ALT=1, CONTROL=2, SHIFT=4, WIN=8
    public uint Vk { get; set; }    // virtual-key code
    public string Display { get; set; } = "";
}

/// <summary>전역 단축키 등록/수신. 메시지 전용 창(HWND_MESSAGE)으로 WM_HOTKEY를 받는다.</summary>
public class HotkeyManager : IDisposable
{
    [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    private const int WM_HOTKEY = 0x0312;

    private readonly HwndSource _src;
    private readonly Dictionary<int, Action> _actions = new();
    private int _nextId = 1;

    public HotkeyManager()
    {
        var p = new HwndSourceParameters("MemoJHotkeySink")
        {
            ParentWindow = new IntPtr(-3) // HWND_MESSAGE
        };
        _src = new HwndSource(p);
        _src.AddHook(WndProc);
    }

    public void Register(uint mod, uint vk, Action action)
    {
        if (mod == 0 || vk == 0) return;
        int id = _nextId++;
        if (RegisterHotKey(_src.Handle, id, mod, vk))
            _actions[id] = action;
    }

    public void UnregisterAll()
    {
        foreach (var id in _actions.Keys)
            UnregisterHotKey(_src.Handle, id);
        _actions.Clear();
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY && _actions.TryGetValue(wParam.ToInt32(), out var action))
        {
            action();
            handled = true;
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        UnregisterAll();
        _src.RemoveHook(WndProc);
        _src.Dispose();
    }
}
