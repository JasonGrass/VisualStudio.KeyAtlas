using System;
using System.Collections.Generic;
using System.Linq;
using static KeyAtlas.Core.LocalizedText;

namespace KeyAtlas.Core;

/// <summary>一次按键重分配的完整差异，先释放旧绑定再添加新绑定。</summary>
internal sealed class BindingPlan
{
    public Dictionary<string, string[]> Before { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string[]> After { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string> Preview { get; } = new();
    public bool HasPrefixConflict { get; private set; }

    public BindingPlan(IEnumerable<ShortcutCommand> commands, string key, string scope, string target)
    {
        var source = commands as IReadOnlyList<ShortcutCommand> ?? commands.ToArray();
        if (!source.Any(command => Shortcut.Equal(command.Name, target))) throw new ArgumentException(nameof(target));
        var selectedScope = scope == Shortcut.All ? Shortcut.Global : scope;
        foreach (var command in source)
        {
            bool assign = Shortcut.Equal(command.Name, target);
            var updated = new List<string>();
            foreach (string binding in command.Keys)
            {
                var currentScope = Shortcut.Scope(binding);
                var gesture = Shortcut.Gesture(binding);
                bool inScope = scope == Shortcut.All || Shortcut.Equal(scope, currentScope);
                if (Shortcut.Conflicts(gesture, key) && (inScope || selectedScope == Shortcut.Global || currentScope == Shortcut.Global))
                {
                    HasPrefixConflict = true;
                    Preview.Add(L.ConflictItem.ToString() + "   " + Shortcut.Display(binding) + "  ·  " + command.Title);
                }
                if (Shortcut.Equal(gesture, key) && inScope && !(assign && currentScope == selectedScope))
                {
                    Preview.Add(L.Remove.ToString() + "   " + Shortcut.ScopeTitle(currentScope) + "  ·  " + command.Title);
                    continue;
                }
                if (Shortcut.Equal(gesture, key) && !inScope && selectedScope == Shortcut.Global)
                    Preview.Add(L.Override.ToString() + "   " + Shortcut.ScopeTitle(currentScope) + "  ·  " + command.Title);
                updated.Add(binding);
            }
            var newKey = selectedScope + "::" + key;
            if (assign && !updated.Contains(newKey, StringComparer.OrdinalIgnoreCase))
            {
                updated.Add(newKey);
                Preview.Add(L.Add.ToString() + "   " + Shortcut.ScopeTitle(selectedScope) + "  ·  " + command.Title);
            }
            if (!Shortcut.SameSet(command.Keys, updated.ToArray()))
            {
                Before.Add(command.Name, command.Keys);
                After.Add(command.Name, updated.ToArray());
            }
        }
    }
}
