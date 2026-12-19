using SnowFlux.Core;

namespace SnowFlux.Tests;

public class DesktopLayoutTests
{
    private static readonly RectI Screen = new(-1920, -180, 0, 900);

    [Fact]
    public void ClipsBothAxesInLocalMonitorSpace()
    {
        WindowFrame[] windows =
        [
            new(1, new(-2100, -160, -1020, 550)),
            new(2, new(-800, -250, -360, 300)),
            new(3, new(-400, 660, 300, 720)),
            new(4, new(5, 800, 300, 950))
        ];
        Assert.Equal([new Ledge(1, 0, 900, 20, 20), new(3, 1520, 1920, 840, 40)],
            DesktopLayout.Resolve(Screen, windows, 40));
    }

    [Fact]
    public void ForegroundOccludesOnlyVisibleSpansAndDoesNotCollectWhenMaximized()
    {
        WindowFrame[] windows =
        [
            new(1, new(10, 0, 30, 50), false),
            new(2, new(50, 0, 70, 35), false),
            new(3, new(0, 40, 100, 100)),
            new(4, new(0, 40, 100, 100))
        ];
        Assert.Equal([new Ledge(3, 0, 10, 40, 20), new(3, 30, 50, 40, 20),
            new(3, 50, 70, 40, 5), new(3, 70, 100, 40, 20)],
            DesktopLayout.Resolve(new(0, 0, 100, 100), windows, 20));
    }

    [Fact]
    public void TaskbarCanCollectInFrontOfMaximizedWindow()
    {
        WindowFrame[] windows = [new(1, new(-1920, 850, 0, 900)), new(2, Screen, false)];
        Assert.Equal(new Ledge(1, 0, 1920, 1030, 30), Assert.Single(DesktopLayout.Resolve(Screen, windows, 30)));
    }

    [Fact]
    public void FullscreenUsesWholeMonitorRatherThanWorkArea()
    {
        Assert.True(DesktopLayout.IsFullscreen(Screen, Screen));
        Assert.True(DesktopLayout.IsFullscreen(Screen, new(-1920, -180, 2560, 1440)));
        Assert.False(DesktopLayout.IsFullscreen(Screen, new(-1920, -180, 0, 850)));
        Assert.False(DesktopLayout.IsFullscreen(Screen, new(0, 0, 1920, 1080)));
    }

    [Fact]
    public void FullscreenVideoOnSecondMonitorStaysPausedWhenMainMonitorGetsFocus()
    {
        RectI main = new(0, 0, 2560, 1440);
        RectI editor = new(25, 30, 1800, 1300);
        WindowFrame[] windows = [new(1, editor, Client: editor), new(2, Screen, Client: Screen)];
        Assert.True(DesktopLayout.ShouldPause(Screen, windows, 1));
        Assert.False(DesktopLayout.ShouldPause(main, windows, 1));
    }

    [Fact]
    public void CoveredFullscreenWindowDoesNotPauseAnOrdinaryForegroundApp()
    {
        RectI editor = new(-1700, 20, -40, 850);
        WindowFrame[] windows = [new(1, editor, Client: editor), new(2, Screen, Client: Screen)];
        Assert.False(DesktopLayout.ShouldPause(Screen, windows, 1));
    }

    [Fact]
    public void HiddenTaskbarStripDoesNotCollectSnow()
    {
        WindowFrame[] windows = [new(1, new(-1920, 898, 0, 950), IsTaskbar: true)];
        Assert.Empty(DesktopLayout.Resolve(Screen, windows, 25));
    }
}
