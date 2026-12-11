using Avalonia.Controls;

namespace CMusic.Modules.Music.Views.Controls;

/// <summary>
/// 歌单墙末格「新建歌单」:点卡展开歌单页的页内编辑表单(命令在歌单页 VM 上,经 ItemsControl 的 DataContext 取)。
/// 原型 .create-playlist:虚线卡边 + coverbg 底的 ＋ 块;不再弹原生 prompt。
/// </summary>
public partial class MusicCreatePlaylistCard : UserControl
{
    public MusicCreatePlaylistCard()
    {
        InitializeComponent();
    }
}
