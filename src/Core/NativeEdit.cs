using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;

namespace KeyFlip
{
    /// <summary>
    /// Standard Windows edit controls support undoable replacement addressed
    /// to one exact HWND. They can also receive multi-line text safely.
    /// </summary>
    internal static class NativeEdit
    {
        private const uint GetSelection = 0x00B0, ReplaceSelection = 0x00C2, PasswordChar = 0x00D2;
        private const uint TextLimit = 0x00D5, TextLength = 0x000E;
        private const uint AbortIfHung = 2, Timeout = 350;
        private const int Style = -16, Password = 0x20, ReadOnly = 0x800, Number = 0x2000;

        internal static bool Supports(IntPtr field)
        {
            if (!IsWindowUnicode(field)) return false;
            var name = new StringBuilder(128);
            if (GetClassName(field, name, name.Capacity) == 0) return false;
            string type = name.ToString().ToUpperInvariant();
            return type == "EDIT" || type == "RICHEDIT20W" || type == "RICHEDIT50W" ||
                   type == "RICHEDIT60W" || type == "RICHEDITD2DPT" ||
                   type.StartsWith("WINDOWSFORMS10.EDIT.", StringComparison.Ordinal) ||
                   type.StartsWith("WINDOWSFORMS10.RICHEDIT", StringComparison.Ordinal);
        }

        internal static FlipStatus Replace(IntPtr field, FlipDirection direction, bool shifted, Func<bool> safe)
        {
            if (!Writable(field)) return FlipStatus.ReadOnly;
            int start, end;
            if (!Bounds(field, out start, out end)) return FlipStatus.Unsupported;
            if (end == start) return FlipStatus.NoSelection;
            if (end - start > SelectionEngine.MaxSelection) return FlipStatus.TooLong;
            if (!safe()) return FlipStatus.FocusChanged;

            var element = AutomationElement.FromHandle(field);
            if (element == null) return FlipStatus.Unsupported;
            if (element.Current.IsPassword || !element.Current.IsEnabled) return FlipStatus.ReadOnly;
            object raw;
            if (!element.TryGetCurrentPattern(TextPattern.Pattern, out raw)) return FlipStatus.Unsupported;
            var pattern = (TextPattern)raw;
            var ranges = pattern.GetSelection();
            if (ranges.Length != 1) return FlipStatus.Unsupported;
            var range = ranges[0];
            if (object.Equals(range.GetAttributeValue(TextPattern.IsReadOnlyAttribute), true))
                return FlipStatus.ReadOnly;
            string selected = range.GetText(SelectionEngine.MaxSelection + 1);
            if (string.IsNullOrEmpty(selected)) return FlipStatus.NoSelection;
            if (selected.Length > SelectionEngine.MaxSelection) return FlipStatus.TooLong;
            // RichEdit counts CRLF as one offset. Refuse an ambiguous or clipped range.
            if (selected.Length != end - start && selected.Replace("\r\n", "\r").Length != end - start)
                return FlipStatus.Unsupported;
            if (selected.IndexOf('\uFFFC') >= 0 || selected.IndexOf('\0') >= 0) return FlipStatus.Unsupported;

            string converted = LayoutConverter.Convert(selected, direction, shifted);
            if (selected == converted) return FlipStatus.NoChange;
            // One 'b' becomes two Arabic characters. Do not silently truncate
            // the replacement when an editor has imposed a character limit.
            if (converted.Length > selected.Length)
            {
                IntPtr limit, length;
                if (Query(field, TextLimit, IntPtr.Zero, IntPtr.Zero, AbortIfHung, Timeout, out limit) == IntPtr.Zero ||
                    Query(field, TextLength, IntPtr.Zero, IntPtr.Zero, AbortIfHung, Timeout, out length) == IntPtr.Zero)
                    return FlipStatus.Unsupported;
                if (limit.ToInt64() > 0 && length.ToInt64() + converted.Length - selected.Length > limit.ToInt64())
                    return FlipStatus.TooLong;
            }
            if (!safe() || !Writable(field) || element.Current.IsPassword) return FlipStatus.FocusChanged;
            var check = pattern.GetSelection();
            int nowStart, nowEnd;
            if (check.Length != 1 || check[0].GetText(SelectionEngine.MaxSelection + 1) != selected ||
                !Bounds(field, out nowStart, out nowEnd) || start != nowStart || end != nowEnd || !safe())
                return FlipStatus.FocusChanged;

            IntPtr result;
            return SendText(field, ReplaceSelection, new IntPtr(1), converted, AbortIfHung, Timeout, out result)
                != IntPtr.Zero ? FlipStatus.Success : FlipStatus.ShortcutBlocked;
        }

        private static bool Writable(IntPtr field)
        {
            if (!IsWindowEnabled(field) || (GetWindowLong(field, Style) & (Password | ReadOnly | Number)) != 0)
                return false;
            IntPtr mask;
            return Query(field, PasswordChar, IntPtr.Zero, IntPtr.Zero, AbortIfHung, Timeout, out mask) != IntPtr.Zero
                && mask == IntPtr.Zero;
        }

        private static bool Bounds(IntPtr field, out int start, out int end)
        {
            IntPtr result;
            return QueryBounds(field, GetSelection, out start, out end, AbortIfHung, Timeout, out result) != IntPtr.Zero
                && start >= 0 && end >= start;
        }

        [DllImport("user32.dll")] private static extern bool IsWindowEnabled(IntPtr field);
        [DllImport("user32.dll")] private static extern bool IsWindowUnicode(IntPtr field);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr field, StringBuilder text, int length);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowLong(IntPtr field, int index);
        [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW", ExactSpelling = true)]
        private static extern IntPtr Query(IntPtr field, uint message, IntPtr wParam, IntPtr lParam,
                                            uint flags, uint timeout, out IntPtr result);
        [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW", ExactSpelling = true)]
        private static extern IntPtr QueryBounds(IntPtr field, uint message, out int start, out int end,
                                                  uint flags, uint timeout, out IntPtr result);
        [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW", ExactSpelling = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr SendText(IntPtr field, uint message, IntPtr undo, string text,
                                               uint flags, uint timeout, out IntPtr result);
    }
}
