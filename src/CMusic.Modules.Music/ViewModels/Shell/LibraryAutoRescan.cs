using System.ComponentModel;
using System.Diagnostics;
using CMusic.Infrastructure.Platform;

namespace CMusic.Modules.Music.ViewModels.Shell;

/// <summary>
/// 曲库目录监听:目录里增删改文件、静止 <see cref="SettleDelay" /> 之后静默重扫一遍;
/// 重扫进行中又变化直接跳过(手动重扫结束时自然再触发);路径不可监听(网络盘等)就退回手动重扫,不打扰。
/// </summary>
public sealed class LibraryAutoRescan : IDisposable
{
    /// <summary>变化静止多久才算稳(监听器自身还有 1.5s 去抖)。</summary>
    public static readonly TimeSpan SettleDelay = TimeSpan.FromMilliseconds(300);

    private readonly Func<bool> _canRescan;
    private readonly Func<Task<bool>> _rescanAsync;
    private readonly Action _changed;
    private FileSystemWatcherAdapter? _watcher;
    private int _rescanning;

    /// <param name="canRescan">现在能不能重扫(库已开且不忙)。</param>
    /// <param name="rescanAsync">重扫一遍,返回曲目数有没有变化。</param>
    /// <param name="changed">曲目数变了之后(补一句状态行)。</param>
    public LibraryAutoRescan(Func<bool> canRescan, Func<Task<bool>> rescanAsync, Action changed)
    {
        _canRescan = canRescan;
        _rescanAsync = rescanAsync;
        _changed = changed;
    }

    /// <summary>监听已挂上(不可监听的路径为 false)。</summary>
    public bool IsWatching => _watcher is not null;

    public void Start(string musicRoot)
    {
        Stop();
        try
        {
            var watcher = new FileSystemWatcherAdapter();
            watcher.Changed += OnChanged;
            watcher.Watch(musicRoot, recursive: true);
            _watcher = watcher;
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or Win32Exception)
        {
            // 监听是锦上添花:监听不了就退回手动重扫。
            _watcher = null;
            Trace.WriteLine($"[CMusic] 曲库监听不可用:{ex.Message}");
        }
    }

    public void Stop()
    {
        if (_watcher is not { } watcher)
        {
            return;
        }

        watcher.Changed -= OnChanged;
        watcher.Dispose();
        _watcher = null;
    }

    public void Dispose() => Stop();

    private void OnChanged(object? sender, string path) => _ = RescanWhenIdleAsync();

    /// <summary>监听触发的静默重扫:忙中跳过,闲时才动。</summary>
    private async Task RescanWhenIdleAsync()
    {
        if (!_canRescan() || Interlocked.Exchange(ref _rescanning, 1) == 1)
        {
            return;
        }

        try
        {
            await Task.Delay(SettleDelay);
            if (_canRescan() && await _rescanAsync())
            {
                _changed();
            }
        }
        finally
        {
            Interlocked.Exchange(ref _rescanning, 0);
        }
    }
}
