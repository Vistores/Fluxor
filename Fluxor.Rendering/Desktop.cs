using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Fluxor.Core;
using Fluxor.Core.Models;
using Fluxor.Platform.Interop;
using Fluxor.Platform.Services;
using System.Diagnostics;
namespace Fluxor.Rendering;

public sealed class Desktop : IDisposable
{
    readonly CursorFeed _feed=new();
    readonly DispatcherTimer _timer=new(DispatcherPriority.Render);
    readonly Motion _motion=new();
    readonly List<Screen> _screens=[];
    readonly Func<Profile,Scene> _factory;
    readonly Preferences _prefs;
    Profile? _running;
    Scene? _scene;
    bool _visible,_drawn,_full;
    Point _lastPosition;
    double _lastMove,_sampleStart,_check;
    int _frames,_foregroundPid=-1;
    string _process="";
    public bool Paused {get;set;}
    public bool PreviewActive {get;set;}
    public int Fps {get;private set;}
    public int Samples=>_motion.Moves.Count;
    public string Name=>_running?.Name??"";
    public Scene? Scene=>_scene;
    [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr handle,out int pid);
    [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr handle,out NativeMethods.Rect rect);
    public Desktop(Preferences prefs,Func<Profile,Scene> factory)
    {
        _prefs=prefs; _factory=factory;
        Refresh();
        _timer.Tick+=Tick;
        _timer.Start();
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged+=DisplayChanged;
        Microsoft.Win32.SystemEvents.PowerModeChanged+=PowerChanged;
    }
    void DisplayChanged(object? s,EventArgs e)=>_timer.Dispatcher.InvokeAsync(Refresh);
    void PowerChanged(object? s,EventArgs e)=>_timer.Dispatcher.InvokeAsync(Reset);
    void Refresh()
    {
        foreach(var s in _screens)s.Close();
        _screens.Clear();
        foreach(var m in new MonitorService().GetMonitors())
        {
            var screen=new Screen(m);
            screen.Show();
            _screens.Add(screen);
        }
        Apply();
    }
    public void Apply()
    {
        var auto=_prefs.AutoProfiles?_prefs.Profiles.FirstOrDefault(p=>p.Application.Length>0 &&
            string.Equals(p.Application,_process,StringComparison.OrdinalIgnoreCase)):null;
        _running=auto??_prefs.Profiles.First(p=>p.Id==_prefs.Active);
        _scene=_factory(_running);
        _timer.Interval=TimeSpan.FromSeconds(1d/Math.Clamp(_running.Fps,24,240));
        Reset();
    }
    void Reset()
    {
        _motion.Clear();
        if(_drawn)foreach(var s in _screens)s.Set(null);
        _drawn=false;
    }
    void Tick(object? sender,EventArgs args)
    {
        double now=Motion.Clock;
        if(now>_check)
        {
            _check=now+.35;
            var h=GetForegroundWindow();
            GetWindowThreadProcessId(h,out int pid);
            string process=_process;
            if(pid!=_foregroundPid)
            {
                process="";
                try
                {
                    using var p=Process.GetProcessById(pid);
                    process=p.ProcessName;
                    _foregroundPid=pid;
                }
                catch(Exception ex) when(ex is ArgumentException or System.ComponentModel.Win32Exception or InvalidOperationException)
                {
                    _foregroundPid=-1;
                }
            }
            _full=pid!=Environment.ProcessId && process is not ("explorer" or "ShellExperienceHost") &&
                GetWindowRect(h,out var r) && _screens.Any(s=>s.Monitor.PhysicalBounds==new Rect(r.Left,r.Top,Math.Max(0,r.Right-r.Left),Math.Max(0,r.Bottom-r.Top)));
            if(process!=_process)
            {
                _process=process;
                if(_prefs.AutoProfiles)
                {
                    var match=_prefs.Profiles.FirstOrDefault(p=>p.Application.Length>0&&
                        string.Equals(p.Application,_process,StringComparison.OrdinalIgnoreCase));
                    if((match?.Id??_prefs.Active)!=_running?.Id)Apply();
                }
            }
        }
        bool paused=Paused || PreviewActive || _running!.Disabled || (_prefs.PauseFullscreen && _full);
        bool changed=false;
        while(_feed.Read(out var e))
        {
            _lastPosition=e.Position;
            if(e.Visible!=_visible){Reset();_visible=e.Visible;}
            if(paused || !_visible)continue;
            _motion.Add(e.Position,e.Time,e.Click);
            changed=true; _lastMove=e.Time;
        }
        if(paused || !_visible)
        {
            if(_drawn || _motion.Moves.Count!=0)Reset();
            Fps=0;
            return;
        }
        if(_motion.Moves.Count==0)
        {
            _motion.Add(_lastPosition,Motion.Clock);changed=true;_lastMove=Motion.Clock;
        }
        if(!changed && now-_lastMove>Motion.Horizon+.06 && !_scene!.Continuous)
        {
            Fps=0;return;
        }
        now=Motion.Clock;
        _motion.Trim(now);
        var group=new DrawingGroup{Opacity=_prefs.Opacity};
        var world=Rect.Empty;
        foreach(var s in _screens)world.Union(s.Monitor.PhysicalBounds);
        world.Inflate(300,300);
        using(var dc=group.Open())_scene!.Draw(dc,new Frame(_motion,now,world,_running!.Fps<=45?.7:1));
        var bounds=group.Bounds;
        foreach(var s in _screens)s.Set((string.IsNullOrEmpty(_running!.Monitor)||_running.Monitor==s.Monitor.Id) &&
            bounds.IntersectsWith(s.Monitor.PhysicalBounds)?group:null);
        _drawn=!bounds.IsEmpty;
        _frames++;
        if(now-_sampleStart>=1){Fps=(int)Math.Round(_frames/(now-_sampleStart));_sampleStart=now;_frames=0;}
    }
    public void Dispose()
    {
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged-=DisplayChanged;
        Microsoft.Win32.SystemEvents.PowerModeChanged-=PowerChanged;
        _timer.Stop(); _feed.Dispose();
        foreach(var s in _screens)s.Close();
    }
    sealed class Screen : Window
    {
        public MonitorInfo Monitor {get;}
        readonly OverlaySurface _surface=new();
        public void Set(DrawingGroup? art)=>_surface.Set(art);
        public Screen(MonitorInfo m)
        {
            Monitor=m;
            Content=_surface;
            _surface.Origin=m.PhysicalBounds.TopLeft;
            HorizontalContentAlignment=HorizontalAlignment.Stretch;
            VerticalContentAlignment=VerticalAlignment.Stretch;
            WindowStyle=WindowStyle.None; ResizeMode=ResizeMode.NoResize;
            AllowsTransparency=true; Background=Brushes.Transparent;
            ShowInTaskbar=false; ShowActivated=false; Topmost=true; Focusable=false; IsHitTestVisible=false;
            Width=m.LogicalBounds.Width;Height=m.LogicalBounds.Height;
            Left=m.LogicalBounds.Left;Top=m.LogicalBounds.Top;
            SourceInitialized+=(_,_)=>{
                var hwnd=new WindowInteropHelper(this).Handle;
                long style=NativeMethods.GetWindowLongPtr(hwnd,NativeMethods.GwlExStyle).ToInt64();
                NativeMethods.SetWindowLongPtr(hwnd,NativeMethods.GwlExStyle,new IntPtr(style|
                    NativeMethods.WsExTransparent|NativeMethods.WsExToolWindow|NativeMethods.WsExNoActivate));
                var r=m.PhysicalBounds;
                NativeMethods.SetWindowPos(hwnd,NativeMethods.HwndTopmost,(int)r.X,(int)r.Y,(int)r.Width,(int)r.Height,NativeMethods.SwpNoActivate);
            };
        }
    }
    sealed class OverlaySurface : FrameworkElement
    {
        public Point Origin {get;set;}
        DrawingGroup? _art;
        public void Set(DrawingGroup? art)
        {
            if(_art==null && art==null)return;
            _art=art;
            InvalidateVisual();
        }
        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            if(_art==null)return;
            var dpi=VisualTreeHelper.GetDpi(this);
            var transform=Matrix.Identity;
            transform.Translate(-Origin.X,-Origin.Y);
            transform.Scale(1/dpi.DpiScaleX,1/dpi.DpiScaleY);
            dc.PushTransform(new MatrixTransform(transform));
            dc.DrawDrawing(_art);dc.Pop();
        }
    }
}
