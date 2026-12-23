using System.Windows;
using System.Windows.Controls;

namespace Foldy.UI.Controls;

/// <summary>
/// 단추를 한 줄로 채운다. 넉넉하면 모두 같은 너비, 모자라면 글이 긴 단추에 더 준다.
/// UniformGrid는 좁은 화면에서 자리가 남는 단추가 있어도 긴 글이 잘린다 (기능키 줄에 [폴더 정리]를 넣으며, 2026-12-23).
/// </summary>
public sealed class FairRow : Panel
{
    private double[] _desired = [];

    /// <summary>필요한 너비(<paramref name="desired"/>)로 <paramref name="available"/>을 나눈다. 합은 늘 available과 같다.</summary>
    public static double[] Widths(IReadOnlyList<double> desired, double available)
    {
        ArgumentNullException.ThrowIfNull(desired);
        if (desired.Count == 0)
        {
            return [];
        }

        var even = Math.Max(0, available) / desired.Count;
        if (desired.All(d => d <= even))
        {
            return [.. desired.Select(_ => even)];
        }

        var sum = desired.Sum();
        return sum <= available
            ? [.. desired.Select(d => d + ((available - sum) / desired.Count))]
            : [.. desired.Select(d => d * Math.Max(0, available) / sum)];
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var children = Shown();
        foreach (var c in children)
        {
            c.Measure(new Size(double.PositiveInfinity, availableSize.Height));
        }

        _desired = [.. children.Select(c => c.DesiredSize.Width)];
        if (double.IsInfinity(availableSize.Width))
        {
            return new Size(_desired.Sum(), children.Select(c => c.DesiredSize.Height).DefaultIfEmpty(0).Max());
        }

        var widths = Widths(_desired, availableSize.Width);
        for (var i = 0; i < children.Count; i++)
        {
            children[i].Measure(new Size(widths[i], availableSize.Height));
        }

        return new Size(Math.Min(_desired.Sum(), availableSize.Width), children.Select(c => c.DesiredSize.Height).DefaultIfEmpty(0).Max());
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var children = Shown();
        var widths = Widths(_desired, finalSize.Width);
        var x = 0.0;
        for (var i = 0; i < children.Count && i < widths.Length; i++)
        {
            children[i].Arrange(new Rect(x, 0, widths[i], finalSize.Height));
            x += widths[i];
        }

        return finalSize;
    }

    private List<UIElement> Shown() => [.. InternalChildren.Cast<UIElement>().Where(c => c.Visibility != Visibility.Collapsed)];
}
