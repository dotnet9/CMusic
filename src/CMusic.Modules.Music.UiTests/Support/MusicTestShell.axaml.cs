using Avalonia.Controls;

namespace CMusic.Modules.Music.UiTests.Support;

/// <summary>测试用主区(内容顶栏 + 页面区 / 播放页 + 常驻播放条),数据面是 <see cref="MusicUiShell" />。</summary>
public partial class MusicTestShell : UserControl
{
    public MusicTestShell()
    {
        InitializeComponent();
    }
}
