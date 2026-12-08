using System;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace AnaDesktopPet
{
    internal sealed class FullscreenCompatibility
    {
        private readonly DispatcherTimer windowTimer;
        private readonly DispatcherTimer skillTimer;
        private readonly Action<int, bool, bool> applySkillState;
        private IntPtr petWindow;
        private IntPtr foreground;
        private bool maintainZOrder;
        private bool pollSkills;

        internal FullscreenCompatibility(Action<int, bool, bool> apply)
        {
            applySkillState = apply;
            windowTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(420) };
            windowTimer.Tick += delegate { Refresh(); };
            skillTimer = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(16) };
            skillTimer.Tick += delegate
            {
                if (Native.GetForegroundWindow() != foreground) Refresh();
                if (skillTimer.IsEnabled)
                    applySkillState(Native.ReadSkillState(), Native.ModifierHeld(), false);
            };
        }

        internal void Configure(IntPtr window, bool zOrder, bool skills)
        {
            petWindow = window;
            maintainZOrder = zOrder;
            pollSkills = skills;
            if (zOrder || skills)
            {
                windowTimer.Start();
                Refresh();
            }
            else Stop();
        }

        internal void Stop()
        {
            windowTimer.Stop();
            SetPolling(false);
            foreground = IntPtr.Zero;
        }

        private void Refresh()
        {
            IntPtr window = Native.GetForegroundWindow();
            bool changed = foreground != window;
            foreground = window;
            IntPtr monitor;
            bool coversDisplay = window != petWindow && Native.CoversDisplay(window, out monitor);
            SetPolling(coversDisplay && pollSkills, changed);

            if (maintainZOrder)
                Native.KeepPetAboveFullScreen(petWindow, window);
        }

        private void SetPolling(bool enabled, bool newForeground = false)
        {
            if (enabled != skillTimer.IsEnabled || (enabled && newForeground))
            {
                // Keys held while switching windows must be released before they can trigger.
                applySkillState(Native.ReadSkillState(), false, true);
            }
            if (enabled) skillTimer.Start();
            else skillTimer.Stop();
        }
    }

    internal static partial class Native
    {
        private const uint NearestMonitor = 2;
        private const uint PreviousInZOrder = 3;
        private const uint NoMoveOrActivate = 0x0213; // NOSIZE | NOMOVE | NOACTIVATE | NOOWNERZORDER

        [StructLayout(LayoutKind.Sequential)]
        private struct MonitorInfo
        {
            public uint Size;
            public Rect Bounds;
            public Rect Work;
            public uint Flags;
        }

        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
        [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr window, uint command);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out Rect bounds, int size);

        internal static bool CoversDisplay(IntPtr window, out IntPtr monitor)
        {
            monitor = IntPtr.Zero;
            if (window == IntPtr.Zero || !IsWindowVisible(window) || IsIconic(window))
                return false;

            monitor = MonitorFromWindow(window, NearestMonitor);
            var info = new MonitorInfo { Size = (uint)Marshal.SizeOf(typeof(MonitorInfo)) };
            Rect frame;
            if (monitor == IntPtr.Zero || !GetMonitorInfo(monitor, ref info))
                return false;
            if (DwmGetWindowAttribute(window, 9, out frame, Marshal.SizeOf(typeof(Rect))) != 0 &&
                !GetWindowRect(window, out frame))
                return false;

            const int tolerance = 2;
            return frame.Left <= info.Bounds.Left + tolerance && frame.Top <= info.Bounds.Top + tolerance &&
                frame.Right >= info.Bounds.Right - tolerance && frame.Bottom >= info.Bounds.Bottom - tolerance;
        }

        internal static bool IsAbove(IntPtr window, IntPtr other)
        {
            IntPtr candidate = GetWindow(other, PreviousInZOrder);
            for (int limit = 0; candidate != IntPtr.Zero && limit < 2048; limit++)
            {
                if (candidate == window) return true;
                candidate = GetWindow(candidate, PreviousInZOrder);
            }
            return false;
        }

        internal static bool KeepPetAboveFullScreen(IntPtr pet, IntPtr other)
        {
            IntPtr monitor;
            if (pet == IntPtr.Zero || pet == other || !IsWindowVisible(pet) ||
                !CoversDisplay(other, out monitor) ||
                monitor != MonitorFromWindow(pet, NearestMonitor) || IsAbove(pet, other))
                return false;

            return SetWindowPos(pet, new IntPtr(-1), 0, 0, 0, 0, NoMoveOrActivate);
        }

        internal static int ReadSkillState()
        {
            // The high bit represents the current key state. The low bit is unreliable
            // with other apps polling the same keys and is deliberately ignored.
            int state = 0;
            if (GetAsyncKeyState(0x51) < 0) state |= 1;
            if (GetAsyncKeyState(0x45) < 0) state |= 2;
            if (GetAsyncKeyState(0xA0) < 0) state |= 4;
            if (GetAsyncKeyState(0xA1) < 0) state |= 8;
            return state;
        }
    }
}

