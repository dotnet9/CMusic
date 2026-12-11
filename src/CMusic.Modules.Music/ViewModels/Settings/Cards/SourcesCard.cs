using System.Collections.Specialized;
using System.ComponentModel;
using CMusic.Modules.Music.ViewModels.Radio;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CMusic.Modules.Music.ViewModels.Settings.Cards;

/// <summary>
/// 「在线音源」卡(M171,恢复 M159b 随卡删除的入口):源清单与添加表单的编排,自己不存数据——
/// 清单是模块共享的 <see cref="MusicSourceListViewModel" />(电台页「我的电台源」同一实例,源行「×」
/// 的确认与状态探测都在那一层);进设置页 Refresh 现取现刷,换库后自然跟随新清单。
/// </summary>
public sealed partial class SourcesCard : ObservableObject
{
    private readonly Func<MusicSourceListViewModel?> _sources;
    private ObservableCollectionChangedSpy? _rowsSpy;

    public SourcesCard(Func<MusicSourceListViewModel?> sources)
    {
        _sources = sources;
        Refresh();
    }

    /// <summary>当前源清单(开库前的空档为 null,卡面显示引导行)。</summary>
    public MusicSourceListViewModel? List { get; private set; }

    /// <summary>添加表单(随清单重建;无清单即无表单)。</summary>
    public SourceAddForm? Form { get; private set; }

    /// <summary>进设置页(或语言切换)刷新:现取模块清单并重建源行。</summary>
    public void Refresh()
    {
        _rowsSpy?.Detach();
        List = _sources();
        Form = List is null ? null : new SourceAddForm(List);
        List?.ReloadRows();
        if (List is { } list)
        {
            _rowsSpy = new ObservableCollectionChangedSpy(list.Rows, () => OnPropertyChanged(nameof(HasSources)));
            _rowsSpy.Attach();
        }

        OnPropertyChanged(nameof(List));
        OnPropertyChanged(nameof(Form));
        OnPropertyChanged(nameof(HasSources));
    }

    /// <summary>是否已有源行(决定列表与引导行的显隐;行增删经 <see cref="INotifyPropertyChanged" /> 通知)。</summary>
    public bool HasSources => List is { Rows.Count: > 0 };

    /// <summary>换库重建模块后旧清单整批丢弃:掐断对旧行集合的订阅。</summary>
    public void Dispose() => _rowsSpy?.Detach();

    /// <summary>行集合变化的转接器:集合重建(ReloadRows 清空再填)与增删都推一次 HasSources。</summary>
    private sealed class ObservableCollectionChangedSpy(
        System.Collections.ObjectModel.ObservableCollection<MusicSourceRowViewModel> rows,
        Action onChanged) : IDisposable
    {
        public void Detach() => rows.CollectionChanged -= OnChanged;

        private void OnChanged(object? sender, NotifyCollectionChangedEventArgs e) => onChanged();

        public void Dispose() => Detach();

        public void Attach() => rows.CollectionChanged += OnChanged;
    }
}

