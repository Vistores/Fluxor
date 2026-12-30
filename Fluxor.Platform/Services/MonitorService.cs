using System.Runtime.InteropServices;
using System.Windows;
using Fluxor.Core.Models;
using Fluxor.Platform.Interop;

namespace Fluxor.Platform.Services;

public sealed class MonitorService
{
    public IReadOnlyList<MonitorInfo> GetMonitors()
    {
        var monitors = new List<MonitorInfo>();

        NativeMethods.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (handle, _, _, _) =>
        {
            var nativeInfo = new NativeMethods.MonitorInfo
            {
                cbSize = Marshal.SizeOf<NativeMethods.MonitorInfo>()
            };

            if (!NativeMethods.GetMonitorInfo(handle, ref nativeInfo))
            {
                return true;
            }

            var dpiX = 96.0;
            var dpiY = 96.0;
            if (NativeMethods.GetDpiForMonitor(handle, NativeMethods.MonitorDpiType.Effective, out var rawDpiX, out var rawDpiY) == 0)
            {
                dpiX = rawDpiX;
                dpiY = rawDpiY;
            }

            var physical = new Rect(
                nativeInfo.rcMonitor.Left,
                nativeInfo.rcMonitor.Top,
                nativeInfo.rcMonitor.Right - nativeInfo.rcMonitor.Left,
                nativeInfo.rcMonitor.Bottom - nativeInfo.rcMonitor.Top);

            var logical = new Rect(
                physical.Left * 96.0 / dpiX,
                physical.Top * 96.0 / dpiY,
                physical.Width * 96.0 / dpiX,
                physical.Height * 96.0 / dpiY);

            monitors.Add(new MonitorInfo(
                $"monitor-{nativeInfo.rcMonitor.Left}-{nativeInfo.rcMonitor.Top}-{nativeInfo.rcMonitor.Right}-{nativeInfo.rcMonitor.Bottom}",
                physical,
                logical,
                dpiX,
                dpiY,
                (nativeInfo.dwFlags & NativeMethods.MonitorinfofPrimary) == NativeMethods.MonitorinfofPrimary));

            return true;
        }, IntPtr.Zero);

        return monitors;
    }
}
