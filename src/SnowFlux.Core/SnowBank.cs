namespace SnowFlux.Core;

public sealed class SnowBank
{
    private readonly float[] _heights, _capacity;

    public SnowBank(Ledge edge, float scale)
    {
        Edge = edge;
        int count = Math.Max(1, (int)Math.Ceiling((edge.Right - edge.Left) / (5f * scale)));
        CellWidth = (edge.Right - edge.Left) / (float)count;
        _heights = new float[count];
        _capacity = new float[count];
        // Two wavelengths preserve a soft silhouette even after hours of snow.
        // Screen-relative phase keeps the profile stable when a ledge is split.
        for (int i = 0; i < count; i++)
        {
            float x = Center(i) / scale + edge.Id % 127;
            float relief = 0.79f + 0.14f * MathF.Sin(x * 0.048f) + 0.07f * MathF.Sin(x * 0.13f);
            _capacity[i] = edge.Headroom < 5 ? edge.Headroom : edge.Headroom * relief;
        }
    }

    public Ledge Edge { get; }
    public float CellWidth { get; }
    public ReadOnlySpan<float> Heights => _heights;
    public float Center(int index) => Edge.Left + (index + 0.5f) * CellWidth;
    public bool Contains(float x) => x >= Edge.Left && x < Edge.Right;
    private int Index(float x) => Math.Clamp((int)((x - Edge.Left) / CellWidth), 0, _heights.Length - 1);
    public float HeightAt(float x) => Contains(x) ? _heights[Index(x)] : 0;

    public void Deposit(float x, float amount)
    {
        if (!Contains(x)) return;
        int center = Index(x);
        for (int i = Math.Max(0, center - 3); i <= Math.Min(_heights.Length - 1, center + 3); i++)
        {
            float weight = (4 - Math.Abs(i - center)) * 0.25f;
            _heights[i] = Math.Min(_capacity[i], _heights[i] + amount * weight);
        }
    }

    internal void CopyOverlap(SnowBank previous)
    {
        for (int i = 0; i < _heights.Length; i++)
        {
            float x = Center(i);
            if (previous.Contains(x))
                _heights[i] = Math.Min(previous.HeightAt(x), _capacity[i]);
        }
    }

    internal void Clear() => Array.Clear(_heights);

    internal float Remove(int index, float amount)
    {
        float removed = Math.Min(amount, _heights[index]);
        _heights[index] -= removed;
        return removed;
    }

    public void Melt(float amount)
    {
        if (amount <= 0) return;
        for (int i = 0; i < _heights.Length; i++)
            _heights[i] = Math.Max(0, _heights[i] - amount);
    }
}
