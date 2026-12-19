using System.Numerics;
using SnowFlux.Core;

namespace SnowFlux.Tests;

public class SnowWorldTests
{
    private static readonly RectI Screen = new(0, 0, 800, 600);
    private static readonly WindowFrame Shelf = new(42, new(100, 280, 700, 500));
    private static readonly SnowSettings Still = new() { Intensity = 0, Wind = 0, Melt = 0 };

    private static SnowWorld WithBank()
    {
        var world = new SnowWorld(Screen, 1, Still, 42);
        world.SetWindows([Shelf]);
        world.Banks[0].Deposit(400, 10);
        return world;
    }

    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(120)]
    public void FallingParticlesBuildDriftsWithoutPassingThroughThinLedges(int fps)
    {
        var world = new SnowWorld(Screen, 1, new() { Speed = 100, Intensity = 100, Melt = 0 }, 7, prefill: false);
        world.SetWindows([new(1, new(0, 500, 800, 501)), new(2, new(0, 550, 800, 551))]);
        for (int i = 0; i < fps * 6; i++) world.Advance(1f / fps);
        Assert.True(world.Banks[0].Heights.ToArray().Sum() > 200);
        Assert.All(world.Banks[0].Heights.ToArray(), h => Assert.InRange(h, 0, 20));
        Assert.Equal(0, world.Banks[1].Heights.ToArray().Sum());
    }

    [Fact]
    public void MovementReleasesParticlesAtOldLocationAndStartsEmpty()
    {
        var world = WithBank();
        world.SetWindows([new(42, new(160, 280, 760, 500))]);
        Assert.True(world.Flakes.Length > 0);
        Assert.All(world.Flakes.ToArray(), f => Assert.InRange(f.Position.X, 380, 420));
        Assert.Equal(0, world.Banks[0].Heights.ToArray().Sum());
    }

    [Fact]
    public void ClosedOrMinimizedWindowsShedSnowAndRemoveTheSurface()
    {
        var world = WithBank();
        world.SetWindows([]);
        Assert.Empty(world.Banks);
        Assert.True(world.Flakes.Length > 0);
        for (int i = 0; i < 300; i++) world.Advance(0.1f);
        Assert.Equal(0, world.Flakes.Length);
    }

    [Fact]
    public void OcclusionDoesNotShowerSnowOverForegroundOrLoseUncoveredSnow()
    {
        var world = WithBank();
        world.Banks[0].Deposit(200, 8);
        world.SetWindows([new(2, new(300, 100, 500, 450), false), Shelf]);
        Assert.Equal(2, world.Banks.Count);
        Assert.Equal(0, world.Flakes.Length);
        Assert.True(world.Banks[0].HeightAt(200) > 0);
        world.SetWindows([Shelf]);
        Assert.Equal(0, world.Banks[0].HeightAt(400));
        Assert.True(world.Banks[0].HeightAt(200) > 0);
    }

    [Fact]
    public void ChangingDepthLimitsExistingSnowAndZeroDisablesAccumulation()
    {
        var world = WithBank();
        world.Configure(Still with { Depth = 5 });
        Assert.Equal(3, world.Banks[0].HeightAt(400));
        world.Configure(Still with { Depth = 0 });
        Assert.Empty(world.Banks);
    }

    [Fact]
    public void MeltDependsOnTimeAndCanBeDisabled()
    {
        var world = WithBank();
        world.Advance(0.1f);
        Assert.Equal(10, world.Banks[0].HeightAt(400));
        world.Configure(Still with { Melt = 100 });
        for (int i = 0; i < 60; i++) world.Advance(1f / 60);
        Assert.Equal(8.2f, world.Banks[0].HeightAt(400), 3);
        for (int i = 0; i < 60; i++) world.Advance(0.1f);
        Assert.Equal(0, world.Banks[0].HeightAt(400));
    }

    [Fact]
    public void HoverFlickAndSweepAreOptInAndResetOnClear()
    {
        var world = WithBank();
        Vector2 cursor = new(300, 275);
        for (int i = 0; i < 50; i++) world.Advance(0.02f, cursor);
        Assert.Null(world.HeldBall);
        for (int i = 0; i < 50; i++) world.Advance(0.02f, cursor, true);
        Assert.NotNull(world.HeldBall);
        world.Advance(0.02f, new(420, 275), true);
        Assert.Null(world.HeldBall);
        Assert.Single(world.Balls);
        Assert.Equal(0, world.Banks[0].HeightAt(400));
        Assert.True(world.Flakes.Length > 0);
        world.Clear();
        Assert.Empty(world.Balls);
        Assert.Equal(0, world.Flakes.Length);
    }

    [Fact]
    public void CollisionBreaksThrownBallIntoLooseSnow()
    {
        var world = WithBank();
        for (int i = 0; i < 45; i++) world.Advance(0.02f, new(400, 120), true);
        world.Advance(0.02f, new(400, 130), true);
        Assert.Single(world.Balls);
        for (int i = 0; i < 15; i++) world.Advance(0.02f);
        Assert.Empty(world.Balls);
        Assert.True(world.Flakes.Length >= 24);
        Assert.Equal(0, world.Banks[0].HeightAt(400));
    }

    [Fact]
    public void ParticleLimitIsEnforcedEvenDuringLargeCollapse()
    {
        var world = new SnowWorld(new(0, 0, 7680, 4320), 1, new() { Intensity = 100 }, 568);
        world.SetWindows([new(1, new(0, 900, 7680, 2000))]);
        for (int x = 0; x < 7680; x += 5) world.Banks[0].Deposit(x, 100);
        world.SetWindows([]);
        Assert.Equal(SnowWorld.ParticleLimit, world.Flakes.Length);
    }

    [Fact]
    public void ScalingKeepsDensityConstantAndDoublesRadiusAndDriftDepth()
    {
        var normal = new SnowWorld(Screen, 1, new(), 77);
        var scaled = new SnowWorld(new(-1600, 0, 0, 1200), 2, new(), 77);
        normal.SetWindows([Shelf]);
        scaled.SetWindows([new(42, new(-1400, 560, -200, 1000))]);
        Assert.Equal(normal.Flakes.Length, scaled.Flakes.Length);
        Assert.Equal(normal.Flakes[0].Radius * 2, scaled.Flakes[0].Radius);
        Assert.Equal(normal.Banks[0].Heights.Length, scaled.Banks[0].Heights.Length);
        Assert.Equal(normal.Banks[0].Edge.Headroom * 2, scaled.Banks[0].Edge.Headroom);
    }
}
