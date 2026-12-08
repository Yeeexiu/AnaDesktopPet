using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Xml.Serialization;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

[assembly: AssemblyTitle("安娜桌宠")]
[assembly: AssemblyProduct("Ana Desktop Pet")]
[assembly: AssemblyVersion("1.0.19.0")]

namespace AnaDesktopPet
{
    public sealed class Preferences
    {
        public string InterfaceLanguage = "system";
        public int Size = 180;
        public int FigureScale = 100;
        public int FrameScale = 100;
        public int Opacity = 100;
        public bool Topmost = true;
        public bool Fullscreen = true;
        public bool GameKeyboard = true;
        public bool ClickThrough;
        public bool LockPosition;
        public bool Typing = true;
        public bool ShowKeyLetters;
        public bool Skills = true;
        public bool IdleMotion = true;
        public bool ReducedMotion;
        public bool Bubbles = true;
        public string[] GreetingLines = DefaultGreetingLines();
        public bool Shortcut = true;
        public bool Hidden;
        public bool HasPosition;
        public int X;
        public int Y;

        internal static string[] DefaultGreetingLines()
        {
            return new[] { "源氏，激素有了，刀呢？", "睡了睡了，先别叫醒！", "紫了！这波能打。", "法鸡，下来吃瓶子。", "这发睡针，够上集锦了。" };
        }

        public void Normalize()
        {
            GreetingLines = (GreetingLines ?? new string[0])
                .Where(line => !String.IsNullOrWhiteSpace(line))
                .Select(line => line.Trim())
                .ToArray();
            if (GreetingLines.Length == 0) GreetingLines = DefaultGreetingLines();
            InterfaceLanguage = Ui.Normalize(InterfaceLanguage);
            FigureScale = Math.Max(55, Math.Min(110, FigureScale));
            FrameScale = Math.Max(65, Math.Min(120, FrameScale));
            Size = Math.Max(100, Math.Min(320, Size));
            Opacity = Math.Max(30, Math.Min(100, Opacity));
        }
    }

    internal sealed class PreferenceStore
    {
        private readonly string path;
        private readonly XmlSerializer serializer = new XmlSerializer(typeof(Preferences));

        public PreferenceStore(string folder) { path = Path.Combine(folder, "settings.xml"); }

