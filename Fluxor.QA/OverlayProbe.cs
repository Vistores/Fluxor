using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using Fluxor.Core;
using Fluxor.Rendering;
using Fluxor.Platform.Services;

internal sealed class OverlayProbe : IEffect
{
    [DllImport("user32.dll")]static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("user32.dll")]static extern int ReleaseDC(IntPtr hwnd,IntPtr dc);
    [DllImport("gdi32.dll")]static extern uint GetPixel(IntPtr dc,int x,int y);
    [DllImport("gdi32.dll")]static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")]static extern IntPtr CreateCompatibleBitmap(IntPtr dc,int w,int h);
    [DllImport("gdi32.dll")]static extern IntPtr SelectObject(IntPtr dc,IntPtr bmp);
    [DllImport("gdi32.dll")]static extern bool BitBlt(IntPtr dest,int x,int y,int w,int h,IntPtr src,int sx,int sy,uint flags);
    [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr bmp);
    [DllImport("gdi32.dll")]static extern bool DeleteDC(IntPtr dc);
    static uint ReadOverlay(IntPtr src,Point p)
    {
        var dc=CreateCompatibleDC(src);
        var bmp=CreateCompatibleBitmap(src,1,1);
        var old=SelectObject(dc,bmp);
        try
        {
            if(!BitBlt(dc,0,0,1,1,src,(int)p.X,(int)p.Y,0x40CC0020))throw new Exception("CAPTUREBLT");
            return GetPixel(dc,0,0);
        }
        finally{SelectObject(dc,old);DeleteObject(bmp);DeleteDC(dc);}
    }
    public Definition Info {get;}=new("probe","probe","QA","Test",[],[],Continuous:true);
    readonly List<Point> _points=new MonitorService().GetMonitors().Select(m=>m.PhysicalBounds.TopLeft+new Vector(135,135)).ToList();
    int _draws;
    public void Draw(DrawingContext dc,Frame f,Values p)
    {
        _draws++;
        foreach(var point in _points)
            dc.DrawRectangle(Brushes.Magenta,null,new Rect(point.X-9,point.Y-9,18,18));
    }
    void SamplePixels(bool expected)
    {
        foreach(Window w in Application.Current.Windows)
        {
            if(w.Content is not FrameworkElement el)continue;
            var dpi=VisualTreeHelper.GetDpi(el);
            var drawings=VisualTreeHelper.GetDrawing(el);
            Console.WriteLine($"window {w.IsVisible} {el.PointToScreen(new Point())} dpi {dpi.DpiScaleX} {el.ActualWidth}x{el.ActualHeight} art={drawings?.Bounds}");
        }
        var dc=GetDC(IntPtr.Zero);
        try
        {
            foreach(var p in _points)
            {
                var rgb=ReadOverlay(dc,p);
                Console.WriteLine($"probe {p} draws={_draws} marker={rgb==0xff00ff} expected={expected}");
                if((rgb==0xff00ff)!=expected)Failed=true;
            }
        }
        finally{ReleaseDC(IntPtr.Zero,dc);}
    }
    bool Failed;
    public static void Run()
    {
        var probe=new OverlayProbe();
        var profile=new Profile {Layers=[Layer.Create(probe.Info)]};
        var settings=new Preferences{Active=profile.Id,Profiles=[profile]};
        using var desktop=new Desktop(settings,p=>new Scene(p.Layers,new Dictionary<string,IEffect>{{"probe",probe}},_=>null));
        var loop=new DispatcherFrame();
        int tick=0;
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(600)};
        timer.Tick+=(_,_)=>{
            var info=new Fluxor.Platform.Interop.NativeMethods.CursorInfo
            {
                Size=Marshal.SizeOf<Fluxor.Platform.Interop.NativeMethods.CursorInfo>()
            };
            bool systemVisible=Fluxor.Platform.Interop.NativeMethods.GetCursorInfo(ref info) && (info.Flags&1)!=0;
            Console.WriteLine($"System cursor visible: {systemVisible}");
            probe.SamplePixels(tick!=1 && systemVisible);
            Console.WriteLine($"samples={desktop.Samples}, fault={desktop.Scene!.Items[0].Fault}");
            desktop.Paused=tick==0;
            if(++tick==3)loop.Continue=false;
        };
        timer.Start();Dispatcher.PushFrame(loop);timer.Stop();
        if(probe._draws==0)Console.WriteLine("Inconclusive: no visible cursor during test");
        if(probe.Failed || probe._draws==0)Environment.ExitCode=1;
    }
}
