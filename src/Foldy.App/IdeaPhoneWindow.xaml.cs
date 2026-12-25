using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Foldy.Core.Localization;
using Foldy.Reporting;

namespace Foldy.App;

/// <summary>인터넷이 없는 PC에서 쓴 의견을 휴대폰 메일로 옮기는 QR (사용자 2026-12-25). 이 PC는 아무것도 보내지 않는다.</summary>
public partial class IdeaPhoneWindow : Window
{
    public IdeaPhoneWindow(string email, string text, string appVersion)
    {
        InitializeComponent();
        App.ApplyScale(this);
        var (uri, hasText) = IdeaMail.Compose(email, text, appVersion);
        Code.Source = Draw(IdeaMail.Modules(uri));
        Note.Text = Loc.F(hasText || string.IsNullOrWhiteSpace(text) ? "idea.phone.note" : "idea.phone.long", email);
    }

    private void OnClose(object sender, RoutedEventArgs e) => Close();

    private static BitmapSource Draw(bool[][] rows)
    {
        const int Cell = 8; // 화면 배율이 달라도 칸 크기가 고르게 보이도록 크게 그린다
        var side = rows.Length * Cell;
        var pixels = new byte[side * side];
        for (var y = 0; y < side; y++)
        {
            for (var x = 0; x < side; x++)
            {
                pixels[(y * side) + x] = rows[y / Cell][x / Cell] ? (byte)0 : (byte)255;
            }
        }

        var bmp = BitmapSource.Create(side, side, 96, 96, PixelFormats.Gray8, null, pixels, side);
        bmp.Freeze();
        return bmp;
    }
}
