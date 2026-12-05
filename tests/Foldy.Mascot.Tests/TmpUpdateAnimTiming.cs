using System.Diagnostics;
using System.IO;
using System.Windows.Media.Imaging;
using Foldy.Presentation.Mascot;
using Foldy.UI.Mascot;

namespace Foldy.Mascot.Tests;

public class TmpUpdateAnimTiming
{
    [Fact]
    public void Time_update_frames() => Sta.Run(() =>
    {
        var dir = Path.Combine(Path.GetTempPath(), "tmp-anim");
        Directory.CreateDirectory(dir);
        var painter = new MascotPainter(MascotPalette.Default);
        var loop = PlayPlan.Create(4, PlaySet.All).TotalDuration;
        var frame = new MascotFrame(MascotScene.Dribble, 1, MascotBubble.None, TossOutcome.None, -1, MascotPhase.None, false, 4, MascotFinish.Dunk);
        var n = (int)Math.Round(loop * 10);
        var sw = Stopwatch.StartNew();
        long render = 0;
        for (var i = 0; i < n; i++)
        {
            var t = loop * i / n;
            var r = Stopwatch.StartNew();
            var bmp = MascotBitmap.RenderVector(painter, 300, frame, Math.Clamp(t / loop, 0, 1), t, 1.5);
            render += r.ElapsedMilliseconds;
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bmp));
            using var fs = File.Create(Path.Combine(dir, $"work_{i:000}.png"));
            enc.Save(fs);
        }

        File.WriteAllText(Path.Combine(Path.GetTempPath(), "anim-timing.txt"), $"loop {loop:n1}s frames {n} total {sw.ElapsedMilliseconds} ms render {render} ms bytes {Directory.GetFiles(dir).Sum(f => new FileInfo(f).Length)}");
    });
}
