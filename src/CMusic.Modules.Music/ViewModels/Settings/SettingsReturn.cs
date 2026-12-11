namespace CMusic.Modules.Music.ViewModels.Settings;

/// <summary>
/// 「从哪进的设置」备忘(原型 settingsReturn):记进设置前最后待过的模块,返回键回那里;
/// 从设置去了别的页面再回来,以最近一次为准。
/// </summary>
public sealed class SettingsReturn
{
    /// <summary>设置页的模块键(外壳 CurrentModule 的取值)。</summary>
    public const string SettingsModule = "settings";

    /// <summary>没待过别处(一启动就进设置)时的落点:音乐。</summary>
    public const string FallbackModule = "music";

    private string _last = FallbackModule;

    /// <summary>外壳当前模块变了:不是设置就记下它。</summary>
    public void Track(string module)
    {
        if (module != SettingsModule)
        {
            _last = module;
        }
    }

    /// <summary>返回目标:进设置前最后待过的模块。</summary>
    public string Target => _last;
}
