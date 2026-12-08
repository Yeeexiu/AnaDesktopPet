using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AnaDesktopPet
{
    internal static class AnaTypingFrames
    {
        internal const int Count = 4;
        private static readonly Rect Stage = new Rect(0, 0, 300, 268);
        // Pair order is left outer, right outer, left inner, right inner.
        private static readonly Point[] Left = {
            new Point(85, 175), new Point(89, 170), new Point(95, 179), new Point(89, 171)
        };
        private static readonly Point[] Right = {
            new Point(149, 170), new Point(146, 176), new Point(147, 171), new Point(136, 179)
        };

        private static readonly Lazy<BitmapSource[]> Frames = new Lazy<BitmapSource[]>(Create);

        internal static void Draw(DrawingContext dc, int index)
        {
            dc.DrawImage(Get(index), Stage);
        }

        internal static BitmapSource Get(int index) { return Frames.Value[index]; }

        private static BitmapSource[] Create()
        {
            var background = AnimeSprites.SpriteImage.Load("AnaTypingBase.png");
            var body = background.ReadFrame(0, 0, background.Width, background.Height);
            var hands = AnimeSprites.SpriteImage.Load("AnaTypingHands.png");
            var left = hands.ReadStamp(0, hands.Width / 2);
            var right = hands.ReadStamp(hands.Width / 2, hands.Width);
            var frames = new BitmapSource[Count];

            for (int i = 0; i < frames.Length; i++)
            {
                var visual = new DrawingVisual();
                using (var context = visual.RenderOpen())
                {
                    body.Draw(context);
                    context.DrawImage(left, new Rect(Left[i], new Size(28, 22)));
                    context.DrawImage(right, new Rect(Right[i], new Size(28, 22)));
                }
                var bitmap = new RenderTargetBitmap(600, 536, 192, 192, PixelFormats.Pbgra32);
                bitmap.Render(visual);
                bitmap.Freeze();
                frames[i] = bitmap;
            }
            return frames;
        }
    }
}

