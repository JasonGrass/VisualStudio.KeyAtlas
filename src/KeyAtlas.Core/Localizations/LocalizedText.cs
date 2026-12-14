using dotnetCampus.Localizations;

namespace KeyAtlas.Core;

/// <summary>文案语言独立于 VS 的命令名称和作用范围标识，切换时无需重写快捷键。</summary>
[LocalizedConfiguration(Default = "en", Current = "en", SupportsNotification = false, EnsureKeysIdentical = true)]
public partial class LocalizedText
{
    public static bool Chinese { get; private set; }
    public static ILocalizedValues L { get; private set; } = Create("en");

    /// <summary>按 VS 的界面 LCID 选择语言。仅匹配简体中文，其余语言及未知值回退英文。</summary>
    public static bool UseChinese(int localeId, string preference) => preference switch
    {
        "zh-hans" => true,
        "en" => false,
        _ => localeId is 0x0004 or 0x0804 or 0x1004
    };

    public static void SelectLanguage(bool chinese)
    {
        Chinese = chinese;
        L = Create(chinese ? "zh-hans" : "en");
    }
}
