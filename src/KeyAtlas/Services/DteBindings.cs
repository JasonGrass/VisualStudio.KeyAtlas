using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Threading;
using System.Xml;
using EnvDTE;
using Microsoft.VisualStudio.Shell;
using Task = System.Threading.Tasks.Task;

using KeyAtlas.Core;
using static KeyAtlas.Core.LocalizedText;

namespace KeyAtlas;

/// <summary>访问当前实例的自动化命令。DTE 在主线程上使用，分批让出消息循环。</summary>
internal sealed class DteBindings : IBindingStore
{
    private readonly DTE dte;
    public string Instance { get; }

    public int LocaleId { get; }

    /// <summary>直达当前版本的键盘页。新版 VS 通过选项页标识路由，旧命令可能打开导入向导。</summary>
    public void ShowKeyboard()
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        try
        {
            if (Instance.StartsWith("17.", StringComparison.Ordinal)) dte.ExecuteCommand("Tools.CustomizeKeyboard");
            else dte.ExecuteCommand("Tools.Options", "{baff6a1a-0cf2-11d1-8c8d-0000f87570ee}");
        }
        catch (Exception error) when (error is COMException || error is ArgumentException || error is InvalidOperationException)
        {
            System.Windows.MessageBox.Show(L.KeyboardFail.ToString(), "KeyAtlas");
        }
    }

    public SchemeCatalog LoadCatalog()
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        return SchemeCatalog.Load(Instance.StartsWith("17.", StringComparison.Ordinal) ? 17 : 18,
            Path.GetDirectoryName(dte.FullName), ResolveCommand);
    }

    private string ResolveCommand(Guid group, int id)
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        try { return dte.Commands.Item(group.ToString("B"), id)?.Name; }
        catch (Exception error) when (error is COMException || error is ArgumentException || error is NotImplementedException)
        {
            return null;
        }
    }
    private readonly Dictionary<string, string> scopeIds = new(StringComparer.OrdinalIgnoreCase)
    {
        [Shortcut.Global] = "{5EFC7975-14BC-11CF-9B2B-00AA00573819}",
        ["Text Editor"] = "{8B382828-6202-11D1-8870-0000F87579D2}",
        ["XAML Designer"] = "{E9B8485C-1217-4277-9ED6-C825A5AC1968}",
        ["Solution Explorer"] = "{3AE79031-E1BC-11D0-8F78-00A0C9110057}",
    };

    public DteBindings(DTE dte)
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        this.dte = dte;
        try { LocaleId = dte.LocaleID; }
        catch (COMException) { LocaleId = 0; }
        Instance = Path.GetFileName(dte.RegistryRoot);
        LoadScopeNames(Instance);
    }

    // DTE 接受的作用范围名称受当前语言影响。优先使用固定 GUID，其他范围从当前实例的设置快照中补充。
    private void LoadScopeNames(string instance)
    {
        var file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Microsoft", "VisualStudio", instance, "Settings", "CurrentSettings.vssettings");
        if (!File.Exists(file)) return;
        try
        {
            using var reader = XmlReader.Create(file, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit });
            if (!reader.ReadToFollowing("ScopeDefinitions")) return;
            using var definitions = reader.ReadSubtree();
            while (definitions.Read())
            {
                if (definitions.NodeType != XmlNodeType.Element || definitions.Name != "Scope") continue;
                var name = definitions.GetAttribute("Name");
                if (!string.IsNullOrWhiteSpace(name) && !scopeIds.ContainsKey(name) && Guid.TryParse(definitions.GetAttribute("ID"), out var id))
                    scopeIds[name] = id.ToString("B");
            }
        }
        catch (Exception error) when (error is IOException || error is XmlException || error is UnauthorizedAccessException)
        {
            // 首次运行或导出文件被占用时，仍可使用内置作用范围。
        }
    }

    private static string Normalize(string binding)
    {
        return Shortcut.CanonicalScope(Shortcut.Scope(binding)) + "::" + Shortcut.CanonicalGesture(Shortcut.Gesture(binding));
    }

    private static string[] GetKeys(Command command)
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        if (!(command.Bindings is Array keys)) return null;
        return keys.OfType<string>().Where(text => text.Contains("::")).Select(Normalize)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public async Task<List<ShortcutCommand>> LoadAsync(Func<bool> closed)
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        var result = new List<ShortcutCommand>();
        var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var commands = dte.Commands;
        var count = commands.Count;
        for (int index = 1; index <= count; index++)
        {
            if (index % 180 == 0)
            {
                await Dispatcher.Yield(DispatcherPriority.Background);
                if (closed()) break;
            }
            try
            {
                var command = commands.Item(index);
                var name = command.Name;
                if (string.IsNullOrWhiteSpace(name) || known.Contains(name)) continue;
                var keys = GetKeys(command);
                if (keys == null) continue;
                string localized;
                try { localized = command.LocalizedName; }
                catch (COMException) { localized = name; }
                known.Add(name);
                result.Add(new ShortcutCommand(name, localized, keys));
            }
            catch (Exception error) when (error is COMException || error is ArgumentException || error is NotImplementedException)
            {
                // 部分动态菜单项没有可读取的自动化命令或快捷键。
            }
        }
        return result;
    }

    public string[] Read(string name)
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        return GetKeys(dte.Commands.Item(name, 0)) ?? throw new InvalidOperationException(L.Unsupported.ToString() + " " + name);
    }

    // DTE 解析失败时可能已清空原绑定，必须在第一次写入之前检查双向转换。
    public void Validate(IEnumerable<string> bindings)
    {
        foreach (var binding in bindings)
        {
            // 未识别的本地化按键可能使 VS 先清空旧绑定再抛错，写入前必须拦截。
            var gesture = Shortcut.Gesture(binding);
            if (gesture.Any(character => character > 127))
                throw new InvalidOperationException(L.UnsafeKey.ToString() + " " + gesture);
            var scope = Shortcut.Scope(binding);
            if (!scopeIds.ContainsKey(scope) && !Guid.TryParse(scope, out _))
                throw new InvalidOperationException(L.Unsafe.ToString() + " " + scope);
        }
    }

    public void Write(string name, string[] bindings)
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        var command = dte.Commands.Item(name, 0);
        command.Bindings = bindings.Select(binding =>
        {
            string scope = Shortcut.Scope(binding);
            string value = scopeIds.TryGetValue(scope, out var id) ? id : scope;
            return (object)(value + "::" + Shortcut.Gesture(binding));
        }).ToArray();
    }
}
