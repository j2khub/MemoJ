using System.Windows;
using System.Windows.Media;

namespace MemoJ.Views;

/// <summary>
/// 앱 전용 화면 배율(2026-12-09, 카카오톡 「화면 배율」과 같은 개념).
/// Windows 배율(예: 100%)은 그대로 두고 MemoJ 화면만 키운다.
///
/// 방식: 창마다 최상위 요소에 LayoutTransform(ScaleTransform)을 건다 — 글자·아이콘은 벡터라 다시 그려져 흐려지지 않는다.
/// 변환은 App 리소스 "UiScaleTransform" 하나를 DynamicResource로 공유해, 값만 바꾸면 열린 창이 모두 즉시 바뀐다.
/// 메뉴·툴팁·콤보 목록 같은 팝업은 WPF가 대상 요소의 변환을 팝업에 그대로 적용하므로 따로 처리하지 않는다.
/// 창 크기(Width/Height)는 변환과 별개라 각 창이 배율을 곱해 맞춘다(메모 창은 저장 크기를 '100% 기준'으로 유지).
/// </summary>
public static class UiScale
{
    public const string ResourceKey = "UiScaleTransform";

    /// <summary>설정 화면에서 고를 수 있는 배율.</summary>
    public static readonly double[] Steps = { 1.0, 1.1, 1.25, 1.5 };

    public static double Value { get; private set; } = 1.0;

    /// <summary>(이전 배율, 새 배율) — 열린 창이 크기를 다시 맞출 때 쓴다.</summary>
    public static event Action<double, double>? Changed;

    /// <summary>설정 파일 값이 비정상이면 100%.</summary>
    public static double Normalize(double v) => v is >= 0.75 and <= 2.0 ? Math.Round(v, 2) : 1.0;

    public static void Apply(double value)
    {
        double old = Value;
        Value = Normalize(value);
        var t = new ScaleTransform(Value, Value);
        t.Freeze();
        Application.Current.Resources[ResourceKey] = t;
        if (Math.Abs(old - Value) > 0.001) Changed?.Invoke(old, Value);
    }
}
