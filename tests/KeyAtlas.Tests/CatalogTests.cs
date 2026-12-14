using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using KeyAtlas.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KeyAtlas.Tests;

[TestClass]
public class CatalogTests
{
    private const string Search = "ReSharper.ReSharper_GotoType";

    [DataTestMethod]
    [DataRow(17)]
    [DataRow(18)]
    public void MergeSourcesAndHideMissingCommands(int major)
    {
        var catalog = SchemeCatalog.Load(major);
        var matches = catalog.Find("ctrl+n").ToArray();
        Assert.AreEqual(13, catalog.SourceCount);
        Assert.IsTrue(catalog.Find("Alt+G").Any(r => r.Source == "Visual Assist" && r.Name == "VAssistX.GotoImplementation"));
        Assert.IsTrue(catalog.Find("Shift+Alt+O").Any(r => r.Name == "VAssistX.OpenFileInSolutionDialog"));
        Assert.IsTrue(matches.Any(r => r.Name == Search && r.Source.EndsWith("IntelliJ IDEA")));
        Assert.IsTrue(matches.Any(r => r.Name == "File.NewProject" && r.Source == "Visual Basic 6"));
        Assert.IsTrue(matches.Count(r => r.Name == "File.NewFile") >= 2);
        Assert.IsTrue(catalog.Find("Ctrl+T").Any(r => r.Name == Search && r.Source.EndsWith("Visual Studio")));
        var commands = new[]
        {
            new ShortcutCommand("File.NewFile", "File", Array.Empty<string>()),
            new ShortcutCommand("Unrelated", "", Array.Empty<string>()),
            new ShortcutCommand("Custom", "", new[] { "Global::Ctrl+N" })
        };
        var narrow = Candidate.Query(commands, catalog, "Ctrl+N", "", false, null);
        CollectionAssert.AreEqual(new[] { "Custom", "File.NewFile" }, narrow.Select(c => c.Id).ToArray());
        Assert.AreEqual(3, Candidate.Query(commands, catalog, "Ctrl+N", "", true, null).Count);
        Assert.AreEqual("Unrelated", Candidate.Query(commands, catalog, "Ctrl+N", "unre", false, null).Single().Id);
    }

    [TestMethod]
    public void NormalizeShortcutNamesAndIgnorePlaceholders()
    {
        var catalog = SchemeCatalog.Load(18);
        Assert.IsFalse(catalog.Find("N/A").Any());
        Assert.AreEqual(2, catalog.Find("Ctrl+Shift+Alt+8").Count(m => m.Name.EndsWith("_EnableDaemon")));
        Assert.IsTrue(catalog.Find("Ctrl+R, M").Any(m => m.Name.EndsWith("_ExtractMethod")));
    }

    [TestMethod]
    public void MergeSettingsWithInheritance()
    {
        var catalog = SchemeCatalog.Load(18);
        using var file = new MemoryStream(Encoding.UTF8.GetBytes(
            "<UserSettings><ShortcutsScheme/><RemoveShortcut Command='File.NewFile' Scope='全局'>Ctrl+N</RemoveShortcut>" +
            "<Shortcut Command='My.Command' Scope='Text Editor'>Ctrl+N</Shortcut></UserSettings>"));
        catalog.Import(file, "Imported");
        var row = catalog.Find("Ctrl+N").Single(r => r.Source == "Imported");
        Assert.AreEqual("My.Command", row.Name);
        Assert.AreEqual("Text Editor", row.Scope);
        Assert.IsTrue(catalog.Find("Ctrl+N").Any(r => r.Name == "File.NewFile"));
        Assert.IsTrue(catalog.Find("Ctrl+O").Any(r => r.Source == "Imported"));
    }

    [TestMethod]
    public void RejectUntrustedOrIrrelevantXml()
    {
        var catalog = new SchemeCatalog();
        using var dtd = new MemoryStream(Encoding.UTF8.GetBytes("<!DOCTYPE x><x/>"));
        Assert.ThrowsException<XmlException>(() => catalog.Import(dtd, "invalid"));
        using var empty = new MemoryStream(Encoding.UTF8.GetBytes("<x/>"));
        Assert.ThrowsException<InvalidDataException>(() => catalog.Import(empty, "empty"));
        Assert.AreEqual(0, catalog.SourceCount);
    }

