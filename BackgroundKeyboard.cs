using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Threading;

namespace AnaDesktopPet
{
    // Windows calls this observer on our own message-pump thread. Rendering and the
    // rest of the pet run on the UI dispatcher and cannot delay the callback.
    internal sealed class BackgroundKeyboard : IDisposable
    {
        private const int LowLevelKeyboard = 13;
        private readonly Dispatcher ui;
        private readonly Action<int, bool, int, int> onInput;
        private readonly HookProc procedure;
        private readonly object gate = new object();
        private Dispatcher worker;
        private bool started;
        private volatile bool desired;
        private volatile bool typing;
        private volatile bool disposed;
        private volatile bool installed;
        private IntPtr hook;

        internal BackgroundKeyboard(Dispatcher ui, Action<int, bool, int, int> onInput)
        {
            this.ui = ui;
            this.onInput = onInput;
            procedure = Observe;
        }

        internal bool Installed { get { return installed; } }

        internal void Configure(bool enabled, bool typingEnabled)
        {
            lock (gate)
            {
                if (disposed || (desired == enabled && typing == typingEnabled)) return;
                desired = enabled;
                typing = typingEnabled;
                if (!started && enabled)
                {
                    started = true;
                    var thread = new Thread(Run) { IsBackground = true, Name = "Ana keyboard messages" };
                    thread.SetApartmentState(ApartmentState.STA);
                    thread.Start();
                }
                else if (worker != null) worker.BeginInvoke(new Action(Reconcile));
            }
        }

        private void Run()
        {
            lock (gate)
            {
                if (disposed) return;
                worker = Dispatcher.CurrentDispatcher;
            }
            try
            {
                Reconcile();
                Dispatcher.Run();
            }
            finally { RemoveHook(); }
        }

        private void Reconcile()
        {
            if (disposed || !desired)
            {
                RemoveHook();
                return;
            }
            if (hook != IntPtr.Zero) return;
            hook = SetWindowsHookEx(LowLevelKeyboard, procedure, GetModuleHandle(null), 0);
            installed = hook != IntPtr.Zero;
        }

        private void RemoveHook()
        {
            if (hook != IntPtr.Zero)
            {
                UnhookWindowsHookEx(hook);
                hook = IntPtr.Zero;
            }
            installed = false;
        }

        private IntPtr Observe(int code, IntPtr message, IntPtr data)
        {
            if (code == 0 && desired && data != IntPtr.Zero)
            {
                int slot;
                bool down;
                int key = Marshal.ReadInt32(data);
                if (DecodeEvent(message.ToInt32(), key, out slot, out down) &&
                    (slot >= 0 || typing))
                {
                    int eventTime = Marshal.ReadInt32(data, 12);
                    ui.BeginInvoke(DispatcherPriority.Input, new Action(delegate
                    {
                        if (desired && !disposed) onInput(slot, down, eventTime, key);
                    }));
                }
            }
            return CallNextHookEx(IntPtr.Zero, code, message, data);
        }

        internal static bool DecodeEvent(int message, int virtualKey, out int skill, out bool down)
        {
            down = message == 0x100 || message == 0x104;
            skill = -1;
            if (!down && message != 0x101 && message != 0x105) return false;
            switch (virtualKey)
            {
                case 0x51: skill = 0; return true;
                case 0x45: skill = 1; return true;
                case 0xA0: skill = 2; return true;
                case 0xA1: skill = 3; return true;
                case 0x10: skill = 2; return true;
                case 0x11: case 0x12: case 0x5B: case 0x5C:
                case 0xA2: case 0xA3: case 0xA4: case 0xA5:
                    return false;
            }
            return virtualKey >= 8 && virtualKey < 255;
        }

        public void Dispose()
        {
            lock (gate)
            {
                if (disposed) return;
                disposed = true;
                desired = false;
                if (worker != null) worker.BeginInvokeShutdown(DispatcherPriority.Send);
            }
        }

        private delegate IntPtr HookProc(int code, IntPtr message, IntPtr data);
        [DllImport("user32.dll", EntryPoint = "SetWindowsHookExW", SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int type, HookProc callback, IntPtr module, uint threadId);
        [DllImport("user32.dll")]
        private static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr GetModuleHandle(string module);
    }
}
