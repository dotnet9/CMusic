using System.Reflection;

namespace CMusic.Modules.Music.ViewModels.Settings;

/// <summary>产品版本号(设置页「关于」用)。</summary>
public static class AppVersion
{
    /// <summary>
    /// 程序集的版本:信息版本去掉「+」后面的源码提交号(如 0.0.1);没有信息版本退回程序集版本(三段)。
    /// </summary>
    public static string Of(Assembly assembly)
    {
        var informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(informational))
        {
            var version = informational.Split('+')[0].Trim();
            if (version.Length > 0)
            {
                return version;
            }
        }

        return assembly.GetName().Version?.ToString(3) ?? string.Empty;
    }
}
