using System.IO;
using System.Xml;
using System.Xml.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using static KeyAtlas.Core.LocalizedText;

namespace KeyAtlas.Core;

/// <summary>按键、命令、来源和范围组成的反向索引。只提供建议，不会直接应用方案。</summary>
internal sealed class SchemeCatalog
{
    private readonly Dictionary<string, List<Mapping>> index = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, SchemeSource> sources = new(StringComparer.OrdinalIgnoreCase);
    internal const string Default = "VS Default";
    public int SourceCount => sources.Count;
    public List<string> Skipped { get; } = new();

    internal sealed class Mapping
    {
        public string Name { get; }
        public string Source { get; }
        public string Scope { get; }
        public string Label => Source == Default ? L.DefaultScheme.ToString() : Source;
        public string Detail => Scope.Length == 0 ? Label : Label + "  ·  " + Shortcut.ScopeTitle(Scope);

        public Mapping(string name, string source, string scope)
        {
            Name = name;
            Source = source;
            Scope = scope;
        }
    }

    public IEnumerable<Mapping> Find(string key) =>
        index.TryGetValue(Shortcut.CanonicalGesture(key), out var rows) ? rows : Enumerable.Empty<Mapping>();

    public void Add(string key, string name, string source, string scope = "")
    {
        if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(name)) return;
        key = Shortcut.CanonicalGesture(key);
        if (!index.TryGetValue(key, out var list)) index.Add(key, list = new List<Mapping>());
        if (list.Any(r => Shortcut.Equal(r.Name, name) && r.Source == source && r.Scope == scope)) return;
        list.Add(new Mapping(name, source, scope));
        if (!sources.ContainsKey(source)) Describe(source, SourceKind.Extension, "");
    }

    /// <summary>统一注册离线方案。当前实例的绑定由命令表实时提供，不混入静态索引。</summary>
    public static SchemeCatalog Load(int major, string ideDirectory = null, Func<Guid, int, string> resolve = null)
    {
        return LoadProviders(new VisualStudioProvider(major, ideDirectory, resolve),
            new ExtensionTableProvider("resharper"), new ExtensionTableProvider("visualassist"),
            new CodeMaidProvider(resolve));
    }

    internal static SchemeCatalog LoadProviders(params ISchemeProvider[] providers)
    {
        var catalog = new SchemeCatalog();
        foreach (var provider in providers) provider.Load(catalog);
        return catalog;
    }

    internal void Describe(string label, SourceKind kind, string location) =>
        sources[label] = new SchemeSource(label, kind, location);

    /// <summary>按当前实例统计可用映射。同一命令在不同按键或范围下可有多条映射。</summary>
    public IEnumerable<SchemeSource> GetSources(IEnumerable<ShortcutCommand> commands)
    {
        var available = new HashSet<string>(commands.Select(c => c.Name), StringComparer.OrdinalIgnoreCase);
        var rows = index.Values.SelectMany(group => group).ToLookup(r => r.Source, StringComparer.OrdinalIgnoreCase);
        foreach (var source in sources.Values)
        {
            var entries = rows[source.Name];
            yield return new SchemeSource(source.Name, source.Kind, source.Location,
                entries.Count(), entries.Count(r => available.Contains(r.Name)));
        }
    }

    internal static string ResourcePath(string resource) =>
        typeof(SchemeCatalog).Assembly.Location + "  ·  KeyAtlas." + resource + ".tsv";

    internal static IEnumerable<string[]> ReadTable(string resource)
    {
        using var stream = typeof(SchemeCatalog).Assembly.GetManifestResourceStream("KeyAtlas." + resource + ".tsv");
        using var reader = new StreamReader(stream);
        string line;
        while ((line = reader.ReadLine()) != null)
            if (line.Length > 0 && line[0] != '#') yield return line.Split('\t');
    }

    internal void RemoveSource(string source)
    {
        foreach (var list in index.Values) list.RemoveAll(row => row.Source == source);
        sources.Remove(source);
    }

    /// <summary>解析 VS 只读设置快照，处理继承、删除和替换。禁止外部实体，限制解析体积。</summary>
    public void Import(Stream input, string label, string path = null)
    {
        using var reader = XmlReader.Create(input, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 16_000_000
        });
        var root = XDocument.Load(reader);
        var scheme = root.Descendants().FirstOrDefault(node => node.Name.LocalName == "ShortcutsScheme");
        var items = root.Descendants().Where(node => node.Name.LocalName is "Shortcut" or "RemoveShortcut")
            .Where(node => !string.IsNullOrWhiteSpace((string)node.Attribute("Command")) && !string.IsNullOrWhiteSpace(node.Value))
            .Select(node => new Change((string)node.Attribute("Command"), node.Value.Trim(),
                Shortcut.CanonicalScope((string)node.Attribute("Scope") ?? Shortcut.Global), node.Name.LocalName == "RemoveShortcut")).ToList();
        if (items.Count == 0 && scheme == null) throw new InvalidDataException();
        string parent = scheme == null ? null : string.IsNullOrWhiteSpace(scheme.Value) ? Default : scheme.Value.Trim();
        if (items.Count == 0 && (parent == null || !sources.ContainsKey(parent))) throw new InvalidDataException();
        RemoveSource(label);
        Describe(label, SourceKind.Import, path);
        Merge(label, parent, items);
    }

    internal void Merge(string label, string parent, List<Change> changes)
    {
        if (!string.IsNullOrEmpty(parent))
        {
            foreach (var pair in index)
                foreach (var row in pair.Value.Where(r => Shortcut.Equal(r.Source, parent)).ToArray())
                    Add(pair.Key, row.Name, label, row.Scope);
        }
        foreach (var item in changes.OrderByDescending(item => item.Remove))
        {
            if (index.TryGetValue(item.Key, out var list))
                list.RemoveAll(row => row.Source == label && Shortcut.Equal(row.Scope, item.Scope)
                    && (!item.Remove || Shortcut.Equal(row.Name, item.Name)));
            if (!item.Remove) Add(item.Key, item.Name, label, item.Scope);
        }
    }
}

internal sealed class Change
{
    public string Name { get; }
    public string Key { get; }
    public string Scope { get; }
    public bool Remove { get; }

    public Change(string name, string key, string scope, bool remove)
    {
        Name = name;
        Key = Shortcut.CanonicalGesture(key);
        Scope = scope;
        Remove = remove;
    }
}
