
using CMusic.Infrastructure.Music;

namespace CMusic.Modules.Music.Domain.Radio;

/// <summary>源可达性探测(端口):这个源现在连得上吗。</summary>
public interface IMusicSourceStatusProbe
{
    Task<bool> IsReachableAsync(MusicSource source, CancellationToken cancellationToken = default);
}
