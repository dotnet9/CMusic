using System.Globalization;
using Avalonia;
using Avalonia.Data.Converters;
using CMusic.Modules.Music.ViewModels.Rows.Menu;
using TKCode.Arc;

namespace CMusic.Modules.Music.Views.Controls.Menu;

/// <summary>
/// 行菜单条目 → Arc 菜单行:动作 → <see cref="MenuEntry" />,分组小标题 → <see cref="MenuEntryLabel" />,分隔线 → <see cref="MenuEntrySeparator" />。
/// Arc 菜单面对「现成的菜单行」原样使用(数据项只会变成没有命令的行头),所以在这里把行 VM 的菜单模型投影成菜单行控件;
/// 条目是不变的记录,值直接落在行上(不走绑定)。
/// 要「先问一句」的动作不绑命令,由行视图在 <see cref="MenuSurface.ItemClicked" /> 里先弹输入框。
/// </summary>
public sealed class TrackMenuRowsConverter : IValueConverter
{
    public static TrackMenuRowsConverter Instance { get; } = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is IReadOnlyList<TrackMenuEntry> entries ? Rows(entries) : AvaloniaProperty.UnsetValue;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();

    private static List<object> Rows(IEnumerable<TrackMenuEntry> entries) =>
        entries.Select<TrackMenuEntry, object>(entry => entry switch
        {
            TrackMenuAction action => new MenuEntry
            {
                DataContext = action, // 点的时候视图据此找回是哪一项
                Header = action.Header,
                Command = action.DirectCommand,
                CommandParameter = action.Parameter,
            },
            TrackMenuHeading heading => new MenuEntryLabel { Text = heading.Header },
            TrackMenuSeparator => new MenuEntrySeparator(),
            _ => throw new InvalidOperationException($"不认识的菜单条目:{entry.GetType().Name}"),
        }).ToList();
}
