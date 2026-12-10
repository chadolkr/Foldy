using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace Foldy.UI.Controls;

/// <summary>
/// 끌어 놓는 동안 놓을 곳(폴더 나무의 폴더, 위치 줄의 폴더 이름, 탭)을 강조색 테두리로 보여 준다 (1.24.0).
/// 한 번에 하나만 그린다. 놓거나 밖으로 나가면 <see cref="Hide"/>.
/// </summary>
public static class DropOutline
{
    private static Shown? _current;

    /// <summary>화면 나무에서 한 칸 위 (글자 조각처럼 Visual이 아닌 것은 논리 나무로).</summary>
    public static DependencyObject? Parent(DependencyObject d) =>
        d is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);

    /// <summary>지금 테두리를 그린 요소 (없으면 null).</summary>
    public static FrameworkElement? Target => _current?.Element;

    public static void Show(FrameworkElement? element)
    {
        if (ReferenceEquals(_current?.Element, element))
        {
            return;
        }

        Hide();
        if (element is null || AdornerLayer.GetAdornerLayer(element) is not { } layer)
        {
            return;
        }

        var a = new OutlineAdorner(element);
        layer.Add(a);
        _current = new Shown(element, layer, a);
    }

    public static void Hide()
    {
        if (_current is { } c)
        {
            c.Layer.Remove(c.Adorner);
            _current = null;
        }
    }

    private sealed record Shown(FrameworkElement Element, AdornerLayer Layer, Adorner Adorner);

    private sealed class OutlineAdorner : Adorner
    {
        public OutlineAdorner(UIElement adorned)
            : base(adorned)
        {
            IsHitTestVisible = false; // 끌어 놓기를 가로막지 않게
        }

        protected override void OnRender(DrawingContext dc)
        {
            var brush = (TryFindResourceIn(AdornedElement, "Brush.Accent") as Brush) ?? Brushes.DodgerBlue;
            var r = new Rect(AdornedElement.RenderSize);
            r.Inflate(-1, -1);
            if (r.Width <= 0 || r.Height <= 0)
            {
                return;
            }

            var fill = brush.Clone();
            fill.Opacity = 0.14;
            dc.DrawRoundedRectangle(fill, new Pen(brush, 2), r, 4, 4);
        }

        private static object? TryFindResourceIn(UIElement e, string key) => (e as FrameworkElement)?.TryFindResource(key);
    }
}
