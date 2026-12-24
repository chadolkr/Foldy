using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace Foldy.UI.Controls;

/// <summary>단추 줄이 자리에 맞춰 줄어드는 단계. 뒤로 갈수록 좁다.</summary>
public enum ActionFit
{
    /// <summary>그림 + 단축키 + 글.</summary>
    Full,

    /// <summary>그림 + 글.</summary>
    Labels,

    /// <summary>자주 쓰거나 그림만으로 뜻이 안 보이는 것(<see cref="ActionButton.KeepsLabel"/> 1 이상)은 글, 나머지는 그림.</summary>
    Compact,

    /// <summary>그림만으로는 알 수 없는 것(<see cref="ActionButton.KeepsLabel"/> 2)만 글, 나머지는 그림.</summary>
    Tight,

    /// <summary>모두 그림만.</summary>
    Icons,
}

/// <summary>창 위 단추 줄의 단추 하나: 그림, 단축키, 글. 무엇을 보일지는 <see cref="ActionRow"/>가 정한다.</summary>
public sealed class ActionButton : Button
{
    private readonly TextBlock _icon = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _text = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly Run _key = new();
    private readonly Run _name = new();
    private string _label = "";
    private string _keyText = "";

    public ActionButton()
    {
        _icon.SetResourceReference(TextBlock.FontFamilyProperty, "Font.Icon");
        _icon.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Accent");
        _key.SetResourceReference(TextElement.ForegroundProperty, "Brush.TextSecondary");
        _text.Inlines.Add(_key);
        _text.Inlines.Add(_name);
        Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { _icon, _text } };
        SetResourceReference(StyleProperty, typeof(Button));
        Padding = new Thickness(8, 3, 8, 3);
        Margin = new Thickness(0, 0, 4, 0);
        MinHeight = 32;
        MinWidth = 32;
        Show(ActionFit.Labels);
    }

    public string Glyph { get => _icon.Text; set => _icon.Text = value; }

    /// <summary>글. 화면 낭독기 이름도 된다.</summary>
    public string Label
    {
        get => _label;
        set
        {
            _label = value;
            _name.Text = value;
            AutomationProperties.SetName(this, value);
        }
    }

    /// <summary>자리가 넉넉할 때 글 앞에 보이는 단축키 (예: F7).</summary>
    public string KeyText { get => _keyText; set => _keyText = value; }

    /// <summary>좁을 때 글을 얼마나 오래 남기나: 0 먼저 그림만, 1 조금 더, 2 끝까지.</summary>
    public int KeepsLabel { get; set; }

    /// <summary>복사·이동이 어느 쪽 창으로 가는지 (-1 왼쪽, 1 오른쪽, 0 없음).</summary>
    public int Direction
    {
        set => _name.Text = value switch { < 0 => "← " + _label, > 0 => _label + " →", _ => _label };
    }

    /// <summary>지금 글이 보이나 (시험용).</summary>
    public bool LabelShown => _text.Visibility == Visibility.Visible;

    internal void Show(ActionFit fit)
    {
        var label = fit switch
        {
            ActionFit.Full or ActionFit.Labels => true,
            ActionFit.Compact => KeepsLabel >= 1,
            ActionFit.Tight => KeepsLabel >= 2,
            _ => false,
        };
        var icon = !label || fit <= ActionFit.Labels;
        _key.Text = fit == ActionFit.Full && _keyText.Length > 0 ? _keyText + " " : "";
        _text.Visibility = label ? Visibility.Visible : Visibility.Collapsed;
        _icon.Visibility = icon ? Visibility.Visible : Visibility.Collapsed;
        _icon.Margin = new Thickness(0, 0, icon && label ? 6 : 0, 0);

        // 안쪽만 바뀌면 WPF는 바깥 단추를 다시 재지 않는다. 줄이 바로 다시 잴 수 있게 단추까지 거슬러 올라가며 알린다
        for (DependencyObject? e = _text; e is UIElement u; e = VisualTreeHelper.GetParent(e))
        {
            u.InvalidateMeasure();
            if (ReferenceEquals(e, this))
            {
                return;
            }
        }

        InvalidateMeasure();
    }
}

/// <summary>
/// 창 하나의 단추 줄 (1.30.0). 넉넉하면 그림·단축키·글을 모두 보이고, 좁아질수록 단축키, 그림, 덜 중요한 글 순서로 줄여
/// 글이 잘리거나 단추가 창 밖으로 밀리지 않게 한다. 두 창을 나란히 보면 노트북에서 창 하나는 550 남짓이다.
/// </summary>
public sealed class ActionRow : Panel
{
    /// <summary>지금 단계.</summary>
    public ActionFit Fit { get; private set; } = ActionFit.Labels;

    protected override Size MeasureOverride(Size availableSize)
    {
        var size = default(Size);
        for (var fit = ActionFit.Full; fit <= ActionFit.Icons; fit++)
        {
            size = MeasureAt(fit, availableSize.Height);
            Fit = fit;
            if (size.Width <= availableSize.Width)
            {
                break;
            }
        }

        return new Size(Math.Min(size.Width, availableSize.Width), size.Height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var x = 0.0;
        foreach (UIElement c in InternalChildren)
        {
            c.Arrange(new Rect(x, 0, c.DesiredSize.Width, finalSize.Height));
            x += c.DesiredSize.Width;
        }

        return finalSize;
    }

    private Size MeasureAt(ActionFit fit, double height)
    {
        double w = 0, h = 0;
        foreach (UIElement c in InternalChildren)
        {
            (c as ActionButton)?.Show(fit);
            c.Measure(new Size(double.PositiveInfinity, height));
            w += c.DesiredSize.Width;
            h = Math.Max(h, c.DesiredSize.Height);
        }

        return new Size(w, h);
    }
}
