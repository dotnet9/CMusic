using CMusic.Modules.Music.ViewModels.Player;
using Xunit;
using Lang = CMusic.Modules.Music.Localization.Language;

namespace CMusic.Modules.Music.Tests.ViewModels.Player;

/// <summary>播放队列行(原型 .queue-item)的展示逻辑:类型徽标紧跟序号、当前曲的行尾文案、移除交回宿主。</summary>
public sealed class QueueRowViewModelTests
{
    [Theory]
    [InlineData(NowPlayingKinds.Local, "♪", Lang.Player.KindLocal)]
    [InlineData(NowPlayingKinds.Online, "☁", Lang.Player.KindOnline)]
    [InlineData(NowPlayingKinds.Station, "◉", Lang.Player.KindStation)]
    public void KindGlyph_FollowsThePrototype_AndCarriesItsOwnTooltip(string kind, string glyph, string labelKey)
    {
        var row = new QueueRowViewModel(new NowPlayingItem("歌", Kind: kind), static _ => { }, static (_, _) => { });

        Assert.Equal(glyph, row.KindGlyph);
        Assert.Equal(labelKey, row.KindLabel); // 测试态返回键名:文案走资源(本地 / 在线 / 电台)
        Assert.Equal(Lang.Player.NowPlayingLabel, row.CurrentLabel);
    }

    [Fact]
    public void Remove_HandsTheRowBackToItsHost()
    {
        QueueRowViewModel? removed = null;
        var row = new QueueRowViewModel(new NowPlayingItem("歌"), r => removed = r, static (_, _) => { });

        row.RemoveCommand.Execute(null);

        Assert.Same(row, removed);
    }
}
