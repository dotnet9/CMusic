namespace CMusic.Modules.Music.ViewModels.Player.Playback;

/// <summary>播放队列的一次存档:上次听到哪一条(位次)和当时的整列条目。</summary>
public sealed record QueueSnapshot(int Index, IReadOnlyList<NowPlayingItem> Items);
