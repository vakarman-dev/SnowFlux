using SkiaSharp;

namespace SnowFlux.Rendering;

internal static class Landscape
{
    internal static SKImage Create(int width, int height, int scale)
    {
        using var buffer = SKSurface.Create(new SKImageInfo(width * scale, height * scale));
        using var paint = new SKPaint { IsAntialias = true };
        var canvas = buffer.Canvas;
        canvas.Scale(scale);
        using var sky = SKShader.CreateLinearGradient(new(0, 0), new(0, 180),
            [new(14, 36, 67), new(47, 94, 139), new(152, 191, 212)], [0, 0.6f, 1], SKShaderTileMode.Clamp);
        paint.Shader = sky;
        canvas.DrawRect(0, 0, width, height, paint);
        using var glow = SKShader.CreateRadialGradient(new(341, 39), 73,
            [new(175, 241, 255, 115), new(165, 225, 255, 0)], SKShaderTileMode.Clamp);
        paint.Shader = glow;
        canvas.DrawRect(0, 0, width, height, paint);
        paint.Shader = null;
        paint.Color = new(224, 249, 255);
        canvas.DrawCircle(341, 39, 14, paint);
        var random = new Random(950);
        for (int i = 0; i < 80; i++)
        {
            paint.Color = new(210, 246, 255, (byte)random.Next(65, 195));
            canvas.DrawCircle(random.Next(width), random.Next(100), random.NextSingle() * 0.75f + 0.2f, paint);
        }

        void Shape(string path, uint color)
        {
            using var mountain = SKPath.ParseSvgPathData(path);
            paint.Color = new(color);
            canvas.DrawPath(mountain, paint);
        }

        Shape("M0,103 L32,78 59,95 101,43 136,82 175,55 232,108 290,47 335,106 382,76 422,109 V190 H0Z", 0xFF427397);
        Shape("M61,93 L101,43 132,78 106,61 103,67 95,60 77,84Z M242,97 L290,47 323,90 290,65 284,75 279,71Z", 0xFF96C5E0);
        Shape("M0,106 L48,63 86,102 124,82 181,120 255,95 286,114 372,57 422,108 V190 H0Z", 0xFF244966);
        Shape("M0,106 L48,63 40,90 31,88 16,108Z M286,114 L372,57 345,97 339,94 313,114Z", 0xFF5187AB);
        Shape("M8,99 L48,63 72,88 48,75 41,83 39,79Z M321,91 L372,57 401,86 373,69 357,84 359,75Z", 0xFFC3E4F6);
        for (int layer = 0; layer < 3; layer++)
        {
            paint.Color = layer switch { 0 => new(35, 75, 96), 1 => new(22, 53, 78), _ => new(12, 35, 55) };
            for (float x = -6; x < width + 10; x += 3 + layer * 2)
            {
                float ground = 147 + layer * 20 - MathF.Abs(x - 212) * 0.12f + MathF.Sin(x * 0.043f) * 5;
                float tree = random.Next(7, 24 + 14 * layer);
                canvas.DrawRect(x - 6, ground - 3, 12, 190 - ground, paint);
                using var path = new SKPath();
                for (int n = 0; n < 3; n++)
                {
                    float tip = ground - tree + n * tree * 0.22f;
                    float half = tree * (0.09f + n * 0.045f);
                    path.MoveTo(x, tip);
                    path.LineTo(x - half, tip + tree * 0.56f);
                    path.LineTo(x + half, tip + tree * 0.56f);
                    path.Close();
                }
                canvas.DrawPath(path, paint);
            }
        }

        paint.Color = new(10, 29, 49, 236);
        canvas.DrawRoundRect(88, 66, 190, 92, 6, 6, paint);
        paint.Color = new(154, 209, 240, 185);
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = 0.85f;
        canvas.DrawRoundRect(88, 66, 190, 92, 6, 6, paint);
        paint.Style = SKPaintStyle.Fill;
        canvas.DrawCircle(99, 75, 2, paint);
        canvas.DrawCircle(107, 75, 2, paint);
        canvas.DrawCircle(115, 75, 2, paint);
        paint.Color = new(63, 105, 140);
        canvas.DrawRect(88, 84, 190, 0.75f, paint);
        paint.Color = new(8, 24, 40);
        canvas.DrawRect(0, 184, width, height - 184, paint);
        paint.Color = new(157, 232, 255);
        for (int i = -1; i <= 1; i++) canvas.DrawRoundRect(208 + i * 14, 190, 7, 7, 1.5f, 1.5f, paint);
        return buffer.Snapshot();
    }
}
