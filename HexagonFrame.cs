using System;
using System.Windows;
using System.Windows.Media;

namespace AnaDesktopPet
{
    internal sealed class HexagonFrame
    {
        private readonly DrawingGroup artwork;
        internal Geometry CharacterClip { get; private set; }

        internal HexagonFrame(Rect viewport)
        {
            double radius = Math.Min((viewport.Width - 14) / Math.Sqrt(3), (viewport.Height - 14) / 2);
            var center = new Point(viewport.X + viewport.Width / 2, viewport.Y + viewport.Height / 2);
            var vertices = new Point[6];
            for (int i = 0; i < vertices.Length; i++)
            {
                double angle = -Math.PI / 2 + i * Math.PI / 3;
                vertices[i] = new Point(center.X + radius * Math.Cos(angle), center.Y + radius * Math.Sin(angle));
            }
            CharacterClip = Path(true, new Point(-1000, -1000), new Point(1000, -1000),
                new Point(1000, center.Y), new Point(vertices[1].X, center.Y), vertices[2], vertices[3],
                vertices[4], new Point(vertices[5].X, center.Y), new Point(-1000, center.Y));
            CharacterClip.Freeze();
            var body = Path(true, vertices);
            var top = Path(false, vertices[5], vertices[0], vertices[1]);
            var rim = Path(false, vertices[1], vertices[2], vertices[3], vertices[4], vertices[5]);
            artwork = new DrawingGroup();
            using (var dc = artwork.Open())
            {
                var fill = new LinearGradientBrush(ColorOf("#152349"), ColorOf("#070F24"), 90);
                dc.DrawGeometry(fill, null, body);
                dc.PushClip(body);
                double pitch = Math.Max(8, radius * .14);
                var brightTile = new SolidColorBrush(ColorOf("#432651AB"));
                var darkTile = new SolidColorBrush(ColorOf("#20284C89"));
                for (int row = 0; row < 16; row++)
                    for (int column = 0; column < 16; column++)
                    {
                        double x = center.X - radius + pitch * column;
                        double y = center.Y - radius + pitch * row;
                        bool lit = (row * 7 + column * 3) % 11 < 3;
                        dc.DrawRectangle(lit ? brightTile : darkTile, null, new Rect(x + 2, y + 2, pitch - 4, pitch - 4));
                    }
                dc.Pop();

                Stroke(dc, top, 2, "#53315792");
                Stroke(dc, rim, 15, "#181270FF");
                Stroke(dc, rim, 10, "#37167FFF");
                Stroke(dc, rim, 6.4, "#E4008CFF");
                Stroke(dc, rim, 2.6, "#FF11CFFF");
                var left = Path(false, Mix(vertices[0], vertices[5], .84), vertices[5], Mix(vertices[5], vertices[4], .59));
                var right = Path(false, Mix(vertices[0], vertices[1], .84), vertices[1], Mix(vertices[1], vertices[2], .59));
                var bottom = Path(false, Mix(vertices[2], vertices[3], .30), vertices[3], Mix(vertices[4], vertices[3], .30));
                foreach (var accent in new[] { left, right, bottom })
                {
                    Stroke(dc, accent, 10.5, "#4822A6FF");
                    Stroke(dc, accent, 6.0, "#FF16BCFF");
                    Stroke(dc, accent, 1.8, "#FF69EAFF");
                }
            }
            artwork.Freeze();
        }

        internal void Draw(DrawingContext context) { context.DrawDrawing(artwork); }

        private static Point Mix(Point from, Point to, double amount) { return from + (to - from) * amount; }

        private static Geometry Path(bool closed, params Point[] points)
        {
            var geometry = new StreamGeometry();
            using (var context = geometry.Open())
            {
                context.BeginFigure(points[0], closed, closed);
                for (int i = 1; i < points.Length; i++) context.LineTo(points[i], true, false);
            }
            return geometry;
        }

        private static Color ColorOf(string hex) { return (Color)ColorConverter.ConvertFromString(hex); }

        private static void Stroke(DrawingContext dc, Geometry path, double width, string hex)
        {
            var pen = new Pen(new SolidColorBrush(ColorOf(hex)), width)
            {
                LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round
            };
            dc.DrawGeometry(null, pen, path);
        }
    }
}



