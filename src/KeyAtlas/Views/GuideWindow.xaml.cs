using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Controls;
using System.Windows;
using static KeyAtlas.Core.LocalizedText;
using System.Windows.Media;
using KeyAtlas.Core;
using Microsoft.VisualStudio.PlatformUI;

namespace KeyAtlas;

/// <summary>设置与帮助共用侧栏。方案信息只取工作台已读到的内存快照。</summary>
public partial class GuideWindow : Window
{
    private readonly int locale;
    private readonly List<ShortcutCommand> boundCommands;
    private readonly List<SchemeSource> schemes;
    private readonly List<string> skipped;
    internal string Preference { get; private set; }

    internal GuideWindow(SchemeCatalog catalog, List<ShortcutCommand> commands, string preference, int locale)
    {
        this.locale = locale;
        boundCommands = commands.Where(c => c.Keys.Length > 0).ToList();
        schemes = catalog.GetSources(commands).OrderByDescending(s => s.Kind == SourceKind.Import)
            .ThenByDescending(s => s.Kind == SourceKind.Extension).ToList();
        skipped = catalog.Skipped;
        InitializeComponent();
        WindowTheme.Apply(this);
        LanguageSelector.SelectedIndex = preference == "zh-hans" ? 1 : preference == "en" ? 2 : 0;
    }

    private void LanguageChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!(LanguageSelector.SelectedItem is ComboBoxItem selected)) return;
        Preference = (string)selected.Tag;
        SelectLanguage(UseChinese(locale, Preference));
        DataContext = L;
        UpdateSources();
    }

    private void FilterChanged(object sender, TextChangedEventArgs e) => UpdateSources();

    /// <summary>显示实时绑定、快照位置及导入路径。文件读取失败时保留路径便于排查。</summary>
    private void UpdateSources()
    {
        if (SourceList == null) return;
        var rows = new List<SourceRow>
        {
            new SourceRow(L.Live.ToString(), "Visual Studio  ·  EnvDTE.Command.Bindings",
                L.LiveHint.ToString(), boundCommands.Sum(c => c.Keys.Length).ToString("N0") + " " + L.Mappings)
        };
        foreach (var path in skipped)
            rows.Add(new SourceRow(System.IO.Path.GetFileName(path), L.Skipped.ToString(), path, "—"));
        foreach (var source in schemes)
        {
            string kind = source.Kind switch
            {
                SourceKind.Verified => L.Verified.ToString(),
                SourceKind.Local => L.LocalFile.ToString(),
                SourceKind.Import => L.ImportedFile.ToString(),
                SourceKind.Extension => L.ExtensionTable.ToString(),
                _ => L.Snapshot.ToString()
            };
            var title = source.Name == SchemeCatalog.Default ? L.DefaultScheme.ToString() : source.Name;
            rows.Add(new SourceRow(title, kind, source.Location, $"{source.Available:N0} / {source.Total:N0}"));
        }
        var query = SourceFilter.Text.Trim();
        FilterHint.Visibility = query.Length == 0 ? Visibility.Visible : Visibility.Hidden;
        var visible = rows.Where(r => (r.Title + " " + r.Kind + " " + r.Path)
            .IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
        // 根据实际命令名称检索扩展绑定，不要求维护厂商前缀名单。
        if (query.Length > 0)
        {
            foreach (var command in boundCommands.Where(c => c.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0))
                visible.Add(new SourceRow(command.Name, L.Live.ToString(), command.Summary, command.Keys.Length.ToString()));
        }
        SourceList.ItemsSource = visible;
        NoSource.Visibility = SourceList.Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (visible.Count > 0) SourceList.ScrollIntoView(visible[0]);
    }

    private sealed class SourceRow
    {
        public string Title { get; }
        public string Kind { get; }
        public string Path { get; }
        public string Count { get; }

        public SourceRow(string title, string kind, string path, string count)
        {
            Title = title;
            Kind = kind;
            Path = path;
            Count = count;
        }
    }

    private void CloseClick(object sender, RoutedEventArgs e) => Close();
}

internal static class WindowTheme
{
    public static void Apply(Window window)
    {
        window.Width = System.Math.Min(window.Width, SystemParameters.WorkArea.Width - 20);
        window.Height = System.Math.Min(window.Height, SystemParameters.WorkArea.Height - 20);
        void SetBrush(string name, string color) =>
            window.Resources[name] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));

        var background = VSColorTheme.GetThemedColor(EnvironmentColors.ToolWindowBackgroundColorKey);
        if (background.GetBrightness() < 0.5)
        {
            SetBrush("Surface", "#20232D");
            SetBrush("Side", "#191C25");
            SetBrush("Ink", "#F0F2FA");
            SetBrush("Muted", "#B2BDD2");
            SetBrush("Line", "#41475B");
            SetBrush("Accent", "#B8AAFF");
            SetBrush("Tint", "#383251");
            SetBrush("Hover", "#303544");
            SetBrush("Warning", "#FFBD8D");
        }
    }
}
