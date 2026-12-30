using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Windows;
using Fluxor.Core;
using Fluxor.Platform.Interop;
namespace Fluxor.Platform.Services;

public readonly record struct Input(Point Position,double Time,bool Click,bool Visible);
public sealed class CursorFeed : IDisposable
{
    readonly ConcurrentQueue<Input> _queue=new();
    readonly ManualResetEvent _stop=new(false);
    readonly Thread _thread;
    public CursorFeed()
    {
        _thread = new Thread(Poll){IsBackground=true,Name="Fluxor input"};
        _thread.Start();
    }
    void Poll()
    {
        Input? last=null;
        bool button=false;
        int size=Marshal.SizeOf<NativeMethods.CursorInfo>();
        double lastVisible=Motion.Clock;
        while(true)
        {
            // cbSize is an input on every call; never reuse an output buffer.
            var info=new NativeMethods.CursorInfo { Size=size };
            double now=Motion.Clock;
            bool ok=NativeMethods.GetCursorInfo(ref info);
            bool visible=ok && (info.Flags&1)!=0;
            if(visible)lastVisible=now;
            // Do not discard the stroke for a transient cursor switch. Ignore
            // hidden samples entirely (games can warp them to the screen center).
            if(!visible && last?.Visible==true && now-lastVisible<(ok ? .048 : .12))
            {
                if(_stop.WaitOne(8))break;
                continue;
            }
            bool down=visible && NativeMethods.GetAsyncKeyState(1)<0;
            var p=visible?new Point(info.Position.X,info.Position.Y):default;
            if(last==null || last.Value.Visible!=visible || p!=last.Value.Position || (down && !button))
            {
                last=new Input(p,now,down && !button,visible);
                _queue.Enqueue(last.Value);
                while(_queue.Count>1024)_queue.TryDequeue(out _);
            }
            button=down;
            if(_stop.WaitOne(visible?4:24))break;
        }
    }
    public bool Read(out Input input)=>_queue.TryDequeue(out input);
    public void Dispose(){_stop.Set();_thread.Join();_stop.Dispose();}
}
