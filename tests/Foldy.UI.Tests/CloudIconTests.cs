using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Foldy.UI.Shell;

namespace Foldy.UI.Tests;

/// <summary>온라인 전용 파일·OneDrive 폴더 아이콘의 구름: 왼쪽 아래에만 그리고 나머지 아이콘은 그대로 둔다.</summary>
public class CloudIconTests
{
    [Fact]
    public void Cloud_covers_only_the_lower_left_of_the_icon() => Sta.Run(() =>
    {
        var icon = new DrawingImage(new GeometryDrawing(Brushes.Red, null, new RectangleGeometry(new Rect(0, 0, 16, 16))));
        var img = IconCache.DrawCloud(icon);
        img.Width.Should().BeApproximately(16, 0.01);
        At(img, 5, 12.5).Should().Be(Color.FromRgb(0x0F, 0x6C, 0xBD));
        At(img, 14, 3).Should().Be(Colors.Red);
        At(img, 14, 13).Should().Be(Colors.Red);
    });

    private static Color At(BitmapSource img, double x, double y)
    {
        var px = new byte[4];
        var scale = img.PixelWidth / 16.0;
        img.CopyPixels(new Int32Rect((int)(x * scale), (int)(y * scale), 1, 1), px, 4, 0);
        return Color.FromRgb(px[2], px[1], px[0]);
    }
}
