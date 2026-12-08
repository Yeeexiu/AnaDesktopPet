using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AnaDesktopPet
{
    internal sealed class SpriteFrame
    {
        internal BitmapSource Image { get; private set; }
        private readonly Rect bounds;

        internal SpriteFrame(BitmapSource image, Rect bounds)
        {
            Image = image;
            this.bounds = bounds;
        }

        internal void Draw(DrawingContext dc) { dc.DrawImage(Image, bounds); }
    }

    internal sealed class AnimeSprites
    {
        internal readonly SpriteFrame Rest;
        private readonly SpriteFrame[] poses;

        internal AnimeSprites()
        {
            var neutral = SpriteImage.Load("AnaNeutral.png");
            Rest = neutral.ReadFrame(0, 0, neutral.Width, neutral.Height);
            var sheet = SpriteImage.Load("AnaActions.png");
            poses = new SpriteFrame[3];
            for (int index = 0; index < poses.Length; index++)
            {
                int left = sheet.Width * index / poses.Length;
                int right = sheet.Width * (index + 1) / poses.Length;
                poses[index] = sheet.ReadFrame(left, 0, right, sheet.Height);
            }
        }

        internal SpriteFrame Select(ActionPose pose)
        {
            switch (pose)
            {
                case ActionPose.Wave: return poses[0];

                case ActionPose.Grenade: return poses[1];
                case ActionPose.Sleep: return poses[2];
                default: return Rest;
            }
        }

        internal sealed class SpriteImage
        {
            private readonly BitmapSource source;
            private readonly byte[] pixels;
            internal int Width { get { return source.PixelWidth; } }
            internal int Height { get { return source.PixelHeight; } }

            private SpriteImage(BitmapSource source)
            {
                this.source = source;
                pixels = new byte[Width * Height * 4];
                source.CopyPixels(pixels, Width * 4, 0);
            }

            internal static SpriteImage Load(string resource)
            {
                using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
                {
                    if (stream == null) throw new InvalidDataException("Missing sprite asset " + resource);
                    var image = BitmapFrame.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                    var format = new FormatConvertedBitmap(image, PixelFormats.Pbgra32, null, 0);
                    format.Freeze();
                    return new SpriteImage(format);
                }
            }

            internal BitmapSource ReadStamp(int x0, int x1)
            {
                int left = x1, right = x0, top = Height, bottom = 0;
                for (int y = 0; y < Height; y++)
                    for (int x = x0; x < x1; x++)
                    {
                        if (pixels[(y * Width + x) * 4 + 3] < 75) continue;
                        left = Math.Min(left, x);
                        right = Math.Max(right, x);
                        top = Math.Min(top, y);
                        bottom = Math.Max(bottom, y);
                    }
                if (right - left < 25 || bottom - top < 25)
                    throw new InvalidDataException("A typing hand sprite could not be located.");
                var image = new CroppedBitmap(source, new Int32Rect(left, top, right - left + 1, bottom - top + 1));
                image.Freeze();
                return image;
            }

            internal SpriteFrame ReadFrame(int x0, int y0, int x1, int y1)
            {
                int left = x1, right = x0, top = y1, bottom = y0, clear = 0;
                for (int y = y0; y < y1; y++)
                    for (int x = x0; x < x1; x++)
                    {
                        byte alpha = pixels[(y * Width + x) * 4 + 3];
                        if (alpha < 30) { clear++; continue; }
                        left = Math.Min(left, x);
                        right = Math.Max(right, x);
                        top = Math.Min(top, y);
                        bottom = Math.Max(bottom, y);
                    }

                if (right - left < 30 || bottom - top < 30 ||
                    clear < (x1 - x0) * (y1 - y0) / 10)
                    throw new InvalidDataException("A sprite frame is missing its transparent margin.");

                int seatLeft = right, seatRight = left;
                int cut = top + (bottom - top) * 90 / 100;
                int slice = top + (bottom - top) * 81 / 100;
                for (int y = slice; y < cut; y++)
                    for (int x = left; x <= right; x++)
                        if (pixels[(y * Width + x) * 4 + 3] > 140)
                        {
                            seatLeft = Math.Min(seatLeft, x);
                            seatRight = Math.Max(seatRight, x);
                        }

                int height = bottom - top + 1;
                int width = right - left + 1;
                double seatCenter = (seatLeft + seatRight) * .5;
                double scale = 229.0 / height;
                double targetX = 126 - (seatCenter - left) * scale;
                var cropped = new CroppedBitmap(source, new Int32Rect(left, top, width, height));
                var image = new TransformedBitmap(cropped, new ScaleTransform(Math.Min(1, 460.0 / height), Math.Min(1, 460.0 / height)));
                image.Freeze();
                return new SpriteFrame(image, new Rect(targetX, 250 - height * scale, width * scale, height * scale));
            }
        }
    }
}


