using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace KeyAtlas.Core;

/// <summary>向反向索引提供建议及其来源。读取器不可切换 VS 方案或修改用户绑定。</summary>
internal interface ISchemeProvider
{
    void Load(SchemeCatalog catalog);
}

internal enum SourceKind { VisualStudio, Verified, Local, Extension, Import }

/// <summary>记录方案的实际来源。内嵌资源使用程序集路径及资源名，文件使用完整路径。</summary>
internal sealed class SchemeSource
{
    public string Name { get; }
    public SourceKind Kind { get; }
    public string Location { get; }
    public int Total { get; }
    public int Available { get; }

    public SchemeSource(string name, SourceKind kind, string location, int total = 0, int available = 0)
    {
        Name = name;
        Kind = kind;
        Location = location;
        Total = total;
        Available = available;
    }
}

/// <summary>匹配当前 VS 主版本，核对本机 VSK，仅对更新或新增的文件解析二进制差异。</summary>
internal sealed class VisualStudioProvider : ISchemeProvider
{
    private readonly string resource;
    private readonly string ideDirectory;
    private readonly Func<Guid, int, string> resolve;

    public VisualStudioProvider(int major, string ideDirectory, Func<Guid, int, string> resolve)
    {
        resource = major == 17 ? "vs17" : "vs18";
        this.ideDirectory = ideDirectory;
        this.resolve = resolve;
    }

    public void Load(SchemeCatalog result)
    {
        var sources = new List<string>();
        var hashes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var cols in SchemeCatalog.ReadTable(resource))
        {
            if (cols[0].StartsWith("!", StringComparison.Ordinal))
            {
                string label = cols[0].Substring(1);
                sources.Add(label == "Default" ? SchemeCatalog.Default : label);
                result.Describe(sources.Last(), SourceKind.VisualStudio, SchemeCatalog.ResourcePath(resource));
                if (cols.Length > 1) hashes[label] = cols[1];
                continue;
            }
            foreach (string id in cols[3].Split(','))
                result.Add(cols[1], cols[0], sources[int.Parse(id)], cols[2]);
        }
        if (resolve != null && Directory.Exists(ideDirectory))
        {
            foreach (string path in Directory.GetFiles(ideDirectory, "*.vsk"))
            {
                var label = Path.GetFileNameWithoutExtension(path);
                try
                {
                    if (new FileInfo(path).Length > 4_000_000) throw new InvalidDataException();
                    var data = File.ReadAllBytes(path);
                    using var sha = SHA256.Create();
                    string hash = BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "");
                    if (hashes.TryGetValue(label, out var expected) && hash == expected)
                    {
                        result.Describe(label, SourceKind.Verified, path);
                        continue;
                    }
                    var changes = VskReader.Read(data, resolve).ToList();
                    result.RemoveSource(label);
                    result.Describe(label, SourceKind.Local, path);
                    result.Merge(label, SchemeCatalog.Default, changes);
                }
                catch (Exception error) when (error is IOException || error is InvalidDataException || error is UnauthorizedAccessException)
                {
                    result.Skipped.Add(path);
                }
            }
        }
    }
}

/// <summary>读取按命令名、快捷键、方案名排列的扩展快照。一张表可包含多套方案。</summary>
internal sealed class ExtensionTableProvider : ISchemeProvider
{
    private readonly string resource;

    public ExtensionTableProvider(string resource)
    {
        this.resource = resource;
    }

    public void Load(SchemeCatalog catalog)
    {
        var path = SchemeCatalog.ResourcePath(resource);
        var labels = new HashSet<string>();
        foreach (var cols in SchemeCatalog.ReadTable(resource))
        {
            if (labels.Add(cols[2])) catalog.Describe(cols[2], SourceKind.Extension, path);
            catalog.Add(cols[1], cols[0], cols[2]);
        }
    }
}

/// <summary>将 CodeMaid VSCT 的命令组和编号解析为当前 VS 的名称。缺少扩展时仅统计快照。</summary>
internal sealed class CodeMaidProvider : ISchemeProvider
{
    private readonly Func<Guid, int, string> resolve;

    public CodeMaidProvider(Func<Guid, int, string> resolve)
    {
        this.resolve = resolve;
    }

    public void Load(SchemeCatalog catalog)
    {
        const string label = "CodeMaid";
        catalog.Describe(label, SourceKind.Extension, SchemeCatalog.ResourcePath("codemaid"));
        var names = new Dictionary<string, string>();
        foreach (var cols in SchemeCatalog.ReadTable("codemaid"))
        {
            var id = cols[0] + ":" + cols[1];
            if (!names.TryGetValue(id, out var name))
            {
                name = resolve?.Invoke(Guid.Parse(cols[0]), int.Parse(cols[1]));
                names[id] = string.IsNullOrWhiteSpace(name) ? id : name;
            }
            catalog.Add(cols[2], names[id], label, Shortcut.Global);
        }
    }
}
