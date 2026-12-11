using System.Text.Encodings.Web;
using System.Text.Json;
using CMusic.Infrastructure.Platform;

namespace CMusic.Modules.Music.ViewModels.Player.Playback;

/// <summary>
/// 队列快照存取(退出保存、开库装回不自动播):JSON 落在通用设置的 QueueSnapshot 字段上。
/// 读写失败一律静默——存不上去不影响退出,读不出来就不恢复,绝不扰启动。
/// </summary>
public sealed class QueueSnapshotStore(SettingsStore settings)
{
    private static readonly JsonSerializerOptions Json = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>存队列快照(当前位次一并记);写在已落盘记录上改字段,不清掉别的设置。</summary>
    public void Save(int currentIndex, IEnumerable<NowPlayingItem> items)
    {
        try
        {
            var raw = JsonSerializer.Serialize(new { index = currentIndex, items = items.ToList() }, Json);
            settings.Save(settings.Load() with { QueueSnapshot = raw });
        }
        catch (Exception)
        {
            // 快照失败不影响退出(下次无恢复)。
        }
    }

    /// <summary>读队列快照;没有 / 空队列 / 坏数据返回 null。</summary>
    public QueueSnapshot? Load()
    {
        try
        {
            var raw = settings.Load().QueueSnapshot;
            if (string.IsNullOrWhiteSpace(raw))
            {
                return null;
            }

            using var document = JsonDocument.Parse(raw);
            var index = document.RootElement.GetProperty("index").GetInt32();
            var items = JsonSerializer.Deserialize<List<NowPlayingItem>>(
                document.RootElement.GetProperty("items").GetRawText(), Json);
            return items is null || items.Count == 0 ? null : new QueueSnapshot(index, items);
        }
        catch (Exception)
        {
            return null;
        }
    }
}