        internal static Preferences ReadDefaults()
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("DefaultSettings.xml"))
            {
                var defaults = (Preferences)new XmlSerializer(typeof(Preferences)).Deserialize(stream);
                defaults.Normalize();
                return defaults;
            }
        }

        public Preferences Load()
        {
            try
            {
                using (var file = File.OpenRead(path))
                {
                    var settings = (Preferences)serializer.Deserialize(file);
                    settings.Normalize();
                    return settings;
                }
            }
            catch (IOException) { return ReadDefaults(); }
            catch (InvalidOperationException) { return ReadDefaults(); }
            catch (UnauthorizedAccessException) { return ReadDefaults(); }
        }

        public void Save(Preferences settings)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path + ".tmp";
            try
            {
                using (var file = File.Create(temporary)) serializer.Serialize(file, settings);
                if (File.Exists(path)) File.Replace(temporary, path, null);
                else File.Move(temporary, path);
            }
            finally
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
        }
    }

    internal static partial class Native
    {
        internal const int RawInputMessage = 0x00FF;
        internal const int HotkeyMessage = 0x0312;
        internal const int ShowSettingsMessage = 0x8155;
        internal const int HotkeyId = 521;
        internal const string WindowName = "AnaDesktopPet.{1E64DB90-F310-41C0-A94E-4CD631EEC401}";

        [StructLayout(LayoutKind.Sequential)]
        internal struct RawDevice
        {
            public ushort Page, Usage;
            public uint Flags;
            public IntPtr Target;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct Point { public int X, Y; }

        [StructLayout(LayoutKind.Sequential)]
        internal struct Rect
        {
            public int Left, Top, Right, Bottom;
            public int Width { get { return Right - Left; } }
            public int Height { get { return Bottom - Top; } }
        }

        [DllImport("user32.dll")] internal static extern int GetMessageTime();
        [DllImport("user32.dll")] internal static extern bool GetCursorPos(out Point point);
        [DllImport("user32.dll")] internal static extern bool GetWindowRect(IntPtr window, out Rect bounds);
        [DllImport("user32.dll")] internal static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] internal static extern int GetWindowLong(IntPtr window, int index);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongW")] internal static extern int SetWindowLong(IntPtr window, int index, int value);
        [DllImport("user32.dll")] internal static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
        [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr window, int id);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] internal static extern IntPtr FindWindow(string className, string title);
        [DllImport("user32.dll")] internal static extern bool PostMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] internal static extern bool RegisterRawInputDevices(RawDevice[] devices, uint count, uint size);
        [DllImport("user32.dll")] internal static extern uint GetRawInputData(IntPtr handle, uint command, IntPtr buffer, ref uint size, uint headerSize);

        internal static bool SetTypingInput(IntPtr window, bool enabled)
        {
            var keyboard = new RawDevice { Page = 1, Usage = 6, Flags = enabled ? 0x100u : 1u, Target = enabled ? window : IntPtr.Zero };
            return RegisterRawInputDevices(new[] { keyboard }, 1, (uint)Marshal.SizeOf(typeof(RawDevice)));
        }

        internal static bool ReadKeyboard(IntPtr message, IntPtr buffer, out bool down, out int skillKey, out int key)
        {
            uint header = (uint)(8 + 2 * IntPtr.Size);
            uint size = 64; key = 0;
            uint copied = GetRawInputData(message, 0x10000003, buffer, ref size, header);
            down = false;
            skillKey = -1;
            if (copied < header + 16 || copied > 64 || Marshal.ReadInt32(buffer) != 1) return false;
            key = Marshal.ReadInt16(buffer, (int)header + 6);
            return DecodeKeyboard(buffer, (int)header, out down, out skillKey);
        }

        internal static bool DecodeKeyboard(IntPtr buffer, int header, out bool down, out int skillKey)
        {
            down = (Marshal.ReadInt16(buffer, header + 2) & 1) == 0;
            short key = Marshal.ReadInt16(buffer, header + 6);
            skillKey = -1;
            switch (key)
            {
                case 0x51: skillKey = 0; break; // Q
                case 0x45: skillKey = 1; break; // E
                case 0xA0: skillKey = 2; break; // Left Shift
                case 0xA1: skillKey = 3; break; // Right Shift
                case 0x10: skillKey = Marshal.ReadInt16(buffer, header) == 0x36 ? 3 : 2; break;
            }
            return key > 0 && key < 255;
        }

        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);

        internal static bool ModifierHeld()
        {
            return GetAsyncKeyState(0x11) < 0 || GetAsyncKeyState(0x12) < 0 ||
                GetAsyncKeyState(0x5B) < 0 || GetAsyncKeyState(0x5C) < 0;
        }

        internal static void Move(IntPtr window, int x, int y)
        {
            SetWindowPos(window, IntPtr.Zero, x, y, 0, 0, 0x15);
        }
    }

    internal sealed class DesktopPet : Window
    {
        private readonly PreferenceStore store;
        private readonly Forms.NotifyIcon tray;
        private readonly Forms.ToolStripMenuItem visibilityItem;
        private readonly Forms.ToolStripMenuItem clickItem;
        private readonly DispatcherTimer idleTimer;
        private readonly FullscreenCompatibility fullscreen;
        private readonly BackgroundKeyboard keyboard;
        private readonly GameKeyboardDevice gameKeyboard;
        private readonly DispatcherTimer bubbleTimer;
        private BitmapSource portrait;
        private readonly AnaActor actor;
        private readonly Viewbox stage;
        private readonly Border bubble;
        private readonly TextBlock message;
        private readonly IntPtr rawBuffer = Marshal.AllocHGlobal(64);
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly bool smoke;
        private SettingsWindow settingsWindow;
        private IntPtr handle;
        private bool registeredTyping, registeredShortcut, held, dragged, closing;
        private Native.Point startCursor;
        private Native.Rect startBounds;
        private long lastTyping = -1000;
        private int greetingIndex;
        private readonly bool[] heldKeys = new bool[256];
        private string lastTypingSource;
        private int lastTypingMessageTime;
        private readonly bool[] pressed = new bool[4];
        internal Preferences Settings { get; private set; }

        internal DesktopPet(PreferenceStore store, bool smoke)
        {
            this.store = store;
            this.smoke = smoke;
            Settings = store.Load();
            Ui.Set(Settings.InterfaceLanguage);
            Title = Native.WindowName;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowActivated = false;
            ShowInTaskbar = false;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = -10000;
            Top = -10000;

            actor = new AnaActor();
            stage = new Viewbox { Child = actor, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Bottom };
            message = new TextBlock { Foreground = Palette.Text, FontSize = 12, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            bubble = new Border
            {
                Child = message, Background = Palette.Panel, BorderBrush = Palette.Line, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(13), Padding = new Thickness(12, 5, 12, 5), VerticalAlignment = VerticalAlignment.Top,
                HorizontalAlignment = HorizontalAlignment.Center, Visibility = Visibility.Collapsed, IsHitTestVisible = false
            };
            var root = new Grid();
            root.Children.Add(stage);
            root.Children.Add(bubble);
            Content = root;
            Cursor = Cursors.Hand;
            MouseLeftButtonDown += BeginDrag;
            MouseMove += Drag;
            MouseLeftButtonUp += EndDrag;
            LostMouseCapture += delegate { held = false; };
            MouseRightButtonUp += delegate { ShowSettings(); };
            SourceInitialized += delegate
            {
                handle = new WindowInteropHelper(this).Handle;
                HwndSource.FromHwnd(handle).AddHook(WindowMessage);
            };

            fullscreen = new FullscreenCompatibility(ApplyFullscreenSkillState);
            keyboard = new BackgroundKeyboard(Dispatcher, (slot, down, eventTime, key) =>
                HandleKeyboard(slot, down, down && Native.ModifierHeld(), "游戏兼容监听", eventTime, key));
            gameKeyboard = new GameKeyboardDevice((slot, down, source, tick, key) => HandleKeyboard(slot, down, false, source, tick, key));
            idleTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            idleTimer.Tick += delegate { if (!held && !actor.IsSkill && clock.ElapsedMilliseconds - lastTyping > 1100) actor.Play(ActionPose.Idle); };
            bubbleTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.4) };
            bubbleTimer.Tick += delegate { HideBubble(); };

            var menu = new Forms.ContextMenuStrip();
            menu.Items.Add("打开设置", null, delegate { ShowSettings(); });
            visibilityItem = (Forms.ToolStripMenuItem)menu.Items.Add("隐藏桌宠", null, delegate { ToggleVisibility(); });
            clickItem = (Forms.ToolStripMenuItem)menu.Items.Add("点击穿透", null, delegate
            {
                Settings.ClickThrough = !Settings.ClickThrough;
                UpdatePresentation();
                SaveOrNotify();
                RefreshSettings();
            });
            menu.Items.Add("移回屏幕右下角", null, delegate { ResetPosition(Forms.Screen.PrimaryScreen); });
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("退出安娜桌宠", null, delegate { Quit(); });
            tray = new Forms.NotifyIcon { Text = "安娜桌宠", ContextMenuStrip = menu };
            tray.Icon = System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location) ?? System.Drawing.SystemIcons.Application;
            tray.DoubleClick += delegate { ShowSettings(); };

            SystemEvents.DisplaySettingsChanged += DisplayChanged;
            ApplySize();
        }

        internal void Start()
        {
            new WindowInteropHelper(this).EnsureHandle();
            tray.Visible = !smoke;
            PlaceFromSettings();
            UpdatePresentation();
            if (!Settings.Hidden) Show();
            UpdatePresentation();
        }

        private void PlaceFromSettings()
        {
            if (Settings.HasPosition)
            {
                var screen = Forms.Screen.FromPoint(new System.Drawing.Point(Settings.X + 30, Settings.Y + 30));
                Place(screen, Settings.X, Settings.Y);
            }
            else Place(Forms.Screen.PrimaryScreen, int.MaxValue, int.MaxValue);
        }

        private void ApplySize()
        {
            actor.SetProportions(Settings.FigureScale, Settings.FrameScale);
            stage.Width = Settings.Size * 1.31;
            stage.Height = Settings.Size * 1.17;
            Width = Math.Max(174, stage.Width + 8);
            Height = stage.Height + 28;
        }

        private void UpdatePresentation()
        {
            Topmost = Settings.Topmost;
            Opacity = Settings.Opacity / 100.0;
            int styles = Native.GetWindowLong(handle, -20);
            Native.SetWindowLong(handle, -20, Settings.ClickThrough ? styles | 0x080000A0 : (styles | 0x08000080) & ~0x20);
            bool wantTyping = (Settings.Typing || Settings.Skills) && !Settings.Hidden && !Settings.ReducedMotion && !smoke;
            if (wantTyping != registeredTyping && Native.SetTypingInput(handle, wantTyping))
            {
                registeredTyping = wantTyping;
                Array.Clear(pressed, 0, pressed.Length);
            }
            if (Settings.Shortcut && !registeredShortcut && !smoke)
                registeredShortcut = Native.RegisterHotKey(handle, Native.HotkeyId, 0x4003, 0x79);
            if (!Settings.Shortcut && registeredShortcut)
            {
                Native.UnregisterHotKey(handle, Native.HotkeyId);
                registeredShortcut = false;
            }

            if (Settings.IdleMotion && !Settings.ReducedMotion && !Settings.Hidden) idleTimer.Start();
            else idleTimer.Stop();
            if (Settings.ReducedMotion || Settings.Hidden) actor.Stop();
            else if (!Settings.Typing) actor.ClearTyping();
            if (!wantTyping) Array.Clear(heldKeys, 0, heldKeys.Length);
            if (!Settings.ShowKeyLetters) actor.ClearKeyLetter();
            keyboard.Configure(wantTyping && Settings.GameKeyboard, wantTyping && Settings.GameKeyboard && Settings.Typing);
            gameKeyboard.Configure(handle, wantTyping && Settings.GameKeyboard, Settings.Skills, Settings.Typing);
            bool useFullscreen = Settings.Fullscreen && !Settings.Hidden && !smoke;
            fullscreen.Configure(handle, useFullscreen && Settings.Topmost,
                useFullscreen && Settings.Skills && !Settings.ReducedMotion);
            if (!Settings.Bubbles || Settings.Hidden) HideBubble();
            tray.Text = Ui.T("安娜桌宠");
            var items = tray.ContextMenuStrip.Items;
            items[0].Text = Ui.T("打开设置");
            visibilityItem.Text = Ui.T(Settings.Hidden ? "显示桌宠" : "隐藏桌宠");
            clickItem.Text = Ui.T("点击穿透");
            items[3].Text = Ui.T("移回屏幕右下角");
            items[5].Text = Ui.T("退出安娜桌宠");
            clickItem.Checked = Settings.ClickThrough;
        }

        internal bool ShortcutAvailable { get { return registeredShortcut; } }
        internal bool TypingAvailable { get { return registeredTyping || keyboard.Installed; } }
        internal string LatestSkillInput { get; private set; }
        internal BitmapSource Character { get { return portrait ?? (portrait = AnaActor.Preview()); } }

        private IntPtr WindowMessage(IntPtr window, int code, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (code == Native.RawInputMessage && registeredTyping)
            {
                bool down;
                int slot, key;
                if (Native.ReadKeyboard(lParam, rawBuffer, out down, out slot, out key))
                    HandleKeyboard(slot, down, down && Native.ModifierHeld(), "常规输入", Native.GetMessageTime(), key);
            }
            if (code == Native.HotkeyMessage && wParam.ToInt32() == Native.HotkeyId)
            {
                ToggleVisibility();
                handled = true;
            }
            if (code == Native.ShowSettingsMessage)
            {
                ShowSettings();
                handled = true;
            }
            return IntPtr.Zero;
        }

        internal void HandleKeyboard(int skillKey, bool down, bool modifier, string source = "常规输入", int? messageTime = null, int key = 0)
        {
            if (skillKey >= 0)
            {
                if (down && modifier && Settings.Skills) return;
                bool repeated = pressed[skillKey];
                pressed[skillKey] = down;
                if (Settings.Skills)
                {
                    if (down && !repeated && !modifier && !held && !Settings.Hidden && !Settings.ReducedMotion)
                    {
                        int skill = Math.Min(skillKey, 2);
                        string label = skill == 0 ? "Q" : skill == 1 ? "E" : "Shift";
                        LatestSkillInput = String.Format(Ui.T("最近收到 {0} · {1}"), label, Ui.T(source));
                        if (settingsWindow != null) settingsWindow.RefreshKeyboardStatus();
                        PlaySkill((ActionPose)((int)ActionPose.Nano + skill));
                    }
                    return;
                }
            }
            if (key > 0 && key < heldKeys.Length)
            {
                bool repeated = heldKeys[key];
                heldKeys[key] = down;
                if (down && repeated) return;
            }
            if (!down || modifier || held || !Settings.Typing || Settings.Hidden || Settings.ReducedMotion) return;
            if (key == 0 && messageTime.HasValue)
            {
                // A physical press can arrive through both Windows input paths.
                long difference = unchecked(messageTime.Value - lastTypingMessageTime);
                if (lastTypingSource != null && source != lastTypingSource && Math.Abs(difference) <= (source == "游戏键盘" || lastTypingSource == "游戏键盘" ? 18 : 8)) return;
                lastTypingSource = source;
                lastTypingMessageTime = messageTime.Value;
            }
            lastTyping = clock.ElapsedMilliseconds;
            actor.PulseTyping(Settings.ShowKeyLetters && key >= 'A' && key <= 'Z' ? (char)key : '\0');
        }

        internal void ApplyFullscreenSkillState(int state, bool modifier, bool syncOnly)
        {
            for (int slot = 0; slot < pressed.Length; slot++)
            {
                bool down = (state & (1 << slot)) != 0;
                if (syncOnly) pressed[slot] = down;
                else if (pressed[slot] != down) HandleKeyboard(slot, down, modifier, "全屏备用检测");
            }
        }

        internal void PlaySkill(ActionPose pose)
        {
            if (Settings.Hidden || Settings.ReducedMotion) return;
            lastTyping = clock.ElapsedMilliseconds;
            actor.Play(pose);
        }

        internal ActionPose CurrentPose { get { return actor.ActivePose; } }
        internal int CurrentTypingFrame { get { return actor.TypingFrameIndex; } }

        private void HideBubble()
        {
            bubbleTimer.Stop();
            bubble.Visibility = Visibility.Collapsed;
        }

        internal string VisibleGreeting { get { return bubble.Visibility == Visibility.Visible ? message.Text : null; } }

        internal void Greet()
        {
            if (!Settings.ReducedMotion && !actor.IsSkill) actor.Play(ActionPose.Wave);
            if (!Settings.Bubbles) return;
            string[] lines = Settings.GreetingLines;
            message.Text = lines[greetingIndex];
            greetingIndex = (greetingIndex + 1) % lines.Length;
            bubble.Visibility = Visibility.Visible;
            bubbleTimer.Stop();
            bubbleTimer.Start();
        }

        private void BeginDrag(object sender, MouseButtonEventArgs e)
        {
            if (!Native.GetCursorPos(out startCursor) || !Native.GetWindowRect(handle, out startBounds)) return;
            held = CaptureMouse();
            dragged = false;
            e.Handled = true;
        }

        private void Drag(object sender, MouseEventArgs e)
        {
            Native.Point current;
            if (!held || Settings.LockPosition || !Native.GetCursorPos(out current)) return;
            int dx = current.X - startCursor.X;
            int dy = current.Y - startCursor.Y;
            if (!dragged && Math.Abs(dx) < 4 && Math.Abs(dy) < 4) return;
            dragged = true;
            Native.Move(handle, startBounds.Left + dx, startBounds.Top + dy);
        }

        private void EndDrag(object sender, MouseButtonEventArgs e)
        {
            if (!held) return;
            held = false;
            ReleaseMouseCapture();
            if (dragged)
            {
                ClampPosition();
                SaveOrNotify();
            }
            else Greet();
            e.Handled = true;
        }

        private void Place(Forms.Screen screen, int x, int y)
        {
            Native.Rect bounds;
            Native.GetWindowRect(handle, out bounds);
            var dpi = PresentationSource.FromVisual(this);
            Matrix matrix = dpi != null && dpi.CompositionTarget != null ? dpi.CompositionTarget.TransformToDevice : Matrix.Identity;
            int width = Math.Max(bounds.Width, (int)Math.Ceiling(Width * matrix.M11));
            int height = Math.Max(bounds.Height, (int)Math.Ceiling(Height * matrix.M22));
            var area = screen.WorkingArea;
            int right = Math.Max(area.Left, area.Right - width - 8);
            int bottom = Math.Max(area.Top, area.Bottom - height - 8);
            Native.Move(handle, Math.Max(area.Left, Math.Min(right, x)), Math.Max(area.Top, Math.Min(bottom, y)));
        }

        private void ClampPosition()
        {
            Native.Rect bounds;
            if (!Native.GetWindowRect(handle, out bounds)) return;
            Place(Forms.Screen.FromHandle(handle), bounds.Left, bounds.Top);
        }

        private void DisplayChanged(object sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(delegate { if (!closing) ClampPosition(); }));
        }

        internal void ResetPosition(Forms.Screen screen)
        {
            Place(screen, int.MaxValue, int.MaxValue);
            Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(delegate
            {
                if (closing) return;
                ClampPosition();
                SaveOrNotify();
            }));
        }

        private void RememberPosition()
        {
            Native.Rect bounds;
            if (!Native.GetWindowRect(handle, out bounds)) return;
            Settings.X = bounds.Left;
            Settings.Y = bounds.Top;
            Settings.HasPosition = true;
        }

        private void SaveOrNotify()
        {
            try { RememberPosition(); store.Save(Settings); }
            catch (IOException) { ShowSaveError(); }
            catch (UnauthorizedAccessException) { ShowSaveError(); }
        }

        private void ShowSaveError()
        {
            tray.ShowBalloonTip(4000, "设置未保存", "请检查当前用户的本地应用数据文件夹。", Forms.ToolTipIcon.Warning);
        }

        internal string Apply(Preferences draft, bool startup, bool restorePosition = false)
        {
            draft.Normalize();
            RememberPosition();
            draft.Hidden = Settings.Hidden;
            if (!restorePosition)
            {
                draft.HasPosition = Settings.HasPosition;
                draft.X = Settings.X;
                draft.Y = Settings.Y;
            }
            bool previousStartup = !smoke && ReadStartup();
            SetStartup(startup);
            try { store.Save(draft); }
            catch
            {
                if (startup != previousStartup) SetStartup(previousStartup);
                throw;
            }
            if (!Settings.GreetingLines.SequenceEqual(draft.GreetingLines))
            {
                greetingIndex = 0;
                HideBubble();
            }
            Settings = draft;
            Ui.Set(Settings.InterfaceLanguage);
            ApplySize();
            UpdatePresentation();
            UpdateLayout();
            if (restorePosition) PlaceFromSettings();
            else ClampPosition();
            SaveOrNotify();

            if (Settings.Shortcut && !registeredShortcut && !smoke)
                return Ui.T("设置已保存。Ctrl + Alt + F10 注册失败，仍可从托盘显示或隐藏。");
            if ((Settings.Typing || Settings.Skills) && !Settings.Hidden && !Settings.ReducedMotion && !TypingAvailable && !smoke)
                return Settings.GameKeyboard || (Settings.Fullscreen && Settings.Skills)
                    ? "已保存。常规键盘输入不可用，仍会尝试兼容监听。"
                    : "设置已保存。Windows 未能启用键盘互动。";
            return Ui.T("设置已保存");
        }

        internal static bool ReadStartup()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
                return key != null && key.GetValue("AnaDesktopPet") != null;
        }

        private void SetStartup(bool enabled)
        {
            if (smoke) return;
            const string run = @"Software\Microsoft\Windows\CurrentVersion\Run";
            const string entry = "AnaDesktopPet";
            string command = enabled ? "\"" + Assembly.GetExecutingAssembly().Location + "\"" : null;
            using (var current = Registry.CurrentUser.OpenSubKey(run))
            {
                if (Object.Equals(current == null ? null : current.GetValue(entry), command)) return;
            }
            using (var key = Registry.CurrentUser.CreateSubKey(run))
            {
                if (enabled) key.SetValue(entry, command);
                else key.DeleteValue(entry, false);
            }
        }

        internal void ToggleVisibility()
        {
            Settings.Hidden = !Settings.Hidden;
            if (Settings.Hidden) Hide();
            else { Show(); ClampPosition(); }
            UpdatePresentation();
            SaveOrNotify();
            RefreshSettings();
        }

        private void RefreshSettings()
        {
            if (settingsWindow != null) settingsWindow.RefreshVisibility();
        }

        internal static bool IsElevated()
        {
            using (var identity = System.Security.Principal.WindowsIdentity.GetCurrent())
            {
                var principal = new System.Security.Principal.WindowsPrincipal(identity);
                return principal.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
            }
        }

        internal string RestartAsAdministrator()
        {
            if (IsElevated()) return "桌宠已使用管理员权限。";
            try
            {
                var start = new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, "--admin-restart")
                {
                    UseShellExecute = true,
                    Verb = "runas",
                    WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory
                };
                using (Process child = Process.Start(start))
                {
                    if (child == null) return "Windows 未能启动管理员模式。";
                }
                Quit();
                return null;
            }
            catch (System.ComponentModel.Win32Exception error)
            {
                return error.NativeErrorCode == 1223 ? "已取消管理员请求。"
                    : "Windows 未能启动管理员模式。错误 " + error.NativeErrorCode + "。";
            }
        }

        internal void ShowSettings()
        {
            if (settingsWindow == null)
            {
                settingsWindow = new SettingsWindow(this);
                settingsWindow.Closed += delegate { settingsWindow = null; };
                settingsWindow.Show();
            }
            if (settingsWindow.WindowState == WindowState.Minimized) settingsWindow.WindowState = WindowState.Normal;
            settingsWindow.Activate();
        }

        internal void Quit()
        {
            closing = true;
            if (settingsWindow != null) settingsWindow.Close();
            if (!smoke) SaveOrNotify();
            Application.Current.Shutdown();
        }

        protected override void OnClosed(EventArgs e)
        {
            SystemEvents.DisplaySettingsChanged -= DisplayChanged;
            fullscreen.Stop();
            keyboard.Dispose();
            gameKeyboard.Dispose();
            idleTimer.Stop();
            actor.Stop();
            bubbleTimer.Stop();
            if (registeredTyping) Native.SetTypingInput(handle, false);
            if (registeredShortcut) Native.UnregisterHotKey(handle, Native.HotkeyId);
            tray.Visible = false;
            tray.ContextMenuStrip.Dispose();
            tray.Icon.Dispose();
            tray.Dispose();
            Marshal.FreeHGlobal(rawBuffer);
            base.OnClosed(e);
        }
    }

    internal static class Program
    {
        [STAThread]
        private static int Main(string[] arguments)
        {
            bool smoke = arguments.Length == 2 && arguments[0] == "--smoke-test";
            bool adminRestart = arguments.Length == 1 && arguments[0] == "--admin-restart";
            bool created;
            using (var instance = new Mutex(true, smoke ? @"Local\AnaDesktopPet.Tests" : @"Local\AnaDesktopPet.App", out created))
            {
                if (!created && adminRestart)
                {
                    try { created = instance.WaitOne(TimeSpan.FromSeconds(9)); }
                    catch (AbandonedMutexException) { created = true; }
                }
                if (!created)
                {
#if GAME_MODE
                    MessageBox.Show("安娜桌宠已经在运行。请先从系统托盘退出旧实例，再打开新版。", "安娜桌宠", MessageBoxButton.OK, MessageBoxImage.Information);
                    return 0;
#else
                    for (int attempt = 0; attempt < 20; attempt++)
                    {
                        IntPtr existing = Native.FindWindow(null, Native.WindowName);
                        if (existing != IntPtr.Zero)
                        {
                            Native.PostMessage(existing, Native.ShowSettingsMessage, IntPtr.Zero, IntPtr.Zero);
                            break;
                        }
                        Thread.Sleep(50);
                    }
                    return 0;
#endif
                }

                try
                {
                    string folder = smoke ? arguments[1] : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AnaDesktopPet");
                    var store = new PreferenceStore(folder);
                    var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                    var pet = new DesktopPet(store, smoke);
                    app.MainWindow = pet;
                    pet.Start();
                    if (smoke) SmokeTest.Attach(pet, store, folder);
                    else if (arguments.Length == 1 && arguments[0] == "--settings") pet.ShowSettings();
                    return app.Run();
                }
                catch (Exception error)
                {
                    if (smoke) File.WriteAllText(Path.Combine(arguments[1], "error.txt"), error.ToString());
                    else MessageBox.Show("无法启动安娜桌宠。\n" + error.Message, "安娜桌宠", MessageBoxButton.OK, MessageBoxImage.Error);
                    return 1;
                }
            }
        }

    }
}

