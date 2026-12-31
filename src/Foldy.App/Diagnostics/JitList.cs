using System.Diagnostics.Tracing;
using System.IO;

namespace Foldy.App.Diagnostics;

// 임시: 무엇을 JIT하는지 본다 (병합 전에 지움)
internal sealed class JitList : EventListener
{
    private static JitList? s_on;
    private readonly System.Collections.Concurrent.ConcurrentQueue<string> _q = new();

    public static void Start()
    {
        if (Environment.GetEnvironmentVariable("FOLDY_JIT_LIST") == "1") s_on = new JitList();
    }

    protected override void OnEventSourceCreated(EventSource eventSource)
    {
        if (eventSource.Name == "Microsoft-Windows-DotNETRuntime") EnableEvents(eventSource, EventLevel.Verbose, (EventKeywords)0x10);
    }

    protected override void OnEventWritten(EventWrittenEventArgs e)
    {
        if (e.EventName?.StartsWith("MethodLoadVerbose", StringComparison.Ordinal) == true && e.Payload is { } p)
        {
            _q?.Enqueue($"{p[5]}\t{p[6]}::{p[7]}\t{p[8]}");
        }
    }

    public static void Write(string path)
    {
        if (s_on is not null) File.WriteAllLines(path, s_on._q);
    }
}
