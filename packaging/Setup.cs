using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

[assembly: AssemblyTitle("KeyFlip Setup")]
[assembly: AssemblyProduct("KeyFlip")]
[assembly: AssemblyVersion("1.1.0.0")]
[assembly: AssemblyFileVersion("1.1.0.0")]

namespace KeyFlip.Packaging
{
    internal static class Setup
    {
        internal const string Product = "KeyFlip";
        internal static readonly Assembly Self = Assembly.GetExecutingAssembly();
        internal static readonly string Version = Self.GetName().Version.ToString(3);
        internal static readonly string Folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", Product);
        internal static readonly string App = Path.Combine(Folder, Product + ".exe");
        internal static readonly string Uninstaller = Path.Combine(Folder, "Uninstall.exe");

        [STAThread]
        private static int Main(string[] args)
        {
            try
            {
                using (var gate = new Mutex(false, @"Local\" + Product + ".Setup"))
                {
                    try
                    {
                        if (!gate.WaitOne(0)) throw new InvalidOperationException("Setup is already running.");
                    }
                    catch (AbandonedMutexException) { }
                    try
                    {
                        bool uninstall = Same(Self.Location, Uninstaller);
                        if (Array.Exists(args, a => Same(a, "/uninstall")) && !uninstall)
                            throw new InvalidOperationException("Please start removal from Windows Settings.");
                        var view = new SetupView(uninstall);
                        view.Show();
                        return view.Completed ? 0 : 1;
                    }
                    finally { gate.ReleaseMutex(); }
                }
            }
            catch (Exception error)
            {
                MessageBox.Show(error.GetBaseException().Message, Product + " Setup",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                return 2;
            }
        }

        internal static bool Same(string a, string b)
        {
            return String.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }
    }

    internal sealed class SetupView
    {
        private readonly Window window;
        private readonly Button proceed;
        private readonly Button dismiss;
        private readonly TextBlock problem;
        private readonly CheckBox desktop;
        private readonly bool uninstall;
        private bool arabic = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ar";
        internal bool Completed { get; private set; }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        internal SetupView(bool remove)
        {
            uninstall = remove;
            using (Stream markup = Setup.Self.GetManifestResourceStream("Setup.xaml"))
                window = (Window)XamlReader.Load(markup);
            using (Stream resource = Setup.Self.GetManifestResourceStream("App.ico"))
            {
                var icon = new IconBitmapDecoder(resource, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                BitmapFrame best = icon.Frames[0];
                foreach (var frame in icon.Frames)
                    if (frame.PixelWidth > best.PixelWidth) best = frame;
                window.Icon = best;
                ((Image)window.FindName("Logo")).Source = best;
            }
            window.SourceInitialized += delegate
            {
                int dark = 1;
                DwmSetWindowAttribute(new WindowInteropHelper(window).Handle, 20, ref dark, 4);
            };
            ((TextBlock)window.FindName("Release")).Text = "Version " + Setup.Version + "    /    Windows x64";
            ((TextBlock)window.FindName("Destination")).Text = Setup.Folder;
            proceed = (Button)window.FindName("Continue");
            dismiss = (Button)window.FindName("Dismiss");
            problem = (TextBlock)window.FindName("Problem");
            desktop = (CheckBox)window.FindName("Desktop");
            proceed.Click += Proceed;
            ((Button)window.FindName("LanguageSwitch")).Click += delegate { arabic = !arabic; Translate(); };
            if (remove)
            {
                ((FrameworkElement)window.FindName("Options")).Visibility = Visibility.Collapsed;
                proceed.IsDefault = false;
                proceed.Background = new SolidColorBrush(Color.FromRgb(255, 166, 161));
            }
            Translate();
        }

        private string T(string en, string ar) { return arabic ? ar : en; }

        private void Translate()
        {
            window.Title = Setup.Product + T(" Setup", "  |  التثبيت");
            window.FlowDirection = arabic ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            ((Button)window.FindName("LanguageSwitch")).Content = T("العربية", "English");
            ((TextBlock)window.FindName("FolderLabel")).Text = T("Install location", "مجلد التثبيت");
            desktop.Content = T("Add a desktop shortcut", "إضافة اختصار على سطح المكتب");
            dismiss.Content = Completed ? T("Close", "إغلاق") : T("Cancel", "إلغاء");
            if (Completed && uninstall)
            {
                Describe(T("Uninstalled", "تمت إزالة البرنامج"),
                    T("Your saved data will be available if you reinstall " + Setup.Product + ".", "بياناتك المحفوظة بتكون متاحة لو ثبّت البرنامج مرة ثانية."));
            }
            else if (Completed)
            {
                Describe(T(Setup.Product + " is ready", "تم التثبيت"),
                    T("You can open the app now or find it in the Start menu.", "تقدر تفتح البرنامج الحين أو تلقاه في قائمة ابدأ."));
                proceed.Content = T("Open ", "فتح ") + Setup.Product;
            }
            else if (uninstall)
            {
                Describe(T("Uninstall " + Setup.Product + "?", "إزالة " + Setup.Product + "؟"),
                    T("This removes the app and its shortcuts. Your saved data and preferences will stay on this PC.",
                    "بيتم حذف البرنامج واختصاراته وبتبقى بياناتك وإعداداتك على الجهاز."));
                proceed.Content = T("Uninstall", "إزالة");
            }
            else
            {
                Describe(T("Install for this account", "تثبيت لهذا الحساب"),
                    T("Open " + Setup.Product + " from the Start menu after installation. Administrator access is not required.",
                    "بعد التثبيت تقدر تفتح البرنامج من قائمة ابدأ. التثبيت ما يحتاج صلاحيات مسؤول."));
                proceed.Content = T("Install", "تثبيت");
            }
        }

        internal void Show() { window.ShowDialog(); }

        private void Describe(string title, string detail)
        {
            ((TextBlock)window.FindName("Headline")).Text = title;
            ((TextBlock)window.FindName("Detail")).Text = detail;
        }

        private void Proceed(object sender, RoutedEventArgs args)
        {
            try
            {
                problem.Visibility = Visibility.Collapsed;
                if (Completed)
                {
                    if (!uninstall)
                        Process.Start(new ProcessStartInfo(Setup.App)
                        {
                            UseShellExecute = false, WorkingDirectory = Setup.Folder
                        });
                    window.Close();
                    return;
                }

                Installation.Apply(uninstall, desktop.IsChecked == true);
                Completed = true;
                ((FrameworkElement)window.FindName("Options")).Visibility = Visibility.Collapsed;
                Translate();
                if (uninstall)
                {
                    proceed.Visibility = Visibility.Collapsed;
                    dismiss.Margin = new Thickness(0);
                }
            }
            catch (Exception error)
            {
                problem.Text = error.GetBaseException().Message;
                problem.Visibility = Visibility.Visible;
            }
        }
    }

    // Replacements stay on the destination volume. Restore earlier files on
    // failure and never delete entire folders or user data recursively.
    internal sealed class FileChanges : IDisposable
    {
        private readonly Stack<Action> undo = new Stack<Action>();
        private readonly List<string> backups = new List<string>();
        private bool finished;

        private static string Sibling(string path)
        {
            return Path.Combine(Path.GetDirectoryName(path),
                Guid.NewGuid().ToString("N") + Path.GetExtension(path));
        }

        internal void Write(string target, Action<string> stage)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            string next = Sibling(target);
            try
            {
                stage(next);
                if (File.Exists(target))
                {
                    string previous = Sibling(target);
                    File.Replace(next, target, previous);
                    undo.Push(() => File.Replace(previous, target, null));
                    backups.Add(previous);
                }
                else
                {
                    File.Move(next, target);
                    undo.Push(() => File.Delete(target));
                }
            }
            finally { TryDelete(next); }
        }

        internal void Remove(string target, string temporary = null)
        {
            if (!File.Exists(target)) return;
            string saved = temporary ?? Sibling(target);
            File.Move(target, saved);
            undo.Push(() => File.Move(saved, target));
            backups.Add(saved);
        }

        private static void TryDelete(string file)
        {
            try { File.Delete(file); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        internal void Commit() { finished = true; }

        public void Dispose()
        {
            if (finished)
            {
                foreach (string saved in backups) TryDelete(saved);
            }
            else
            {
                foreach (Action step in undo)
                {
                    try { step(); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
        }
    }

    internal static class Installation
    {
        private const string Software = @"Software\Microsoft\Windows\CurrentVersion\";
        private const string Entry = Software + @"Uninstall\" + Setup.Product;
        private const string Startup = Software + "Run";

        private static string Shortcut(Environment.SpecialFolder which)
        {
            string folder = Environment.GetFolderPath(which);
            if (String.IsNullOrEmpty(folder)) throw new IOException("Windows could not locate your shortcuts folder.");
            return Path.Combine(folder, Setup.Product + ".lnk");
        }

        // Inspect the target before updating or removing a same-named link.
        private static bool Link(string path, bool save)
        {
            Type type = Type.GetTypeFromProgID("WScript.Shell", true);
            dynamic shell = Activator.CreateInstance(type);
            try
            {
                dynamic link = shell.CreateShortcut(path);
                try
                {
                    if (save)
                    {
                        link.TargetPath = Setup.App;
                        link.WorkingDirectory = Setup.Folder;
                        link.Description = Setup.Product;
                        link.IconLocation = Setup.App + ",0";
                        link.Save();
                    }
                    return Setup.Same((string)link.TargetPath, Setup.App);
                }
                finally { Marshal.ReleaseComObject(link); }
            }
            finally { Marshal.ReleaseComObject(shell); }
        }

        private static void UpdateShortcut(FileChanges files, string path, bool remove)
        {
            if (File.Exists(path) && !Link(path, false))
            {
                if (remove) return;
                throw new IOException("A different shortcut already uses " + path + ". Rename it and try again.");
            }
            if (remove) files.Remove(path);
            else files.Write(path, next => Link(next, true));
        }

        private static void CheckTarget(bool remove)
        {
            if (Directory.Exists(Setup.Folder) &&
                (File.GetAttributes(Setup.Folder) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("The destination is a link or redirected folder. Use the portable version here.");

            using (var entry = Registry.CurrentUser.OpenSubKey(Entry))
            {
                if (entry == null)
                {
                    if (remove) throw new IOException("The installation record could not be found.");
                    if (File.Exists(Setup.App) || File.Exists(Setup.Uninstaller))
                        throw new IOException("An unmanaged copy already exists here. Move it before installing.");
                }
                else if (!Setup.Same(entry.GetValue("InstallLocation") as string, Setup.Folder) ||
                         !Setup.Same(entry.GetValue("UninstallString") as string, UninstallCommand))
                    throw new IOException("Another installation is registered under this name.");
            }

            if (!File.Exists(Setup.App)) return;
            try
            {
                using (File.Open(Setup.App, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
            }
            catch (IOException)
            {
                throw new IOException("Exit " + Setup.Product + " from the system tray and try again.");
            }
            catch (UnauthorizedAccessException)
            {
                throw new IOException("Exit " + Setup.Product + " and check that you can write to its install folder.");
            }
        }

        private static string UninstallCommand { get { return "\"" + Setup.Uninstaller + "\" /uninstall"; } }

        private static void Install(FileChanges files, bool desktop)
        {
            files.Write(Setup.App, next =>
            {
                using (Stream payload = Setup.Self.GetManifestResourceStream("Payload"))
                using (Stream output = new FileStream(next, FileMode.CreateNew, FileAccess.Write))
                    payload.CopyTo(output);
            });
            files.Write(Setup.Uninstaller, next => File.Copy(Setup.Self.Location, next));
            UpdateShortcut(files, Shortcut(Environment.SpecialFolder.Programs), false);
            if (desktop) UpdateShortcut(files, Shortcut(Environment.SpecialFolder.DesktopDirectory), false);

            using (var entry = Registry.CurrentUser.CreateSubKey(Entry))
            {
                entry.SetValue("InstallLocation", Setup.Folder);
                entry.SetValue("UninstallString", UninstallCommand);
                entry.SetValue("DisplayName", Setup.Product);
                entry.SetValue("DisplayIcon", Setup.App);
                entry.SetValue("DisplayVersion", Setup.Version);
                if (desktop) entry.SetValue("DesktopShortcut", 1, RegistryValueKind.DWord);
                entry.SetValue("NoModify", 1, RegistryValueKind.DWord);
                entry.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                var bytes = new FileInfo(Setup.App).Length + new FileInfo(Setup.Uninstaller).Length;
                entry.SetValue("EstimatedSize", (int)((bytes + 1023) / 1024), RegistryValueKind.DWord);
            }
        }

        private static void Remove(FileChanges files)
        {
            UpdateShortcut(files, Shortcut(Environment.SpecialFolder.Programs), true);
            using (var entry = Registry.CurrentUser.OpenSubKey(Entry))
            {
                if (entry != null && Object.Equals(entry.GetValue("DesktopShortcut"), 1))
                    UpdateShortcut(files, Shortcut(Environment.SpecialFolder.DesktopDirectory), true);
            }
            files.Remove(Setup.App);
            // Windows keeps the running image open. Move it to a unique temp
            // file so a locked copy can be reclaimed by normal temp cleanup.
            string temp = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Temp");
            Directory.CreateDirectory(temp);
            if (Setup.Same(Directory.GetCurrentDirectory(), Setup.Folder))
                Directory.SetCurrentDirectory(temp);
            files.Remove(Setup.Uninstaller, Path.Combine(temp, Setup.Product + "-" + Guid.NewGuid().ToString("N") + ".tmp"));
            using (var run = Registry.CurrentUser.OpenSubKey(Startup, true))
            {
                if (run != null)
                {
                    string current = run.GetValue(Setup.Product) as string;
                    string own = "\"" + Setup.App + "\"";
                    if (Setup.Same(current, own) || Setup.Same(current, own + " --tray"))
                        run.DeleteValue(Setup.Product, false);
                }
            }
            Registry.CurrentUser.DeleteSubKey(Entry, false);
        }

        internal static void Apply(bool remove, bool desktop)
        {
            CheckTarget(remove);
            using (var files = new FileChanges())
            {
                if (remove) Remove(files);
                else Install(files, desktop);
                files.Commit();
            }
            if (remove)
            {
                try { Directory.Delete(Setup.Folder, false); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
