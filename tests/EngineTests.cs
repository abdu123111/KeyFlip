using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace KeyFlip.Tests
{
    internal static class EngineTests
    {
        private static int checks;

        [STAThread]
        public static int Main(string[] args)
        {
            try
            {
                ConverterCases();
                GuardCases();
                if (Array.IndexOf(args, "--controls") >= 0) ControlCases();
                Console.WriteLine("KeyFlip passed {0} checks.", checks);
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                return 1;
            }
        }

        private static void Equal<T>(T expected, T actual, string reason)
        {
            if (!object.Equals(expected, actual))
                throw new Exception(string.Format("{0}: expected <{1}>, got <{2}>.", reason, expected, actual));
            ++checks;
        }

        private static void ConverterCases()
        {
            const FlipDirection ar = FlipDirection.ToArabic, en = FlipDirection.ToEnglish;
            Equal("", LayoutConverter.Convert(null), "Null input");
            Equal("", LayoutConverter.Convert(""), "Empty input");
            Equal("السلام عليكم", LayoutConverter.Convert("hgsghl ugd;l"), "English to Arabic");
            Equal("hello world", LayoutConverter.Convert("اثممخ صخقمي"), "Arabic to English");
            Equal("السلام عليكم", LayoutConverter.Convert("HGSGHL UGD;L"), "Caps Lock");
            Equal("hgsbl ugd;l", LayoutConverter.Convert("السلام عليكم"), "Canonical lam-alef");
            Equal("b", LayoutConverter.Convert("ﻻ"), "Presentation form lam-alef");
            Equal("BBGGTTbb", LayoutConverter.Convert("ﻵﻶﻷﻸﻹﻺﻻﻼ", en, true), "All lam-alef forms");
            Equal("لآ لأ لإ لا", LayoutConverter.Convert("B G T b", ar, true), "Shifted ligatures");
            Equal("B G T b", LayoutConverter.Convert("لآ لأ لإ لا", en, true), "Reverse shifted ligatures");
            Equal("a?", LayoutConverter.Convert("ش؟"), "Arabic question mark");
            Equal("ش؟", LayoutConverter.Convert("a?", ar, true), "Shifted punctuation");
            Equal("ما\r\nف\tم!", LayoutConverter.Convert("lh\r\nt\tl!"), "Whitespace and line breaks");
            Equal("123 ٤٥٦ 12.34 1,000 12/25", LayoutConverter.Convert("123 ٤٥٦ 12.34 1,000 12/25", ar),
                "Numerals, decimal separators and dates");
            Equal("اثممخ عالم", LayoutConverter.Convert("hello عالم"), "Preserve Arabic in predominantly English input");
            Equal("hello ok", LayoutConverter.Convert("اثممخ ok"), "Preserve English in predominantly Arabic input");
            Equal("hi لك", LayoutConverter.Convert("hi لك"), "Tie is left as typed");
            Equal("123!?😄", LayoutConverter.Convert("123!?😄"), "Non-letters");
            Equal("ج د ك ط و ز ظ ذ", LayoutConverter.Convert("[ ] ; ' , . / `", ar), "Letter keys on US punctuation");
            Equal("hello", LayoutConverter.Convert("hello", en), "Already English");
            Equal("مرحبا", LayoutConverter.Convert("مرحبا", ar), "Already Arabic");
            Equal(FlipDirection.Auto, LayoutConverter.Detect(null), "No detection on null");
            Equal(FlipDirection.Auto, LayoutConverter.Detect("١٠٠"), "Arabic digits do not force a direction");
            Equal(ar, LayoutConverter.Detect("ab ت"), "Dominant English");
            Equal(en, LayoutConverter.Detect("a بت"), "Dominant Arabic");

            var culture = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
                Equal("ه", LayoutConverter.Convert("I"), "Invariant capitalization");
            }
            finally { Thread.CurrentThread.CurrentCulture = culture; }

            RoundTrip("`qwertyuiop[]", "ذضصثقفغعهخحجد", false);
            RoundTrip("asdfghjkl;'", "شسيبلاتنمكط", false);
            RoundTrip("zxcvbnm,./", "ئءؤرلاىةوزظ", false);
            RoundTrip("~QWERTYUIOP{}", "\u0651\u064E\u064B\u064F\u064Cلإإ‘÷×؛<>", true);
            RoundTrip("ASDFGHJKL", "\u0650\u064D][لأأـ،/", true);
            RoundTrip("ZXCVBNM<>?()", "~\u0652}{لآآ’,.؟)(", true);
        }

        private static void RoundTrip(string keys, string expected, bool shifted)
        {
            Equal(expected, LayoutConverter.Convert(keys, FlipDirection.ToArabic, shifted), "Forward row " + keys);
            // Test keys individually. Adjacent 'g' + 'h' give the same output as 'b'.
            foreach (char key in keys)
            {
                string value = LayoutConverter.Convert(key.ToString(), FlipDirection.ToArabic, shifted);
                Equal(key.ToString(), LayoutConverter.Convert(value, FlipDirection.ToEnglish, shifted), "Key " + key);
            }
        }

        private static void GuardCases()
        {
            Equal(true, SelectionEngine.CanSendAsText("السلام عليكم! 😄"), "Printable text");
            foreach (char c in "\r\n\t\0\b\u001B\u2028\u2029\uFFFC")
                Equal(false, SelectionEngine.CanSendAsText("abc" + c + "def"), "Unsafe control " + (int)c);
            Equal(false, new SelectionEngine.Target().IsCurrent(), "Missing target is rejected");
        }

        // Optional interactive-Windows test. Uses hidden disposable fields,
        // targets their exact handles, and never calls SendInput or the clipboard.
        private static void ControlCases()
        {
            using (var form = new Form())
            {
                foreach (var field in new TextBoxBase[] { new TextBox(), new RichTextBox() })
                {
                    form.Controls.Add(field);
                    field.Multiline = true;
                    field.Text = "Before hgsghl ugd;l after";
                    field.Select(7, 12);
                    IntPtr handle = field.Handle;
                    Equal(true, NativeEdit.Supports(handle), "Native control");
                    Equal(FlipStatus.FocusChanged, TryReplace(handle, false), "Focus guard");
                    Equal("Before hgsghl ugd;l after", field.Text, "Focus guard preserves content");
                    Equal(FlipStatus.Success, TryReplace(handle, true), "Replace selection");
                    Equal("Before السلام عليكم after", field.Text, "Preserve surrounding text");
                    Equal(FlipStatus.NoSelection, TryReplace(handle, true), "Collapsed selection");
                    field.Select(7, 4);
                    field.ReadOnly = true;
                    Equal(FlipStatus.ReadOnly, TryReplace(handle, true), "Read-only control");
                    field.ReadOnly = false;
                    field.Text = new string('s', SelectionEngine.MaxSelection + 1);
                    field.SelectAll();
                    Equal(FlipStatus.TooLong, TryReplace(handle, true), "Oversized selection");
                    field.Text = "hgsghl\r\nugd;l";
                    field.SelectAll();
                    Equal(FlipStatus.Success, TryReplace(handle, true), "Multiline replacement");
                    Equal("السلام\nعليكم", field.Text.Replace("\r\n", "\n"), "Preserve line breaks");
                    field.MaxLength = 3;
                    field.Text = "bbb";
                    field.SelectAll();
                    Equal(FlipStatus.TooLong, TryReplace(handle, true), "Expanding ligatures would exceed limit");
                    Equal("bbb", field.Text, "Never truncate expansion");
                }
                var password = new TextBox { PasswordChar = '*', Text = "test" };
                form.Controls.Add(password);
                password.SelectAll();
                Equal(FlipStatus.ReadOnly, TryReplace(password.Handle, true), "Masked field");
            }
        }

        private static FlipStatus TryReplace(IntPtr handle, bool permit)
        {
            var work = Task.Run(() => NativeEdit.Replace(handle, FlipDirection.Auto, false, () => permit));
            var deadline = DateTime.UtcNow.AddSeconds(10);
            while (!work.IsCompleted && DateTime.UtcNow < deadline)
            {
                Application.DoEvents();
                Thread.Sleep(2);
            }
            if (!work.IsCompleted) throw new TimeoutException("Hidden test control did not respond.");
            return work.Result;
        }
    }
}
