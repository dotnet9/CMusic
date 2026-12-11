using System.Globalization;
using Avalonia;
using Avalonia.Data.Converters;
using MusicLang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.Views.Converters;

/// <summary>
/// 审批卡的审批档小字:each / highrisk / auto → 「写操作 · 审批档:每次询问 / 高危询问 / 自动」。
/// 档位名与设置页「审批档」键用的是同一个词。
/// </summary>
public sealed class AiApprovalModeLineConverter : IValueConverter
{
    public static readonly AiApprovalModeLineConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value as string switch
    {
        "each" => Tr.F(MusicLang.Ai.ApprovalModeLine, Tr.R(MusicLang.Settings.AiApprovalAskAlways)),
        "highrisk" => Tr.F(MusicLang.Ai.ApprovalModeLine, Tr.R(MusicLang.Settings.AiApprovalAskHighRisk)),
        "auto" => Tr.F(MusicLang.Ai.ApprovalModeLine, Tr.R(MusicLang.Settings.AiApprovalAuto)),
        _ => AvaloniaProperty.UnsetValue,
    };

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
