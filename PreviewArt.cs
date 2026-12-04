using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace NaiwaDesktop
{
    // Drawn here so the preview can run with just its executable.
    internal static class PreviewArt
    {
        internal const int Width = 288, Height = 368, BlinkFrames = 7, LaughFrames = 24;
        private static readonly Color Ink = Color.FromArgb(24, 52, 64);

        internal static Bitmap Draw(float look, float blink, float smile, int step = 0, bool pointing = false)
        {
            var frame = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(frame))
            using (var outline = new Pen(Ink, 4) { LineJoin = LineJoin.Round })
            using (var strap = new Pen(Ink, 13) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            using (var paper = new SolidBrush(Color.FromArgb(253, 244, 218)))
            using (var ink = new SolidBrush(Ink))
            using (var coral = new SolidBrush(Color.FromArgb(248, 142, 106)))
            using (var box = new LinearGradientBrush(new Rectangle(49, 63, 190, 226),
                Color.FromArgb(56, 162, 154), Color.FromArgb(26, 113, 123), 75f))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.DrawLine(strap, 104, 278, 100 - step, 330);
                g.DrawLine(strap, 184, 278, 188 + step, 330);
                g.FillEllipse(ink, 73 - step, 326, 46, 26);
                g.FillEllipse(ink, 169 + step, 326, 46, 26);
                g.DrawLine(strap, 62, 194, 39, 234 + step);
                if (pointing)
                    g.DrawLines(strap, new[] {new Point(226,194),new Point(252,209),new Point(274,196)});
                else
                    g.DrawLine(strap, 226, 194, 249, 234 - step);
                Point[] carton = {new Point(53,110),new Point(89,74),new Point(202,74),
                    new Point(235,109),new Point(235,282),new Point(221,295),
                    new Point(66,295),new Point(53,282)};
                g.FillPolygon(box, carton);
                g.DrawPolygon(outline, carton);
                g.DrawLine(outline, 54, 111, 233, 111);
                g.FillPolygon(coral, new[] {new Point(125,76),new Point(155,76),
                    new Point(164,110),new Point(164,142),new Point(134,142),new Point(134,110)});
                g.FillRectangle(paper, 78, 153, 132, 108);
                g.DrawRectangle(outline, 78, 153, 132, 108);
                float eyeHeight = Math.Max(2, 15 * (1 - blink));
                g.FillEllipse(ink, 109 + look * 9, 180 - eyeHeight/2, 10, eyeHeight);
                g.FillEllipse(ink, 161 + look * 9, 180 - eyeHeight/2, 10, eyeHeight);
                g.FillEllipse(coral, 96, 195, 13, 6);
                g.FillEllipse(coral, 179, 195, 13, 6);
                if (smile > .08f)
                {
                    g.FillEllipse(ink, 131, 200, 26, 4 + 19 * smile);
                    g.FillEllipse(coral, 137, 201 + 10 * smile, 14, 6 * smile);
                }
                else g.DrawArc(outline, 135, 194, 18, 13, 20, 140);
                g.DrawLine(outline, 90, 246, 109, 246);
                g.DrawLine(outline, 113, 246, 121, 246);
                g.DrawLine(outline, 179, 246, 197, 246);
            }
            return frame;
        }

        internal static byte[] Laugh(int index)
        {
            using (var frame = Draw(.2f, .3f, (float)(.2 + .8 * Math.Abs(Math.Sin(index * Math.PI / 8)))))
            using (var stream = new MemoryStream())
            {
                frame.Save(stream, ImageFormat.Png);
                return stream.ToArray();
            }
        }
    }
}
