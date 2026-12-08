using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace AnaDesktopPet
{
    internal sealed class GameKeyboardDevice : IDisposable
    {
        // DirectInput scan-code positions for Q, E, left/right Shift, WASD, and Space.
        private static readonly int[] ScanCodes = { 0x10, 0x12, 0x2A, 0x36, 0x39, 0x1E, 0x30, 0x2E, 0x20, 0x21, 0x22, 0x23, 0x17, 0x24, 0x25, 0x26, 0x32, 0x31, 0x18, 0x19, 0x13, 0x1F, 0x14, 0x16, 0x2F, 0x11, 0x2D, 0x15, 0x2C };
        private const string OrdinaryKeys = " ABCDFGHIJKLMNOPRSTUVWXYZ";
        private static int VirtualKey(int slot) { return slot < 4 ? new[] { 0x51, 0x45, 0xA0, 0xA1 }[slot] : OrdinaryKeys[slot - 4]; }
        private readonly DispatcherTimer timer;
        private readonly Action<int, bool, string, int?, int> input;
        private readonly byte[] state = new byte[256];
        private readonly bool[] held = new bool[ScanCodes.Length];
        private IntPtr window, foreground, directInput, device;
        private bool enabled, skills, movement, inGame, primed;
        private int nextAcquire, nextWindowCheck;
        private AcquireDevice acquire;
        private ReadDeviceState read;

        internal GameKeyboardDevice(Action<int, bool, string, int?, int> input)
        {
            this.input = input;
            timer = new DispatcherTimer(DispatcherPriority.Input);
            timer.Tick += Tick;
        }

        internal void Configure(IntPtr owner, bool enabled, bool skills, bool movement)
        {
            bool changed = this.enabled != enabled || this.skills != skills || this.movement != movement;
            window = owner;
            this.enabled = enabled;
            this.skills = skills;
            this.movement = movement;
            if (!enabled || (!skills && !movement))
            {
                timer.Stop();
                LeaveGame();
                return;
            }
            if (!changed && timer.IsEnabled) return;
            primed = false;
            nextWindowCheck = 0;
            timer.Interval = TimeSpan.FromMilliseconds(inGame ? 12 : 250);
            timer.Start();
        }

        private void Tick(object sender, EventArgs eventArgs)
        {
            var current = Native.GetForegroundWindow();
            int now = Environment.TickCount;
            if (current != foreground || unchecked(now - nextWindowCheck) >= 0)
            {
                foreground = current;
                nextWindowCheck = unchecked(now + 750);
                bool isGame = IsOverwatch(current);
                if (!isGame) { LeaveGame(); return; }
                if (!inGame)
                {
                    inGame = true;
                    primed = false;
                    nextAcquire = now;
                    timer.Interval = TimeSpan.FromMilliseconds(12);
                }
            }
            if (!inGame) return;
            if (device == IntPtr.Zero)
            {
                if (unchecked(now - nextAcquire) < 0) return;
                nextAcquire = unchecked(now + 1500);
                Open();
            }
            if (device == IntPtr.Zero) return;
            if (read(device, (uint)state.Length, state) < 0)
            {
                primed = false;
                if (unchecked(now - nextAcquire) >= 0)
                {
                    nextAcquire = unchecked(now + 1000);
                    acquire(device);
                }
                return;
            }

            for (int slot = 0; slot < ScanCodes.Length; slot++)
            {
                bool down = (state[ScanCodes[slot]] & 0x80) != 0;
                if (primed && down != held[slot] && (slot < 4 ? skills || movement : movement))
                    input(slot < 4 ? slot : -1, down, "游戏键盘", now, VirtualKey(slot));
                held[slot] = down;
            }
            primed = true;
        }

        internal static bool IsOverwatch(IntPtr window)
        {
            if (window == IntPtr.Zero) return false;
            uint process;
            GetWindowThreadProcessId(window, out process);
            try
            {
                using (var candidate = Process.GetProcessById((int)process))
                    return String.Equals(candidate.ProcessName, "Overwatch", StringComparison.OrdinalIgnoreCase);
            }
            catch (ArgumentException) { return false; }
            catch (InvalidOperationException) { return false; }
            catch (System.ComponentModel.Win32Exception) { return false; }
        }

        private void LeaveGame()
        {
            if (inGame)
            {
                for (int slot = 0; slot < held.Length; slot++)
                    if (held[slot]) input(slot < 4 ? slot : -1, false, "游戏键盘", null, VirtualKey(slot));
            }
            inGame = false;
            primed = false;
            Array.Clear(held, 0, held.Length);
            Close();
            timer.Interval = TimeSpan.FromMilliseconds(250);
        }

        private void Open()
        {
            Guid interfaceId = new Guid("bf798031-483a-4da2-aa99-5d64ed369700");
            Guid keyboardId = new Guid("6f1d2b61-d5a0-11cf-bfc7-444553540000");
            if (DirectInput8Create(GetModuleHandle(null), 0x0800, ref interfaceId, out directInput, IntPtr.Zero) < 0) return;
            var createDevice = Method<CreateDevice>(directInput, 3);
            if (createDevice(directInput, ref keyboardId, out device, IntPtr.Zero) < 0) { Close(); return; }
            var configureCooperation = Method<SetCooperation>(device, 13);
            if (configureCooperation(device, window, 0x0A) < 0 || !ConfigureFormat()) { Close(); return; }
            acquire = Method<AcquireDevice>(device, 7);
            read = Method<ReadDeviceState>(device, 9);
            acquire(device);
        }

        private bool ConfigureFormat()
        {
            var guid = Marshal.AllocHGlobal(16);
            int objectSize = Marshal.SizeOf(typeof(ObjectFormat));
            var objects = Marshal.AllocHGlobal(state.Length * objectSize);
            try
            {
                Marshal.StructureToPtr(new Guid("55728220-d33c-11cf-bfc7-444553540000"), guid, false);
                for (int key = 0; key < state.Length; key++)
                {
                    var entry = new ObjectFormat { Guid = guid, Offset = (uint)key, Type = 0x8000000Cu | (uint)(key << 8) };
                    Marshal.StructureToPtr(entry, IntPtr.Add(objects, key * objectSize), false);
                }
                var format = new KeyboardFormat
                {
                    Size = (uint)Marshal.SizeOf(typeof(KeyboardFormat)),
                    ObjectSize = (uint)objectSize, Flags = 2, DataSize = (uint)state.Length,
                    Count = (uint)state.Length, Objects = objects
                };
                return Method<SetFormat>(device, 11)(device, ref format) >= 0;
            }
            finally { Marshal.FreeHGlobal(objects); Marshal.FreeHGlobal(guid); }
        }

        private void Close()
        {
            if (device != IntPtr.Zero)
            {
                Method<AcquireDevice>(device, 8)(device);
                Marshal.Release(device);
                device = IntPtr.Zero;
            }
            if (directInput != IntPtr.Zero) { Marshal.Release(directInput); directInput = IntPtr.Zero; }
        }

        private static T Method<T>(IntPtr api, int index) where T : class
        {
            IntPtr table = Marshal.ReadIntPtr(api);
            IntPtr method = Marshal.ReadIntPtr(table, index * IntPtr.Size);
            return (T)(object)Marshal.GetDelegateForFunctionPointer(method, typeof(T));
        }

        internal bool VerifyDeviceFormat(IntPtr owner)
        {
            window = owner;
            Open();
            bool configured = device != IntPtr.Zero;
            Close();
            return configured;
        }

        public void Dispose() { timer.Stop(); Close(); }

        [StructLayout(LayoutKind.Sequential)]
        private struct ObjectFormat { public IntPtr Guid; public uint Offset, Type, Flags; }
        [StructLayout(LayoutKind.Sequential)]
        private struct KeyboardFormat { public uint Size, ObjectSize, Flags, DataSize, Count; public IntPtr Objects; }

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int CreateDevice(IntPtr api, ref Guid guid, out IntPtr dev, IntPtr unknown);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int SetCooperation(IntPtr device, IntPtr window, uint flags);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int SetFormat(IntPtr device, ref KeyboardFormat format);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int AcquireDevice(IntPtr device);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int ReadDeviceState(IntPtr device, uint size, [Out] byte[] bytes);

        [DllImport("dinput8.dll")] private static extern int DirectInput8Create(IntPtr module, uint version,
            ref Guid iid, out IntPtr api, IntPtr unknown);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandle(string name);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    }
}
