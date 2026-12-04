using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace NaiwaDesktop
{
    internal sealed class FileSnack
    {
        internal static readonly FileSnack[] Menu =
        {
            new FileSnack("图片果冻", "像一口晚霞。", Color.FromArgb(94, 153, 139), 0),
            new FileSnack("文档饼干", "纸香酥脆。", Color.FromArgb(197, 132, 63), 1),
            new FileSnack("压缩包糖", "外面一颗，里面三颗！", Color.FromArgb(140, 108, 175), 2)
        };

        internal readonly string Label, Reply;
        private readonly Color color;
        private readonly int decoration;

        private FileSnack(string label, string reply, Color color, int decoration)
        { Label = label; Reply = reply; this.color = color; this.decoration = decoration; }

        internal Bitmap DrawIcon()
        {
            var icon = new Bitmap(24, 24, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(icon))
            using (var fill = new SolidBrush(color))
            using (var white = new SolidBrush(Color.White))
            using (var line = new Pen(Color.White, 1.2f))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.FillRectangle(fill, 3, 4, 18, 16);
                if (decoration == 0)
                {
                    g.FillEllipse(white, 14, 7, 3, 3);
                    g.FillPolygon(white, new[] {new Point(5,17),new Point(10,11),new Point(13,15),
                        new Point(16,12),new Point(19,17)});
                }
                else if (decoration == 1)
                {
                    g.DrawLine(line, 7, 8, 17, 8);
                    g.DrawLine(line, 7, 12, 17, 12);
                    g.DrawLine(line, 7, 16, 13, 16);
                }
                else
                {
                    g.DrawLine(line, 12, 5, 12, 16);
                    for (int y = 7; y <= 13; y += 3)
                        g.DrawLine(line, 10, y, 14, y);
                    g.DrawEllipse(line, 10, 14, 4, 4);
                }
            }
            return icon;
        }
    }
}
