using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;

internal sealed class Comic : IDisposable
{
    private static readonly Color Ink = Color.FromArgb(19, 17, 37);
    private static readonly Color Cream = Color.FromArgb(255, 247, 214);
    private static readonly Color Cyan = Color.FromArgb(17, 203, 250);
    private static readonly Color Scarlet = Color.FromArgb(244, 36, 70);

    private readonly Bitmap sprite;
    private readonly GraphicsPath bubble;
    private readonly GraphicsPath firstLine;
    private readonly GraphicsPath secondLine;

    public Comic()
    {
        using (Stream resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("SpiderMan.png"))
        using (Image artwork = Image.FromStream(resource))
            sprite = new Bitmap(artwork);

        bubble = MakeBubble();
        firstLine = Lettering("DRINK WATER", new RectangleF(19, 26, 248, 35));
        secondLine = Lettering("BOI", new RectangleF(84, 69, 120, 72));
    }

    public void Render(Graphics g, Motion motion, float scale, float sceneWidth, float sceneHeight)
    {
        g.Clear(Color.Transparent);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.ScaleTransform(scale, scale);

        if (Math.Abs(motion.Streaks) > 0.015f)
            DrawStreaks(g, motion);

        DrawCharacter(g, motion, false);
        if (motion.Y > 0)
        {
            DrawWeb(g, motion);
            DrawCharacter(g, motion, true);
        }

        if (motion.Bubble > 0.003f)
            DrawBubble(g, motion, sceneWidth, sceneHeight);
    }

    private void DrawCharacter(Graphics g, Motion motion, bool gripOnly)
    {
        GraphicsState state = g.Save();
        g.TranslateTransform(motion.X, motion.Y);
        g.RotateTransform(motion.Tilt);
        if (gripOnly)
        {
            using (GraphicsPath grip = new GraphicsPath())
            {
                grip.AddEllipse(-15, -5, 30, 18);
                g.SetClip(grip, CombineMode.Intersect);
            }
        }
        g.DrawImage(sprite, new RectangleF(-Motion.ArtWidth / 2f, -Motion.GripY, Motion.ArtWidth, Motion.ArtHeight));
        g.Restore(state);
    }

    private static void DrawWeb(Graphics g, Motion motion)
    {
        float bend = (motion.X - Motion.AnchorX) * -0.22f;
        float thickness = 2.7f - Motion.Unit((motion.Y - Motion.RestLength) / 145f) * 0.75f;
        using (GraphicsPath web = new GraphicsPath())
        using (GraphicsPath filament = new GraphicsPath())
        using (Pen outline = new Pen(Color.FromArgb(219, 20, 28, 55), thickness + 2.3f))
        using (Pen silver = new Pen(Color.FromArgb(236, 206, 236, 255), thickness))
        using (Pen sparkle = new Pen(Color.FromArgb(226, 255, 255, 255), 0.95f))
        {
            web.AddBezier(Motion.AnchorX, -5, Motion.AnchorX + bend, motion.Y * 0.31f,
                motion.X + bend, motion.Y * 0.73f, motion.X, motion.Y);
            g.DrawPath(outline, web);
            g.DrawPath(silver, web);
            float previousX = Motion.AnchorX;
            float previousY = 0;
            for (float y = 5; y <= motion.Y; y += 5)
            {
                float t = y / motion.Y;
                float x = Motion.AnchorX + (motion.X - Motion.AnchorX) * Motion.Smooth(t)
                    + 3f * bend * t * (1f - t) + (float)Math.Sin(y * 0.22f) * 1.3f;
                filament.AddLine(previousX, previousY, x, y);
                previousX = x;
                previousY = y;
            }
            g.DrawPath(sparkle, filament);
        }
    }

