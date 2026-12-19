using System.Numerics;

namespace SnowFlux.Core;

public struct Flake
{
    public Vector2 Position;
    public Vector2 Impulse;
    public float Radius;
    public float Phase;
    public float Layer;
    public bool Crystal;
    internal float FreeFall;
}

public readonly record struct Snowball(Vector2 Position, Vector2 Velocity, float Radius);

/// <summary>One physical display or preview. Owned by its rendering thread.</summary>
public sealed class SnowWorld
{
    public const int ParticleLimit = 2200;
    private readonly Flake[] _flakes = new Flake[ParticleLimit];
    private readonly List<Snowball> _balls = new(8);
    private readonly Random _random;
    private readonly RectI _screen;
    private WindowFrame[] _windows = [];
    private List<SnowBank> _banks = [];
    private int _count;
    private float _elapsed;
    private float _spawnCredit;
    private Vector2? _lastPointer;
    private float _charge;
    private int _depth = -1;
    private SnowSettings _settings = new();

    public SnowWorld(RectI screen, float scale, SnowSettings settings, int seed, bool prefill = true)
    {
        _screen = screen;
        Scale = scale;
        _random = new(seed);
        Configure(settings);
        if (prefill)
            while (_count < TargetCount) Spawn(_random.NextSingle() * screen.Height);
    }

    public float Scale { get; }
    public ReadOnlySpan<Flake> Flakes => _flakes.AsSpan(0, _count);
    public IReadOnlyList<SnowBank> Banks => _banks;
    public IReadOnlyList<Snowball> Balls => _balls;
    public Snowball? HeldBall { get; private set; }
    public int TargetCount { get; private set; }

    public void Configure(SnowSettings settings)
    {
        _settings = settings.Normalize();
        float area = _screen.Width * (float)_screen.Height / (Scale * Scale);
        TargetCount = Math.Min(ParticleLimit - 200, (int)(area * _settings.Intensity / 240000f));
        int depth = (int)Math.Ceiling(_settings.Depth * 0.56f * Scale);
        if (depth != _depth)
        {
            _depth = depth;
            RebuildBanks(_windows);
        }
        for (int i = 0; i < _count; i++)
            _flakes[i].Radius = Radius(_flakes[i].Layer);
    }

    public void SetWindows(ReadOnlySpan<WindowFrame> windows)
    {
        if (windows.SequenceEqual(_windows)) return;
        RebuildBanks(windows.ToArray());
    }

    private void RebuildBanks(WindowFrame[] windows)
    {
        var ledges = DesktopLayout.Resolve(_screen, windows, _depth);
        var next = new List<SnowBank>(ledges.Count);
        var unchanged = new HashSet<long>();
        foreach (var now in windows)
        {
            if (!now.Collects) continue;
            foreach (var old in _windows)
            {
                if (old.Id != now.Id) continue;
                if (now.Bounds == old.Bounds) unchanged.Add(now.Id);
                break;
            }
        }

        // Reuse unchanged cells when an unrelated window moves. A split or
        // merged span only inherits the visible portion of its old height map.
        foreach (var edge in ledges)
        {
            SnowBank? bank = null;
            if (unchanged.Contains(edge.Id))
            {
                foreach (var old in _banks)
                {
                    if (old.Edge == edge)
                    {
                        bank = old;
                        break;
                    }
                    if (old.Edge.Id == edge.Id && old.Edge.Left < edge.Right && old.Edge.Right > edge.Left)
                    {
                        bank ??= new SnowBank(edge, Scale);
                        bank.CopyOverlap(old);
                    }
                }
            }
            next.Add(bank ?? new SnowBank(edge, Scale));
        }

        // Do not turn newly occluded cells into snow falling over the foreground.
        foreach (var bank in _banks)
        {
            if (unchanged.Contains(bank.Edge.Id)) continue;
            for (int i = 0; i < bank.Heights.Length; i++)
            {
                float height = bank.Heights[i];
                if (height < 0.3f) continue;
                var origin = new Vector2(bank.Center(i), bank.Edge.Y - height * 0.5f);
                Scatter(origin, Math.Min(5, 1 + (int)(height / (4 * Scale))), 45);
            }
        }
        _banks = next;
        _windows = windows;
    }

