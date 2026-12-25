using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Automation.Text;

namespace KeyFlip
{
    /// <summary>
    /// The hotkey operates only on a verified, nonempty selection. It never
    /// copies, pastes or assumes that Ctrl+C means "there was a selection".
    /// </summary>
    internal static class SelectionEngine
    {
        internal const int MaxSelection = 4096;

        internal struct Target
        {
            internal IntPtr Window, Focus;
            internal uint Thread;

            internal bool IsCurrent()
            {
                if (Window == IntPtr.Zero || Focus == IntPtr.Zero) return false;
                var current = FocusedWindow();
                return current.Window == Window && current.Focus == Focus && current.Thread == Thread;
            }
        }

        internal static Target FocusedWindow()
        {
            IntPtr window = GetForegroundWindow();
            uint thread = GetWindowThreadProcessId(window, IntPtr.Zero);
            var info = new GuiThreadInfo { Size = Marshal.SizeOf(typeof(GuiThreadInfo)) };
            if (thread == 0 || !GetGUIThreadInfo(thread, ref info) || info.Active != window ||
                info.MenuOwner != IntPtr.Zero || info.MoveSize != IntPtr.Zero) return new Target();
            return new Target { Window = window, Focus = info.Focus, Thread = thread };
        }

        internal static FlipStatus Replace(Target target, int trigger, FlipDirection direction,
                                           bool shifted, CancellationToken token)
        {
            try
            {
                var timer = Stopwatch.StartNew();
                while (KeyDown(trigger) || ModifierDown())
                {
                    if (token.IsCancellationRequested || !target.IsCurrent()) return FlipStatus.FocusChanged;
                    if (timer.ElapsedMilliseconds > 1800) return FlipStatus.ShortcutBlocked;
                    Thread.Sleep(12);
                }
                if (token.IsCancellationRequested || !target.IsCurrent()) return FlipStatus.FocusChanged;
                var input = new LastInput { Size = (uint)Marshal.SizeOf(typeof(LastInput)) };
                if (!GetLastInputInfo(ref input)) return FlipStatus.Unsupported;
                uint initial = input.Time;
                Func<bool> safe = () => !token.IsCancellationRequested && timer.ElapsedMilliseconds < 3500 &&
                    !ModifierDown() && target.IsCurrent() && GetLastInputInfo(ref input) && input.Time == initial;
                if (NativeEdit.Supports(target.Focus))
                    return NativeEdit.Replace(target.Focus, direction, shifted, safe);

                return ReplaceAutomation(direction, shifted, safe);
            }
            catch (ElementNotAvailableException) { return FlipStatus.FocusChanged; }
            catch (UnauthorizedAccessException) { return FlipStatus.ReadOnly; }
            catch (InvalidOperationException) { return FlipStatus.Unsupported; }
            catch (COMException) { return FlipStatus.Unsupported; }
            catch (Exception) { return FlipStatus.Failed; }
        }

