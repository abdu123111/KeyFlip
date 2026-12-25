using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Windows.Interop;

namespace KeyFlip
{
    public enum FlipStatus
    {
        Success, NoSelection, NoChange, FocusChanged, ShortcutBlocked,
        TooLong, Unsupported, ReadOnly, Failed
    }

    /// <summary>
    /// One explicit shortcut on the owning WPF window. Registration and disposal
    /// run on its dispatcher. No global keyboard or mouse hook is installed.
    /// </summary>
    public sealed class SelectionHotkey : IDisposable
    {
        private const int HotkeyMessage = 0x0312;
        private const int FirstId = 0x4B46;
        private const uint NoRepeat = 0x4000;
        private readonly IntPtr hwnd;
        private readonly HwndSource source;
        private int activeId, virtualKey;
        private ModifierKeys modifiers;
        private CancellationTokenSource operation;
        private bool disposed;

        public bool IsRegistered { get { return activeId != 0; } }
        public bool Busy { get { return operation != null; } }
        public FlipDirection Direction { get; set; }
        public bool Shifted { get; set; }
        public event Action<FlipStatus> Completed;

        public SelectionHotkey(IntPtr hwnd)
        {
            this.hwnd = hwnd;
            source = HwndSource.FromHwnd(hwnd);
            if (source == null) throw new ArgumentException("A live WPF window is required.", "hwnd");
            source.Dispatcher.VerifyAccess();
            source.AddHook(WindowMessage);
            source.Disposed += OnSourceDisposed;
        }

        /// <summary>If the new combination is unavailable, the old one remains registered.</summary>
        public bool TryRegister(ModifierKeys modifiers, Key key)
        {
            source.Dispatcher.VerifyAccess();
            if (disposed || key == Key.None || key == Key.F12 ||
                (modifiers & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Windows)) == 0)
                return false;
            int vk = KeyInterop.VirtualKeyFromKey(key);
            if (vk <= 0 || vk > 255 || (vk >= 0x10 && vk <= 0x12) ||
                (vk >= 0xA0 && vk <= 0xA5) || vk == 0x5B || vk == 0x5C)
                return false;
            if (IsRegistered && virtualKey == vk && this.modifiers == modifiers) return true;

            int next = activeId == FirstId ? FirstId + 1 : FirstId;
            if (!RegisterHotKey(hwnd, next, (uint)modifiers | NoRepeat, (uint)vk)) return false;
            Pause();
            activeId = next;
            virtualKey = vk;
            this.modifiers = modifiers;
            return true;
        }

        public void Pause()
        {
            source.Dispatcher.VerifyAccess();
            if (operation != null) operation.Cancel();
            if (IsRegistered) UnregisterHotKey(hwnd, activeId);
            activeId = 0;
        }

        private IntPtr WindowMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (message == HotkeyMessage && IsRegistered && wParam == new IntPtr(activeId))
            {
                handled = true;
                if (!Busy)
                {
                    operation = new CancellationTokenSource();
                    var target = SelectionEngine.FocusedWindow();
                    var direction = Direction;
                    bool shifted = Shifted;
                    int key = virtualKey;
                    source.Dispatcher.BeginInvoke(new Action(() => Run(target, key, direction, shifted)));
                }
            }
            return IntPtr.Zero;
        }

        private async void Run(SelectionEngine.Target target, int key, FlipDirection direction, bool shifted)
        {
            var request = operation;
            var token = request.Token;
            var result = FlipStatus.Failed;
            bool notify = false;
            try
            {
                var conversion = Task.Run(() => SelectionEngine.Replace(target, key, direction, shifted, token));
                // A stalled accessibility provider must not block the window or
                // cause the conversion to execute later in a different editor.
                var first = await Task.WhenAny(conversion, Task.Delay(4000, token));
                notify = !token.IsCancellationRequested;
                if (first == conversion)
                    result = await conversion;
                else
                {
                    request.Cancel();
                    result = FlipStatus.Unsupported;
                }
            }
            catch (Exception)
            {
                notify = !token.IsCancellationRequested;
                result = FlipStatus.Failed;
            }
            finally
            {
                operation = null;
                request.Dispose();
            }
            var handler = Completed;
            if (!disposed && notify && handler != null) handler(result);
        }

        private void OnSourceDisposed(object sender, EventArgs args)
        {
            Dispose();
        }

        public void Dispose()
        {
            if (disposed) return;
            Pause();
            disposed = true;
            source.Disposed -= OnSourceDisposed;
            if (!source.IsDisposed) source.RemoveHook(WindowMessage);
        }

        [DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);

        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr window, int id);
    }
}
