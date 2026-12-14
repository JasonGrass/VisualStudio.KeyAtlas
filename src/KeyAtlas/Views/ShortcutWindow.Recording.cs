using System.Windows;
using System.Windows.Input;
using static KeyAtlas.Core.LocalizedText;

namespace KeyAtlas;

/// <summary>在录入按钮持有焦点时捕获按键，保留 Tab 导航与 Esc 取消。</summary>
public partial class ShortcutWindow
{
    private void StartRecording()
    {
        if (!busy && commands.Count > 0) SetStatus(L.Continue.ToString());
        recording = true;
        firstStroke = null;
        Recorder.Focus();
        GestureLabel.Text = Chord.IsChecked == true ? L.First.ToString() : L.Recording.ToString();
        RefreshPlan();
    }

    private void RecordClick(object sender, RoutedEventArgs e) => StartRecording();

    private void RecordLostFocus(object sender, KeyboardFocusChangedEventArgs e) => EndRecording();

    private void EndRecording()
    {
        if (recording && !busy && commands.Count > 0) SetStatus(Stats);
        recording = false;
        firstStroke = null;
        GestureLabel.Text = key.Length == 0 ? L.Click.ToString() : key;
        RefreshPlan();
    }

    private void ClearClick(object sender, RoutedEventArgs e)
    {
        Search.Clear();
        key = "";
        expanded = false;
        Filter();
        StartRecording();
    }

    private void RecordKey(object sender, KeyEventArgs e)
    {
        if (!recording) return;
        var pressed = e.Key == Key.System ? e.SystemKey : e.Key;
        if (pressed == Key.Tab && (Keyboard.Modifiers & ~ModifierKeys.Shift) == 0) return;
        e.Handled = true;
        if (pressed == Key.Escape)
        {
            EndRecording();
            Search.Focus();
            return;
        }
        if (e.IsRepeat || pressed is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift
            or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin) return;

        var stroke = FormatKey(pressed, Keyboard.Modifiers, firstStroke != null);
        if (stroke == null)
        {
            GestureLabel.Text = L.InvalidKey.ToString();
            return;
        }
        if (Chord.IsChecked == true && firstStroke == null)
        {
            firstStroke = stroke;
            GestureLabel.Text = stroke + ", …";
            return;
        }
        expanded = false;
        key = firstStroke == null ? stroke : firstStroke + ", " + stroke;
        EndRecording();
        Search.Clear();
        Filter();
        Search.Focus();
    }

    // 输出 DTE 使用的按键文本，避免将 WPF 的 D1、OemPlus 等枚举名直接写入绑定表。
    private static string FormatKey(Key pressed, ModifierKeys mods, bool second)
    {
        if (mods.HasFlag(ModifierKeys.Windows)) return null;
        string value = pressed switch
        {
            >= Key.A and <= Key.Z => pressed.ToString(),
            >= Key.D0 and <= Key.D9 => (pressed - Key.D0).ToString(),
            >= Key.F1 and <= Key.F24 => pressed.ToString(),
            Key.Space => "Space", Key.Enter => "Enter", Key.Tab => "Tab",
            Key.Back => "Bkspce", Key.Insert => "Ins", Key.Delete => "Del",
            Key.Home => "Home", Key.End => "End", Key.PageUp => "PgUp", Key.PageDown => "PgDn",
            Key.Up or Key.Down or Key.Left or Key.Right => pressed + " Arrow",
            Key.OemPlus => "=", Key.OemMinus => "-", Key.OemPeriod => ".", Key.OemComma => ",",
            Key.OemQuestion => "/", Key.OemSemicolon => ";", Key.OemQuotes => "'",
            Key.OemOpenBrackets => "[", Key.OemCloseBrackets => "]", Key.OemPipe => "\\", Key.OemTilde => "\u0060",
            _ => null
        };
        if (value == null || (!second && value.Length == 1 && (mods & (ModifierKeys.Control | ModifierKeys.Alt)) == 0))
            return null;
        if ((mods & ModifierKeys.Alt) != 0) value = "Alt+" + value;
        if ((mods & ModifierKeys.Shift) != 0) value = "Shift+" + value;
        if ((mods & ModifierKeys.Control) != 0) value = "Ctrl+" + value;
        return value;
    }
}
