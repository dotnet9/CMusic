using CMusic.Infrastructure.Music;

namespace CMusic.Modules.Music.ViewModels.Pages;

/// <summary>歌单详情装载结果(头图卡信息 + 曲目)。</summary>
public sealed record PlaylistDetail(
    string Name, int TrackCount, string? CoverPath, IReadOnlyList<MusicTrack> Tracks);
