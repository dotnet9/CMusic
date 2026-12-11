using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.Domain.Search;

namespace CMusic.Modules.Music.Application.Search;

/// <summary>一个搜歌源的应答:Songs 为 null 表示这个源失败 / 超时了,Error 是原因。</summary>
public sealed record SourceAnswer(MusicSource Source, IReadOnlyList<OnlineSong>? Songs, string Error);
