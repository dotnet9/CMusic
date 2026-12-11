using System.Windows.Input;

namespace CMusic.Modules.Music.ViewModels.Rows.Menu;

/// <summary>菜单里能点的一项:文字 + 命令。</summary>
/// <param name="Prompt">点了要先问一句(如「＋ 新歌单」要名字):问到的文字当命令参数。</param>
public sealed record TrackMenuAction(string Header, ICommand? Command, object? Parameter = null, TrackMenuPrompt? Prompt = null)
    : TrackMenuEntry
{
    /// <summary>菜单行直接绑的命令:要问一句的项不直接执行,由视图问完再执行 <see cref="Command" />。</summary>
    public ICommand? DirectCommand => Prompt is null ? Command : null;
}
