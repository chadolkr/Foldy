using Foldy.Presentation.Navigation;

namespace Foldy.Presentation.Shell;

/// <summary>되돌릴 작업의 종류.</summary>
public enum UndoKind
{
    /// <summary>이름 바꾸기: <see cref="UndoStep.Moves"/> 한 쌍 (옛 위치 → 새 위치).</summary>
    Rename,

    /// <summary>새로 생긴 것 (새 폴더, 복사, 복사본): <see cref="UndoStep.Paths"/>를 휴지통으로.</summary>
    Create,

    /// <summary>옮기기: <see cref="UndoStep.Moves"/>를 원래 폴더로 되돌린다.</summary>
    Move,

    /// <summary>휴지통으로 보내기: <see cref="UndoStep.Paths"/>를 휴지통에서 되살린다.</summary>
    Recycle,
}

/// <summary>Foldy에서 한 파일 작업 하나 (Ctrl+Z로 되돌릴 수 있는 것).</summary>
public sealed record UndoStep(UndoKind Kind, string Description, IReadOnlyList<string> Paths, IReadOnlyList<(string From, string To)> Moves, DateTime AtUtc);

/// <summary>
/// Ctrl+Z 되돌리기 기록 (1.25.0, 탐색기와 같음). Foldy에서 한 이름 바꾸기·새 폴더·복사·옮기기·휴지통으로 보내기를
/// 최근 것부터 되돌린다. 완전히 지우기·SFTP는 되살릴 수 없어서 기록하지 않는다. 디스크에는 저장하지 않는다(켜 있는 동안만).
/// 되돌릴 때는 그사이 바뀐 것을 건드리지 않게, 기록한 결과가 아직 그대로인 것만 되돌린다.
/// </summary>
public sealed class UndoHistory
{
    /// <summary>기억하는 작업 수 (오래된 것부터 잊는다).</summary>
    public const int Max = 30;

    private readonly List<UndoStep> _steps = [];
    private readonly object _gate = new();

    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _steps.Count;
            }
        }
    }

    public void Push(UndoStep step)
    {
        if (step.Paths.Count == 0 && step.Moves.Count == 0)
        {
            return;
        }

        lock (_gate)
        {
            _steps.Add(step);
            if (_steps.Count > Max)
            {
                _steps.RemoveAt(0);
            }
        }
    }

    public UndoStep? Pop()
    {
        lock (_gate)
        {
            if (_steps.Count == 0)
            {
                return null;
            }

            var s = _steps[^1];
            _steps.RemoveAt(_steps.Count - 1);
            return s;
        }
    }

    /// <summary>SFTP나 위치를 알 수 없는 것은 기록하지 않는다 (휴지통이 없고 되살릴 수 없다).</summary>
    public static bool IsLocal(string path) => !PathUtil.IsSftp(path) && path.Length > 2 && (path[1] == ':' || path.StartsWith(@"\\", StringComparison.Ordinal));

    /// <summary>
    /// 복사·옮기기를 시작하기 전: 각 원본이 놓일 자리 중 아직 비어 있는 것만 (원본 → 놓일 자리).
    /// 이미 같은 이름이 있던 자리(덮어쓰기·둘 다 두기)는 되돌릴 때 남의 파일을 건드릴 수 있어 넣지 않는다.
    /// </summary>
    public static List<(string From, string To)> PlanTransfer(IReadOnlyList<string> src, string dest, Func<string, bool> exists)
    {
        var plan = new List<(string, string)>();
        if (!IsLocal(dest))
        {
            return plan;
        }

        foreach (var s in src)
        {
            if (!IsLocal(s))
            {
                continue;
            }

            var to = Path.Combine(dest, Path.GetFileName(s.TrimEnd('\\')));
            if (!string.Equals(to.TrimEnd('\\'), s.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase) && !exists(to))
            {
                plan.Add((s, to));
            }
        }

        return plan;
    }

    /// <summary>복사·옮기기가 끝난 뒤: 실제로 된 것만. 복사는 놓인 자리에 있는 것, 옮기기는 원본이 없어지고 놓인 자리에 있는 것.</summary>
    public static List<(string From, string To)> Done(IEnumerable<(string From, string To)> plan, bool move, Func<string, bool> exists) =>
        [.. plan.Where(p => exists(p.To) && (!move || !exists(p.From)))];

    /// <summary>복사본 만들기 전후 폴더 이름 목록으로 새로 생긴 것 (Windows가 이름을 지어서 미리 알 수 없다).</summary>
    public static List<string> NewNames(string folder, IReadOnlySet<string> before, IEnumerable<string> after) =>
        [.. after.Where(n => !before.Contains(n)).Select(n => Path.Combine(folder, n))];

    /// <summary>
    /// 옮긴 것을 되돌릴 계획: 원래 폴더마다 (그 폴더, 지금 있는 것들). 그사이 다른 곳으로 가 버렸거나
    /// 원래 자리에 같은 이름이 새로 생겼으면 뺀다.
    /// </summary>
    public static List<(string Folder, List<string> Items)> PlanMoveBack(IEnumerable<(string From, string To)> moves, Func<string, bool> exists) =>
        [.. moves.Where(m => exists(m.To) && !exists(m.From))
            .GroupBy(m => PathUtil.Parent(m.From) ?? m.From, StringComparer.OrdinalIgnoreCase)
            .Select(g => (g.Key, g.Select(m => m.To).ToList()))];
}
