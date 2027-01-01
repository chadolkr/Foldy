using System.Runtime.CompilerServices;
using Foldy.App.Diagnostics;

namespace Foldy.App;

/// <summary>
/// 프로그램이 시작하는 곳. 업데이트 중에 켜져 Foldy의 dll이 섞였으면 <see cref="App"/>을 만들기도 전에 실패할 수 있어, 그 바깥에서 잡는다 (#209).
/// </summary>
internal static class EntryPoint
{
    [STAThread]
    public static void Main(string[] args)
    {
        try
        {
            Run();
        }
        catch (Exception ex) when (MixedInstall.IsCause(ex))
        {
            EndMixed(args);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)] // App을 못 읽는 오류가 위의 try 안에서 나게
    private static void Run() => App.Main();

    /// <summary>사람이 연 실행이면 안내하고, 프로세스를 끝낸다. 창 없이 남으면 새 파일로 바꾸는 것을 막는다.</summary>
    public static void EndMixed(IEnumerable<string> args)
    {
        if (MixedInstall.ShouldTell(args))
        {
            MixedInstallNotice.Show();
        }

        Environment.Exit(3); // App.OnExit도 섞인 dll을 부를 수 있어 거치지 않는다
    }
}
