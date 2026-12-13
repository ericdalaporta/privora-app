using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace Privora.App
{
    /// <summary>Small factory helpers so code-built UI stays consistent and accessible.</summary>
    public static class Ui
    {
        public static TextBlock H1(string text)
        {
            var t = new TextBlock { Text = text, FontFamily = Theme.Display, FontSize = 30, FontWeight = FontWeights.SemiBold, Foreground = Theme.Text, Margin = new Thickness(0, 0, 0, 6), TextWrapping = TextWrapping.Wrap };
            AutomationProperties.SetHeadingLevel(t, AutomationHeadingLevel.Level1);
            return t;
        }

        public static TextBlock H2(string text)
        {
            var t = new TextBlock { Text = text, FontFamily = Theme.Display, FontSize = 19, FontWeight = FontWeights.SemiBold, Foreground = Theme.Text, Margin = new Thickness(0, 22, 0, 8), TextWrapping = TextWrapping.Wrap };
            AutomationProperties.SetHeadingLevel(t, AutomationHeadingLevel.Level2);
            return t;
        }

        public static TextBlock P(string text)
        {
            return new TextBlock { Text = text, FontSize = 14, Foreground = Theme.Text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8), LineHeight = 21 };
        }

        public static TextBlock Muted(string text)
        {
            return new TextBlock { Text = text, FontSize = 13, Foreground = Theme.Muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) };
        }

        public static TextBlock Strong(string text)
        {
            return new TextBlock { Text = text, FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = Theme.Text, TextWrapping = TextWrapping.Wrap };
        }

        private static Button Btn(string text, string styleKey, string automationId, RoutedEventHandler onClick)
        {
            var b = new Button { Content = text };
            var style = Application.Current != null ? Application.Current.TryFindResource(styleKey) as Style : null;
            if (style != null) b.Style = style;
            else { b.Padding = new Thickness(12, 6, 12, 6); b.Margin = new Thickness(0, 0, 8, 0); b.MinHeight = 32; }
            AutomationProperties.SetName(b, text.Replace("_", ""));
            if (automationId != null) AutomationProperties.SetAutomationId(b, automationId);
            if (onClick != null) b.Click += onClick;
            return b;
        }

        public static Button Primary(string text, string id, RoutedEventHandler onClick) { return Btn(text, "Primary", id, onClick); }
        public static Button Secondary(string text, string id, RoutedEventHandler onClick) { return Btn(text, "Secondary", id, onClick); }
        public static Button DangerBtn(string text, string id, RoutedEventHandler onClick) { return Btn(text, "Danger", id, onClick); }
        public static Button Quiet(string text, string id, RoutedEventHandler onClick) { return Btn(text, "Quiet", id, onClick); }

        /// <summary>Large clickable tile: a title, a short line and an optional status line.</summary>
        public static Button Tile(string title, string line, string status, Brush statusBrush, string id, RoutedEventHandler onClick)
        {
            return Tile(title, line, status, statusBrush, id, null, null, onClick);
        }

        public static Button Tile(string title, string line, string status, Brush statusBrush, string id, string statusId, string statusName, RoutedEventHandler onClick)
        {
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = title, FontFamily = Theme.Display, FontSize = 21, FontWeight = FontWeights.SemiBold, Foreground = Theme.Text, TextWrapping = TextWrapping.Wrap });
            sp.Children.Add(new TextBlock { Text = line, FontSize = 14, Foreground = Theme.Muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0), LineHeight = 20 });
            if (status != null)
            {
                var st = new TextBlock { Text = status, FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = statusBrush ?? Theme.Accent, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 14, 0, 0) };
                if (statusId != null) AutomationProperties.SetAutomationId(st, statusId);
                if (statusName != null) AutomationProperties.SetName(st, statusName);
                sp.Children.Add(st);
            }
            var b = new Button { Content = sp };
            var style = Application.Current != null ? Application.Current.TryFindResource("Tile") as Style : null;
            if (style != null) b.Style = style; else b.Padding = new Thickness(16);
            AutomationProperties.SetName(b, title + ". " + line + (status != null ? ". " + status : ""));
            if (id != null) AutomationProperties.SetAutomationId(b, id);
            if (onClick != null) b.Click += onClick;
            return b;
        }

        /// <summary>Friendly empty state: what is missing and the one action that fixes it.</summary>
        public static Border Empty(string title, string body, Button action)
        {
            var sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Left, MaxWidth = 560 };
            sp.Children.Add(new TextBlock { Text = title, FontFamily = Theme.Display, FontSize = 20, FontWeight = FontWeights.SemiBold, Foreground = Theme.Text, TextWrapping = TextWrapping.Wrap });
            sp.Children.Add(new TextBlock { Text = body, FontSize = 14, Foreground = Theme.Muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 14), LineHeight = 20 });
            if (action != null) { action.HorizontalAlignment = HorizontalAlignment.Left; sp.Children.Add(action); }
            var b = new Border { Background = Theme.Surface, BorderBrush = Theme.Border, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Padding = new Thickness(28, 24, 28, 24), Margin = new Thickness(0, 8, 0, 12), Child = sp };
            AutomationProperties.SetName(b, title + ". " + body);
            return b;
        }

        /// <summary>A real sequence of steps (numbered because order matters).</summary>
        public static FrameworkElement Step(int n, string title, UIElement body)
        {
            var g = new Grid { Margin = new Thickness(0, 0, 0, 18) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            var dot = new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(15), Background = Theme.AccentSoft, VerticalAlignment = VerticalAlignment.Top,
                Child = new TextBlock { Text = n.ToString(), Foreground = Theme.Accent, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            AutomationProperties.SetName(dot, "Passo " + n);
            g.Children.Add(dot);
            var sp = new StackPanel();
            var h = new TextBlock { Text = title, FontSize = 16, FontWeight = FontWeights.SemiBold, Foreground = Theme.Text, Margin = new Thickness(0, 4, 0, 8), TextWrapping = TextWrapping.Wrap };
            AutomationProperties.SetHeadingLevel(h, AutomationHeadingLevel.Level2);
            sp.Children.Add(h);
            if (body != null) sp.Children.Add(body);
            Grid.SetColumn(sp, 1);
            g.Children.Add(sp);
            return g;
        }

        public static StackPanel Row(params UIElement[] children)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 6) };
            foreach (var c in children) p.Children.Add(c);
            return p;
        }

        public static StackPanel Stack(params UIElement[] children)
        {
            var p = new StackPanel();
            foreach (var c in children) p.Children.Add(c);
            return p;
        }

        public static Border Card(UIElement content)
        {
            return new Border
            {
                Background = Theme.Surface, BorderBrush = Theme.Border, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12), Padding = new Thickness(20, 16, 20, 16), Margin = new Thickness(0, 0, 0, 12), Child = content
            };
        }

        public enum Tone { Info, Warn, Danger, Accent }

        public static Border Callout(Tone tone, string title, string body)
        {
            Brush bg, fg;
            switch (tone)
            {
                case Tone.Warn: bg = Theme.WarnSoft; fg = Theme.Warn; break;
                case Tone.Danger: bg = Theme.DangerSoft; fg = Theme.Danger; break;
                case Tone.Accent: bg = Theme.AccentSoft; fg = Theme.Accent; break;
                default: bg = Theme.InfoSoft; fg = Theme.Info; break;
            }
            var sp = new StackPanel();
            if (title != null) sp.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, Foreground = fg, FontSize = 14, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 4) });
            sp.Children.Add(new TextBlock { Text = body, Foreground = Theme.Text, FontSize = 14, TextWrapping = TextWrapping.Wrap, LineHeight = 20 });
            var b = new GroupBorder { Background = bg, BorderBrush = fg, BorderThickness = new Thickness(4, 0, 0, 0), CornerRadius = new CornerRadius(4), Padding = new Thickness(14, 10, 14, 10), Margin = new Thickness(0, 4, 0, 12), Child = sp };
            AutomationProperties.SetName(b, title ?? body);
            return b;
        }

        /// <summary>A Border that UI Automation (and Narrator) sees as a named group, so callouts can be found and announced.</summary>
        public sealed class GroupBorder : Border
        {
            protected override System.Windows.Automation.Peers.AutomationPeer OnCreateAutomationPeer() { return new GroupPeer(this); }
        }

        private sealed class GroupPeer : System.Windows.Automation.Peers.FrameworkElementAutomationPeer
        {
            public GroupPeer(FrameworkElement owner) : base(owner) { }
            protected override System.Windows.Automation.Peers.AutomationControlType GetAutomationControlTypeCore() { return System.Windows.Automation.Peers.AutomationControlType.Group; }
            protected override string GetClassNameCore() { return "Callout"; }
        }

        /// <summary>Label + control, with the accessible name and access key wired.</summary>
        public static FrameworkElement Field(string label, Control control, string help)
        {
            var sp = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            var lbl = new Label { Content = label, Target = control, Padding = new Thickness(0, 0, 0, 4), FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = Theme.Text };
            sp.Children.Add(lbl);
            sp.Children.Add(control);
            string plain = label.Replace("_", "");
            AutomationProperties.SetName(control, plain);
            AutomationProperties.SetLabeledBy(control, lbl);
            if (help != null)
            {
                sp.Children.Add(new TextBlock { Text = help, FontSize = 12.5, Foreground = Theme.Muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) });
                AutomationProperties.SetHelpText(control, help);
            }
            return sp;
        }

        public static TextBox Input(string id, string value)
        {
            var t = new TextBox { Text = value ?? "" };
            if (id != null) AutomationProperties.SetAutomationId(t, id);
            return t;
        }

        public static TextBox MultiInput(string id, string value, int lines)
        {
            var t = Input(id, value);
            t.AcceptsReturn = true;
            t.TextWrapping = TextWrapping.Wrap;
            t.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            t.MinHeight = 22 * lines;
            t.MaxHeight = 22 * lines * 3;
            return t;
        }

        public static ComboBox Choice<T>(string id, IEnumerable<T> values, Func<T, string> label, T selected)
        {
            var c = new ComboBox();
            if (id != null) AutomationProperties.SetAutomationId(c, id);
            foreach (var v in values)
            {
                var item = new ComboBoxItem { Content = label(v), Tag = v };
                AutomationProperties.SetName(item, label(v));
                c.Items.Add(item);
                if (EqualityComparer<T>.Default.Equals(v, selected)) c.SelectedItem = item;
            }
            if (c.SelectedIndex < 0 && c.Items.Count > 0) c.SelectedIndex = 0;
            return c;
        }

        public static T Selected<T>(ComboBox c)
        {
            var item = c.SelectedItem as ComboBoxItem;
            return item == null ? default(T) : (T)item.Tag;
        }

        public static ScrollViewer Scroll(UIElement content)
        {
            return new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false };
        }

        /// <summary>Columns of identical width (the widest child sets it) with a 16px gap.</summary>
        public static Panel EqualColumns(int n) { return new GapGrid { Columns = n }; }

        private sealed class GapGrid : System.Windows.Controls.Primitives.UniformGrid
        {
            protected override void OnVisualChildrenChanged(DependencyObject added, DependencyObject removed)
            {
                base.OnVisualChildrenChanged(added, removed);
                var fe = added as FrameworkElement;
                if (fe != null) fe.Margin = new Thickness(0, 0, 16, 0);
            }
        }

        public static FrameworkElement PageFrame(UIElement content)
        {
            var inner = new Border { Padding = new Thickness(40, 28, 40, 40), Child = content, MaxWidth = 1040, HorizontalAlignment = HorizontalAlignment.Left };
            return Scroll(inner);
        }

        public static Border Badge(string text, Brush fg, Brush bg)
        {
            return new Border
            {
                Background = bg, BorderBrush = fg, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10),
                Padding = new Thickness(8, 1, 8, 2), Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = text, Foreground = fg, FontSize = 12.5, FontWeight = FontWeights.SemiBold }
            };
        }

        public static ListBoxItem ListItem(string accessibleName, UIElement content, object tag)
        {
            var li = new ListBoxItem { Content = content, Tag = tag, Padding = new Thickness(8, 6, 8, 6), HorizontalContentAlignment = HorizontalAlignment.Stretch };
            AutomationProperties.SetName(li, accessibleName);
            return li;
        }
    }
}
