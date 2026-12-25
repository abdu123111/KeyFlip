using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace KeyFlip
{
    internal sealed class MainView : Shell
    {
        SelectionHotkey shortcut;
        ModifierKeys mods = ModifierKeys.Control;
        Key key = Key.Space;
        bool paused, shifted, conflict;
        FlipDirection direction;
        string input = "";
        TextBox source, result;
        TextBlock sourceHint, resultHint, sourceLabel, resultLabel, sourceCount, resultCount;
        Button copy, clear, sample;
        Border shortcutHost;
        TextBlock zoomLabel;
        int zoom = 100;
        Button from, to, swap;
        Popup picker;
        protected override bool CloseToTrayDefault { get { return true; } }
        protected override string Footer { get { return T("KeyFlip maps physical US English and Arabic 101 keys. It only checks selected text when you press the shortcut. The converter keeps no history.",
            "يحوّل KeyFlip النص حسب مواقع مفاتيح الإنجليزية الأمريكية والعربية 101. يقرأ التحديد عند ضغط الاختصار فقط، ولا يحفظ سجل للنصوص."); } }

        protected override void SizeWindow()
        {
            Win.Width = 774; Win.Height = 420;
            Win.MinWidth = 588; Win.MinHeight = 324;
        }
        protected override void InitializeData()
        {
            if (!int.TryParse(Get("Zoom", "100"), out zoom) || zoom < 70 || zoom > 200) zoom = 100;
            paused = Flag("Paused", false); shifted = Flag("Shifted", false);
            if (!Enum.TryParse(Get("Modifiers", "Control"), out mods) || !Enum.TryParse(Get("Key", "Space"), out key)
                || !Valid(mods, key))
            { mods = ModifierKeys.Control; key = Key.Space; }
            if (!Enum.TryParse(Get("Direction", "Auto"), out direction) || !Enum.IsDefined(typeof(FlipDirection), direction))
                direction = FlipDirection.Auto;
        }
        protected override void Connected(IntPtr hwnd)
        {
            shortcut = new SelectionHotkey(hwnd) { Direction = direction, Shifted = shifted };
            shortcut.Completed += Completed;
            if (!paused) conflict = !shortcut.TryRegister(mods, key);
            RefreshShortcut();
            if (conflict) Balloon(T("Shortcut in use. Open KeyFlip to choose another.", "الاختصار مستخدم. افتح KeyFlip لاختيار اختصار ثاني."));
        }
        protected override void Cleanup() { if (shortcut != null) shortcut.Dispose(); }
        protected override void TrayItems(Forms.ContextMenuStrip menu)
        {
            menu.Items.Add(paused || conflict ? T("Enable shortcut", "تفعيل الاختصار") : T("Pause shortcut", "إيقاف الاختصار"),
                null, delegate { SetEnabled(paused || conflict); });
        }
        protected override void ExtraSettings(StackPanel card)
        {
            card.Children.Add(Setting(T("Global shortcut", "اختصار التحويل"), T("Select the text first, then press and release the keys.", "حدّد النص أولاً، ثم اضغط الاختصار وارفع يدك عن المفاتيح."),
                ActionButton(KeyLabel(mods, key), "edit", ChooseShortcut)));
            card.Children.Add(Rule());
            string title = T("Map Shift combinations", "تحويل مفاتيح Shift");
            card.Children.Add(Setting(title, T("Treat capitals as shifted keys for accents and symbols. Off treats them as lowercase.", "يحوّل الأحرف الكبيرة إلى حركات ورموز حسب تخطيط المفاتيح. عند إيقافه تُعامل كأحرف صغيرة."),
                Toggle(title, shifted, delegate(bool on) { shifted = on; shortcut.Shifted = on; SaveOption("Shifted", on); UpdateText(); })));
            card.Children.Add(Rule());
        }
        void Completed(FlipStatus status)
        {
            if (status == FlipStatus.Success) return;
            string msg;
            switch (status)
            {
                case FlipStatus.NoSelection: msg = T("Select some editable text first.", "حدّد النص اللي تبي تحوّله أولاً."); break;
                case FlipStatus.NoChange: msg = T("No change. Try choosing a conversion direction.", "ما تغيّر النص. جرّب تحديد اتجاه التحويل."); break;
                case FlipStatus.ReadOnly: msg = T("Protected or read-only field.", "هذا الحقل محمي أو للقراءة فقط."); break;
                case FlipStatus.FocusChanged: msg = T("The active field changed. Select the text again.", "تغيّر الحقل النشط. حدّد النص من جديد."); break;
                case FlipStatus.ShortcutBlocked: msg = T("Release the shortcut keys and try again.", "ارفع يدك عن المفاتيح وجرّب مرة ثانية."); break;
                case FlipStatus.TooLong: msg = T("Selection too long. Paste it in KeyFlip instead.", "التحديد طويل. الصق النص داخل KeyFlip."); break;
                default: msg = T("Can't verify this selection. Paste the text into KeyFlip.", "تعذّر التحقق من التحديد. الصق النص داخل KeyFlip."); break;
            }
            if (Win.IsActive) Notice(msg, true); else Balloon(msg);
        }
        void SetEnabled(bool enabled)
        {
            if (enabled) conflict = !shortcut.TryRegister(mods, key);
            else { shortcut.Pause(); conflict = false; }
            paused = !enabled;
            SaveOption("Paused", paused);
            RefreshShortcut();
            if (conflict) BringBack();
        }
        static bool Valid(ModifierKeys m, Key k)
        {
            return (m & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Windows)) != 0 &&
                (m & ~(ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Shift | ModifierKeys.Windows)) == 0 &&
                (k == Key.Space || (k >= Key.A && k <= Key.Z) || (k >= Key.D0 && k <= Key.D9) || (k >= Key.F1 && k <= Key.F11));
        }
        static string KeyLabel(ModifierKeys m, Key k)
        {
            var parts = new List<string>();
            if (m.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
            if (m.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
            if (m.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
            if (m.HasFlag(ModifierKeys.Windows)) parts.Add("Win");
            parts.Add(k >= Key.D0 && k <= Key.D9 ? k.ToString().Substring(1) : k.ToString());
            return string.Join(" + ", parts);
        }
        void ChooseShortcut()
        {
            shortcut.Pause();
            ModifierKeys newMods = mods; Key newKey = key;
            var label = Text(KeyLabel(mods, key), 20, Accent, true);
            label.FlowDirection = FlowDirection.LeftToRight; label.HorizontalAlignment = HorizontalAlignment.Center;
            var feedback = Text("", 13, Bad, false, true);
            var cancel = ActionButton(T("Cancel", "إلغاء"), null, Dismiss);
            var save = ActionButton(T("Save shortcut", "حفظ الاختصار"), "check", delegate
            {
                if (!shortcut.TryRegister(newMods, newKey))
                {
                    feedback.Text = T("That shortcut is in use. Try another.", "الاختصار محجوز. جرّب اختصار ثاني."); return;
                }
                mods = newMods; key = newKey; conflict = false; paused = false;
                SaveOption("Modifiers", mods.ToString()); SaveOption("Key", key.ToString()); SaveOption("Paused", false);
                Dismiss();
            }, true);
            var reset = Click(Text(T("Use default", "الافتراضي"), 13, Accent, true), "Ctrl + Space", delegate
            {
                newMods = ModifierKeys.Control; newKey = Key.Space; label.Text = KeyLabel(newMods, newKey); feedback.Text = "";
            });
            var actions = Row(cancel, Space(save, 8));
            actions.HorizontalAlignment = HorizontalAlignment.Right;
            var form = Col(Text(T("Change shortcut", "تغيير الاختصار"), 22, Bright, true),
                Space(Text(T("Press Ctrl, Alt or Win with a letter, number, Space or F1–F11. You can add Shift.", "اضغط Ctrl أو Alt أو Win مع حرف، رقم، مسافة أو F1–F11. تقدر تضيف Shift."), 14, Secondary, false, true), 0, 10, 0, 20),
                Box(label, Paper, 4, Outline, 14), Space(feedback, 0, 7, 0, 8), Pair(reset, actions));
            form.Focusable = true;
            form.PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                Key k = e.Key == Key.System ? e.SystemKey : e.Key;
                var m = Keyboard.Modifiers;
                if (k == Key.Escape || k == Key.Tab || (m == ModifierKeys.None && (k == Key.Enter || k == Key.Space))) return;
                e.Handled = true;
                if (Valid(m, k))
                {
                    newMods = m; newKey = k; label.Text = KeyLabel(m, k); feedback.Text = "";
                }
            };
            Overlay.IsVisibleChanged += AfterShortcut;
            Dialog(form, 452);
            form.Focus();
        }
        void AfterShortcut(object s, DependencyPropertyChangedEventArgs e)
        {
            if (Overlay.IsVisible) return;
            Overlay.IsVisibleChanged -= AfterShortcut;
            if (!paused) conflict = !shortcut.TryRegister(mods, key);
            if (SettingsOpen) ChangeView(true);
            RefreshShortcut();
        }
        protected override void HeaderTools(StackPanel tools)
        {
            if (SettingsOpen) return;
            var pin = Tool(Win.Topmost ? "unpin" : "pin", Win.Topmost ? T("Unpin", "إلغاء التثبيت") : T("Always on top", "البقاء في المقدمة"),
                delegate { Win.Topmost = !Win.Topmost; ChangeView(false); }, 32, Win.Topmost ? Accent : Bright);
            tools.Children.Add(Space(pin, 0, 0, 3));
        }
        void RefreshShortcut()
        {
            bool running = !paused && !conflict;
            string txt = conflict ? T("Shortcut in use", "الاختصار محجوز") :
                running ? T("Shortcut", "الاختصار") : T("Paused", "متوقف");
            var keyname = Text(KeyLabel(mods, key), 13, conflict ? Bad : Bright, true);
            keyname.FlowDirection = FlowDirection.LeftToRight;
            var edit = Click(Row(Space(Text(txt, 12, conflict ? Bad : Secondary), 0, 0, 9), keyname,
                Space(Icon("edit", 12, Quiet), 8)), T("Edit shortcut", "تغيير الاختصار"), ChooseShortcut, 28);
            edit.Padding = new Thickness(5,0,5,0);
            edit.ToolTip = T("Change the keyboard shortcut", "تغيير اختصار التحويل");
            var toggle = Toggle(T("Quick flip", "التحويل السريع"), running, SetEnabled);
            toggle.ToolTip = running ? T("Pause shortcut", "إيقاف الاختصار") : T("Enable shortcut", "تفعيل الاختصار");
            shortcutHost.Child = Row(toggle, Space(edit, 2));
            RefreshTray();
        }
        protected override void Commands(KeyEventArgs e)
        {
            if (Keyboard.Modifiers != ModifierKeys.Control) return;
            if (e.Key == Key.OemPlus || e.Key == Key.Add) ChangeZoom(10);
            else if (e.Key == Key.OemMinus || e.Key == Key.Subtract) ChangeZoom(-10);
            else if (e.Key == Key.D0 || e.Key == Key.NumPad0) ChangeZoom(0);
            else return;
            e.Handled = true;
        }
        void ChangeZoom(int amount)
        {
            zoom = amount == 0 ? 100 : Math.Max(70, Math.Min(200, zoom + amount));
            source.FontSize = result.FontSize = 22 * zoom / 100.0;
            zoomLabel.Text = zoom + "%";
            SaveOption("Zoom", zoom.ToString());
        }
        protected override void Home()
        {
            var page = Rows(46, 1, -1, 1, 42);
            var toolbar = Columns(-1, 46, -1);
            from = Click(null, T("Source layout", "تخطيط الإدخال"), delegate { OpenPicker(false); }, 34);
            to = Click(null, T("Result layout", "تخطيط النتيجة"), delegate { OpenPicker(true); }, 34);
            from.HorizontalAlignment = HorizontalAlignment.Right; to.HorizontalAlignment = HorizontalAlignment.Left;
            from.Padding = to.Padding = new Thickness(14,0,14,0);
            swap = Tool("flip", T("Swap layouts and text", "تبديل اللغتين والنص"), Swap, 32, Bright);
            swap.HorizontalAlignment = HorizontalAlignment.Center;
            sourceLabel = Text("", 14, Bright, true); resultLabel = Text("", 14, Bright, true);
            from.Content = Row(sourceLabel, Space(Icon("down", 10), 10));
            to.Content = Row(resultLabel, Space(Icon("down", 10), 10));
            Put(toolbar, from); Put(toolbar, swap, 0, 1); Put(toolbar, to, 0, 2);
            Put(page, Space(toolbar, 0, 0, 0, 4));
            Put(page, Rule(), 1);
            var panes = Columns(-1, 1, -1);
            Put(panes, Editor(false)); Put(panes, new Border { Background = B(Line) }, 0, 1);
            Put(panes, Editor(true), 0, 2);
            panes.PreviewMouseWheel += delegate(object sender, MouseWheelEventArgs e)
            {
                if (Keyboard.Modifiers != ModifierKeys.Control) return;
                ChangeZoom(e.Delta > 0 ? 10 : -10); e.Handled = true;
            };
            Put(page, panes, 2); Put(page, Rule(), 3);
            shortcutHost = Box(null, "Transparent", 0);
            zoomLabel = Text(zoom + "%", 12, Secondary); zoomLabel.FlowDirection = FlowDirection.LeftToRight;
            var reset = Click(zoomLabel, T("Reset zoom", "الحجم الافتراضي"), delegate { ChangeZoom(0); }, 27);
            reset.Width = 46;
            var zoomRow = Row(Tool("minus", T("Zoom out", "تصغير النص"), delegate { ChangeZoom(-10); }, 27),
                reset, Tool("add", T("Zoom in", "تكبير النص"), delegate { ChangeZoom(10); }, 27));
            zoomRow.FlowDirection = FlowDirection.LeftToRight;
            Put(page, Space(Pair(shortcutHost, Row(zoomRow,
                Space(new Border { Background = B(Outline), Height = 15, Width = 1 }, 10,0,8), LanguageButton())), 13, 0, 8), 4);
            Put(Body, page);
            source.Text = input; source.CaretIndex = source.Text.Length;
            source.TextChanged += delegate { input = source.Text; UpdateText(); };
            RefreshShortcut(); UpdateText();
            Win.Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(delegate { if (Win.IsActive && !SettingsOpen && !Overlay.IsVisible) source.Focus(); }));
        }

        void SetDirection(FlipDirection mode)
        {
            direction = mode;
            if (shortcut != null) shortcut.Direction = mode;
            SaveOption("Direction", mode.ToString());
            UpdateText(); source.Focus();
        }
        void Swap()
        {
            var mode = direction == FlipDirection.Auto ? LayoutConverter.Detect(input) : direction;
            if (mode == FlipDirection.Auto) return;
            string previous = result.Text;
            if (direction != FlipDirection.Auto)
                SetDirection(mode == FlipDirection.ToArabic ? FlipDirection.ToEnglish : FlipDirection.ToArabic);
            source.Text = previous; source.CaretIndex = source.Text.Length; source.Focus();
        }
        void OpenPicker(bool output)
        {
            if (picker != null && picker.IsOpen) { picker.IsOpen = false; return; }
            var list = Col(); list.FlowDirection = Reading;
            var menu = new Popup { PlacementTarget = output ? to : from, Placement = PlacementMode.Bottom,
                VerticalOffset = 4, StaysOpen = false, AllowsTransparency = true, PopupAnimation = PopupAnimation.Fade };
            picker = menu;
            var options = output ? new[] { FlipDirection.Auto, FlipDirection.ToArabic, FlipDirection.ToEnglish }
                : new[] { FlipDirection.Auto, FlipDirection.ToEnglish, FlipDirection.ToArabic };
            Button chosen = null;
            foreach (var choice in options)
            {
                bool active = choice == direction;
                string caption = choice == FlipDirection.Auto ? T("Auto detect", "كشف تلقائي") :
                    (choice == FlipDirection.ToArabic) == output ? T("Arabic", "العربية") : T("English", "الإنجليزية");
                var line = Columns(28, -1);
                if (active) Put(line, Icon("check", 14, Accent));
                Put(line, Space(Text(caption, 14), 4), 0, 1);
                var option = Click(line, caption, delegate { menu.IsOpen = false; SetDirection(choice); },
                    34, active ? Shade : "Transparent");
                option.Width = 176; option.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                if (active) chosen = option;
                list.Children.Add(option);
            }
            KeyboardNavigation.SetDirectionalNavigation(list, KeyboardNavigationMode.Cycle);
            KeyboardNavigation.SetTabNavigation(list, KeyboardNavigationMode.Cycle);
            list.PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Escape) { menu.IsOpen = false; e.Handled = true; source.Focus(); }
            };
            menu.Child = Box(list, Surface, 7, Outline, 4);
            list.Resources[typeof(Button)] = Win.FindResource(typeof(Button));
            list.Resources["TextBrush"] = B(Bright); list.Resources["HoverBrush"] = B(Hover);
            menu.Opened += delegate { if (chosen != null) chosen.Focus(); };
            menu.IsOpen = true;
        }
        Border Editor(bool output)
        {
            var table = Rows(-1, 52);
            var field = new TextBox { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, FontSize = 22 * zoom / 100d,
                VerticalContentAlignment = VerticalAlignment.Top, IsReadOnly = output, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                IsUndoEnabled = !output, UndoLimit = 50, IsInactiveSelectionHighlightEnabled = true };
            AutomationProperties.SetName(field, output ? T("Converted text", "النص الناتج") : T("Input text", "النص الأصلي"));
            var hint = Text(output ? T("Converted text", "النص المحوّل") : T("Type or paste text", "اكتب أو الصق النص"), 20, Quiet, false, true);
            hint.VerticalAlignment = VerticalAlignment.Top; hint.IsHitTestVisible = false;
            var center = new Grid(); Put(center, field); Put(center, Space(hint, 2));
            Put(table, Space(center, 20, 18, 20, 5));
            var count = Text("", 12, Quiet);
            if (!output)
            {
                source = field; sourceHint = hint; sourceCount = count;
                var paste = ActionButton(T("Paste", "لصق"), "paste", delegate
                {
                    try
                    {
                        var text = Clipboard.GetText();
                        if (string.IsNullOrEmpty(text)) { Notice(T("No text in the clipboard.", "ما فيه نص بالحافظة."), true); return; }
                        source.Text = text; source.CaretIndex = text.Length; source.Focus();
                    }
                    catch (Exception) { Notice(T("Clipboard unavailable.", "الحافظة غير متاحة."), true); }
                }, false, 32);
                clear = Tool("close", T("Clear", "مسح النص"), delegate { source.Clear(); source.Focus(); }, 32);
                sample = Click(Text(T("Try an example", "جرّب مثال"), 13, Accent), T("Example", "مثال"), delegate
                { source.Text = direction == FlipDirection.ToEnglish ? "اثممخ" : "hgsghl ugd;l"; source.CaretIndex = source.Text.Length; source.Focus(); }, 32);
                sample.Padding = new Thickness(9,0,9,0);
                Put(table, Space(Pair(Row(paste, Space(clear,5)), Row(sample, count)), 18, 0, 17, 6), 1);
            }
            else
            {
                result = field; resultHint = hint; resultCount = count;
                copy = ActionButton(T("Copy", "نسخ"), "copy", delegate
                {
                    try { Clipboard.SetText(result.Text); Notice(T("Copied", "تم النسخ")); }
                    catch (Exception) { Notice(T("Clipboard unavailable.", "الحافظة غير متاحة."), true); }
                }, true, 32);
                Put(table, Space(Pair(count, copy), 17, 0, 18, 6), 1);
            }
            return Box(table, output ? EditSurface : Paper, 0);
        }
        string CharacterCount(int n)
        {
            if (n == 0) return "";
            return T(n.ToString("N0") + (n == 1 ? " character" : " characters"), "الأحرف " + n.ToString("N0"));
        }
        void UpdateText()
        {
            if (source == null) return;
            var mode = direction == FlipDirection.Auto ? LayoutConverter.Detect(input) : direction;
            bool unknown = mode == FlipDirection.Auto, toArabic = mode == FlipDirection.ToArabic;
            var detected = direction == FlipDirection.Auto ? T(" (auto)", " (تلقائي)") : "";
            sourceLabel.Text = unknown ? T("Auto detect", "كشف تلقائي") : (toArabic ? T("English", "الإنجليزية") : T("Arabic", "العربية")) + detected;
            resultLabel.Text = unknown ? T("Arabic or English", "العربية أو الإنجليزية") : toArabic ? T("Arabic", "العربية") : T("English", "الإنجليزية");
            swap.IsEnabled = !unknown;
            source.FlowDirection = unknown ? Reading : toArabic ? FlowDirection.LeftToRight : FlowDirection.RightToLeft;
            result.FlowDirection = unknown ? Reading : toArabic ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            result.Text = LayoutConverter.Convert(input, direction, shifted);
            bool empty = input.Length == 0;
            sourceCount.Text = CharacterCount(input.Length); resultCount.Text = CharacterCount(result.Text.Length);
            sourceHint.Visibility = resultHint.Visibility = sample.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
            clear.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
            copy.IsEnabled = !empty;
        }
    }
}
