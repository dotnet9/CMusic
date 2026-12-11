using CMusic.Modules.Music.ViewModels.Pages;

namespace CMusic.Modules.Music.ViewModels.Contracts;

/// <summary>
/// 页面装载策略(策略模式):每个页面子 VM 认领自己的分类键并负责装载数据。
/// 门面只按当前分类逐个询问,不知道任何一页怎么装。
/// </summary>
public interface IMusicPage
{
    /// <summary>这一页是否由本策略负责(参数是分类稳定键,见 MusicPageState)。</summary>
    bool Matches(string category);

    /// <summary>装载数据(同步返回;需要联网的自己后台拉取)。category 是触发装载的分类键(多 Tab 的页面据此分装)。</summary>
    void Load(string category);
}
