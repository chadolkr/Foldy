using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;

namespace Foldy.Presentation.Git;

/// <summary>
/// 내용을 한 번에 바꾸는 ObservableCollection. Clear 뒤 Add 를 N 번 하면 화면이 N 번 다시 배치되지만,
/// <see cref="ReplaceAll"/> 은 Reset 알림 한 번만 보낸다 (변경 파일 수천 개 저장소에서 Git 화면이 멈추지 않게).
/// 스레드 소유권: UI 스레드 전용.
/// </summary>
public sealed class BulkObservableCollection<T> : ObservableCollection<T>
{
    public void ReplaceAll(IEnumerable<T> items)
    {
        CheckReentrancy();
        Items.Clear();
        foreach (var i in items) Items.Add(i);
        OnPropertyChanged(new PropertyChangedEventArgs(nameof(Count)));
        OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
        OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
    }
}
