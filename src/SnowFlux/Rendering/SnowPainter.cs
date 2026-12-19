using Avalonia.Platform;
using SkiaSharp;
using SnowFlux.Core;

namespace SnowFlux.Rendering;

internal sealed class SnowPainter : IDisposable
{
    private readonly SKImage _particle = Load("snow-particle");
    private readonly SKImage _crystal = Load("snowflake");
    private readonly SKImage _ball = Load("snowball");
    private readonly SKImage _drift = Load("snowdrift");
    private readonly SKPaint _snow = new() { IsAntialias = true, Color = new(224, 245, 255, 232) };
    private readonly SKPaint _sprite = new() { IsAntialias = true };
    private readonly SKPath _path = new();
    private static readonly SKSamplingOptions Sampling = new(SKFilterMode.Linear);

    private static SKImage Load(string name)
    {
        using var stream = AssetLoader.Open(new Uri($"avares://SnowFlux/Assets/{name}.png"));
        return SKImage.FromEncodedData(stream) ?? throw new InvalidDataException(name);
    }

    public void Draw(SKCanvas canvas, SnowWorld world)
    {
        foreach (var bank in world.Banks) DrawBank(canvas, bank);
        foreach (ref readonly var f in world.Flakes)
        {
            float x = f.Position.X, y = f.Position.Y;
            _sprite.Color = SKColors.White.WithAlpha((byte)(135 + 120 * f.Layer));
            if (f.Crystal)
            {
                canvas.Save();
                canvas.Translate(x, y);
                canvas.RotateRadians(f.Phase * 0.6f);
                DrawSprite(canvas, _crystal, 0, 0, f.Radius * 1.65f);
                canvas.Restore();
            }
            else DrawSprite(canvas, _particle, x, y, f.Radius * 1.45f);
        }
        _sprite.Color = SKColors.White;
        foreach (var ball in world.Balls) DrawSprite(canvas, _ball, ball.Position.X, ball.Position.Y, ball.Radius);
        if (world.HeldBall is { } held)
            DrawSprite(canvas, _ball, held.Position.X, held.Position.Y, held.Radius);
    }

    private void DrawSprite(SKCanvas canvas, SKImage image, float x, float y, float radius) =>
        canvas.DrawImage(image, new SKRect(x - radius, y - radius, x + radius, y + radius), Sampling, _sprite);

    private void DrawBank(SKCanvas canvas, SnowBank bank)
    {
        var edge = bank.Edge;
        float max = 0;
        var heights = bank.Heights;
        _path.Rewind();
        _path.MoveTo(edge.Left, edge.Y);
        for (int i = 0; i < heights.Length; i++)
        {
            float h = heights[i];
            max = Math.Max(max, h);
            float x = bank.Center(i);
            float next = i + 1 == heights.Length ? 0 : heights[i + 1];
            _path.QuadTo(x, edge.Y - h, x + bank.CellWidth * 0.5f, edge.Y - (h + next) * 0.5f);
        }
        if (max < 0.15f) return;
        _path.LineTo(edge.Right, edge.Y);
        _path.Close();
        canvas.DrawPath(_path, _snow);
        if (max < 2) return;

        // Clip the supplied highlight to the actual simulated silhouette.
        canvas.Save();
        canvas.ClipPath(_path, antialias: true);
        for (int x = edge.Left; x < edge.Right; x += 160)
            canvas.DrawImage(_drift, new SKRect(x, edge.Y - max * 1.4f, x + 160, edge.Y + 1), Sampling);
        canvas.Restore();
    }

    public void Dispose()
    {
        _particle.Dispose();
        _crystal.Dispose();
        _ball.Dispose();
        _drift.Dispose();
        _snow.Dispose();
        _sprite.Dispose();
        _path.Dispose();
    }
}
