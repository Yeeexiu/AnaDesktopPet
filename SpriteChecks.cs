using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AnaDesktopPet
{
    internal static class SpriteChecks
    {
        internal static void Verify(DesktopPet pet, string folder)
        {
            var idle = new DrawingVisual();
            using (var dc = idle.RenderOpen())
            {
                dc.DrawRectangle(Palette.Background, null, new Rect(0, 0, 268, 278));
                dc.PushTransform(new TranslateTransform(8, 5));
                AnaActor.Draw(dc, ActionPose.Idle, 0);
                dc.Pop();
            }
            var portrait = new RenderTargetBitmap(536, 556, 192, 192, PixelFormats.Pbgra32);
            portrait.Render(idle);
            Save(portrait, Path.Combine(folder, "AnaV312Idle.png"));
            VerifyRawDecode();
            VerifyKeyboardObserver();
            using (var gameKeyboard = new GameKeyboardDevice(delegate {}))
            {
                var handle = new System.Windows.Interop.WindowInteropHelper(pet).Handle;
                Require(gameKeyboard.VerifyDeviceFormat(handle), "Windows could not initialize the non-exclusive DirectInput keyboard.");
            }
            VerifyTypingHold(pet);
            VerifyTypingSequence(pet);
            pet.HandleKeyboard(-1, true, false, key: 'A');
            int heldFrame = pet.CurrentTypingFrame;
            pet.HandleKeyboard(-1, true, false, key: 'A');
            Require(pet.CurrentTypingFrame == heldFrame, "Holding A advanced the animation.");
            pet.HandleKeyboard(-1, false, false, key: 'A');
            pet.HandleKeyboard(-1, true, false, key: 'A');
            Require(pet.CurrentTypingFrame != heldFrame, "A fresh press did not advance.");
            pet.HandleKeyboard(-1, false, false, key: 'A');
            VerifyTypingFramePixels(folder);

            pet.HandleKeyboard(-1, true, false);
            Require(pet.CurrentPose == ActionPose.Typing, "Typing did not move a hand.");
            pet.HandleKeyboard(0, true, false);
            Require(pet.CurrentPose == ActionPose.Nano, "Q did not start Nano Boost.");
            pet.HandleKeyboard(1, true, false);
            Require(pet.CurrentPose == ActionPose.Grenade, "E did not start Bio Grenade.");
            pet.HandleKeyboard(0, true, false);
            Require(pet.CurrentPose == ActionPose.Grenade, "A repeating Q restarted a skill.");
            pet.HandleKeyboard(0, false, false);
            pet.HandleKeyboard(0, true, false);
            Require(pet.CurrentPose == ActionPose.Nano, "A fresh Q did not start Nano Boost.");
            pet.HandleKeyboard(3, true, false);
            Require(pet.CurrentPose == ActionPose.Sleep, "Shift did not start Sleep Dart.");
            pet.HandleKeyboard(1, false, false);
            pet.HandleKeyboard(1, true, true);
            Require(pet.CurrentPose == ActionPose.Sleep, "A modifier chord started a skill.");

            VerifyFullscreenSkillInput(pet);
            VerifyFullscreenZOrder(pet);

            WriteSheet(folder);
            for (int frame = 0; frame < 23; frame++) WriteSheet(folder, frame);
            Save(pet.Character, Path.Combine(folder, "AnaV3Portrait.png"));
        }

        private static void VerifyKeyboardObserver()
        {
            int slot;
            bool down;
            Require(BackgroundKeyboard.DecodeEvent(0x100, 0x51, out slot, out down) && slot == 0 && down, "The observer did not classify Q.");
            Require(BackgroundKeyboard.DecodeEvent(0x101, 0x45, out slot, out down) && slot == 1 && !down, "The observer did not classify E release.");
            Require(BackgroundKeyboard.DecodeEvent(0x100, 0xA1, out slot, out down) && slot == 3 && down, "The observer did not classify Right Shift.");
            Require(BackgroundKeyboard.DecodeEvent(0x100, 0x57, out slot, out down) && slot == -1 && down, "A regular key did not become a generic typing pulse.");
            using (var observer = new BackgroundKeyboard(System.Windows.Threading.Dispatcher.CurrentDispatcher, delegate {}))
            {
                observer.Configure(true, false);
                Require(System.Threading.SpinWait.SpinUntil(() => observer.Installed, 2500), "Windows did not install the background keyboard observer.");
                observer.Configure(false, false);
                Require(System.Threading.SpinWait.SpinUntil(() => !observer.Installed, 2500), "Windows did not remove the background keyboard observer.");
            }
        }

        private static void VerifyTypingHold(DesktopPet pet)
        {
            pet.HandleKeyboard(-1, true, false);
            ActionPose typing = pet.CurrentPose;
            Require(typing == ActionPose.Typing, "Typing did not enter a typing pose.");
            PumpDispatcher(310);
            Require(pet.CurrentPose == typing, "A short gap reset the typing pose.");
            pet.HandleKeyboard(-1, true, false);
            PumpDispatcher(550);
            pet.HandleKeyboard(-1, true, false);
            PumpDispatcher(550);
            Require(pet.CurrentPose == typing, "A new keystroke changed or failed to extend the typing pose.");
            PumpDispatcher(AnaActor.TypingHoldMilliseconds);
            Require(pet.CurrentPose == ActionPose.Idle, "Typing did not return to idle after the hold.");
        }

        private static void PumpDispatcher(int milliseconds)
        {
            var frame = new System.Windows.Threading.DispatcherFrame();
            var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(milliseconds) };
            timer.Tick += delegate { timer.Stop(); frame.Continue = false; };
            timer.Start();
            System.Windows.Threading.Dispatcher.PushFrame(frame);
        }

        private static void VerifyTypingFramePixels(string folder)
        {
            byte[] first = null;
            const double scale = 2;
            var handArea = new Rect(83 * scale, 168 * scale, 98 * scale, 35 * scale);
            for (int index = 0; index < AnaTypingFrames.Count; index++)
            {
                BitmapSource frame = AnaTypingFrames.Get(index);
                Save(frame, Path.Combine(folder, "typing-" + index + ".png"));
                int width = frame.PixelWidth;
                int stride = width * 4;
                byte[] pixels = new byte[stride * frame.PixelHeight];
                frame.CopyPixels(pixels, stride, 0);
                if (first == null)
                {
                    first = pixels;
                    continue;
                }
                int changed = 0;
                for (int i = 0; i < pixels.Length; i += 4)
                {
                    if (pixels[i] == first[i] && pixels[i + 1] == first[i + 1] &&
                        pixels[i + 2] == first[i + 2] && pixels[i + 3] == first[i + 3]) continue;
                    changed++;
                    int pixel = i / 4;
                    Require(handArea.Contains(pixel % width, pixel / width), "A typing frame changed the body or scene.");
                }
                Require(changed > 100, "A typing frame did not change the hand positions.");
            }
        }

        private static void VerifyTypingSequence(DesktopPet pet)
        {
            int prior = pet.CurrentTypingFrame;
            int expected = (prior + 1) % AnaTypingFrames.Count;
            pet.HandleKeyboard(-1, true, false, "常规输入", 7000);
            Require(pet.CurrentTypingFrame == expected, "The press did not advance the typing frame.");
            pet.HandleKeyboard(-1, true, false, "游戏兼容监听", 7001);
            Require(pet.CurrentTypingFrame == expected, "The two input paths advanced the same press twice.");
            for (int step = 1; step <= AnaTypingFrames.Count; step++)
            {
                pet.HandleKeyboard(-1, true, false, "常规输入", 7000 + step * 100);
                Require(pet.CurrentTypingFrame == (expected + step) % AnaTypingFrames.Count, "The typing images did not cycle in order.");
            }
        }

        private static void VerifyFullscreenSkillInput(DesktopPet pet)
        {
            pet.ApplyFullscreenSkillState(0, false, true);
            pet.ApplyFullscreenSkillState(1, false, false);
            Require(pet.CurrentPose == ActionPose.Nano, "Fullscreen Q fallback did not trigger.");
            pet.HandleKeyboard(1, true, false);
            pet.ApplyFullscreenSkillState(3, false, false);
            Require(pet.CurrentPose == ActionPose.Grenade, "Fullscreen polling duplicated Raw Input or a held key.");
            pet.ApplyFullscreenSkillState(0, false, false);
            pet.ApplyFullscreenSkillState(4, false, false);
            Require(pet.CurrentPose == ActionPose.Sleep, "Fullscreen Shift fallback did not trigger.");
            pet.ApplyFullscreenSkillState(0, false, false);
            pet.ApplyFullscreenSkillState(2, false, false);
            Require(pet.CurrentPose == ActionPose.Grenade, "Fullscreen E fallback did not trigger.");
            pet.ApplyFullscreenSkillState(1, false, true);
            pet.ApplyFullscreenSkillState(1, false, false);
            Require(pet.CurrentPose == ActionPose.Grenade, "A key held when entering fullscreen triggered a skill.");
            pet.ApplyFullscreenSkillState(0, false, false);
            pet.ApplyFullscreenSkillState(1, true, false);
            Require(pet.CurrentPose == ActionPose.Grenade, "A fullscreen shortcut chord triggered a skill.");
            pet.ApplyFullscreenSkillState(0, false, true);
        }

        private static void VerifyFullscreenZOrder(DesktopPet pet)
        {
            var host = new System.Windows.Interop.WindowInteropHelper(pet).Handle;
            var display = System.Windows.Forms.Screen.FromHandle(host).Bounds;
            var priorForeground = Native.GetForegroundWindow();
            Native.Rect before, after;
            Require(Native.GetWindowRect(host, out before), "Desktop pet has no bounds.");
            using (var windowed = MockWindow(display.X, display.Y, 400, 300))
            {
                IntPtr monitor;
                Require(!Native.CoversDisplay(windowed.Handle, out monitor), "A normal window was treated as fullscreen.");
                Require(!Native.KeepPetAboveFullScreen(host, windowed.Handle), "Compatibility re-ordered a normal window.");
            }
            using (var screen = MockWindow(display.X, display.Y, display.Width, display.Height))
            {
                IntPtr monitor;
                Require(Native.CoversDisplay(screen.Handle, out monitor), "Fullscreen borderless window was not detected.");
                Require(Native.IsAbove(screen.Handle, host), "The borderless test window did not start above the pet.");
                Require(Native.KeepPetAboveFullScreen(host, screen.Handle), "Could not reassert topmost over borderless fullscreen.");
                Require(Native.IsAbove(host, screen.Handle), "The window was left behind the fullscreen fixture.");
                Require(!Native.KeepPetAboveFullScreen(host, screen.Handle), "The z-order was changed again without cause.");
                Require(Native.GetForegroundWindow() == priorForeground, "Compatibility stole foreground focus.");
                Require(Native.GetWindowRect(host, out after) && before.Left == after.Left && before.Top == after.Top,
                    "Reasserting topmost moved the pet.");
            }
        }

        private static System.Windows.Interop.HwndSource MockWindow(int x, int y, int width, int height)
        {
            var parameters = new System.Windows.Interop.HwndSourceParameters("Ana fullscreen smoke fixture", width, height)
            {
                PositionX = x,
                PositionY = y,
                WindowStyle = unchecked((int)0x90000000),
                ExtendedWindowStyle = 0x08000088,
                UsesPerPixelOpacity = true
            };
            return new System.Windows.Interop.HwndSource(parameters) { RootVisual = new DrawingVisual() };
        }

        private static void VerifyRawDecode()
        {
            IntPtr buffer = Marshal.AllocHGlobal(16);
            try
            {
                short[] keys = { 0x51, 0x45, 0xA0, 0xA1, 0x41 };
                for (int index = 0; index < keys.Length; index++)
                {
                    Marshal.WriteInt16(buffer, 2, 0);
                    Marshal.WriteInt16(buffer, 6, keys[index]);
                    bool down;
                    int slot;
                    Require(Native.DecodeKeyboard(buffer, 0, out down, out slot) && down &&
                        slot == (index < 4 ? index : -1), "Keyboard packet was misclassified.");
                    Marshal.WriteInt16(buffer, 2, 1);
                    Require(Native.DecodeKeyboard(buffer, 0, out down, out slot) && !down, "Release was classified as a press.");
                }
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        private static Brush Paint(string hex)
        {
            return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        }

        private static void Caption(DrawingContext dc, string label, double size, double x, double y, bool primary)
        {
            var text = new FormattedText(label, CultureInfo.GetCultureInfo("zh-CN"), FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Microsoft YaHei UI"), FontStyles.Normal, primary ? FontWeights.Bold : FontWeights.Normal, FontStretches.Normal),
                size, Paint(primary ? "#ECF4FA" : "#AAC3D5"), 1);
            dc.DrawText(text, new Point(x, y));
        }

        private static void WriteSheet(string folder, int frame = -1)
        {
            string[] descriptions = { "纳米激素强化源氏", "药瓶抛出，紫金飞溅", "睡眠针命中铁拳" };
            string[] titles = { "Q  纳米激素", "E  生物手雷", "Shift  睡眠针" };
            string[] backgrounds = { "#21354C", "#39393C", "#30304C" };
            double[] phases = { .48, .63, .68 };
            double[] duration = { 1320, 1250, 1390 };
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                dc.DrawRectangle(Paint("#111A27"), null, new Rect(0, 0, 930, 380));
                Caption(dc, "安娜桌宠 · 技能动作", 24, 24, 15, true);
                for (int index = 0; index < titles.Length; index++)
                {
                    int x = 23 + index * 298;
                    dc.DrawRoundedRectangle(Paint(backgrounds[index]), null, new Rect(x, 59, 287, 296), 13, 13);
                    dc.PushTransform(new TranslateTransform(x - 4, 62));
                    dc.PushTransform(new ScaleTransform(.96, .96));
                    AnaActor.Draw(dc, (ActionPose)((int)ActionPose.Nano + index),
                        frame < 0 ? phases[index] : Math.Min(1, frame * 70.0 / duration[index]));
                    dc.Pop();
                    dc.Pop();
                    Caption(dc, titles[index], 17, x + 15, 299, true);
                    Caption(dc, descriptions[index], 12, x + 15, 324, false);
                }
            }
            var sheet = new RenderTargetBitmap(930, 380, 96, 96, PixelFormats.Pbgra32);
            sheet.Render(visual);
            Save(sheet, Path.Combine(folder, frame >= 0 ? String.Format("motion-{0:00}.png", frame) : "AnaV3Skills.png"));
        }

        private static void Save(BitmapSource image, string destination)
        {
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            using (Stream stream = File.Create(destination)) encoder.Save(stream);
        }
    }
}


