namespace CMusic.Modules.Music.Domain.Sources;

/// <summary>曲库源记忆(领域端口):记住上次检索成功的曲库源,下次默认用它(首装回落目录默认)。</summary>
public interface ICatalogSourceMemory
{
    /// <summary>上次成功的曲库源 Id;从未成功过返回 null。</summary>
    string? Last();

    /// <summary>记下这次成功的曲库源。</summary>
    void Remember(string sourceId);
}
