using System.Diagnostics.CodeAnalysis;

namespace CMusic.Modules.Music.Domain.Sources;

/// <summary>
/// 源地址(值对象):用户为一条音乐源填的那一行地址,判过合法性才建得出来。
/// 在线源只认绝对的 http / https;本地清单另可放宽到 file(见 <see cref="TryParse" />)。
/// 名称留空时的缺省源名 = 主机名(file 地址取文件名)。
/// </summary>
public sealed record MusicSourceAddress
{
    private MusicSourceAddress(string text, Uri uri)
    {
        Text = text;
        Uri = uri;
    }

    /// <summary>用户填的地址(已去首尾空白;入库与查重都用这个原文)。</summary>
    public string Text { get; }

    /// <summary>解析出的绝对地址。</summary>
    public Uri Uri { get; }

    /// <summary>名称留空时的缺省源名:主机名;file 地址取不带扩展名的文件名。</summary>
    public string DefaultName => Uri.Scheme == Uri.UriSchemeFile
        ? Path.GetFileNameWithoutExtension(Uri.LocalPath)
        : Uri.Host;

    /// <summary>一个字都没填(与「填了但不合法」是两种提示)。</summary>
    public static bool IsBlank([NotNullWhen(false)] string? text) => string.IsNullOrWhiteSpace(text);

    /// <summary>解析并判合法性:绝对的 http / https(可选放宽 file);不合法返回 false。</summary>
    public static bool TryParse(
        string? text,
        bool allowLocalFile,
        [NotNullWhen(true)] out MusicSourceAddress? address)
    {
        address = null;
        var trimmed = text?.Trim() ?? string.Empty;
        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri))
        {
            return false;
        }

        var accepted = uri.Scheme is "http" or "https"
            || (allowLocalFile && uri.Scheme == Uri.UriSchemeFile);
        if (!accepted)
        {
            return false;
        }

        address = new MusicSourceAddress(trimmed, uri);
        return true;
    }
}
