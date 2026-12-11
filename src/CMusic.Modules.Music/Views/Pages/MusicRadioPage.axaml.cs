using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.VisualTree;
using ArcButton = TKCode.Arc.Button;
using Avalonia.Interactivity;
using CMusic.Modules.Music.Views.Controls;

namespace CMusic.Modules.Music.Views.Pages;

/// <summary>MusicRadioPage:数据与命令都在页面 VM 上;这里管档位版面(窄档过滤条收单列,原型 .radio-toolbar 折行)。</summary>
public partial class MusicRadioPage : UserControl
{
    /// <summary>宽档:输入框 *,搜索键 Auto 同行;窄档:单列,搜索键垫底(按钮居右宽度自适应)。</summary>
    private const string WideFilterColumns = "*,Auto";

    private const string NarrowFilterColumns = "*";

    static MusicRadioPage()
    {
        MusicTiers.IsNarrowProperty.Changed.AddClassHandler<MusicRadioPage>((page, _) => page.ApplyTier());
    }

    public MusicRadioPage()
    {
        InitializeComponent();
        ApplyTier();
    }

    /// <summary>窄档:过滤条收单列,搜索键换行垫底;宽档恢复同行。</summary>
    private void ApplyTier()
    {
        // XAML 填充中途 FilterBar 可能还没赋值:空则等构造尾的再一次调用
        if (FilterBar is null)
        {
            return;
        }

        var narrow = GetValue(MusicTiers.IsNarrowProperty);
        FilterBar.ColumnDefinitions = new ColumnDefinitions(narrow ? NarrowFilterColumns : WideFilterColumns);
        // 原型 ≤950:.radio-grid 单列(面板在 ItemsPanelTemplate 里,从可视树找)
        var stationPanel = StationList.GetVisualDescendants().OfType<UniformGrid>().FirstOrDefault();
        if (stationPanel is { })
        {
            stationPanel.Columns = narrow ? 1 : 2;
        }
        FilterBar.RowDefinitions = new RowDefinitions(narrow ? "Auto,Auto" : "Auto");
        var search = FilterBar.Children.OfType<ArcButton>().FirstOrDefault(b => b.Classes.Contains("primarybtn"));
        if (search is { } button)
        {
            // 宽档回到第 1 列(Auto,搜索键只占自身宽);窄档单列垫底——此前无条件第 0 列 + Stretch,
            // 宽档下按钮整条盖住输入框(M172 实机定位的回归,M167-2 引入)。
            Grid.SetColumn(button, narrow ? 0 : 1);
            Grid.SetRow(button, narrow ? 1 : 0);
            button.HorizontalAlignment = narrow ? Avalonia.Layout.HorizontalAlignment.Left : Avalonia.Layout.HorizontalAlignment.Stretch;
        }
    }
}
