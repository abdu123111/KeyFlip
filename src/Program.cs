using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

[assembly: AssemblyVersion("1.1.0.0")]
[assembly: AssemblyFileVersion("1.1.0.0")]
[assembly: AssemblyTitle("KeyFlip")]
[assembly: AssemblyProduct("KeyFlip")]

namespace KeyFlip
{
    internal static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            bool first;
            using (var signal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\KeyFlip.Open.v1", out first))
            {
                if (!first) { signal.Set(); return; }
                var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
                try
                {
                    var main = new MainView();
                    var win = main.CreateWindow();
                    app.MainWindow = win;
                    var listener = ThreadPool.RegisterWaitForSingleObject(signal, delegate
                    {
                        if (!app.Dispatcher.HasShutdownStarted) app.Dispatcher.BeginInvoke(new Action(main.BringBack));
                    }, null, -1, false);
                    try
                    {
                        main.Connect(args.Length == 1 && args[0] == "--tray");
                        app.Run();
                    }
                    finally { listener.Unregister(null); main.Dispose(); }
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, "KeyFlip", MessageBoxButton.OK, MessageBoxImage.Error);
                    Environment.ExitCode = 1;
                }
            }
        }
    }

    internal abstract partial class Shell : IDisposable
    {
        protected const string Title = "KeyFlip";
        protected Window Win;
        protected Grid Body, ContentLayer, Overlay;
        protected bool Arabic, SettingsOpen, Quitting;
        protected Button SettingsButton;
        readonly Dictionary<string, string> options = new Dictionary<string, string>();
        readonly string settingsFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Title);
        readonly DispatcherTimer toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.4) };
        Border toast;
        Forms.NotifyIcon tray;
        System.Drawing.Icon trayIcon;
        StackPanel tools;
        TextBlock maximizeGlyph;
        protected virtual bool SidebarSettings { get { return false; } }
        protected virtual void HeaderTools(StackPanel panel) { }
        protected abstract bool CloseToTrayDefault { get; }
        protected abstract void SizeWindow();
        protected abstract void Home();
        protected virtual void InitializeData() { }
        protected virtual void Connected(IntPtr hwnd) { }
        protected virtual void Cleanup() { }
        protected virtual void Commands(KeyEventArgs e) { }
        protected virtual void TrayItems(Forms.ContextMenuStrip menu) { }
        protected virtual void ExtraSettings(StackPanel panel) { }
        protected virtual bool CanClose { get { return true; } }
        protected virtual bool CanGoToSettings { get { return true; } }
        protected virtual string Footer { get { return ""; } }
        protected string T(string en, string ar) { return Arabic ? ar : en; }
        protected FlowDirection Reading { get { return Arabic ? FlowDirection.RightToLeft : FlowDirection.LeftToRight; } }

        protected string Get(string key, string fallback)
        {
            string value;
            return options.TryGetValue(key, out value) ? value : fallback;
        }
        protected bool Flag(string key, bool fallback) { return Get(key, fallback ? "1" : "0") == "1"; }
        protected void SaveOption(string key, bool value) { SaveOption(key, value ? "1" : "0"); }
        protected void SaveOption(string key, string value)
        {
            options[key] = value;
            try
            {
                Directory.CreateDirectory(settingsFolder);
                string path = Path.Combine(settingsFolder, "settings.ini"), temp = path + ".tmp";
                using (var writer = new StreamWriter(temp, false))
                    foreach (var item in options) writer.WriteLine(item.Key + "=" + item.Value);
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            catch (Exception) { Notice(T("Could not save settings.", "تعذّر حفظ الإعدادات."), true); }
        }
        void LoadOptions()
        {
            try
            {
                string path = Path.Combine(settingsFolder, "settings.ini");
                if (File.Exists(path))
                    foreach (string line in File.ReadAllLines(path))
                    {
                        int i = line.IndexOf('=');
                        if (i > 0) options[line.Substring(0, i)] = line.Substring(i + 1);
                    }
            }
            catch (Exception) { }
            Arabic = Flag("Arabic", CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ar");
        }

        internal Window CreateWindow()
        {
            LoadOptions();
            bool daylight = false;
            try { daylight = object.Equals(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 0), 1); }
            catch (Exception) { }
            Light = Flag("Light", daylight);
            Assembly exe = Assembly.GetExecutingAssembly();
            using (var stream = exe.GetManifestResourceStream("Main.xaml")) Win = (Window)XamlReader.Load(stream);
            Win.Title = Title;
            SizeWindow();
            Rect work = SystemParameters.WorkArea;
            Win.MinWidth = Math.Min(Win.MinWidth, work.Width);
            Win.MinHeight = Math.Min(Win.MinHeight, work.Height);
            Win.Width = Math.Min(Win.Width, work.Width);
            Win.Height = Math.Min(Win.Height, work.Height);
            using (var icon = exe.GetManifestResourceStream("App.ico"))
            {
                trayIcon = new System.Drawing.Icon(icon, 32, 32);
                Win.Icon = Imaging.CreateBitmapSourceFromHIcon(trayIcon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            }
            WindowChrome.SetWindowChrome(Win, new WindowChrome { CaptionHeight = 36, GlassFrameThickness = new Thickness(0),
                ResizeBorderThickness = new Thickness(6), CornerRadius = new CornerRadius(0), UseAeroCaptionButtons = false });
            var root = new Grid();
            var layout = Rows(40, -1);
            var mark = new Image { Source = Win.Icon, Width = 18, Height = 18 };
            RenderOptions.SetBitmapScalingMode(mark, BitmapScalingMode.HighQuality);
            var name = Text(Title, 12, Bright);
            name.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
            var bar = Pair(Row(mark, Space(name, 10)), tools = Row());
            WindowChrome.SetIsHitTestVisibleInChrome(tools, true);
            Put(layout, Space(bar, 14));
            ContentLayer = new Grid(); Body = new Grid();
            Put(ContentLayer, Body); Put(layout, ContentLayer, 1);
            Put(root, layout);
            Overlay = new Grid { Background = B("#AF080A0E"), Visibility = Visibility.Collapsed };
            Put(root, Overlay);
            toast = Box(null, Raised, 10, Line, 13);
            toast.VerticalAlignment = VerticalAlignment.Bottom; toast.HorizontalAlignment = HorizontalAlignment.Center;
            toast.Visibility = Visibility.Collapsed; toast.MaxWidth = 540;
            toast.Margin = new Thickness(16, 0, 16, 28); toast.IsHitTestVisible = false;
            toastTimer.Tick += delegate { toastTimer.Stop(); toast.Visibility = Visibility.Collapsed; };
            Put(root, toast);
            Win.Content = root;
            Win.StateChanged += delegate
            {
                if (maximizeGlyph != null) maximizeGlyph.Text = Glyphs[Win.WindowState == WindowState.Maximized ? "normal" : "max"];
                root.Margin = Win.WindowState == WindowState.Maximized ? new Thickness(8) : new Thickness(0);
            };
            Win.Closing += delegate(object s, System.ComponentModel.CancelEventArgs e)
            {
                if (!CanClose) { e.Cancel = true; return; }
                if (!Quitting && tray != null && Flag("CloseToTray", CloseToTrayDefault))
                {
                    e.Cancel = true;
                    if (Overlay.IsVisible) Dismiss();
                    Win.Hide();
                    if (!Flag("TrayHintSeen", false))
                    {
                        SaveOption("TrayHintSeen", true);
                        Balloon(T("Still running. Right-click the tray icon to exit.", "البرنامج شغّال بالخلفية. اضغط بزر الفأرة الأيمن على أيقونته بجانب الساعة للخروج."));
                    }
                }
            };
            Win.PreviewKeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (Overlay.IsVisible)
                {
                    if (e.Key == Key.Escape) { Dismiss(); e.Handled = true; }
                    return;
                }
                if (e.Key == Key.Escape && SettingsOpen) { ChangeView(false); e.Handled = true; }
                else if (e.Key == Key.OemComma && Keyboard.Modifiers == ModifierKeys.Control && CanGoToSettings)
                { ChangeView(!SettingsOpen); e.Handled = true; }
                else if (!SettingsOpen) Commands(e);
            };
            InitializeData();
            ChangeView(false);
            return Win;
        }

        public void Connect(bool hidden)
        {
            IntPtr handle = new WindowInteropHelper(Win).EnsureHandle();
            tray = new Forms.NotifyIcon { Icon = trayIcon, Text = Title };
            tray.MouseClick += delegate(object s, Forms.MouseEventArgs e) { if (e.Button == Forms.MouseButtons.Left) BringBack(); };
            tray.BalloonTipClicked += delegate { BringBack(); };
            RefreshTray(); tray.Visible = true;
            Connected(handle);
            if (!hidden) Win.Show();
        }
        protected void RefreshTray()
        {
            if (tray == null) return;
            var menu = new Forms.ContextMenuStrip { RightToLeft = Arabic ? Forms.RightToLeft.Yes : Forms.RightToLeft.No };
            menu.Items.Add(T("Open ", "فتح ") + Title, null, delegate { BringBack(); });
            TrayItems(menu);
            menu.Items.Add(T("Settings", "الإعدادات"), null, delegate
            {
                BringBack(); if (!Overlay.IsVisible && CanGoToSettings) ChangeView(true);
            });
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add(T("Exit", "خروج"), null, delegate { if (CanClose) { Quitting = true; Win.Close(); } });
            var old = tray.ContextMenuStrip; tray.ContextMenuStrip = menu;
            if (old != null) Win.Dispatcher.BeginInvoke(new Action(old.Dispose));
        }
        internal void BringBack()
        {
            if (!Win.IsVisible) Win.Show();
            if (Win.WindowState == WindowState.Minimized) Win.WindowState = WindowState.Normal;
            Win.Activate();
        }
        protected void Balloon(string message)
        {
            if (tray != null && tray.Visible) tray.ShowBalloonTip(3000, Title, message, Forms.ToolTipIcon.Info);
        }
        protected void Notice(string message, bool warning = false)
        {
            toastTimer.Stop();
            toast.Background = B(Raised); toast.BorderBrush = B(Outline);
            toast.FlowDirection = Reading;
            toast.Child = Text(message, 14, warning ? Bad : Accent, true, true);
            toast.Visibility = Visibility.Visible; toastTimer.Start();
        }
        Button Caption(string name, string tooltip, Action action)
        {
            var glyph = Icon(name, 10, Bright);
            glyph.ClearValue(TextBlock.ForegroundProperty);
            if (name == "max")
            {
                maximizeGlyph = glyph;
                if (Win.WindowState == WindowState.Maximized) glyph.Text = Glyphs["normal"];
            }
            var control = Click(glyph, tooltip, action, 40);
            control.Style = (Style)Win.FindResource("Caption"); control.Foreground = B(Bright);
            control.Width = 46; control.IsTabStop = false; control.Tag = name;
            control.VerticalAlignment = VerticalAlignment.Top;
            return control;
        }
        protected Button LanguageButton()
        {
            var lang = Click(Text(T("العربية", "English"), 13, Secondary), "العربية / English", SwitchLanguage, 30);
            lang.Width = 65; return lang;
        }
        protected void ChangeView(bool settings)
        {
            SettingsOpen = settings;
            ContentLayer.FlowDirection = Overlay.FlowDirection = Reading;
            Win.Background = B(Root);
            Win.Resources["TextBrush"] = B(Bright);
            Win.Resources["HoverBrush"] = B(Hover);
            Win.Resources["ThumbBrush"] = B(Quiet);
            Win.Resources["Selection"] = B(Accent);
            tools.Children.Clear();
            HeaderTools(tools);
            SettingsButton = Tool(settings ? "back" : "settings", T(settings ? "Back" : "Settings", settings ? "رجوع" : "الإعدادات"),
                delegate { if (CanGoToSettings) ChangeView(!SettingsOpen); }, 32, Bright);
            if (!SidebarSettings || settings) tools.Children.Add(Space(SettingsButton, 0, 0, 10));
            tools.Children.Add(Caption("min", T("Minimize", "تصغير"), delegate { Win.WindowState = WindowState.Minimized; }));
            tools.Children.Add(Caption("max", T("Maximize / restore", "تكبير أو استعادة"), delegate
            { Win.WindowState = Win.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; }));
            tools.Children.Add(Caption("close", T("Close", "إغلاق"), delegate { Win.Close(); }));
            Body.Children.Clear();
            if (settings) ShowSettings(); else Home();
        }
        void SwitchLanguage()
        {
            if (!CanGoToSettings) return;
            Arabic = !Arabic; SaveOption("Arabic", Arabic);
            ChangeView(SettingsOpen); RefreshTray();
        }
        protected void Dialog(UIElement content, double width = 420)
        {
            Body.IsEnabled = tools.IsEnabled = false;
            Overlay.Children.Clear(); Overlay.Visibility = Visibility.Visible;
            var panel = Box(Scroll(content), Surface, 8, Outline, 22);
            panel.MaxWidth = width; panel.Margin = new Thickness(16);
            panel.VerticalAlignment = VerticalAlignment.Center;
            KeyboardNavigation.SetTabNavigation(panel, KeyboardNavigationMode.Cycle);
            Put(Overlay, panel);
        }
        protected void Dismiss()
        {
            Overlay.Children.Clear(); Overlay.Visibility = Visibility.Collapsed;
            Body.IsEnabled = tools.IsEnabled = true;
        }

        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        string CommandLine { get { return "\"" + Assembly.GetExecutingAssembly().Location + "\" --tray"; } }
        bool StartsWithWindows()
        {
            try { return string.Equals(Registry.GetValue(@"HKEY_CURRENT_USER\" + RunKey, Title, "") as string, CommandLine, StringComparison.OrdinalIgnoreCase); }
            catch (Exception) { return false; }
        }
        void SetStartup(bool enabled)
        {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (enabled) key.SetValue(Title, CommandLine);
                    else if (StartsWithWindows()) key.DeleteValue(Title, false);
                }
            }
            catch (Exception)
            {
                Notice(T("Windows could not update startup settings.", "تعذّر تغيير إعدادات بدء التشغيل."), true);
                ChangeView(true);
            }
        }
        protected Grid Setting(string title, string hint, FrameworkElement action)
        {
            var labels = Col(Text(title, 14, Bright, false), Space(Text(hint, 12, Quiet, false, true), 0, 4));
            labels.VerticalAlignment = VerticalAlignment.Center;
            return Space(Pair(Space(labels, 0, 0, 18), action), 18, 15, 16, 15);
        }
        void ShowSettings()
        {
            var card = Col();
            var dark = T("Dark mode", "الوضع الداكن");
            card.Children.Add(Setting(dark, T("Change the appearance of this app.", "تغيير مظهر البرنامج."), Toggle(dark, !Light, delegate(bool on)
            {
                Light = !on; SaveOption("Light", Light); ChangeView(true);
            })));
            card.Children.Add(Rule());
            card.Children.Add(Setting(T("Language", "لغة الواجهة"), T("English", "العربية"), LanguageButton()));
            card.Children.Add(Rule());
            ExtraSettings(card);
            string start = T("Run at sign-in", "بدء التشغيل مع ويندوز");
            string hide = T("Close to system tray", "الاستمرار في الخلفية");
            card.Children.Add(Setting(start, T("Start quietly in the notification area.", "يفتح البرنامج بجانب الساعة بدون إظهار النافذة."), Toggle(start, StartsWithWindows(), SetStartup)));
            card.Children.Add(Rule());
            card.Children.Add(Setting(hide, T("Keep running when you close the window. Use Exit in the tray menu to quit.", "يبقى البرنامج شغّال بعد إغلاق النافذة. لإيقافه اختر «خروج» من أيقونته بجانب الساعة."),
                Toggle(hide, Flag("CloseToTray", CloseToTrayDefault), delegate(bool on) { SaveOption("CloseToTray", on); })));
            var main = Col(Space(Pair(Text(T("Settings", "الإعدادات"), 26, Bright, true),
                ActionButton(T("Done", "تم"), "check", delegate { ChangeView(false); })), 0, 0, 0, 20),
                Box(card, Surface, 7, Line), Space(Text(Footer, 13, Secondary, false, true), 2, 20),
                Space(Text(Title + "   1.1.0", 12, Quiet), 2, 16));
            main.MaxWidth = 680;
            Put(Body, Scroll(Space(main, 28, 26, 28, 30)));
        }
        public void Dispose()
        {
            Cleanup(); toastTimer.Stop();
            if (tray != null)
            {
                tray.Visible = false;
                if (tray.ContextMenuStrip != null) tray.ContextMenuStrip.Dispose();
                tray.Dispose();
            }
            if (trayIcon != null) trayIcon.Dispose();
        }
    }
}
