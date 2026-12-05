using System.Collections;
using System.Windows.Input;

namespace Foldy.UI.Controls;

/// <summary>
/// 빈 곳에서 끌어 그리는 사각형(러버밴드)으로 여러 줄 고르기의 계산 부분 (화면과 떼어 시험한다).
/// 좌표는 목록 내용 기준(머리글 아래 첫 줄 위가 0, 스크롤과 상관없음)이라 끄는 동안 굴러가도 시작점이 그대로다.
/// </summary>
public static class BandSelect
{
    /// <summary>사각형 위·아래(내용 좌표)에 걸친 줄 범위. 걸친 줄이 없으면 (0, -1).</summary>
    public static (int First, int Last) RowsIn(double top, double bottom, double rowHeight, int count)
    {
        if (count <= 0 || rowHeight <= 0)
        {
            return (0, -1);
        }

        if (bottom < top)
        {
            (top, bottom) = (bottom, top);
        }

        if (bottom < 0 || top >= count * rowHeight)
        {
            return (0, -1);
        }

        var first = Math.Max(0, (int)Math.Floor(top / rowHeight));
        var last = Math.Min(count - 1, (int)Math.Floor(bottom / rowHeight));
        return (first, last);
    }

    /// <summary>
    /// 끌기 전 선택(<paramref name="before"/>)에 사각형 안 줄을 더해 <paramref name="target"/>을 만든다.
    /// 꾸밈 키 없음: 사각형 안만. Shift: 원래 선택 + 사각형. Ctrl: 사각형 안은 원래와 반대로 (탐색기와 같음).
    /// </summary>
    public static void Apply(BitArray target, BitArray before, int first, int last, ModifierKeys mods)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(before);
        var keep = (mods & (ModifierKeys.Control | ModifierKeys.Shift)) != 0;
        var n = Math.Min(target.Length, before.Length);
        for (var k = 0; k < target.Length; k++)
        {
            target[k] = keep && k < n && before[k];
        }

        var toggle = (mods & ModifierKeys.Control) != 0;
        for (var k = Math.Max(0, first); k <= last && k < target.Length; k++)
        {
            target[k] = !toggle || !(k < n && before[k]);
        }
    }
}
