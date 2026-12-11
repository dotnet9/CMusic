using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CMusic.Modules.Music.ViewModels.Settings;

/// <summary>
/// 单键循环选项(原型设置行右侧那颗键):键面显示当前档的名字,点一下切到下一档,末档回头。
/// 自己不存状态——读写都经委托落到真正持有状态的对象上(播放中心 / 外壳),
/// 所以别处改了(播放条的模式键、标题栏的月亮钮),这里 <see cref="Refresh" /> 一下键面就跟上。
/// </summary>
public sealed class CyclingOption<T> : ObservableObject
{
    private readonly IReadOnlyList<T> _values;
    private readonly Func<T, string> _labelOf;
    private readonly Func<T> _get;
    private readonly Action<T> _set;

    /// <param name="values">档位表(点击顺序)。</param>
    /// <param name="labelOf">档位 → 键面文案。</param>
    /// <param name="get">读当前档(状态在持有者那里)。</param>
    /// <param name="set">写当前档。</param>
    public CyclingOption(IReadOnlyList<T> values, Func<T, string> labelOf, Func<T> get, Action<T> set)
    {
        _values = values;
        _labelOf = labelOf;
        _get = get;
        _set = set;
        CycleCommand = new RelayCommand(Cycle);
    }

    /// <summary>当前档。</summary>
    public T Value => _get();

    /// <summary>键面文案:当前档的名字。</summary>
    public string Label => _labelOf(Value);

    public ICommand CycleCommand { get; }

    /// <summary>切到下一档(末档回头)并刷新键面。</summary>
    public void Cycle()
    {
        _set(_values[(IndexOf(Value) + 1) % _values.Count]);
        Refresh();
    }

    /// <summary>状态在别处被改过:重读当前档,刷新键面。</summary>
    public void Refresh()
    {
        OnPropertyChanged(nameof(Value));
        OnPropertyChanged(nameof(Label));
    }

    // 当前值不在档位表里(存量脏数据)按 -1 算:点一下落到首档。
    private int IndexOf(T value)
    {
        for (var i = 0; i < _values.Count; i++)
        {
            if (EqualityComparer<T>.Default.Equals(_values[i], value))
            {
                return i;
            }
        }

        return -1;
    }
}
