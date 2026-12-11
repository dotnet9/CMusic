using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace CMusic.Modules.Music.Views.Settings.Cards;

/// <summary>设置页「外观」卡(原型定稿):主题 / 语言两行单选,即点即效。</summary>
public partial class AppearanceCardView : UserControl
{
    public AppearanceCardView()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