    private static void DrawStreaks(Graphics g, Motion motion)
    {
        float strength = Math.Abs(motion.Streaks);
        float direction = Math.Sign(motion.Streaks);
        for (int i = 0; i < 9; i++)
        {
            float side = i % 2 == 0 ? -1 : 1;
            float x = motion.X + side * (39 + i * 9);
            float y = motion.Y + direction * (13 + (i * 61 % 155));
            float length = (19 + (i * 17 % 57)) * strength;
            int alpha = (int)(strength * (i % 3 == 0 ? 182f : 116f));
            Color color = i % 3 == 0 ? Cyan : (i % 3 == 1 ? Cream : Scarlet);
            using (SolidBrush brush = new SolidBrush(Color.FromArgb(alpha, color)))
            {
                g.FillPolygon(brush, new[]
                {
                    new PointF(x, y - direction * length),
                    new PointF(x + side * 5, y),
                    new PointF(x + side * 1.5f, y + direction * 19f * strength)
                });
            }
        }
    }

    private void DrawBubble(Graphics g, Motion motion, float sceneWidth, float sceneHeight)
    {
        float progress = motion.Bubble;
        float fade = Motion.Smooth(Motion.Unit(progress * 1.85f));
        float pop = 1f + 2.7f * (float)Math.Pow(progress - 1f, 3)
            + 1.7f * (float)Math.Pow(progress - 1f, 2);
        float x = Math.Min(sceneWidth - 313f, motion.X + 50f);
        float y = Math.Min(sceneHeight - 176f, motion.Y + 65f);
        GraphicsState state = g.Save();
        g.TranslateTransform(x, y + 111f);
        g.RotateTransform(-5.25f + (1f - progress) * 10f);
        g.ScaleTransform(pop, pop);
        g.TranslateTransform(0, -111f);

        using (SolidBrush ink = Paint(Ink, fade))
        using (SolidBrush paper = Paint(Cream, fade))
        using (SolidBrush cyan = Paint(Cyan, fade))
        using (SolidBrush scarlet = Paint(Scarlet, fade))
        using (Pen border = new Pen(Color.FromArgb((int)(255 * fade), Ink), 4.3f))
        {
            border.LineJoin = LineJoin.Round;
            DrawBurst(g, cyan, scarlet, paper, border, fade);

            GraphicsState shadow = g.Save();
            g.TranslateTransform(8.5f, 10f);
            g.FillPath(ink, bubble);
            g.Restore(shadow);

            g.FillPath(paper, bubble);
            GraphicsState dots = g.Save();
            g.SetClip(bubble);
            using (SolidBrush dot = Paint(Color.FromArgb(230, 87, 101), fade * 0.47f))
            {
                for (int row = 0; row < 7; row++)
                {
                    for (int column = 0; column < 35; column++)
                    {
                        float cx = 5 + 8 * column + row % 2 * 4;
                        float cy = 145 - 6.5f * row;
                        float radius = Math.Max(0f, (row < 2 ? 1.8f : 0.95f) - (float)Math.Sin(column * Math.PI / 34f) * row * 0.28f);
                        if (radius > 0)
                            g.FillEllipse(dot, cx, cy, radius * 2f, radius * 2f);
                    }
                }
            }
            g.Restore(dots);
            g.DrawPath(border, bubble);

            GraphicsState lettersShadow = g.Save();
            g.TranslateTransform(2.3f, 2.8f);
            g.FillPath(cyan, firstLine);
            g.TranslateTransform(1f, 2.3f);
            g.FillPath(ink, secondLine);
            g.DrawPath(border, secondLine);
            g.Restore(lettersShadow);
            g.FillPath(ink, firstLine);
            g.FillPath(scarlet, secondLine);
            g.DrawPath(border, secondLine);
        }
        g.Restore(state);
    }