        private static FlipStatus ReplaceAutomation(FlipDirection direction, bool shifted, Func<bool> safe)
        {
            var field = AutomationElement.FocusedElement;
            if (field == null || !field.Current.HasKeyboardFocus) return FlipStatus.Unsupported;
            if (field.Current.IsPassword || !field.Current.IsEnabled) return FlipStatus.ReadOnly;

            object raw;
            if (!field.TryGetCurrentPattern(TextPattern.Pattern, out raw)) return FlipStatus.Unsupported;
            var pattern = (TextPattern)raw;
            var selection = pattern.GetSelection();
            if (selection.Length == 0) return FlipStatus.NoSelection;
            if (selection.Length != 1) return FlipStatus.Unsupported;
            var range = selection[0];
            if (range.CompareEndpoints(TextPatternRangeEndpoint.Start, range, TextPatternRangeEndpoint.End) == 0)
                return FlipStatus.NoSelection;

            object readOnly = range.GetAttributeValue(TextPattern.IsReadOnlyAttribute);
            if (object.Equals(readOnly, true)) return FlipStatus.ReadOnly;
            if (field.TryGetCurrentPattern(ValuePattern.Pattern, out raw))
            {
                if (((ValuePattern)raw).Current.IsReadOnly) return FlipStatus.ReadOnly;
            }
            else if (!object.Equals(readOnly, false) && field.Current.ControlType != ControlType.Edit)
                return FlipStatus.Unsupported;

            string text = range.GetText(MaxSelection + 1);
            if (string.IsNullOrEmpty(text)) return FlipStatus.NoSelection;
            if (text.Length > MaxSelection) return FlipStatus.TooLong;
            string converted = LayoutConverter.Convert(text, direction, shifted);
            if (converted == text) return FlipStatus.NoChange;
            if (converted.Length > MaxSelection) return FlipStatus.TooLong;
            // Never post a return, tab or control key to an arbitrary app.
            if (!CanSendAsText(converted)) return FlipStatus.Unsupported;
            var inputs = MakeInputs(converted);

            if (!safe() || !Automation.Compare(field, AutomationElement.FocusedElement) ||
                !field.Current.HasKeyboardFocus || field.Current.IsPassword || !field.Current.IsEnabled)
                return FlipStatus.FocusChanged;
            var latest = pattern.GetSelection();
            if (latest.Length != 1 || !range.Compare(latest[0]) ||
                latest[0].GetText(MaxSelection + 1) != text || !safe())
                return FlipStatus.FocusChanged;

            uint count = SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(Input)));
            return count == inputs.Length ? FlipStatus.Success : FlipStatus.ShortcutBlocked;
        }

        internal static bool CanSendAsText(string value)
        {
            foreach (char c in value)
                if (char.IsControl(c) || c == '\u2028' || c == '\u2029' || c == '\uFFFC') return false;
            return true;
        }

        private static Input[] MakeInputs(string value)
        {
            var inputs = new Input[value.Length * 2];
            for (int i = 0; i < value.Length; ++i)
            {
                var key = new Input { Type = 1 };
                key.Data.Keyboard.Unicode = value[i];
                key.Data.Keyboard.Flags = 4; // KEYEVENTF_UNICODE
                inputs[2 * i] = key;
                key.Data.Keyboard.Flags |= 2; // KEYEVENTF_KEYUP
                inputs[2 * i + 1] = key;
            }
            return inputs;
        }

        private static bool ModifierDown()
        {
            return KeyDown(0x10) || KeyDown(0x11) || KeyDown(0x12) || KeyDown(0x5B) || KeyDown(0x5C);
        }

        private static bool KeyDown(int key) { return (GetAsyncKeyState(key) & 0x8000) != 0; }

        [StructLayout(LayoutKind.Sequential)]
        private struct GuiThreadInfo
        {
            public int Size, Flags;
            public IntPtr Active, Focus, Capture, MenuOwner, MoveSize, Caret;
            public int Left, Top, Right, Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct LastInput { public uint Size, Time; }

        [StructLayout(LayoutKind.Sequential)]
        private struct Input { public uint Type; public InputData Data; }

        // The native INPUT union is sized by MOUSEINPUT even for keyboard events.
        [StructLayout(LayoutKind.Explicit)]
        private struct InputData
        {
            [FieldOffset(0)] public KeyboardInput Keyboard;
            [FieldOffset(0)] public MouseInput Mouse;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MouseInput
        {
            public int X, Y;
            public uint Data, Flags, Time;
            public UIntPtr ExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct KeyboardInput
        {
            public ushort Key, Unicode;
            public uint Flags, Time;
            public UIntPtr ExtraInfo;
        }

        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, IntPtr process);
        [DllImport("user32.dll")] private static extern bool GetGUIThreadInfo(uint thread, ref GuiThreadInfo info);
        [DllImport("user32.dll")] private static extern bool GetLastInputInfo(ref LastInput input);
        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] private static extern uint SendInput(uint count, Input[] inputs, int size);
    }
}
