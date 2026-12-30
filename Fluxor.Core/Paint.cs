using System.Buffers;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Fluxor.Core;

public static class Paint
{
    static readonly Dictionary<Color,SolidColorBrush> BrushesByColor=[];
    public static SolidColorBrush Ink(Color c,double a=1)
    {
        c.A=(byte)(c.A*Math.Clamp(a,0,1));
        if(BrushesByColor.TryGetValue(c,out var cached))return cached;
        if(BrushesByColor.Count>2048) BrushesByColor.Clear();
        var b=new SolidColorBrush(c); b.Freeze(); return BrushesByColor[c]=b;
    }
    public static Color Mix(Color a,Color b,double t)
    {
        byte Blend(byte x,byte y)=>(byte)Math.Clamp(x+(y-x)*t,0,255);
        return Color.FromArgb(Blend(a.A,b.A),Blend(a.R,b.R),Blend(a.G,b.G),Blend(a.B,b.B));
    }
    public static Color At(Color[] colors,double t)
    {
        double i=(colors.Length-1)*Math.Clamp(t,0,1);
        int k=(int)i;
        return Mix(colors[k],colors[Math.Min(k+1,colors.Length-1)],i-k);
    }
    public static double Random(int seed)
    {
        uint x=unchecked((uint)(seed*747796405+2891336453));
        x=((x>>((int)(x>>28)+4))^x)*277803737;
        return ((x>>22)^x)/(double)uint.MaxValue;
    }
    public static Vector Dir(double angle)=>new(Math.Cos(angle),Math.Sin(angle));
    public static void Glow(DrawingContext dc, Point p, Color col, double r, double alpha)
    {
        var c=col; c.A=(byte)(col.A*Math.Clamp(alpha,0,1));
        var b=new RadialGradientBrush(c,Color.FromArgb(0,c.R,c.G,c.B));
        dc.DrawEllipse(b,null,p,r,r);
    }

    // One winding-filled silhouette per bristle. Shared normals meet at turns;
    // a cap is added at the input position rather than a connector to the cursor.
    public static void Ribbon(DrawingContext dc, IReadOnlyList<Knot> path, Brush ink,
        double width, double taper, double offset=0, double thickness=1, double grain=0,
        double frequency=.04,double velocity=0,bool follow=true,double breakup=0)
    {
        if(path.Count<2)return;
        var geo=new StreamGeometry { FillRule=FillRule.Nonzero };
        // Both sides use the same pressure and bristle displacement. Keep the
        // reverse edge in scratch storage until the forward edge is complete.
        var reverse=ArrayPool<Point>.Shared.Rent(path.Count);
        try
        {
            using var g=geo.Open();
            double fadeStart=breakup*(.11+.095*Math.Sin(offset*57));
            for(int start=0;start<path.Count;)
            {
                int end=start;
                Point first=default,last=default;
                do
                {
                    var k=path[end];
                    double u=k.Progress;
                    double size=width*.5*Math.Pow(u,taper)*Math.Clamp(u*10,0,1);
                    if(velocity!=0)size*=1+velocity*Math.Tanh((k.Speed-1000)/1500);
                    double shift=offset, half=thickness;
                    if(grain!=0)
                    {
                        double d=k.Distance*frequency;
                        shift+=grain*(.23*Math.Sin(d+offset*11)+.13*Math.Sin(d*2.4+offset));
                        half*=Math.Max(.025,1+grain*3*Math.Sin(d*1.13+offset*19));
                    }
                    if(breakup>0)
                    {
                        double fibers=Math.Sin(k.Distance*.37+offset*93)*.4+Math.Sin(k.Distance*.71+offset*186)*.18+
                            Math.Sin(k.Distance*.104+offset*52)*.58;
                        shift+=breakup*.035*fibers;
                        half*=Math.Clamp(1+breakup*fibers*2,.015,2.1);
                        size*=Math.Clamp((u-fadeStart)*15,0,1);
                    }
                    var axis=follow?k.Normal:new Vector(-.42,.91);
                    last=k.P+axis*(size*(shift+half));
                    reverse[end]=k.P+axis*(size*(shift-half));
                    if(end==start){first=last;g.BeginFigure(first,true,true);}
                    else g.LineTo(last,true,true);
                    end++;
                } while(end<path.Count && path[end].Stroke==path[start].Stroke);
                Cap(g,last,reverse[end-1]);
                for(int i=end-2;i>=start;i--) g.LineTo(reverse[i],true,true);
                Cap(g,reverse[start],first);
                start=end;
            }
        }
        finally {ArrayPool<Point>.Shared.Return(reverse);}
        static void Cap(StreamGeometryContext g,Point a,Point b)
        {
            Vector d=(a-b)*.5;
            var tangent=new Vector(d.Y,-d.X)*1.333;
            g.BezierTo(a+tangent,b+tangent,b,true,true);
        }
        geo.Freeze();
        dc.DrawGeometry(ink,null,geo);
    }

    // Deterministic distance-based emission: a slow poll does not leave a gap
    // and particles keep their own origin when the oldest sample expires.
    public static IEnumerable<(Point P,double Age,int Seed)> Particles(Frame f,double life,double interval)
    {
        for(int i=f.Moves.Count-1;i>0;i--)
        {
            var a=f.Moves[i-1];var b=f.Moves[i];
            if(f.Now-b.Time>=life) yield break;
            if(a.Stroke!=b.Stroke || b.Time-a.Time>=life || b.Distance<=a.Distance)continue;
            for(int j=(int)(b.Distance/interval); j*interval>a.Distance;j--)
            {
                double t=(j*interval-a.Distance)/(b.Distance-a.Distance);
                double age=(f.Now-(a.Time+(b.Time-a.Time)*t))/life;
                if(age>1)yield break;
                if(age>=0)yield return (a.P+(b.P-a.P)*t,age,j);
            }
        }
    }

    public static void Image(DrawingContext dc,ImageSource image,Point p,double size,double rotation,double aspect=1)
    {
        var m=Matrix.Identity;
        m.Rotate(rotation); m.Translate(p.X,p.Y);
        dc.PushTransform(new MatrixTransform(m));
        dc.DrawImage(image,new Rect(-size*.5,-size*aspect*.5,size,size*aspect));
        dc.Pop();
    }
}
