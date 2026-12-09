using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MemoJ.Views;

/// <summary>알림 시각·반복 설정용 간단 대화상자(코드로 구성, 별도 XAML 없음).</summary>
public class ReminderDialog : Window
{
    private readonly DatePicker _date = new() { Width = 132 };
    private readonly ComboBox _hour = new() { Width = 58 };
    private readonly ComboBox _min = new() { Width = 58 };
    private readonly ComboBox _repeat = new() { Width = 120 };

    public DateTime? ResultAt { get; private set; }
    public string ResultRepeat { get; private set; } = "none";
    public bool Cleared { get; private set; }

    public ReminderDialog(DateTime? current, string repeat)
    {
        Title = "알림 설정";
        Width = 340 * UiScale.Value;   // 앱 전용 화면 배율(내용은 아래 root 변환으로 확대)
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        FontFamily = new FontFamily("Segoe UI, Malgun Gothic");
        Background = new SolidColorBrush(Color.FromRgb(0xFA, 0xFA, 0xFA));

        for (int h = 0; h < 24; h++) _hour.Items.Add(h.ToString("00"));
        for (int m = 0; m < 60; m += 5) _min.Items.Add(m.ToString("00"));
        _repeat.Items.Add("없음"); _repeat.Items.Add("매일"); _repeat.Items.Add("매주"); _repeat.Items.Add("매월");

        var init = current ?? DateTime.Now.AddHours(1);
        _date.SelectedDate = init.Date;
        _hour.SelectedIndex = init.Hour;
        _min.SelectedIndex = Math.Min(11, init.Minute / 5);
        _repeat.SelectedIndex = repeat switch { "daily" => 1, "weekly" => 2, "monthly" => 3, _ => 0 };

        var root = new StackPanel { Margin = new Thickness(16) };

        root.Children.Add(new TextBlock { Text = "알림 시각", Foreground = new SolidColorBrush(Color.FromRgb(0x66, 0x66, 0x66)), Margin = new Thickness(0, 0, 0, 4) });
        var dt = new StackPanel { Orientation = Orientation.Horizontal };
        dt.Children.Add(_date);
        dt.Children.Add(new TextBlock { Width = 10 });
        dt.Children.Add(_hour);
        dt.Children.Add(new TextBlock { Text = " : ", VerticalAlignment = VerticalAlignment.Center });
        dt.Children.Add(_min);
        root.Children.Add(dt);

        var presets = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
        presets.Children.Add(MakePreset("10분 후", TimeSpan.FromMinutes(10)));
        presets.Children.Add(MakePreset("1시간 후", TimeSpan.FromHours(1)));
        presets.Children.Add(MakePreset("내일 9시", null));
        root.Children.Add(presets);

        var rep = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 0) };
        rep.Children.Add(new TextBlock { Text = "반복  ", VerticalAlignment = VerticalAlignment.Center });
        rep.Children.Add(_repeat);
        root.Children.Add(rep);

        var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 20, 0, 0) };
        var ok = new Button { Content = "설정", Width = 64, Height = 28, Margin = new Thickness(0, 0, 6, 0), IsDefault = true };
        var clr = new Button { Content = "알림 해제", Width = 80, Height = 28, Margin = new Thickness(0, 0, 6, 0) };
        var cancel = new Button { Content = "취소", Width = 64, Height = 28, IsCancel = true };
        ok.Click += (_, _) => { ResultAt = Compose(); ResultRepeat = RepeatValue(); DialogResult = true; };
        clr.Click += (_, _) => { Cleared = true; DialogResult = true; };
        btns.Children.Add(ok);
        btns.Children.Add(clr);
        btns.Children.Add(cancel);
        root.Children.Add(btns);

        root.SetResourceReference(LayoutTransformProperty, UiScale.ResourceKey);
        Content = root;
    }

    private Button MakePreset(string label, TimeSpan? delta)
    {
        var b = new Button { Content = label, Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(8, 3, 8, 3) };
        b.Click += (_, _) =>
        {
            DateTime t = delta.HasValue ? DateTime.Now + delta.Value : DateTime.Today.AddDays(1).AddHours(9);
            _date.SelectedDate = t.Date;
            _hour.SelectedIndex = t.Hour;
            _min.SelectedIndex = Math.Min(11, t.Minute / 5);
        };
        return b;
    }

    private DateTime Compose()
    {
        var d = _date.SelectedDate ?? DateTime.Today;
        int h = _hour.SelectedIndex < 0 ? 9 : _hour.SelectedIndex;
        int m = _min.SelectedIndex < 0 ? 0 : _min.SelectedIndex * 5;
        return new DateTime(d.Year, d.Month, d.Day, h, m, 0);
    }

    private string RepeatValue() => _repeat.SelectedIndex switch { 1 => "daily", 2 => "weekly", 3 => "monthly", _ => "none" };
}
