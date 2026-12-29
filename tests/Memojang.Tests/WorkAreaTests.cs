namespace Memojang.Tests;

using System.Windows;
using Memojang.App.WindowsInterop;

public class WorkAreaTests
{
    [Theory]
    // Reported case: 1024x768 with a 48 px taskbar.
    [InlineData("104,104,1044,720", "0,0,1024,720", "0,0,1024,720")]
    [InlineData("130,130,1080,720", "0,0,1366,720", "130,0,1080,720")]
    // Room enough: nothing changes, even right at the edge.
    [InlineData("130,130,1080,720", "0,0,1920,1032", "130,130,1080,720")]
    [InlineData("840,312,1080,720", "0,0,1920,1032", "840,312,1080,720")]
    // Second monitor to the left or above has negative coordinates; the window stays on it.
    [InlineData("-1900,-20,1080,720", "-1920,0,1920,1032", "-1900,0,1080,720")]
    [InlineData("-300,-1000,1080,720", "-1280,-1024,1280,984", "-1080,-1000,1080,720")]
    // A monitor that is gone: Windows names the nearest one left, and the window comes back onto it.
    [InlineData("3000,-900,1080,720", "0,0,1920,1032", "840,0,1080,720")]
    // Taskbar on the left or top moves the origin of the work area.
    [InlineData("0,0,1080,720", "62,40,1304,728", "62,40,1080,720")]
    public void Fit_KeepsTheWholeWindowInsideTheWorkArea(string window, string workArea, string expected)
    {
        Assert.Equal(Rect.Parse(expected), WorkArea.Fit(Rect.Parse(window), Rect.Parse(workArea)));
    }
}
