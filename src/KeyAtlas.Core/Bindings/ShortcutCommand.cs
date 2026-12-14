using System;
using System.Collections.Generic;
using System.Linq;
using static KeyAtlas.Core.LocalizedText;

namespace KeyAtlas.Core;

/// <summary>保留 VS 的命令标识与原始名称。少量友好名称用于翻译，不参与方案匹配。</summary>
internal sealed class ShortcutCommand
{
    private readonly string localized;
    public string Name { get; }
    public string[] Keys { get; }
    public string Title => Name switch
    {
        "File.NewFile" => L.NewFile.ToString(),
        "File.NewProject" => L.NewProject.ToString(),
        "ReSharper.ReSharper_GotoType" => L.GoToType.ToString(),
        _ => localized
    };
    public string Summary => Keys.Length == 0 ? L.NoKeys.ToString() : string.Join("    ·    ", Keys.Select(Shortcut.Display));
    public string SearchText => Title + " " + localized + " " + Name + " " + Summary;
    public string Provider => Name.Contains(".") ? Name.Split('.')[0] : "Visual Studio";

    public ShortcutCommand(string name, string localized, IEnumerable<string> keys)
    {
        Name = name;
        this.localized = string.IsNullOrWhiteSpace(localized) ? name : localized;
        Keys = keys.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public ShortcutCommand WithKeys(string[] keys) => new ShortcutCommand(Name, localized, keys);
}

internal static class Shortcut
{
    public const string Global = "Global";
    public const string All = "*";

    public static string ScopeTitle(string scope) => scope switch
    {
        Global => L.Global.ToString(),
        All => L.All.ToString(),
        "Text Editor" => L.Editor.ToString(),
        "XAML Designer" => L.Designer.ToString(),
        "Solution Explorer" => L.Explorer.ToString(),
        _ => scope
    };

    public static string CanonicalScope(string scope) => scope switch
    {
        "全局" => Global,
        "文本编辑器" => "Text Editor",
        "XAML 设计器" => "XAML Designer",
        "解决方案资源管理器" => "Solution Explorer",
        _ => scope
    };

    // 统一 DTE 读取的本地化键名。中文 VS 返回“空格键”，但回写只能使用英文 Space。
    public static string CanonicalGesture(string gesture) => gesture
        .Replace("空格键", "Space").Replace("选项卡", "Tab")
        .Replace("上箭头", "Up Arrow").Replace("下箭头", "Down Arrow")
        .Replace("左箭头", "Left Arrow").Replace("右箭头", "Right Arrow");

    public static string Scope(string binding) => binding.Substring(0, binding.IndexOf("::", StringComparison.Ordinal));
    public static string Gesture(string binding) => binding.Substring(binding.IndexOf("::", StringComparison.Ordinal) + 2);
    public static string Display(string binding) => Gesture(binding) + "  (" + ScopeTitle(Scope(binding)) + ")";
    public static bool Equal(string left, string right) => StringComparer.OrdinalIgnoreCase.Equals(left, right);
    public static bool SameSet(string[] left, string[] right) => new HashSet<string>(left, StringComparer.OrdinalIgnoreCase).SetEquals(right);

    public static bool Conflicts(string left, string right) =>
        left.StartsWith(right + ", ", StringComparison.OrdinalIgnoreCase) ||
        right.StartsWith(left + ", ", StringComparison.OrdinalIgnoreCase);
}
