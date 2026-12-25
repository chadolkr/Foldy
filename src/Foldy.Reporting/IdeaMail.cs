using System.Text;
using QRCoder;

namespace Foldy.Reporting;

/// <summary>
/// 인터넷이 없는 PC의 의견을 휴대폰 메일로 옮기는 QR (사용자 2026-12-25 "인터넷이 안되는 오프라인 pc들이 요즘 많아지고 있어").
/// QR에는 mailto 주소가 들어 있어 휴대폰 카메라로 비추면 받는 주소와 글이 채워진 메일 화면이 열린다. PC는 아무것도 보내지 않는다.
/// </summary>
public static class IdeaMail
{
    /// <summary>QR 25형(117칸)에 오류 보정 L로 담기는 바이트. 더 촘촘하면 화면을 휴대폰으로 읽기 어렵다.</summary>
    public const int MaxBytes = 1273;

    /// <summary>메일 주소. 글이 길어 QR에 담기지 않으면 글을 빼고 받는 주소와 제목만 넣는다.</summary>
    public static (string Uri, bool HasText) Compose(string email, string text, string appVersion)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        ArgumentNullException.ThrowIfNull(text);
        var head = $"mailto:{email}?subject={Uri.EscapeDataString("Foldy " + appVersion)}";
        var body = text.Trim().ReplaceLineEndings("\r\n"); // mailto의 줄바꿈은 %0D%0A (RFC 6068)
        if (body.Length == 0)
        {
            return (head, false);
        }

        var full = head + "&body=" + Uri.EscapeDataString(body);
        return Encoding.UTF8.GetByteCount(full) <= MaxBytes ? (full, true) : (head, false);
    }

    /// <summary>QR의 칸. true가 검은 칸이고, 읽는 데 필요한 흰 여백(4칸)이 둘레에 들어 있다.</summary>
    public static bool[][] Modules(string uri)
    {
        using var data = QRCodeGenerator.GenerateQrCode(uri, QRCodeGenerator.ECCLevel.L);
        return [.. data.ModuleMatrix.Select(row => row.Cast<bool>().ToArray())];
    }
}