    public bool IsEmpty => _count == 0 && _balls.Count == 0 && HeldBall == null &&
        !_banks.Exists(bank => bank.Heights.ContainsAnyExcept(0f));

    public void Clear()
    {
        _count = 0;
        _spawnCredit = 0;
        foreach (var bank in _banks) bank.Clear();
        _balls.Clear();
        ResetGesture();
    }

    public void ResetGesture()
    {
        _lastPointer = null;
        _charge = 0;
        HeldBall = null;
    }

    // Substep long frames, but never fast-forward through time spent asleep.
    public void Advance(float seconds, Vector2? pointer = null, bool interactive = false)
    {
        if (!(seconds > 0)) return;
        seconds = Math.Min(seconds, 0.1f);
        if (pointer is { } p && interactive) Gesture(p, seconds);
        else ResetGesture();
        int steps = (int)Math.Ceiling(seconds * 90);
        for (int i = 0; i < steps; i++)
            Step(seconds / steps, interactive || _settings.Cursor ? pointer : null);
    }

    private float Radius(float layer) => (1 + _settings.Size * 0.066f) * (0.55f + layer) * Scale;

    private void Spawn(float y)
    {
        float layer = _random.NextSingle();
        _flakes[_count++] = new()
        {
            Position = new(_random.NextSingle() * _screen.Width, y),
            Layer = layer,
            Radius = Radius(layer),
            Phase = _random.NextSingle() * MathF.Tau,
            Crystal = layer > 0.66f && _random.Next(5) == 0
        };
    }

    private void Scatter(Vector2 origin, int amount, float speed)
    {
        while (amount-- > 0 && _count < ParticleLimit)
        {
            Spawn(origin.Y);
            ref var flake = ref _flakes[_count - 1];
            flake.Position = origin;
            flake.Impulse = new Vector2((_random.NextSingle() - 0.5f) * 2, -_random.NextSingle()) * speed * Scale;
            flake.FreeFall = 0.24f;
        }
    }

    private void Step(float dt, Vector2? pointer)
    {
        _elapsed += dt;
        float fall = (25 + 1.65f * _settings.Speed) * Scale;
        float breeze = _settings.Wind * Scale * (0.73f + 0.27f * MathF.Sin(_elapsed * 0.67f));
        float decay = MathF.Exp(-3.2f * dt);
        float melt = _settings.Melt * _settings.Melt * 0.00018f * Scale * dt;
        foreach (var bank in _banks) bank.Melt(melt);
        AdvanceBalls(dt, breeze);

        _spawnCredit = Math.Min(TargetCount, _spawnCredit + dt * TargetCount *
            (fall / _screen.Height + 0.35f));
        while (_count < TargetCount && _spawnCredit >= 1)
        {
            Spawn(-5 * Scale);
            _spawnCredit--;
        }

        for (int i = _count - 1; i >= 0; i--)
        {
            ref var f = ref _flakes[i];
            var previous = f.Position;
            f.Phase += dt * (0.8f + f.Layer);
            float drift = MathF.Sin(f.Phase) * 16 * Scale;
            var velocity = new Vector2(breeze + drift, fall) * (0.52f + f.Layer);
            if (pointer is { } cursor)
            {
                Vector2 delta = previous - cursor;
                float r = 76 * Scale;
                float distance = delta.LengthSquared();
                if (distance < r * r)
                    f.Impulse += delta * (dt * 22 * (1 - distance / (r * r)));
            }
            f.Position += (velocity + f.Impulse) * dt;
            f.Impulse *= decay;
            if (f.FreeFall > 0)
            {
                f.Impulse.Y += 550 * Scale * dt;
                f.FreeFall -= dt;
            }

            if (f.Position.Y > _screen.Height + f.Radius)
            {
                _flakes[i] = _flakes[--_count];
                continue;
            }

            if (f.Position.X < 0) f.Position.X += _screen.Width;
            if (f.Position.X >= _screen.Width) f.Position.X -= _screen.Width;

            // Sweep across the surface instead of testing a single destination pixel.
            if (f.FreeFall <= 0 && f.Position.Y > previous.Y &&
                Contact(previous, f.Position, 0, foreground: f.Layer > 0.8f) is { } hit)
            {
                hit.Deposit(f.Position.X, f.Radius * 0.42f);
                _flakes[i] = _flakes[--_count];
            }
        }
    }

