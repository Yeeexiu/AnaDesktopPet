using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace AnaDesktopPet
{
    internal enum ActionPose { Idle, Typing, Wave, Nano, Grenade, Sleep }

    internal sealed class AnaActor : FrameworkElement
    {
        private static readonly Dictionary<string, Geometry> GeometryCache = new Dictionary<string, Geometry>();
        private static readonly Dictionary<string, Brush> BrushesByColor = new Dictionary<string, Brush>();
        private static readonly Dictionary<string, Pen> Pens = new Dictionary<string, Pen>();
        private static readonly Lazy<AnimeSprites> Sprites = new Lazy<AnimeSprites>(() => new AnimeSprites());
        private readonly DispatcherTimer timer;
        private readonly Stopwatch clock = new Stopwatch();
        private readonly Stopwatch uptime = Stopwatch.StartNew();
        internal const int TypingHoldMilliseconds = 1200;
        private long typingUntil;
        private int typingFrame = -1;
        private ActionPose action;
        private double elapsed;

        internal AnaActor()
        {
            Width = 300;
            Height = 268;
            timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(1000.0 / 40) };
            timer.Tick += delegate
            {
                double age = clock.Elapsed.TotalMilliseconds;
                if (action == ActionPose.Typing)
                {
                    if (uptime.ElapsedMilliseconds >= typingUntil) Stop();
                    return;
                }
                else
                {
                    elapsed = age / Duration(action);
                    if (elapsed >= 1)
                    {
                        if (uptime.ElapsedMilliseconds < typingUntil) Play(ActionPose.Typing);
                        else Stop();
                        return;
                    }
                }
                InvalidateVisual();
            };
        }

        internal ActionPose ActivePose { get { return action; } }
        internal int TypingFrameIndex { get { return typingFrame; } }

        internal bool IsSkill { get { return timer.IsEnabled && action >= ActionPose.Nano; } }

        private char keyLetter;
        internal void ClearKeyLetter() { keyLetter = '\0'; InvalidateVisual(); }

        internal void PulseTyping(char letter)
        {
            keyLetter = letter;
            typingUntil = uptime.ElapsedMilliseconds + TypingHoldMilliseconds;
            typingFrame = (typingFrame + 1) % AnaTypingFrames.Count;
            if (action == ActionPose.Idle) Play(ActionPose.Typing);
            else if (action == ActionPose.Typing) InvalidateVisual();
        }

        internal void ClearTyping()
        {
            typingUntil = 0;
            if (action == ActionPose.Typing) Stop();
        }

        internal void Play(ActionPose pose)
        {
            if (IsSkill && action == pose) return;
            action = pose;
            elapsed = 0;
            clock.Restart();
            timer.Start();
            InvalidateVisual();
        }

        internal void Stop()
        {
            timer.Stop();
            clock.Stop();
            typingUntil = 0;
            action = ActionPose.Idle;
            elapsed = 0;
            InvalidateVisual();
        }

        private static double Duration(ActionPose pose)
        {
            switch (pose)
            {
                case ActionPose.Nano: return 1320;
                case ActionPose.Grenade: return 1250;
                case ActionPose.Sleep: return 1390;
                case ActionPose.Wave: return 820;
                case ActionPose.Idle: return 580;
                default: return 205;
            }
        }

        private static readonly HexagonFrame DefaultFrame = CreateFrame(1);
        private HexagonFrame frameStyle = DefaultFrame;
        private double figureScale = 1;
        private int framePercent = 100;

        private static HexagonFrame CreateFrame(double scale)
        {
            return new HexagonFrame(new Rect(126 - 96 * scale, 268 - 208 * scale, 192 * scale, 208 * scale));
        }

        internal void SetProportions(int figure, int frame)
        {
            figureScale = figure / 100.0;
            if (frame != framePercent)
            {
                framePercent = frame;
                frameStyle = CreateFrame(frame / 100.0);
            }
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            if (action == ActionPose.Typing)
            {
                frameStyle.Draw(dc);
                dc.PushClip(frameStyle.CharacterClip);
                dc.PushTransform(new ScaleTransform(figureScale, figureScale, 126, 230));
                AnaTypingFrames.Draw(dc, TypingFrameIndex);
                DrawKeyLetter(dc);
                dc.Pop();
                dc.Pop();
            }
            else Draw(dc, action, elapsed, frameStyle, figureScale);
        }

        private void DrawKeyLetter(DrawingContext dc)
        {
            if (keyLetter == '\0') return;
            string[] rows = { "QWERTYUIOP", "ASDFGHJKL", "ZXCVBNM" };
            for (int row = 0; row < rows.Length; row++)
            {
                int column = rows[row].IndexOf(keyLetter);
                if (column < 0) continue;
                double x = 95 + row * 4 + column * 7;
                double y = 167 + row * 6;
                var label = new FormattedText(keyLetter.ToString(), System.Globalization.CultureInfo.InvariantCulture,
                    FlowDirection.LeftToRight, new Typeface("Segoe UI Semibold"), 13, Brushes.White, 1.0);
                dc.DrawRoundedRectangle(BrushFor("#E6223048"), null, new Rect(x - 9, y - 8, 18, 18), 4, 4);
                dc.DrawText(label, new Point(x - label.Width / 2, y - 8));
                return;
            }
        }

        private static Brush BrushFor(string color)
        {
            if (color == null) return null;
            Brush brush;
            if (!BrushesByColor.TryGetValue(color, out brush))
            {
                brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
                brush.Freeze();
                BrushesByColor.Add(color, brush);
            }
            return brush;
        }

        private static Pen PenFor(string color, double thickness)
        {
            if (color == null) return null;
            string key = color + ":" + thickness;
            Pen pen;
            if (!Pens.TryGetValue(key, out pen))
            {
                pen = new Pen(BrushFor(color), thickness) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                pen.Freeze();
                Pens.Add(key, pen);
            }
            return pen;
        }

        private static void Shape(DrawingContext dc, string data, string fill, string edge = null, double thickness = 3)
        {
            Geometry geometry;
            if (!GeometryCache.TryGetValue(data, out geometry))
            {
                geometry = Geometry.Parse(data);
                geometry.Freeze();
                GeometryCache.Add(data, geometry);
            }
            dc.DrawGeometry(BrushFor(fill), PenFor(edge, thickness), geometry);
        }

        private static void Oval(DrawingContext dc, double x, double y, double w, double h, string fill, string edge = null, double stroke = 2)
        {
            dc.DrawEllipse(BrushFor(fill), PenFor(edge, stroke), new Point(x, y), w, h);
        }

        private static void Box(DrawingContext dc, double x, double y, double w, double h, double radius, string fill, string edge = null)
        {
            dc.DrawRoundedRectangle(BrushFor(fill), PenFor(edge, 2), new Rect(x, y, w, h), radius, radius);
        }

        private static void Line(DrawingContext dc, double x, double y, double x2, double y2, string color, double width)
        {
            dc.DrawLine(PenFor(color, width), new Point(x, y), new Point(x2, y2));
        }

        private static double Ease(double value)
        {
            double t = Math.Max(0, Math.Min(1, value));
            return t * t * (3 - 2 * t);
        }

        private static double Accent(double t, double start, double peak, double end)
        {
            return Ease((t - start) / (peak - start)) * (1 - Ease((t - peak) / (end - peak)));
        }

        internal static void Draw(DrawingContext dc, ActionPose action, double time, HexagonFrame border = null, double scale = 1)
        {
            border = border ?? DefaultFrame;
            border.Draw(dc);
            var t = Math.Max(0, Math.Min(1, time));
            var poseWindow = t > .10 && t < .83;
            var usePose = action != ActionPose.Idle && poseWindow && (action != ActionPose.Grenade || t < .34);
            bool release = action == ActionPose.Grenade && t >= .34 && t < .70;
            var frame = Sprites.Value.Rest;
            if (release) frame = ThrowRelease.Value;
            else if (usePose && action == ActionPose.Nano) frame = NanoWrist.Value;

            else if (usePose) frame = Sprites.Value.Select(action);
            var movement = Accent(t, 0, .38, 1);
            double rotation = 0;
            double y = 0;

            if (action == ActionPose.Idle)
            {
                rotation = 1.4 * movement;
                y = -2 * movement;
            }
            if (usePose && action == ActionPose.Wave)
            {
                rotation = Math.Sin(t * 27) * (1.2 * movement);
                y = -3.5 * movement;
            }
            if (usePose && action == ActionPose.Grenade)
                rotation = -12 * Ease((t - .08) / .16) + 9 * Ease((t - .23) / .11);
            if (usePose && action == ActionPose.Nano) rotation = NanoTilt(t);
            if (usePose && action == ActionPose.Sleep)
                rotation = -3.0 * Accent(t, .29, .36, .52);

            dc.PushClip(border.CharacterClip);
            dc.PushTransform(new ScaleTransform(scale, scale, 126, 230));
            if (release) rotation = -21 + 8 * Ease((t - .34) / .30);
            dc.PushTransform(new TranslateTransform(release ? 15 * Accent(t, .30, .40, .70) : 0, y));
            dc.PushTransform(new RotateTransform(rotation, 126, 237));
            frame.Draw(dc);
            dc.Pop();
            dc.Pop();
            dc.Pop();
            dc.Pop();


            if (action == ActionPose.Nano && t > .27 && t < .91) Nano(dc, t, scale);
            if (action == ActionPose.Grenade && t >= .34 && t < .96) Grenade(dc, t);
            if (action == ActionPose.Sleep && t > .30 && t < .96) Sleep(dc, t);
        }

        private static void Vial(DrawingContext dc, double x, double y)
        {
            Box(dc, x - 6, y - 9, 12, 17, 4, "#CF8BFC", "#593D83");
            Box(dc, x - 4, y - 11, 8, 4, 1, "#F6DB99");
            Line(dc, x - 2, y + 2, x + 2, y - 2, "#FFF4D4", 1.7);
        }

        private static readonly Lazy<SpriteFrame> NanoWrist = new Lazy<SpriteFrame>(() =>
        {
            var source = AnimeSprites.SpriteImage.Load("AnaNano.png");
            return source.ReadFrame(0, 0, source.Width, source.Height);
        });

        private static readonly Lazy<SpriteFrame> ThrowRelease = new Lazy<SpriteFrame>(() =>
        {
            var source = AnimeSprites.SpriteImage.Load("AnaThrow.png");
            return source.ReadFrame(0, 0, source.Width, source.Height);
        });

        private static readonly Lazy<BitmapSource> Genji = new Lazy<BitmapSource>(() => ReadTarget("Genji.png"));
        private static readonly Lazy<BitmapSource> Doomfist = new Lazy<BitmapSource>(() => ReadTarget("Doomfist.png"));

        private static BitmapSource ReadTarget(string asset)
        {
            var image = AnimeSprites.SpriteImage.Load(asset);
            return image.ReadStamp(0, image.Width);
        }

        private static void TargetSprite(DrawingContext dc, BitmapSource art, double x, double floor, double maxWidth, double maxHeight)
        {
            double scale = Math.Min(maxWidth / art.PixelWidth, maxHeight / art.PixelHeight);
            double width = art.PixelWidth * scale;
            double height = art.PixelHeight * scale;
            dc.DrawImage(art, new Rect(x - width / 2, floor - height, width, height));
        }

        private static double NanoTilt(double time) { return -15 - 2 * Accent(time, .25, .36, .62); }

        private static void Nano(DrawingContext dc, double t, double scale)
        {
            double deploy = Ease((t - .27) / .14);
            double fade = 1 - Ease((t - .72) / .19);
            var tilt = new RotateTransform(NanoTilt(t), 126, 237);
            Point cuff = tilt.Transform(new Point(231, 111));
            Vector direction = tilt.Transform(new Point(232, 110.52)) - cuff;
            double slope = -direction.Y / direction.X;
            double muzzleX = 126 + (cuff.X - 126) * scale;
            double muzzleY = 230 + (cuff.Y - 230) * scale;
            double targetX = Math.Min(263, muzzleX + Math.Max(18, (muzzleY - 33) / slope));
            double targetY = muzzleY - (targetX - muzzleX) * slope;
            double x = targetX + 5;
            double y = targetY + 3;
            dc.PushOpacity(fade);
            DrawDragonbladeGenji(dc, x - 2, y + 29, t);
            dc.PushOpacity(1 - Ease((t - .47) / .24));
            double endX = muzzleX + (targetX - muzzleX) * deploy;
            double endY = muzzleY + (targetY - muzzleY) * deploy;
            Line(dc, muzzleX, muzzleY, endX, endY, "#5239BCFF", 10);
            Line(dc, muzzleX, muzzleY, endX, endY, "#FF69DFFF", 4.6);
            Line(dc, muzzleX, muzzleY, endX, endY, "#FFFFF2BB", 1.5);
            dc.PushOpacity(1 - Ease((t - .37) / .12));
            Oval(dc, muzzleX, muzzleY, 7, 5, "#743ACEFF");
            Oval(dc, muzzleX, muzzleY, 3.5, 3.5, "#FFFFF3B4");
            dc.Pop();
            dc.Pop();
            dc.Pop();
        }

        private static void DrawDragonbladeGenji(DrawingContext dc, double x, double floor, double t)
        {
            var art = Genji.Value;
            double height = Math.Min(64, 61.0 * art.PixelHeight / art.PixelWidth);
            double width = height * art.PixelWidth / art.PixelHeight;
            double handX = x - width * .40;
            double handY = floor - height * .43;
            double charge = Ease((t - .40) / .08);
            dc.PushTransform(new RotateTransform(-7 * charge, x, floor));
            TargetSprite(dc, art, x, floor, 61, 64);
            if (charge > 0)
            {
                var bounds = new Rect(x - width / 2, floor - height, width, height);
                var mask = new ImageBrush(art)
                {
                    ViewportUnits = BrushMappingMode.Absolute,
                    Viewport = bounds,
                    Stretch = Stretch.Fill
                };
                dc.PushOpacity(charge);
                dc.PushOpacityMask(mask);
                double pulse = .5 + .5 * Math.Sin(50 * t);
                dc.DrawRectangle(BrushFor("#8043C9FF"), null, bounds);
                dc.PushTransform(new TranslateTransform(bounds.Left, bounds.Top));
                dc.PushTransform(new ScaleTransform(width / 60, height / 64));
                dc.PushOpacity(.55 + .40 * pulse);
                Shape(dc, "M0,11 L17,22 L25,15 L35,29 L58,18 M1,36 L16,29 L26,39 L38,35 L48,45 L60,40 M3,58 L19,49 L27,58 L43,51 L59,59", null, "#FFC8F4FF", 2.6);
                dc.Pop();
                dc.Pop();
                dc.Pop();
                dc.Pop();
                dc.Pop();
            }
            dc.PushTransform(new TranslateTransform(handX, handY));
            Shape(dc, "M0,0 Q-18,-6 -31,-27 L-36,-34 Q-29,-33 -26,-31 Q-12,-14 2,-5 Z", "#88F32B", "#22394A", 1.6);
            Shape(dc, "M-34,-32 Q-20,-16 -2,-4 L0,-2 Q-17,-8 -34,-32 Z", "#E5FF9C");
            Line(dc, -4, 1, 3, -7, "#C1DD81", 2.5);
            Line(dc, 1, -1, 6, 4, "#28304B", 2.5);
            dc.Pop();
            dc.Pop();
        }

        private static void Grenade(DrawingContext dc, double t)
        {
            double p = Math.Min(1, (t - .34) / .33);
            if (p < 1)
            {
                double x = 238 + 41 * p;
                double y = 88 - 280 * p + 412 * p * p;
                double previous = Math.Max(0, p - .13);
                double tailX = 238 + 41 * previous;
                double tailY = 88 - 280 * previous + 412 * previous * previous;
                Line(dc, tailX, tailY, x, y, "#7768A7FF", 6);
                Line(dc, tailX, tailY, x, y, "#FFEDBCFF", 2);
                dc.PushTransform(new RotateTransform(80 + 580 * p, x, y));
                Vial(dc, x, y);
                dc.Pop();
                return;
            }
            double splash = Ease((t - .67) / .29);
            dc.PushOpacity(1 - splash);
            Oval(dc, 279, 220, 11 + 24 * splash, 6 + 10 * splash, null, "#C280F7", 3);
            Oval(dc, 279, 220, 7 + 18 * splash, 4 + 6 * splash, "#5C3E82", "#FFD780", 2);
            for (int i = 0; i < 7; i++)
            {
                double x = 279 + (i - 3) * (6 + 4 * splash);
                double y = 217 - (3 + i % 3) * 10 * splash;
                Oval(dc, x, y, 2.5, 3.4, i % 2 == 0 ? "#FFD77A" : "#D297FF");
            }
            dc.Pop();
        }

        private static void Sleep(DrawingContext dc, double t)
        {
            double progress = Math.Min(1, (t - .30) / .17);
            double fall = Ease((t - .47) / .19);
            dc.PushOpacity(1 - Ease((t - .82) / .14));
            dc.PushTransform(new RotateTransform(34 * (1 - fall), 277, 154));
            TargetSprite(dc, Doomfist.Value, 265, 153 + 9 * fall, 66, 44);
            dc.Pop();
            if (progress < 1)
            {
                double x = 241 + 20 * progress;
                double y = 106 + 24 * progress;
                Line(dc, x - 8, y - 3, x + 1, y, "#BFC9FF", 3.5);
                Line(dc, x - 2, y - 1, x + 2, y + 1, "#F6F4FF", 1.8);
            }
            if (fall > 0)
            {
                dc.PushOpacity(fall);
                dc.PushTransform(new TranslateTransform(6, -10 * fall));
                Shape(dc, "M267,127 L274,127 L267,136 L275,136 M280,117 L291,117 L279,128 L291,128", null, "#D8C6FF", 2);
                dc.Pop();
                dc.Pop();
            }
            dc.Pop();
        }

        internal static BitmapSource Preview()
        {
            return Sprites.Value.Rest.Image;
        }
    }
}













