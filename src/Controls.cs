using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Input;

namespace KeyFlip
{
    internal abstract partial class Shell
    {
        // All UI colors are resolved in one place when creating a view.
        protected static bool Light;
        protected const string Accent = "#6EDAC2", Ink = "#090909", Bright = "#FAFAFA", Secondary = "#D2D2D2",
            Quiet = "#ACACAC", Line = "#3B3B3B", Surface = "#2B2B2B", Raised = "#383838",
            Shade = "#323232", Bad = "#FF9292", Root = "#202020", Paper = "#1B1B1B", Outline = "#4B4B4B",
            Hover = "#12FFFFFF", EditSurface = "#232323";
        static readonly Dictionary<string,string> Day = new Dictionary<string,string>()
        {
            {Accent,"#006E5D"}, {Ink,"#FFFFFF"}, {Bright,"#181818"}, {Secondary,"#414141"}, {Quiet,"#626262"},
            {Line,"#DFDFDF"}, {Surface,"#FCFCFC"}, {Raised,"#FFFFFF"}, {Shade,"#E6E6E6"}, {Bad,"#C42B1C"},
            {Root,"#F3F3F3"}, {Paper,"#FFFFFF"}, {EditSurface,"#F9F9F9"}, {Outline,"#D0D0D0"}, {Hover,"#0B000000"}
        };
        static readonly Dictionary<string, string> Glyphs = new Dictionary<string, string>
        {
            {"close", "\uE8BB"}, {"min", "\uE921"}, {"max", "\uE922"}, {"normal", "\uE923"},
            {"back", "\uE72B"}, {"add", "\uE710"}, {"edit", "\uE70F"}, {"delete", "\uE74D"},
            {"save", "\uE74E"}, {"restore", "\uE768"}, {"refresh", "\uE72C"}, {"undo", "\uE7A7"},
            {"display", "\uE7F4"}, {"layout", "\uECA5"}, {"window", "\uE737"}, {"check", "\uE73E"},
            {"copy", "\uE8C8"}, {"paste", "\uE77F"}, {"flip", "\uE8AB"}, {"right", "\uE72A"},
            {"lock", "\uE72E"}, {"keyboard", "\uE765"}, {"globe", "\uE774"}, {"settings", "\uE713"},
            {"down", "\uE70D"}, {"more", "\uE712"}, {"search", "\uE721"}, {"info", "\uE946"},
            {"sun", "\uE706"}, {"moon", "\uE708"}, {"minus", "\uE738"}, {"pin", "\uE718"},
            {"unpin", "\uE77A"}, {"folder", "\uE8B7"}, {"apps", "\uECAA"}, {"rename", "\uE8AC"},
            {"history", "\uE81C"}, {"play", "\uE768"}, {"pause", "\uE769"}, {"next", "\uE76C"}
        };
        static readonly Dictionary<string, Brush> BrushesByName = new Dictionary<string, Brush>();
        protected static Brush B(string hex)
        {
            string alt;
            if (Light && Day.TryGetValue(hex, out alt)) hex = alt;
            Brush value;
            if (!BrushesByName.TryGetValue(hex, out value))
            {
                value = (Brush)new BrushConverter().ConvertFromString(hex);
                value.Freeze();
                BrushesByName[hex] = value;
            }
            return value;
        }
        protected static TextBlock Icon(string name, double size = 16, string color = Secondary)
        {
            return new TextBlock { Text = Glyphs[name], FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
                FontSize = size, Foreground = B(color), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center,
                FontWeight = FontWeights.Normal, TextAlignment = TextAlignment.Center, FlowDirection = FlowDirection.LeftToRight,
                UseLayoutRounding = false, SnapsToDevicePixels = false, IsHitTestVisible = false };
        }
        protected static TElement Space<TElement>(TElement el, double l, double t = 0, double r = 0, double b = 0) where TElement : FrameworkElement
        {
            el.Margin = new Thickness(l, t, r, b);
            return el;
        }
        protected static TextBlock Text(string value, double size = 14, string color = Bright, bool strong = false, bool wrap = false)
        {
            return new TextBlock { Text = value, FontSize = size, Foreground = B(color),
                FontWeight = strong ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
                TextTrimming = wrap ? TextTrimming.None : TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
        }
        protected static Border Box(UIElement child, string fill = Surface, double radius = 5, string border = null, double padding = 0)
        {
            return new Border { Child = child, Background = B(fill), CornerRadius = new CornerRadius(radius), Padding = new Thickness(padding),
                BorderThickness = new Thickness(border == null ? 0 : 1), BorderBrush = border == null ? null : B(border) };
        }
        protected static StackPanel Stack(bool horizontal, params UIElement[] children)
        {
            var s = new StackPanel { Orientation = horizontal ? Orientation.Horizontal : Orientation.Vertical };
            foreach (var c in children) if (c != null) s.Children.Add(c);
            if (horizontal) s.VerticalAlignment = VerticalAlignment.Center;
            return s;
        }
        protected static StackPanel Row(params UIElement[] children) { return Stack(true, children); }
        protected static StackPanel Col(params UIElement[] children) { return Stack(false, children); }
        // Negative sizes use proportional units. Zero is auto.
        static GridLength Length(double n) { return n == 0 ? GridLength.Auto : n < 0 ? new GridLength(-n, GridUnitType.Star) : new GridLength(n); }
        protected static Grid Columns(params double[] sizes)
        {
            var g = new Grid();
            foreach (double n in sizes) g.ColumnDefinitions.Add(new ColumnDefinition { Width = Length(n) });
            return g;
        }
        protected static Grid Rows(params double[] sizes)
        {
            var g = new Grid();
            foreach (double n in sizes) g.RowDefinitions.Add(new RowDefinition { Height = Length(n) });
            return g;
        }
        protected static void Put(Grid grid, UIElement item, int row = 0, int col = 0)
        {
            Grid.SetRow(item, row); Grid.SetColumn(item, col); grid.Children.Add(item);
        }
        protected static Grid Pair(UIElement left, UIElement right)
        {
            var g = Columns(-1, 0);
            Put(g, left); Put(g, right, 0, 1); return g;
        }
        protected static ScrollViewer Scroll(UIElement content)
        {
            return new ScrollViewer { Content = content, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Focusable = false, PanningMode = PanningMode.VerticalOnly };
        }
        protected static Button Click(UIElement content, string label, Action onClick, double h = 38, string fill = "Transparent", string border = null)
        {
            var btn = new Button { Content = content, Height = h, Background = B(fill), BorderBrush = B(border ?? "Transparent"),
                VerticalAlignment = VerticalAlignment.Center };
            AutomationProperties.SetName(btn, label);
            btn.Click += delegate { onClick(); };
            return btn;
        }
        protected static Button ActionButton(string label, string icon, Action onClick, bool primary = false, double h = 34)
        {
            string color = primary ? Ink : Bright;
            var content = Row(icon == null ? null : Space(Icon(icon, 15, color), 0, 0, 8), Text(label, 14, color, false));
            var b = Click(content, label, onClick, h, primary ? Accent : Raised, primary ? null : Outline);
            b.Padding = new Thickness(16, 0, 16, 0); return b;
        }
        protected static Button Tool(string icon, string label, Action onClick, double size = 34, string color = Secondary)
        {
            var b = Click(Icon(icon, 16, color), label, onClick, size);
            b.Width = size; b.ToolTip = label; ToolTipService.SetInitialShowDelay(b, 280); return b;
        }
        protected static Button Toggle(string name, bool initial, Action<bool> action)
        {
            bool value = initial;
            var b = Click(null, name, delegate {}, 30);
            b.Width = 46;
            Action refresh = delegate
            {
                var dot = new Ellipse { Fill = B(value ? Ink : Secondary), Height = 12, Width = 12,
                    HorizontalAlignment = value ? HorizontalAlignment.Right : HorizontalAlignment.Left, Margin = new Thickness(3) };
                var body = Box(dot, value ? Accent : "Transparent", 10, value ? Accent : Quiet);
                body.Width = 40; body.Height = 20; b.Content = body;
                AutomationProperties.SetItemStatus(b, value ? "On" : "Off");
            };
            refresh(); b.Click += delegate { value = !value; refresh(); action(value); }; return b;
        }
        protected static Border Rule()
        {
            return new Border { Height = 1, Background = B(Line) };
        }
    }
}