    [TestMethod]
    public void ParseKnownVskFormatOnly()
    {
        var data = new byte[73];
        BitConverter.GetBytes(0x20070612).CopyTo(data, 0);
        data[8] = 1;
        data[28] = 216;
        new Guid("5efc7975-14bc-11cf-9b2b-00aa00573819").ToByteArray().CopyTo(data, 32);
        data[64] = 78;
        data[65] = 6;
        data[70] = 16;
        var change = VskReader.Read(data, (_, id) => id == 216 ? "File.NewProject" : null).Single();
        Assert.AreEqual("Ctrl+Shift+N", change.Key);
        Assert.AreEqual(Shortcut.Global, change.Scope);
        data[0] = 0;
        Assert.ThrowsException<InvalidDataException>(() => VskReader.Read(data, (_, _) => null).ToArray());
    }

    [TestMethod]
    public void ResolveExtensionDefaultsOnlyForRegisteredCommands()
    {
        var absent = SchemeCatalog.LoadProviders(new CodeMaidProvider(null));
        var empty = absent.GetSources(Array.Empty<ShortcutCommand>()).Single();
        Assert.AreEqual(27, empty.Total);
        Assert.AreEqual(0, empty.Available);
        StringAssert.Contains(empty.Location, "KeyAtlas.codemaid.tsv");

        var command = new ShortcutCommand("CodeMaid.CleanupActiveCode", "", Array.Empty<string>());
        var catalog = SchemeCatalog.LoadProviders(new CodeMaidProvider((group, id) =>
            group == new Guid("369b04df-0688-4074-911d-d0d6c6a31632") && id == 0x1200 ? command.Name : null));
        var commands = new[] { command };
        Assert.AreEqual(2, catalog.GetSources(commands).Single().Available);
        Assert.AreEqual(0, Candidate.Query(commands, absent, "Ctrl+M, Ctrl+Space", "", false, null).Count);
        Assert.AreEqual(command.Name, Candidate.Query(commands, catalog, "Ctrl+M, Ctrl+Space", "", false, null).Single().Id);
    }

    [DataTestMethod]
    [DataRow("Ctrl+M, Ctrl+空格键", "Ctrl+M, Ctrl+Space")]
    [DataRow("Ctrl+选项卡", "Ctrl+Tab")]
    [DataRow("Ctrl+左箭头", "Ctrl+Left Arrow")]
    public void MatchLocalizedGestureAcrossSources(string localized, string canonical)
    {
        var catalog = new SchemeCatalog();
        catalog.Add(localized, "Example", "VS");
        catalog.Add(canonical, "Example", "VS");
        Assert.AreEqual(1, catalog.Find(canonical).Count());
        Assert.AreEqual(canonical, Shortcut.CanonicalGesture(localized));
        Assert.AreEqual(canonical, Shortcut.CanonicalGesture(canonical));
    }

    [TestMethod]
    public void ReimportUpdatesPathAndCounts()
    {
        var catalog = new SchemeCatalog();
        foreach (var path in new[] { "old.vssettings", "new.vssettings" })
        {
            using var input = new MemoryStream(Encoding.UTF8.GetBytes("<x><Shortcut Command='My.Command'>Ctrl+N</Shortcut></x>"));
            catalog.Import(input, "custom", path);
        }
        var row = catalog.GetSources(Array.Empty<ShortcutCommand>()).Single();
        Assert.AreEqual("new.vssettings", row.Location);
        Assert.AreEqual(SourceKind.Import, row.Kind);
        Assert.AreEqual(1, row.Total);
    }

    [DataTestMethod]
    [DataRow(2052, null, true)]
    [DataRow(4100, "auto", true)]
    [DataRow(1028, "auto", false)]
    [DataRow(1041, "auto", false)]
    [DataRow(0, null, false)]
    [DataRow(1033, "zh-hans", true)]
    [DataRow(2052, "en", false)]
    public void FollowVisualStudioLanguage(int locale, string preference, bool expected)
    {
        Assert.AreEqual(expected, LocalizedText.UseChinese(locale, preference));
    }

    [TestMethod]
    public void LanguageSwitchPreservesBindingIdentity()
    {
        try
        {
            var cmd = new ShortcutCommand("File.NewFile", "", new[] { "Global::Ctrl+N" });
            LocalizedText.SelectLanguage(true);
            Assert.AreEqual("新建文件", cmd.Title);
            Assert.AreEqual("全局", Shortcut.ScopeTitle(Shortcut.Global));
            LocalizedText.SelectLanguage(false);
            Assert.AreEqual("New File", cmd.Title);
            Assert.AreEqual("Global::Ctrl+N", cmd.Keys.Single());
        }
        finally { LocalizedText.SelectLanguage(false); }
    }
}