    private SnowBank? Contact(Vector2 from, Vector2 to, float radius, bool foreground = false)
    {
        SnowBank? hit = null;
        float first = float.MaxValue;
        foreach (var bank in _banks)
        {
            // A near layer drifts in front of windows, keeping some snowfall
            // visible below high ledges. The taskbar catches both layers.
            if (foreground && !bank.Edge.IsTaskbar) continue;
            if (bank.Edge.Y < from.Y + radius || bank.Edge.Y - bank.Edge.Headroom > to.Y + radius ||
                !bank.Contains(to.X)) continue;
            float top = bank.Edge.Y - bank.HeightAt(to.X);
            if (to.Y + radius >= top && top < first)
            {
                hit = bank;
                first = top;
            }
        }
        return hit;
    }

    // Hover, then flick. Interactive mode never needs to take mouse capture or
    // register a global keyboard/mouse hook, so the tray remains reachable.
    private void Gesture(Vector2 point, float seconds)
    {
        var start = _lastPointer ?? point;
        _lastPointer = point;
        var velocity = (point - start) / seconds;
        float speed = velocity.Length() / Scale;
        if (speed > 45)
        {
            int steps = Math.Clamp((int)(Vector2.Distance(start, point) / (20 * Scale)), 1, 64);
            for (int i = 1; i <= steps; i++)
                Sweep(Vector2.Lerp(start, point, (float)i / steps), 37 * Scale);
        }

        if (HeldBall.HasValue && speed > 380)
        {
            if (_balls.Count < 8)
                _balls.Add(new(start, velocity * Math.Min(1, 1150 / speed), 13 * Scale));
            _charge = 0;
            HeldBall = null;
        }
        else
        {
            if (HeldBall is null) _charge = speed < 35 ? _charge + seconds : 0;
            if (_charge >= 0.55f)
                HeldBall = new(point, Vector2.Zero, Scale * 13 * Math.Min(1, (_charge - 0.45f) * 4));
            if (HeldBall.HasValue) _charge = Math.Min(1, _charge + seconds);
        }
    }

    private void Sweep(Vector2 point, float radius)
    {
        foreach (var bank in _banks)
        {
            if (Math.Abs(bank.Edge.Y - point.Y) > radius + bank.Edge.Headroom ||
                point.X + radius < bank.Edge.Left || point.X - radius > bank.Edge.Right) continue;
            for (int i = 0; i < bank.Heights.Length; i++)
            {
                float h = bank.Heights[i];
                if (h <= 0) continue;
                Vector2 center = new(bank.Center(i), bank.Edge.Y - h * 0.5f);
                float distance = Vector2.Distance(center, point);
                if (distance >= radius) continue;
                float amount = bank.Remove(i, radius - distance);
                if (amount > 0.5f) Scatter(center, 2, 175);
            }
        }
    }

    private void AdvanceBalls(float dt, float breeze)
    {
        for (int i = _balls.Count - 1; i >= 0; i--)
        {
            var ball = _balls[i];
            var velocity = ball.Velocity + new Vector2(breeze, 890 * Scale) * dt;
            var next = ball.Position + velocity * dt;
            if (velocity.Y > 0 && Contact(ball.Position, next, ball.Radius) is not null)
            {
                Sweep(next, 60 * Scale);
                Scatter(next, 24, 250);
                _balls.RemoveAt(i);
            }
            else if (next.Y > _screen.Height || next.X < 0 || next.X > _screen.Width)
                _balls.RemoveAt(i);
            else
                _balls[i] = new(next, velocity, ball.Radius);
        }
    }
}