    private static void DrawBurst(Graphics g, Brush cyan, Brush scarlet, Brush paper, Pen border, float fade)
    {
        PointF[] cyanBurst =
        {
            new PointF(3, 63), new PointF(-9, 23), new PointF(42, 38), new PointF(64, 5),
            new PointF(91, 30), new PointF(146, 4), new PointF(151, 28), new PointF(221, 3),
            new PointF(223, 26), new PointF(261, 17), new PointF(260, 40), new PointF(307, 43),
            new PointF(282, 75), new PointF(311, 97), new PointF(271, 105), new PointF(292, 138),
            new PointF(241, 132), new PointF(239, 160), new PointF(191, 144), new PointF(129, 157),
            new PointF(89, 140), new PointF(62, 157), new PointF(46, 136), new PointF(4, 144),
            new PointF(24, 107), new PointF(-11, 95)
        };
        g.FillPolygon(cyan, cyanBurst);
        g.DrawPolygon(border, cyanBurst);
        PointF[] flash =
        {
            new PointF(252, 18), new PointF(269, -10), new PointF(273, 11), new PointF(294, 4),
            new PointF(281, 24), new PointF(289, 31), new PointF(265, 36)
        };
        g.FillPolygon(scarlet, flash);
        g.DrawPolygon(border, flash);
        using (Pen white = new Pen(Color.FromArgb((int)(245 * fade), Cream), 2.4f))
        {
            g.DrawLine(white, 279, 22, 287, 12);
            g.DrawLine(white, 290, 33, 305, 26);
        }
        PointF[] glint =
        {
            new PointF(302, 126), new PointF(306, 137), new PointF(317, 142), new PointF(306, 146),
            new PointF(302, 157), new PointF(297, 146), new PointF(286, 142), new PointF(297, 138)
        };
        g.FillPolygon(paper, glint);
        g.DrawPolygon(border, glint);
    }

    private static GraphicsPath MakeBubble()
    {
        GraphicsPath path = new GraphicsPath();
        path.StartFigure();
        path.AddBezier(19, 114, 2, 106, -2, 88, 6, 76);
        path.AddBezier(6, 76, -1, 54, 16, 37, 34, 35);
        path.AddBezier(34, 35, 43, 16, 62, 12, 80, 18);
        path.AddBezier(80, 18, 95, 4, 116, 7, 131, 14);
        path.AddBezier(131, 14, 152, 4, 176, 8, 188, 17);
        path.AddBezier(188, 17, 207, 7, 232, 13, 245, 28);
        path.AddBezier(245, 28, 270, 27, 282, 39, 283, 56);
        path.AddBezier(283, 56, 299, 68, 296, 86, 284, 98);
        path.AddBezier(284, 98, 292, 117, 273, 137, 249, 138);
        path.AddBezier(249, 138, 233, 153, 208, 153, 190, 145);
        path.AddBezier(190, 145, 166, 155, 143, 153, 127, 147);
        path.AddBezier(127, 147, 105, 158, 72, 152, 54, 138);
        path.AddBezier(54, 138, 25, 142, 6, 145, -22, 158);
        path.AddBezier(-22, 158, -6, 140, 5, 131, 19, 114);
        path.CloseFigure();
        return path;
    }

    private static GraphicsPath Lettering(string text, RectangleF bounds)
    {
        using (FontFamily family = new FontFamily("Impact"))
        using (Matrix fit = new Matrix())
        using (Matrix shear = new Matrix(1, 0, -0.16f, 1, 0, 0))
        {
            GraphicsPath letters = new GraphicsPath();
            letters.AddString(text, family, (int)FontStyle.Regular, 100, Point.Empty, StringFormat.GenericTypographic);
            letters.Transform(shear);
            RectangleF original = letters.GetBounds();
            fit.Translate(bounds.X, bounds.Y);
            fit.Scale(bounds.Width / original.Width, bounds.Height / original.Height);
            fit.Translate(-original.X, -original.Y);
            letters.Transform(fit);
            return letters;
        }
    }

    private static SolidBrush Paint(Color color, float opacity)
    {
        return new SolidBrush(Color.FromArgb((int)(opacity * 255f), color));
    }

    public void Dispose()
    {
        sprite.Dispose();
        bubble.Dispose();
        firstLine.Dispose();
        secondLine.Dispose();
    }
}
