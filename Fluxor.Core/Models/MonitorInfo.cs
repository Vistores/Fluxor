using System.Windows;

namespace Fluxor.Core.Models;

public sealed record MonitorInfo(
    string Id,
    Rect PhysicalBounds,
    Rect LogicalBounds,
    double DpiX,
    double DpiY,
    bool IsPrimary);
