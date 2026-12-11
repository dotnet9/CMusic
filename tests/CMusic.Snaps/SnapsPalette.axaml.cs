using Avalonia.Markup.Xaml;
using Avalonia.Controls;

namespace CMusic.Snaps;

/// <summary>快照宿主品牌字典(转接共享 CMusicPalette;见 SnapsPalette.axaml)。</summary>
public partial class SnapsPalette : ResourceDictionary
{
    public SnapsPalette()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
