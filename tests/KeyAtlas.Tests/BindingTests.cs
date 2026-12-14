using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using KeyAtlas.Core;

namespace KeyAtlas.Tests;

/// <summary>在内存中模拟 DTE 整组替换绑定，包括清空后才报告失败的行为。</summary>
internal sealed class TestBindings : IBindingStore
{
    public Dictionary<string, string[]> Data { get; }
    public string FailOnce { get; set; }
    public string RetainOnce { get; set; }
    public int Writes { get; private set; }

    public TestBindings(IEnumerable<ShortcutCommand> commands)
    {
        Data = commands.ToDictionary(c => c.Name, c => c.Keys);
    }

    public string[] Read(string name) => Data[name];
    public void Validate(IEnumerable<string> keys)
    {
        if (keys.Any(k => Shortcut.Scope(k) == "未知范围"))
            throw new InvalidOperationException("范围无效");
    }

    public void Write(string name, string[] bindings)
    {
        Writes++;
        if (name == FailOnce)
        {
            FailOnce = null;
            Data[name] = Array.Empty<string>();
            throw new InvalidOperationException("写入失败");
        }
        if (name == RetainOnce)
        {
            RetainOnce = null;
            bindings = bindings.Concat(new[] { Data[name].Last() }).ToArray();
        }
        Data[name] = bindings;
    }
}

[TestClass]
public class BindingTests
{
    private const string NewFile = "File.NewFile";
    private const string Search = "ReSharper.ReSharper_GotoType";
    private const string GlobalKey = "Global::Ctrl+N";
    private const string LocalKey = "Text Editor::Ctrl+N";
    private const string Other = "Global::Ctrl+T";
    private readonly ShortcutCommand file = new(NewFile, "", new[] { GlobalKey });
    private readonly ShortcutCommand search = new(Search, "", new[] { Other, LocalKey, "XAML Designer::Ctrl+N" });
    private ShortcutCommand[] Commands => new[] { file, search };

    [TestMethod]
    public void UnifyAndUndo()
    {
        var commands = Commands;
        var all = new BindingPlan(commands, "Ctrl+N", Shortcut.All, NewFile);
        var store = new TestBindings(commands);
        BindingEdit.Apply(store, all.Before, all.After);
        CollectionAssert.AreEqual(new[] { Other }, store.Read(Search));
        Assert.AreEqual(GlobalKey, store.Read(NewFile).Single());
        BindingEdit.Apply(store, all.After, all.Before);
        Assert.IsTrue(Shortcut.SameSet(store.Read(Search), search.Keys));
    }

    [TestMethod]
    public void ClearRemainingScopeInSecondPass()
    {
        var all = new BindingPlan(Commands, "Ctrl+N", Shortcut.All, NewFile);
        var store = new TestBindings(Commands) { RetainOnce = Search };
        BindingEdit.Apply(store, all.Before, all.After);
        Assert.AreEqual(3, store.Writes);
        Assert.AreEqual(Other, store.Read(Search).Single());
    }

    [TestMethod]
    public void RemovingLastOfTwoKeysPreservesFirst()
    {
        var commands = new[] { file.WithKeys(Array.Empty<string>()), search.WithKeys(new[] { Other, GlobalKey }) };
        var store = new TestBindings(commands) { RetainOnce = Search };
        var plan = new BindingPlan(commands, "Ctrl+N", Shortcut.All, NewFile);
        BindingEdit.Apply(store, plan.Before, plan.After);
        CollectionAssert.AreEqual(new[] { Other }, store.Read(Search));
        CollectionAssert.AreEqual(new[] { GlobalKey }, store.Read(NewFile));
        BindingEdit.Apply(store, plan.After, plan.Before);
        Assert.IsTrue(Shortcut.SameSet(store.Read(Search), commands[1].Keys));
    }

    [TestMethod]
    public void PreserveUnrelatedScopes()
    {
        var local = new BindingPlan(Commands, "Ctrl+N", "Text Editor", NewFile);
        Assert.AreEqual(2, local.After[Search].Length);
        Assert.AreEqual(2, local.After[NewFile].Length);
        var global = new BindingPlan(Commands, "Ctrl+N", Shortcut.Global, Search);
        Assert.AreEqual(4, global.After[Search].Length);
        Assert.AreEqual(0, global.After[NewFile].Length);
    }

    [TestMethod]
    public void RestoreAfterPartialFailure()
    {
        var reverse = new BindingPlan(Commands, "Ctrl+N", Shortcut.All, Search);
        var store = new TestBindings(Commands) { FailOnce = Search };
        Assert.ThrowsException<InvalidOperationException>(() => BindingEdit.Apply(store, reverse.Before, reverse.After));
        Assert.IsTrue(Commands.All(c => Shortcut.SameSet(c.Keys, store.Read(c.Name))));
        BindingEdit.Apply(store, reverse.Before, reverse.After);
        Assert.IsTrue(Shortcut.SameSet(store.Read(Search), new[] { GlobalKey, Other }));
        Assert.AreEqual(0, store.Read(NewFile).Length);
    }

    [TestMethod]
    public void RejectUnknownOrStaleChangesBeforeFirstWrite()
    {
        var store = new TestBindings(Commands);
        var invalid = new BindingPlan(Commands, "Ctrl+N", "未知范围", NewFile);
        Assert.ThrowsException<InvalidOperationException>(() => BindingEdit.Apply(store, invalid.Before, invalid.After));
        store.Data[NewFile] = Array.Empty<string>();
        var reverse = new BindingPlan(Commands, "Ctrl+N", Shortcut.All, Search);
        Assert.ThrowsException<InvalidOperationException>(() => BindingEdit.Apply(store, reverse.Before, reverse.After));
        Assert.AreEqual(0, store.Writes);
        Assert.ThrowsException<ArgumentException>(() => new BindingPlan(Commands, "Ctrl+N", Shortcut.All, "Unknown"));
    }

    [TestMethod]
    public void ChordConflictsRespectScope()
    {
        Assert.IsTrue(Shortcut.Conflicts("Ctrl+K", "Ctrl+K, Ctrl+C"));
        Assert.IsTrue(Shortcut.Conflicts("Ctrl+K, Ctrl+C", "Ctrl+K"));
        Assert.IsFalse(Shortcut.Conflicts("Ctrl+K, Ctrl+C", "Ctrl+K, Ctrl+U"));
        var commands = new[] { file, search.WithKeys(new[] { "Text Editor::Ctrl+K, Ctrl+C" }) };
        Assert.IsFalse(new BindingPlan(commands, "Ctrl+K", "XAML Designer", NewFile).HasPrefixConflict);
        Assert.IsTrue(new BindingPlan(commands, "Ctrl+K", Shortcut.Global, NewFile).HasPrefixConflict);
    }
}
