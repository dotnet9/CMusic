namespace CMusic.Modules.Music.ViewModels.Rows.Menu;

/// <summary>菜单里分组之间的一条分隔线。</summary>
public sealed record TrackMenuSeparator : TrackMenuEntry
{
    private TrackMenuSeparator()
    {
    }

    public static TrackMenuSeparator Instance { get; } = new();
}
