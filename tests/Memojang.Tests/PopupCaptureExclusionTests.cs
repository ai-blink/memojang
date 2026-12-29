namespace Memojang.Tests;

using Memojang.App.WindowsInterop;

// Only the decisions: hooking and showing real menus needs windows and is checked in a virtual machine.
public class PopupCaptureExclusionTests
{
    [Theory]
    [InlineData(0x0018, 1, 0, true)] // WM_SHOWWINDOW, shown
    [InlineData(0x0018, 0, 0, false)] // WM_SHOWWINDOW, hidden
    [InlineData(0x0046, 0, 0x0040 | 0x0010, true)] // WM_WINDOWPOSCHANGING with SWP_SHOWWINDOW
    [InlineData(0x0047, 0, 0x0040, true)]
    [InlineData(0x0046, 0, 0x0080, false)] // SWP_HIDEWINDOW
    [InlineData(0x0046, 0, 0x0013, false)] // plain move
    [InlineData(0x000F, 1, 0x0040, false)] // WM_PAINT
    public void IsBeingShown_CoversEveryWayAWindowAppears(int message, int wParam, int flags, bool expected)
    {
        Assert.Equal(expected, PopupCaptureExclusion.IsBeingShown((uint)message, wParam, (uint)flags));
    }

    [Theory]
    [InlineData(unchecked((int)0x86000000), true)] // WPF popup: WS_POPUP
    [InlineData(0x00CF0000, true)] // ordinary window
    [InlineData(0x50000000, false)] // control inside a dialog: WS_CHILD
    public void IsTopLevel_SkipsControlsInsideWindows(int style, bool expected)
    {
        Assert.Equal(expected, PopupCaptureExclusion.IsTopLevel(style));
    }
}
