using System.Windows;
using System.Diagnostics;

namespace Fluxor.Core;

public readonly record struct Sample(Point P, double Time, double Distance=0, int Stroke=0);
public readonly record struct Knot(Point P, Vector Normal, double Progress, double Distance, double Speed, int Stroke);
public sealed class Motion
{
    public static double Clock => (double)Stopwatch.GetTimestamp()/Stopwatch.Frequency;
    public const double Horizon=3.0;
    public List<Sample> Moves { get; } = new(800);
    public List<Sample> Clicks { get; } = new(40);
    public Point Cursor { get; private set; }
    // Cursor and clicks are always exact. Small motions accumulate against
    // the last accepted anchor, so a deliberately slow move still progresses.
    public double DeadZone { get; init; } = 2.25;
    int _stroke;
    double _distance;
    public void Add(Point p, double seconds, bool click=false)
    {
        Cursor=p;
        if(click) Clicks.Add(new(p,seconds,_distance,_stroke));
        if(Moves.Count>0)
        {
            var last=Moves[^1];
            var movement=p-last.P;
            if(seconds<last.Time || movement.LengthSquared<=DeadZone*DeadZone)return;
            if(seconds-last.Time>Horizon) ++_stroke;
            else _distance+=movement.Length;
        }
        Moves.Add(new(p,seconds,_distance,_stroke));
    }
    public void Trim(double now)
    {
        int n=0;
        while(n<Moves.Count-2 && Moves[n+2].Time<now-Horizon) n++;
        if(n>0) Moves.RemoveRange(0,n);
        while(Clicks.Count>0 && Clicks[0].Time<now-Horizon) Clicks.RemoveAt(0);
    }
    public void Clear() { Moves.Clear(); Clicks.Clear(); _distance=0; ++_stroke; }
}

public sealed class Frame(Motion input, double now, Rect bounds, double detail=1)
{
    public IReadOnlyList<Sample> Moves => input.Moves;
    public IReadOnlyList<Sample> Clicks => input.Clicks;
    public Point Cursor => input.Cursor;
    public double Now => now;
    public Rect Bounds => bounds;
    public double Detail => detail;
    readonly Dictionary<(double,double),List<Knot>> _cache=[];
    public IReadOnlyList<Knot> Path(double life,double smoothing=.85)
    {
        if(_cache.TryGetValue((life,smoothing), out var saved)) return saved;
        if(Moves.Count<2 || Moves[^1].Time<now-life)return Array.Empty<Knot>();
        double cutoff=now-life;
        int first=1, hi=Moves.Count-1;
        while(first<hi)
        {
            int mid=first+(hi-first)/2;
            if(Moves[mid].Time<cutoff)first=mid+1;
            else hi=mid;
        }
        double lengthHint=(Moves[^1].Distance-Moves[first-1].Distance)*detail/4;
        var path=new List<Knot>(Math.Clamp((int)(lengthHint+Moves.Count-first+4),8,2048));
        _cache[(life,smoothing)]=path;
        bool Joined(Sample a, Sample b) => a.Stroke==b.Stroke && b.Time-a.Time<life;
        // Causal cubic spans: once a span is emitted, later samples cannot
        // change its curvature, tessellation or brush phase.
        int group=0;
        for(int i=first;i<Moves.Count;i++)
        {
            var b=Moves[i-1]; var c=Moves[i];
            if(!Joined(b,c)) { group++; continue; }
            var v=c.P-b.P;
            double length=v.Length;
            if(length<.001)continue;
            var unit=v/length;
            var prev=i>=2 && Joined(Moves[i-2],b)? b.P-Moves[i-2].P : v;
            double prevLength=prev.Length;
            var incoming=prevLength>.001?prev/prevLength:unit;
            double dot=Vector.Multiply(incoming,unit);
            if(dot<-.8)
            {
                // Both strokes cap at the same pivot; do not twist the two edges
                // through each other or form a loop on a near-180 degree turn.
                group++;
                incoming=unit;
            }
            double handle=length-(length-Math.Min(length,Math.Min(64,prevLength*1.6)))*Math.Clamp(1-dot,0,1);
            var left=v*(1-smoothing)+incoming*(handle*smoothing);
            var right=v;
            double dt=Math.Max(.00001,c.Time-b.Time);
            double start=Math.Clamp((cutoff-b.Time)/dt,0,1);
            // Keep the grid anchored to this span. Only a single clipped
            // boundary moves as it ages, never the surviving interior knots.
            int steps=Math.Clamp((int)Math.Ceiling(length*detail/4),dot<.86?4:1,96);
            bool begin=path.Count==0 || path[^1].Stroke!=group;
            void Emit(double t)
            {
                double t2=t*t;
                Point p=b.P+v*(t2*(3-2*t))+left*(t*(1-t)*(1-t))+right*(t2*(t-1));
                var direction=v*(6*t*(1-t))+left*(1-4*t+3*t2)+right*(3*t2-2*t);
                if(direction.LengthSquared<.000001)direction=v;
                direction.Normalize();
                path.Add(new(p,new Vector(-direction.Y,direction.X),
                    Math.Clamp((b.Time+dt*t-cutoff)/life,0,1),
                    b.Distance+length*t,length/dt,group));
            }
            if(begin)Emit(start);
            for(int j=(int)Math.Floor(start*steps)+1;j<=steps;j++)Emit((double)j/steps);
        }
        return path;
    }
}
