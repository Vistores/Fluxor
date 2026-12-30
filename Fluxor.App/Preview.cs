using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Fluxor.Core;
using System.Globalization;
using System.Windows.Input;

namespace Fluxor.App;

internal sealed class Preview : FrameworkElement
{
    public Scene? Draft, Original;
    public Guid? Solo;
    public bool Compare,Playing=true,Recording;
    public int Mode,BackgroundIndex;
    public double Time=1.47, Rate=1;
    public ImageSource? Backdrop;
    public bool Live => IsMouseOver || Recording;
    public double Duration=>Mode==4 && _record.Count>1?Math.Max(.5,_record[^1].T+.45):2.4;
    public Action? Changed;
    readonly Motion _motion=new(){DeadZone=0};
    readonly Motion _manual=new(),_demo=new(){DeadZone=0};
    static readonly Geometry Arrow=CursorShape();
    static readonly Pen WhiteEdge=new(Brushes.White,1),BlackEdge=new(Brushes.Black,1),SplitLine=new(Brushes.Gray,1);
    static readonly SolidColorBrush CanvasInk=Paint.Ink(Color.FromRgb(8,10,14));
    static Geometry CursorShape()
    {
        var shape=Geometry.Parse("M0,0 L1,19 L6,14 L10,22 L14,20 L10,12 L17,12 Z");
        shape.Freeze();
        return shape;
    }
    readonly List<(Point P,double T,bool Click)> _record=[];
    double _started;
    public bool HasRecording=>_record.Count>1;
    readonly record struct Area(double W,double H);
    public Preview()
    {
        ClipToBounds=true;
        MouseEnter+=(_,_)=>{if(!Recording)_motion.Clear();};
        MouseMove+=(_,e)=>{if(!Recording)Capture(e.GetPosition(this),false);};
        MouseLeftButtonDown+=(_,e)=>Capture(e.GetPosition(this),true);
        MouseLeave+=(_,_)=>{if(!Recording)_motion.Clear();InvalidateVisual();};
    }
    void Capture(Point p,bool clicked)
    {
        double seconds=Motion.Clock;
        double w=ActualWidth/(Compare?2:1);
        if(w<=0||ActualHeight<=0)return;
        var pt=new Point((p.X%w)/w,p.Y/ActualHeight);
        _motion.Add(pt,seconds,clicked);
        if(Recording)
        {
            if(_record.Count==0)_started=seconds;
            _record.Add((pt,seconds-_started,clicked));
        }
    }
    public void Record()
    {
        if(Recording)
        {
            Recording=false;
            Mode=_record.Count>1?4:0;Time=0;Playing=true;
        }
        else
        {
            _record.Clear();_motion.Clear();Recording=true;_started=Motion.Clock;
        }
        Changed?.Invoke();
    }
    public void Advance(double dt)
    {
        if(Recording)
        {
            if(IsMouseOver)Capture(Mouse.GetPosition(this),false);
            if(Motion.Clock-_started>12)Record();
        }
        if(Live)_motion.Trim(Motion.Clock);
        if(!Live && Playing)Time=(Time+dt*Rate)%Duration;
        if(Live||Playing)InvalidateVisual();
    }
    public void Seek(double t)
    {
        Playing=false; Time=Math.Clamp(t,0,Duration);InvalidateVisual();Changed?.Invoke();
    }
    static Point Curve(double u,int mode)
    {
        double x=.09+.82*u;
        if(mode==0)
        {
            double progress=u<.3?u*.2:u>.84?.94+(u-.84)*.375:.06+.88*(u-.3)/.54;
            return new(.085+.83*progress,.81-.62*progress+.073*Math.Sin(progress*Math.PI*2));
        }
        return mode switch
        {
            1=>new(.5-.35*Math.Cos(u*Math.PI*2),.5+.32*Math.Sin(u*Math.PI*4)),
            2=>new(x,.5+.28*2/Math.PI*Math.Asin(Math.Sin(u*Math.PI*7))),
            3=>new(.5+.32*Math.Cos(6.283*u),.5+.31*Math.Sin(6.283*u)),
            _=>new(x,.5)
        };
    }
    Motion Trace(Area a,double now,int mode,bool manual)
    {
        // The frame is consumed synchronously, including both comparison panes.
        var m=manual||mode==4?_manual:_demo;
        m.Clear();
        Point Fit(Point p)=>new(p.X*a.W,p.Y*a.H);
        if(manual)
        {
            foreach(var s in _motion.Moves)m.Add(Fit(s.P),s.Time);
            foreach(var s in _motion.Clicks)m.Clicks.Add(new(Fit(s.P),s.Time));
        }
        else if(mode==4)
        {
            foreach(var s in _record)
            {
                if(s.T>now)break;
                m.Add(Fit(s.P),s.T,s.Click);
            }
        }
        else
        {
            bool clickOnly=Draft?.Items.Any(layer=>layer.Layer.Effect=="ripple"||layer.Values["move"]=="false")==true;
            for(int i=0;i<=Math.Min(216,(int)(now*120));i++)
            {
                double t=i/120d;
                m.Add(Fit(Curve(t/1.8,mode)),t,i==190 || (i==105 && clickOnly));
            }
            if(now<1.8)m.Add(Fit(Curve(now/1.8,mode)),now);
        }
        return m;
    }

