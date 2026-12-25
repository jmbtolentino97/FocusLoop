using System.Runtime.InteropServices;
using Avalonia.Controls;

namespace FocusLoop.Services;

/// <summary>Makes a window ignore the mouse, so clicks land on whatever is behind it. Avalonia has no API for this.</summary>
public static class ClickThrough
{
    /// <summary>Returns false if the platform isn't supported or the request failed; the window is then unchanged.</summary>
    public static bool TryEnable(Window window)
    {
        if (window.TryGetPlatformHandle() is not { } handle)
            return false;
        try
        {
            if (OperatingSystem.IsWindows())
                return TryEnableOnWindows(handle.Handle);
            if (OperatingSystem.IsLinux())
                return TryEnableOnX11(handle.Handle);
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            Console.Error.WriteLine($"Focus Loop: click-through isn't available: {ex.Message}");
        }
        return false;
    }

    private static bool TryEnableOnWindows(IntPtr hwnd)
    {
        const int ExStyle = -20;
        const long Layered = 0x00080000;
        const long Transparent = 0x00000020;
        const long NoActivate = 0x08000000;
        const uint UseAlpha = 0x2;

        var style = GetWindowLongPtr(hwnd, ExStyle).ToInt64();
        SetWindowLongPtr(hwnd, ExStyle, new IntPtr(style | Layered | Transparent | NoActivate));
        SetLayeredWindowAttributes(hwnd, 0, 255, UseAlpha);
        return (GetWindowLongPtr(hwnd, ExStyle).ToInt64() & Transparent) != 0;
    }

    /// <summary>An empty input shape: the window still draws, but occupies no area as far as the mouse is concerned.</summary>
    private static bool TryEnableOnX11(IntPtr window)
    {
        const int ShapeInput = 2;

        var display = XOpenDisplay(IntPtr.Zero);
        if (display == IntPtr.Zero)
        {
            Console.Error.WriteLine("Focus Loop: click-through isn't available: could not connect to the X server.");
            return false;
        }
        try
        {
            var region = XFixesCreateRegion(display, IntPtr.Zero, 0);
            XFixesSetWindowShapeRegion(display, window, ShapeInput, 0, 0, region);
            XFixesDestroyRegion(display, region);
            XSync(display, false);
            return true;
        }
        finally
        {
            XCloseDisplay(display);
        }
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr value);

    [DllImport("user32.dll")]
    private static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint colorKey, byte alpha, uint flags);

    [DllImport("libX11.so.6")]
    private static extern IntPtr XOpenDisplay(IntPtr name);

    [DllImport("libX11.so.6")]
    private static extern int XCloseDisplay(IntPtr display);

    [DllImport("libX11.so.6")]
    private static extern int XSync(IntPtr display, bool discard);

    [DllImport("libXfixes.so.3")]
    private static extern IntPtr XFixesCreateRegion(IntPtr display, IntPtr rectangles, int count);

    [DllImport("libXfixes.so.3")]
    private static extern void XFixesSetWindowShapeRegion(IntPtr display, IntPtr window, int kind, int x, int y, IntPtr region);

    [DllImport("libXfixes.so.3")]
    private static extern void XFixesDestroyRegion(IntPtr display, IntPtr region);
}
