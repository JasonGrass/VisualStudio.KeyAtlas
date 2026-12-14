using System;
using System.Collections.Generic;
using System.Linq;
using static KeyAtlas.Core.LocalizedText;

namespace KeyAtlas.Core;

/// <summary>按实际绑定、推荐和历史排序。列表以已注册命令为准，同一命令展示所有适用的来源。</summary>
internal sealed class Candidate
{
    public ShortcutCommand Command { get; }
    public int Rank { get; }
    public string Reason => Rank switch
    {
        0 => L.Current.ToString(),
        1 => L.Suggested.ToString(),
        2 => L.Previous.ToString(),
        _ => Command.Provider
    };
    public string Origin { get; }
    public string Details { get; }
    public string Title => Command.Title;
    public string Id => Command.Name;
    public string Summary => Command.Summary;

    private Candidate(ShortcutCommand command, int rank, SchemeCatalog.Mapping[] matches)
    {
        Command = command;
        Rank = rank;
        var labels = matches.Select(r => r.Label).Distinct().ToList();
        Origin = string.Join("   ·   ", labels.Take(1)) + (labels.Count > 1 ? "   +" + (labels.Count - 1) : "");
        Details = string.Join("   ·   ", matches.Select(r => r.Detail).Distinct());
    }

    public static List<Candidate> Query(IEnumerable<ShortcutCommand> commands, SchemeCatalog catalog,
        string key, string query, bool expand, ISet<string> history)
    {
        var matches = catalog.Find(key).ToLookup(row => row.Name, StringComparer.OrdinalIgnoreCase);
        var rows = new List<Candidate>();
        foreach (var command in commands)
        {
            bool current = command.Keys.Any(k => Shortcut.Equal(Shortcut.Gesture(k), key));
            int rank = current ? 0 : matches.Contains(command.Name) ? 1 : history?.Contains(command.Name) == true ? 2 : 3;
            if (rank == 3 && !expand && key.Length != 0 && query.Length == 0) continue;
            if (query.Length > 0 && command.SearchText.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0) continue;
            rows.Add(new Candidate(command, rank, matches[command.Name].ToArray()));
        }
        return rows.OrderBy(row => row.Rank).ThenBy(row => row.Command.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }
}
