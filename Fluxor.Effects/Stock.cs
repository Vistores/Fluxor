using System.Windows;
using System.Windows.Media;
using Fluxor.Core;
using static Fluxor.Core.Paint;
namespace Fluxor.Effects;

public static class Stock
{
    public static IEnumerable<IEffect> All()
    {
        yield return new Trail("silk","Silk","#BE83FF",32,"Silk Wave");
        yield return new Trail("basic","Basic","#48F4DC",14,"Clean");
        yield return new Trail("brush","Brush Trail","#FFB05D",28,"Gouache");
        yield return new Trail("frost","Frost","#94CAFF",15,"Glacier");
        yield return new Light("firefly","Firefly","Частинки","#CDFF54");
        yield return new Light("glow","Glow","Орбіти","#68F6FF");
        yield return new Light("ripple","Ripple","Кліки","#2FF6FF");
    }
}
sealed class Trail(string mode,string name,string color,int width,string preset) : IEffect
{
    public Definition Info {get;}=new(mode,name,"Fluxor","Шлейфи",[
        new("color","Колір","Шлейф",Field.Color,color),
        Property.Number("size","Розмір","Шлейф",width,2,100,1,"px"),
        Property.Number("life","Згасання","Шлейф",.88,.12,3,.01,"с"),
        Property.Number("smooth","Згладжування","Динаміка",92,0,100,1,"%"),
        new("curve","Звуження хвоста","Динаміка",Field.Curve,"0.82",.1,3,.01),
        new("glow","Сяйво","Світло",Field.Toggle,mode=="brush"?"false":"true"),
        Property.Number("shine","Сила сяйва","Світло",40,0,100,1,"%") with { Requires="glow" }
    ],[new(preset,[]),new("Rose",new(){["color"]="#FF618B",["life"]="1.15"}),new("Pearl",new(){["color"]="#F4F6FF",["size"]="9"})]);
    public void Draw(DrawingContext dc,Frame f,Values v)
    {
        double life=v.N("life"),width=v.N("size"),taper=v.N("curve");
        var path=f.Path(life,v.N("smooth")*.01);
        if(path.Count<2)return;
        var col=v.C();const double fade=1;
        if(v.On("glow"))
        for(int i=4;i>=1;i--)Ribbon(dc,path,Ink(col,v.N("shine")*.0018*fade),width*(1+.58*i),taper);
        if(mode=="silk")
        {
            for(int i=0;i<13;i++)
            {
                double offset=(i-6)*.19;
                Ribbon(dc,path,Ink(Mix(col,Colors.White,.44*Random(i)),fade*(i%4==0?.45:.21)),
                    width,taper,offset,.19+Random(i)*.21,.86,.011+.003*Random(i));
            }
        }
        else
        {
            Ribbon(dc,path,Ink(col,fade),width,taper);
            if(mode=="brush")
            {
                for(int i=0;i<14;i++)
                    Ribbon(dc,path,Ink(Mix(col,Colors.White,.26*Random(i)),fade),width,taper,
                        (i%2==0?1:-1)*(.68+.65*Random(i+5)),.04,.46,.028);
            }
            else Ribbon(dc,path,Ink(Mix(col,Colors.White,.78),fade),width*.33,taper);
            if(mode=="frost")
            foreach(var (p,t,j) in Particles(f,life,12).Take(240))
            {
                double r=width*(.22+Random(j))*(1-t);
                var dir=Dir(j*2.4);
                var tip=p+dir*r*1.6;
                var side=new Vector(dir.Y,-dir.X)*r*.23;
                var geom=new StreamGeometry();
                using(var g=geom.Open())
                {
                    g.BeginFigure(p,true,true);g.LineTo(p+dir*r*.45+side,true,true);g.LineTo(tip,true,true);
                    g.LineTo(p+dir*r*.45-side,true,true);
                }
                dc.DrawGeometry(Ink(Mix(col,Colors.White,Random(j+7)),1-t),null,geom);
            }
        }
    }
}

sealed class Light(string mode,string name,string category,string color) : IEffect
{
    public Definition Info {get;}=new(mode,name,"Fluxor",category,[
        new("color","Колір",category,Field.Color,color),
        Property.Number("size","Розмір",category,mode=="glow"?34:mode=="ripple"?72:7,2,152,1,"px"),
        ..(mode=="glow"?Array.Empty<Property>():[Property.Number("life","Згасання",category,1,.12,3,.01,"с")]),
        ..(mode=="ripple"?new[]{Property.Number("count","Кільця",category,3,1,7)}:[]),
        ..(mode=="firefly"?new[]{Property.Number("spread","Розліт",category,54,0,140)}:[])
    ],[new(name,[]),new("Coral",new(){["color"]="#FF6A75"})]);
    public void Draw(DrawingContext dc,Frame f,Values v)
    {
        double size=v.N("size");
        var c=v.C();
        if(mode=="glow") {Glow(dc,f.Cursor,c,size,.57); Glow(dc,f.Cursor,c,size*.4,.7);return;}
        if(mode=="ripple")
        {
            foreach(var b in f.Clicks.TakeLast(12))
            for(int i=0;i<v.N("count");i++)
            {
                double t=(f.Now-b.Time)/v.N("life")-i*.115;
                if(t is <0 or >1)continue;
                double r=size*t*(2-t);
                dc.DrawEllipse(Ink(c,.045*(1-t)),new Pen(Ink(c,1-t*t),.8+2.25*(1-t)),b.P,r,r);
                dc.DrawEllipse(null,new Pen(Ink(c,.14*(1-t)),6),b.P,r,r);
            }
        }
        if(mode=="firefly")
        foreach(var (p,t,j) in Particles(f,v.N("life"),10).Take(260))
        {
            var point=p+Dir(j*2.39+t*2)*(v.N("spread")*Random(j)*Math.Sqrt(t));
            double r=size*(.35+Random(j+2))*(1-t)*(.87+.25*Math.Sin(t*10+j));
            Glow(dc,point,c,r*3.5,.75);
            dc.DrawEllipse(Ink(Mix(c,Colors.White,.53),1-t),null,point,r*.39,r*.39);
        }
    }
}
