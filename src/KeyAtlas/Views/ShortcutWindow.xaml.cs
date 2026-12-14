using System.Diagnostics;
using System.IO;
using KeyAtlas.Core;
using static KeyAtlas.Core.LocalizedText;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;


namespace KeyAtlas;

public partial class ShortcutWindow : Window
{
    private readonly DteBindings store;
    private readonly Dictionary<string, HashSet<string>> history = new(StringComparer.OrdinalIgnoreCase);
    private List<ShortcutCommand> commands = new();
    private string key = "";
    private string firstStroke;
    private bool recording;
    private bool busy;
    private bool closed;
    private BindingPlan lastChange;
    private string lastKey;

    private SchemeCatalog catalog = new();
    private readonly Dictionary<string, string> imports = new(StringComparer.OrdinalIgnoreCase);
    private readonly string preferences;
    private bool expanded;
    private string preference = "auto";
    internal bool OpenKeyboardRequested { get; private set; }

    internal ShortcutWindow(DteBindings store)
    {
        this.store = store;
        InitializeComponent();
        Closed += (sender, args) => closed = true;

        WindowTheme.Apply(this);
        preferences = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "KeyAtlas", store.Instance, "language.txt");
        try
        {
            if (File.Exists(preferences)) preference = File.ReadAllText(preferences).Trim();
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException) { }
        ApplyLanguage();
        StateChanged += (sender, args) =>
        {
            bool full = WindowState == WindowState.Maximized;
            Outline.Margin = new Thickness(full ? 8 : 0);
            MaximizeButton.Content = full ? "\uE923" : "\uE922";
        };
    }

    private void MaximizeClick(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Normal ? WindowState.Maximized : WindowState.Normal;

    private void SettingsClick(object sender, RoutedEventArgs e)
    {
        var settings = new GuideWindow(catalog, commands, preference, store.LocaleId) { Owner = this };
        settings.ShowDialog();
        if (preference != settings.Preference) ChangeLanguage(settings.Preference);
    }

    private void KeyboardClick(object sender, RoutedEventArgs e)
    {
        OpenKeyboardRequested = true;
        Close();
    }

    private const string RepositoryUrl = "https://github.com/JasonGrass/VisualStudio.KeyAtlas";
    private const string SponsorUrl = RepositoryUrl;
    private void GitHubClick(object sender, RoutedEventArgs e) => OpenLink(RepositoryUrl);
    private void SponsorClick(object sender, RoutedEventArgs e) => OpenLink(SponsorUrl);

    private void OpenLink(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (Exception error) { SetStatus(L.ExternalError.ToString() + " " + error.Message, true); }
    }

    // 显式提供字符串内容及样式，避免 VS 宿主将本地化值呈现为空白提示。
    private void ApplyLanguage()
    {
        SelectLanguage(UseChinese(store.LocaleId, preference));
        DataContext = L;
        SetTip(Import, L.ImportHelp.ToString());
        SetTip(Refresh, L.RefreshHelp.ToString());
        SetTip(Undo, L.UndoHelp.ToString());
        SetTip(Save, L.SaveHelp.ToString());
    }

    private void SetTip(Button button, string message)
    {
        ToolTipService.SetShowOnDisabled(button, true);
        ToolTipService.SetInitialShowDelay(button, 350);
        ToolTipService.SetShowDuration(button, 15000);
        button.ToolTip = new ToolTip
        {
            Style = (Style)FindResource("ActionTip"),
            Content = message,
            Placement = System.Windows.Controls.Primitives.PlacementMode.Top,
            VerticalOffset = -6
        };
    }

    private void ChangeLanguage(string value)
    {
        string selected = (Results.SelectedValue as ShortcutCommand)?.Name;
        preference = value;
        ApplyLanguage();
        if (key.Length == 0) GestureLabel.Text = L.Click.ToString();
        ResetScopes();
        Filter();
        if (selected != null) Results.SelectedValue = commands.Find(c => c.Name == selected);
        if (key.Length == 0 && Search.Text.Length == 0 && !expanded) StartRecording();
        SetStatus(Stats);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(preferences));
            File.WriteAllText(preferences, preference);
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
        {
            SetStatus(error.Message, true);
        }
    }

    private string Stats => L.Commands.ToString() + "  " + commands.Count.ToString("N0")
        + "    ·    " + L.Sources.ToString() + "  " + (catalog.SourceCount + 1);

    private void ResetScopes()
    {
        string scope = ScopeSelector.SelectedValue as string;
        ScopeSelector.ItemsSource = new[] { Shortcut.All, Shortcut.Global, "Text Editor", "XAML Designer", "Solution Explorer" }
            .Concat(commands.SelectMany(c => c.Keys).Select(Shortcut.Scope).OrderBy(value => value))
            .Distinct(StringComparer.OrdinalIgnoreCase).Select(id => new { Label = Shortcut.ScopeTitle(id), Id = id }).ToArray();
        ScopeSelector.SelectedValue = scope;
        if (ScopeSelector.SelectedIndex < 0) ScopeSelector.SelectedIndex = 0;
    }

    // 仅保留当前窗口中的引用，不把用户的设置文件或路径写入索引。
    private void ImportClick(object sender, RoutedEventArgs e)
    {
        var picker = new Microsoft.Win32.OpenFileDialog { Filter = "Visual Studio (*.vssettings)|*.vssettings", Title = L.Import.ToString() };
        if (picker.ShowDialog(this) != true) return;
        string baseLabel = "📄 " + Path.GetFileName(picker.FileName);
        string label = baseLabel;
        for (int i = 2; imports.TryGetValue(label, out var path) && !Shortcut.Equal(path, picker.FileName); i++)
            label = baseLabel + " (" + i + ")";
        try
        {
            using var input = File.OpenRead(picker.FileName);
            catalog.Import(input, label, picker.FileName);
            imports[label] = picker.FileName;
            Filter();
            SetStatus(L.Imported.ToString() + "  " + label);
        }
        catch (Exception error)
        {
            SetStatus(L.ImportFail.ToString() + " " + error.Message, true);
        }
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        StartRecording();
        await Reload();
    }

    private async void RefreshClick(object sender, RoutedEventArgs e) => await Reload();

    private async Task Reload()
    {
        if (busy) return;
        busy = true;
        SettingsButton.IsEnabled = Import.IsEnabled = Refresh.IsEnabled = Save.IsEnabled = Undo.IsEnabled = false;
        SetStatus(L.Reading.ToString());
        try
        {
            commands = await store.LoadAsync(() => closed);
            if (closed) return;
            catalog = store.LoadCatalog();
            foreach (var item in imports)
            {
                try
                {
                    using var input = File.OpenRead(item.Value);
                    catalog.Import(input, item.Key, item.Value);
                }
                catch (Exception) { catalog.Skipped.Add(item.Value); }
            }
            ResetScopes();
            if (catalog.Skipped.Count == 0) SetStatus(Stats);
            else SetStatus(L.Skipped.ToString() + " " + string.Join(", ", catalog.Skipped.Select(Path.GetFileName)), true);
        }
        catch (Exception error)
        {
            commands.Clear();
            SetStatus(L.ReadError.ToString() + " " + error.Message, true);
        }
        finally
        {
            busy = false;
            SettingsButton.IsEnabled = Import.IsEnabled = Refresh.IsEnabled = true;
            Undo.IsEnabled = lastChange != null;
            Filter();
        }
    }

    private void SetStatus(string text, bool warning = false)
    {
        Status.Text = text;
        Status.SetResourceReference(ForegroundProperty, warning ? "Warning" : "Muted");
    }

    private void SearchChanged(object sender, TextChangedEventArgs e) => Filter();

    private void SearchKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Down && Results.Items.Count > 0)
        {
            Results.SelectedIndex = 0;
            Results.Focus();
            Results.UpdateLayout();
            (Results.ItemContainerGenerator.ContainerFromIndex(0) as ListBoxItem)?.Focus();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            Search.Clear();
            StartRecording();
            e.Handled = true;
        }
    }


    private void ExampleClick(object sender, RoutedEventArgs e)
    {
        key = (string)((Button)sender).Tag;
        Chord.IsChecked = key.Contains(", ");
        expanded = false;
        EndRecording();
        Search.Clear();
        Filter();
        Search.Focus();
    }

    private void ExpandClick(object sender, RoutedEventArgs e)
    {
        expanded = !expanded;
        Filter();
        if (expanded) Search.Focus();
        else if (key.Length == 0) StartRecording();
    }

    private void Filter()
    {
        if (busy || Results == null || closed) return;
        var query = Search.Text.Trim();
        Hint.Visibility = query.Length == 0 ? Visibility.Visible : Visibility.Hidden;
        var owners = commands.SelectMany(c => c.Keys.Where(k => Shortcut.Equal(Shortcut.Gesture(k), key))
            .Select(k => Shortcut.ScopeTitle(Shortcut.Scope(k)) + "\n" + c.Title)).ToList();
        Owners.Text = key.Length == 0 ? L.Initial.ToString() : owners.Count == 0 ? L.Free.ToString() : string.Join("\n\n", owners);
        history.TryGetValue(key, out var previous);
        bool welcome = key.Length == 0 && query.Length == 0 && !expanded;
        Welcome.Visibility = welcome ? Visibility.Visible : Visibility.Collapsed;
        Results.Visibility = welcome ? Visibility.Collapsed : Visibility.Visible;
        var rows = welcome ? new List<Candidate>() : Candidate.Query(commands, catalog, key, query, expanded, previous);
        Results.ItemsSource = rows;
        if (rows.Count > 0) Results.ScrollIntoView(rows[0]);
        bool narrow = key.Length > 0 && query.Length == 0 && !expanded;
        CountLabel.Text = welcome ? "" : (narrow ? L.Related : L.Commands).ToString() + "  " + rows.Count.ToString("N0");
        Expand.Visibility = query.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        Expand.Content = expanded ? (key.Length == 0 ? L.HideAll : L.Collapse).ToString() : "+   " + L.Expand.ToString();
        EmptyLabel.Text = narrow ? L.NoRelated.ToString() : L.NoMatches.ToString();
        EmptyLabel.Visibility = !welcome && rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        RefreshPlan();
    }

    private void ScopeChanged(object sender, SelectionChangedEventArgs e) => UpdateSelectionStatus();
    private void SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateSelectionStatus();

    // 切换候选或范围时立即提示未保存的操作，避免沿用上次的成功提示。
    private void UpdateSelectionStatus()
    {
        var pending = RefreshPlan();
        if (busy || Status == null || commands.Count == 0) return;
        if (pending != null)
            SetStatus(L.Pending.ToString() + "   " + key + "  →  " + ((ShortcutCommand)Results.SelectedValue).Title);
        else
            SetStatus(Stats);
    }

    private BindingPlan RefreshPlan()
    {
        if (Save == null || busy) return null;
        Save.IsEnabled = false;
        Preview.SetResourceReference(ForegroundProperty, "Muted");
        if (recording || key.Length == 0 || !(ScopeSelector.SelectedValue is string scope))
        {
            Preview.Text = L.Intro.ToString();
            return null;
        }
        if (!(Results.SelectedValue is ShortcutCommand selected))
        {
            Preview.Text = L.Choose.ToString() + "   ·   " + key;
            return null;
        }
        var plan = new BindingPlan(commands, key, scope, selected.Name);
        Preview.Text = plan.Preview.Count == 0 ? L.NoChange.ToString() : string.Join("\n", plan.Preview);
        if (plan.HasPrefixConflict)
        {
            Preview.SetResourceReference(ForegroundProperty, "Warning");
            Preview.Text = L.Conflict.ToString() + "\n" + Preview.Text;
            return null;
        }
        Save.IsEnabled = plan.After.Count > 0;
        return Save.IsEnabled ? plan : null;
    }

    private void SaveClick(object sender, RoutedEventArgs e)
    {
        var plan = RefreshPlan();
        if (plan == null) return;
        Apply(plan, false);
    }

    private void UndoClick(object sender, RoutedEventArgs e)
    {
        if (lastChange != null) Apply(lastChange, true);
    }

    private void Apply(BindingPlan plan, bool undo)
    {
        var changedKey = undo ? lastKey : key;
        var from = undo ? plan.After : plan.Before;
        var to = undo ? plan.Before : plan.After;
        try
        {
            BindingEdit.Apply(store, from, to);
            if (!history.TryGetValue(changedKey, out var entries))
                history[changedKey] = entries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            entries.UnionWith(from.Keys);
            lastChange = undo ? null : plan;
            lastKey = changedKey;
            Undo.IsEnabled = !undo;
            commands = commands.Select(c => to.TryGetValue(c.Name, out var keys)
                ? c.WithKeys(keys) : c).ToList();
            key = changedKey;
            EndRecording();
            Search.Clear();
            Filter();
            SetStatus(changedKey + "  " + (undo ? L.Restored : L.Saved).ToString());
        }
        catch (Exception error)
        {
            SetStatus(error.Message, true);
        }
    }

    private void CloseClick(object sender, RoutedEventArgs e) => Close();
}
