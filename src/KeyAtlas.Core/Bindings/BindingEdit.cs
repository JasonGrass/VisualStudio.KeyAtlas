using System;
using System.Collections.Generic;
using System.Linq;
using static KeyAtlas.Core.LocalizedText;

namespace KeyAtlas.Core;

/// <summary>提供实例内单条命令的完整绑定读写，支持写入后校验和恢复。</summary>
internal interface IBindingStore
{
    void Validate(IEnumerable<string> bindings);
    string[] Read(string name);
    void Write(string name, string[] bindings);
}

internal static class BindingEdit
{
    public static void Apply(IBindingStore store, Dictionary<string, string[]> expected, Dictionary<string, string[]> desired)
    {
        store.Validate(expected.Values.Concat(desired.Values).SelectMany(keys => keys));
        if (!Matches(store, expected))
            throw new InvalidOperationException(L.Stale.ToString());
        try
        {
            Replace(store, expected, desired);
            if (!Matches(store, desired))
                throw new InvalidOperationException(L.Unexpected.ToString());
        }
        catch (Exception failure)
        {
            try
            {
                Replace(store, desired, expected);
                if (!Matches(store, expected))
                    throw new InvalidOperationException(L.RollbackError.ToString());
            }
            catch (Exception rollback)
            {
                throw new InvalidOperationException(L.Partial.ToString() + " " + rollback.Message, failure);
            }
            throw new InvalidOperationException(L.RolledBack.ToString() + " " + failure.Message, failure);
        }
    }

    private static bool Matches(IBindingStore store, Dictionary<string, string[]> expected) =>
        expected.All(item => Shortcut.SameSet(store.Read(item.Key), item.Value));

    private static void Replace(IBindingStore store, Dictionary<string, string[]> original, Dictionary<string, string[]> desired)
    {
        // 先写仅删除的命令，防止 Visual Studio 自动抢占导致中途状态覆盖。
        foreach (var item in desired.OrderBy(entry => entry.Value.Except(original[entry.Key], StringComparer.OrdinalIgnoreCase).Any()))
        {
            ReplaceCommand(store, item.Key, item.Value);
        }
    }

    // DTE 可能只删除数组中的部分旧键，或先将要保留的键移到数组尾部。
    // 仅当回读结果完全由已知键组成时，分批清空该命令再重建。每轮必须严格减少。
    private static void ReplaceCommand(IBindingStore store, string name, string[] desired)
    {
        var before = store.Read(name);
        if (Shortcut.SameSet(before, desired)) return;
        store.Write(name, desired);
        var actual = store.Read(name);
        if (Shortcut.SameSet(actual, desired)) return;

        var comparer = StringComparer.OrdinalIgnoreCase;
        var error = L.Unexpected.ToString() + " " + name;
        if (actual.Except(before.Concat(desired), comparer).Any() ||
            desired.Except(actual, comparer).Any() || !before.Except(desired, comparer).Any())
            throw new InvalidOperationException(error);

        while (actual.Length > 0)
        {
            store.Write(name, Array.Empty<string>());
            var remaining = store.Read(name);
            if (remaining.Length >= actual.Length || remaining.Except(actual, comparer).Any())
                throw new InvalidOperationException(error);
            actual = remaining;
        }
        if (desired.Length > 0) store.Write(name, desired);
        if (!Shortcut.SameSet(store.Read(name), desired)) throw new InvalidOperationException(error);
    }
}
