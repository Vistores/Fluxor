using System.Windows;
using System.Windows.Media;
using System.Diagnostics;

namespace Fluxor.Core;

public sealed class Scene
{
    public sealed class Item(IEffect effect, Layer layer, Values values)
    {
        public IEffect Effect {get;}=effect;
        public Layer Layer {get;}=layer;
        public Values Values {get;}=values;
        public double DrawMs {get;set;}
        public string? Fault {get;set;}
    }
    public List<Item> Items {get;}=[];
    public bool Continuous => Items.Any(i=>i.Layer.Visible && i.Effect.Info.Continuous);
    public Scene(IEnumerable<Layer> layers, IReadOnlyDictionary<string,IEffect> effects,Func<string,ImageSource?> resolve)
    {
        foreach(var l in layers.Reverse())
            if(effects.TryGetValue(l.Effect,out var e))
                Items.Add(new(e,l,new Values(e.Info,l,resolve)));
    }
    public void Draw(DrawingContext dc,Frame f,Guid? solo=null)
    {
        foreach(var item in Items)
        {
            if(item.Fault!=null || (solo!=null?solo!=item.Layer.Id:!item.Layer.Visible))continue;
            var start=Stopwatch.GetTimestamp();
            try
            {
                // Isolate each layer's drawing stack from a faulty extension.
                var group=new DrawingGroup {Opacity=Math.Clamp(item.Layer.Opacity,0,1)};
                using(var ctx=group.Open())item.Effect.Draw(ctx,f,item.Values);
                dc.DrawDrawing(group);
                item.DrawMs=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            }
            catch(Exception ex){item.Fault=ex.Message;}
        }
    }
}