    protected override void OnRender(DrawingContext dc)
    {
        var w=ActualWidth/(Compare?2:1);
        var h=ActualHeight;
        if(w<2||h<2)return;
        var rect=new Rect(0,0,w,h);
        double t=Live?Motion.Clock:Time;
        var path=Trace(new(w,h),t,Mode,Live);
        var frame=new Frame(path,t,rect);
        Brush background=BackgroundIndex switch{1=>Brushes.WhiteSmoke,2=>Brushes.DimGray,
            3 when Backdrop!=null=>new ImageBrush(Backdrop){Stretch=Stretch.UniformToFill},_=>CanvasInk};
        for(int i=0;i<(Compare?2:1);i++)
        {
            dc.PushTransform(new TranslateTransform(i*w,0));
            dc.PushClip(new RectangleGeometry(rect));
            dc.DrawRectangle(background,null,rect);
            var scene=Compare&&i==0?Original:Draft;
            if(path.Moves.Count>0)
            {
                scene?.Draw(dc,frame,scene==Draft?Solo:null);
                if(!Live || Compare)
                {
                    dc.PushTransform(new TranslateTransform(path.Cursor.X,path.Cursor.Y));
                    dc.DrawGeometry(BackgroundIndex==1?Brushes.Black:Brushes.White,BackgroundIndex==1?WhiteEdge:BlackEdge,Arrow);
                    dc.Pop();
                }
            }
            if(Compare)
            {
                var caption=new FormattedText(i==0?Ui.T("A   Оригінал"):Ui.T("B   Чернетка"),CultureInfo.CurrentCulture,FlowDirection.LeftToRight,
                    new Typeface("Segoe UI Semibold"),14,BackgroundIndex==1?Brushes.Black:Brushes.White,1);
                dc.DrawText(caption,new Point(14,12));
                if(i==1)dc.DrawLine(SplitLine,new Point(),new Point(0,h));
            }
            dc.Pop();dc.Pop();
        }
    }
    public static ImageSource Thumb(Scene scene,double time=1.46,RenderTargetBitmap? surface=null)
    {
        var v=new DrawingVisual();
        using(var dc=v.RenderOpen())
        {
            dc.DrawRectangle(CanvasInk,null,new Rect(0,0,320,174));
            var m=new Motion{DeadZone=0};
            bool ripple=scene.Items.Any(i=>i.Layer.Visible && (i.Layer.Effect=="ripple"||i.Values["move"]=="false"));
            bool anchored=scene.Items.All(i=>!i.Layer.Visible || i.Effect.Info.Continuous ||
                i.Layer.Effect is "ripple" or "glow" || i.Values["move"]=="false");
            int samples=anchored?2:150;
            for(int i=0;i<=samples;i++)
            {
                double u=i/(double)samples;
                var point=anchored?new Point(160,87):new Point(24+272*u,89-30*Math.Sin(u*5-2.5)-32*(u-.5)+Math.Sin(time*4+u*5)*8);
                m.Add(point,time-.72+.72*u+Math.Sin(time*4)*.06*(u-1),i==samples/2 && ripple);
            }
            scene.Draw(dc,new Frame(m,time,new Rect(0,0,320,174),.85));
        }
        var bmp=surface??new RenderTargetBitmap(320,174,96,96,PixelFormats.Pbgra32);
        bmp.Render(v);
        if(surface==null)bmp.Freeze();
        return bmp;
    }
}
