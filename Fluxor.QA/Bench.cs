using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using Fluxor.App;
using Fluxor.Core;

// dotnet run --project Fluxor.QA -c Release -- --bench
internal static class Bench
{
    static void Run(string title,int count,Action<int> work)
    {
        for(int i=0;i<12;i++)work(i);
        var times=new double[count];
        GC.Collect();
        GC.WaitForPendingFinalizers();
        long bytes=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<count;i++)
        {
            long start=Stopwatch.GetTimestamp();
            work(i);
            times[i]=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }
        long allocation=(GC.GetAllocatedBytesForCurrentThread()-bytes)/count;
        Array.Sort(times);
        Console.WriteLine($"{title}: median={times[count/2]:F3}ms p95={times[count*95/100]:F3}ms {allocation} B/op");
    }
    public static void Measure(Library library)
    {
        var scene=library.Create(library.Active);
        var motion=new Motion();
        for(int i=0;i<154;i++)motion.Add(new Point(34+i*6,200+140*Math.Sin(i*.082)),i/160d);
        var area=new Rect(0,0,1100,480);
        var visual=new DrawingVisual();
        Run("Silk stroke",100,i=>{
            using var dc=visual.RenderOpen();
            scene.Draw(dc,new Frame(motion,.96+(i%10)*.012,area));
        });
        if(scene.Items[0].Fault!=null)throw new Exception(scene.Items[0].Fault);

        var preview=new Preview();
        preview.Measure(area.Size);
        preview.Arrange(area);
        var render=typeof(Preview).GetMethod("OnRender",BindingFlags.NonPublic|BindingFlags.Instance)!
            .CreateDelegate<Action<DrawingContext>>(preview);
        foreach(var id in new[]{"basic","silk"})
        {
            preview.Draft=new Scene([Layer.Create(library.Effects[id].Info)],library.Effects,library.Resolve);
            Run(id+" preview",120,i=>{
                preview.Time=.5+i%60/48d;
                using var dc=visual.RenderOpen();
                render(dc);
            });
        }
        var sh=new Shell(library,true){WindowStartupLocation=WindowStartupLocation.Manual,Left=-12000,Top=-12000,ShowInTaskbar=false};
        sh.Show();
        Run("Library selection",48,i=>{
            sh.OpenEffect(i%2==0?"silk":"frost");
            sh.UpdateLayout();
        });
        sh.Close();
    }
}
