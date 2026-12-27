using Editor.Core.Panels;

// 05-015: a side panel's own window on the monitors there are
internal static partial class Program
{
    static void CheckWindowPlace()
    {
        WindowPlace main = new(0, 0, 1920, 1040), second = new(1920, 0, 2560, 1400), left = new(-1280, 200, 1280, 984);
        WindowPlace at = new(2500, 100, 400, 900);
        Check(at.Keep([main, second], 28) == at && at.Keep([second, main], 28) == at, "own window: opens where it was left, on the second monitor");
        Check(at.Keep([main], 28) is { Left: 1520, Top: 100, Width: 400, Height: 900 }, "own window: that monitor is gone, it comes whole to the one there is");
        Check(at.Keep([left, main], 28).Left == 1520, "own window: to the nearest one of two");
        Check(new WindowPlace(-900, 300, 300, 600).Keep([main, left], 28) == new WindowPlace(-900, 300, 300, 600), "own window: a monitor at the left has places below zero");
        Check(new WindowPlace(1800, 50, 400, 600).Keep([main, second], 28).Left == 1800, "own window: across two monitors it stays");
        Check(new WindowPlace(1700, 900, 400, 600).Keep([main], 28) is { Left: 1700, Top: 900 }, "own window: partly off the screen it stays while its head can be taken");
        Check(new WindowPlace(1880, 100, 400, 600).Keep([main], 28).Left == 1520 && new WindowPlace(300, 1030, 400, 600).Keep([main], 28).Top == 440, "own window: its head off the screen, it comes back");
        Check(new WindowPlace(300, -10, 400, 600).Keep([main], 28).Top == 0, "own window: its head is not cut by the top of the screen");
        Check(new WindowPlace(2000, 0, 2400, 1400).Keep([main], 28) == new WindowPlace(0, 0, 1920, 1040), "own window: never larger than the monitor");
        Check(new WindowPlace(0, 0, 0, 0).Keep([main], 28) is { Width: >= 1, Height: >= 1 } && at.Keep([], 28) == at, "own window: a broken place and no monitors do not break it");

        Check(main.Meets(new(1919, 1039, 400, 600)) && !main.Meets(new(1920, 0, 400, 600)) && !main.Meets(new(0, 1040, 400, 600)) && !main.Meets(new(-400, 0, 400, 600)), "own window: it lies on another by a corner, not by standing beside");
        Check(!SideDock.Out(-24, 300, 0, 0, 1440, 900) && SideDock.Out(-25, 300, 0, 0, 1440, 900) && SideDock.Out(1465, 300, 0, 0, 1440, 900) &&
            SideDock.Out(700, -25, 0, 0, 1440, 900) && SideDock.Out(700, 925, 0, 0, 1440, 900) && !SideDock.Out(700, 924, 0, 0, 1440, 900), "own window: more than 24 px past any edge of the Studio window");
    }
}
