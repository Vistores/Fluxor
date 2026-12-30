using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using Fluxor.Core;
using static Fluxor.App.Ui;
namespace Fluxor.App;
internal sealed partial class Shell
{
    static string Number(double n)=>n.ToString("0.###",CultureInfo.InvariantCulture);
    FrameworkElement Numeric(Property p,double value,Action<double> change)
    {
        bool graph=p.Type==Field.Curve;
        var grid=GridOf([graph?0:120,-1,72]);
        if(!graph){var label=Text(p.Label,14);label.TextWrapping=TextWrapping.Wrap;grid.Put(label);}
        var slider=new Slider{Minimum=p.Min,Maximum=p.Max,TickFrequency=p.Step,IsSnapToTickEnabled=true,
            SmallChange=p.Step,LargeChange=p.Step*5,Value=value};
        grid.Put(slider.Space(4,0,9),0,1);
        var input=new TextBox{Text=Number(value),FontSize=13,TextAlignment=TextAlignment.Right,Padding=new(1,1,3,1)};
        grid.Put(Pair(input,Text(p.Unit,11,Sub).Space(4)),0,2);
        var canvas=new Canvas{Background=Dark,Height=92,ClipToBounds=true,Cursor=Cursors.Cross};
        void Plot()
        {
            if(!graph)return;
            canvas.Children.Clear();
            double w=canvas.ActualWidth,h=canvas.Height;
            for(int i=1;i<6;i++)canvas.Put(new System.Windows.Shapes.Line{X1=w*i/6,X2=w*i/6,Y2=h,Stroke=Line});
            for(int i=1;i<4;i++)canvas.Put(new System.Windows.Shapes.Line{Y1=h*i/4,Y2=h*i/4,X2=w,Stroke=Line});
            var curve=new System.Windows.Shapes.Polyline{Stroke=Accent,StrokeThickness=2};
            for(int i=0;i<=80;i++)curve.Points.Add(new(w*i/80,h*(1-Math.Pow(i/80d,slider.Value))));
            canvas.Put(curve);
            var grip=canvas.Put(new System.Windows.Shapes.Ellipse{Width=11,Height=11,Stroke=White,Fill=Active,StrokeThickness=2});
            Canvas.SetLeft(grip,w*.5-5);Canvas.SetTop(grip,h*(1-Math.Pow(.5,slider.Value))-5);
        }
        bool dragging=false;
        slider.PreviewMouseLeftButtonDown+=(_,_)=>{Snapshot();dragging=true;};
        slider.LostMouseCapture+=(_,_)=>dragging=false;
        slider.PreviewMouseLeftButtonUp+=(_,_)=>dragging=false;
        slider.ValueChanged+=(_,_)=>{
            if(!dragging)Snapshot();
            input.Text=Number(slider.Value);change(slider.Value);Plot();
        };
        void Commit()
        {
            if(double.TryParse(input.Text.Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture,out double n)&&double.IsFinite(n))
                slider.Value=Math.Clamp(n,p.Min,p.Max);
            input.Text=Number(slider.Value);
        }
        input.KeyDown+=(_,ev)=>{if(ev.Key==Key.Enter){Commit();Keyboard.ClearFocus();}};
        input.LostFocus+=(_,_)=>Commit();
        if(!graph)return grid;
        void Adjust(MouseEventArgs e)
        {
            double y=Math.Clamp(1-e.GetPosition(canvas).Y/92,.02,.99);
            slider.Value=Math.Round(Math.Clamp(Math.Log(y)/Math.Log(.5),p.Min,p.Max),2);
        }
        canvas.SizeChanged+=(_,_)=>Plot();
        canvas.MouseLeftButtonDown+=(_,ev)=>{Snapshot();dragging=true;canvas.CaptureMouse();Adjust(ev);};
        canvas.MouseMove+=(_,ev)=>{if(canvas.IsMouseCaptured)Adjust(ev);};
        canvas.MouseLeftButtonUp+=(_,_)=>{dragging=false;canvas.ReleaseMouseCapture();};
        return Stack(Text(p.Label,13),Box(canvas,null,Line).Space(0,7,0,5),grid);
    }
    FrameworkElement ControlFor(Definition def,Layer l,Property p)
    {
        string v=l.Parameters.GetValueOrDefault(p.Key,p.Default);
        void Change(string val){Snapshot();l.Parameters[p.Key]=val;Refresh();}
        switch(p.Type)
        {
            case Field.Number: case Field.Curve:
                return Numeric(p,double.TryParse(v,CultureInfo.InvariantCulture,out double initial)&&double.IsFinite(initial)?initial:double.Parse(p.Default,CultureInfo.InvariantCulture),n=>{l.Parameters[p.Key]=Number(n);UpdateScene();});
            case Field.Toggle:
                return Pair(Text(p.Label),Toggle(v=="true",b=>Change(b?"true":"false")));
            case Field.Choice:
                return Pair(Text(p.Label),Select(v,p.Choices??[],Change));
            case Field.Color:
                return Pair(Text(p.Label),ColorButton(v,Change,true));
            case Field.Gradient:
                var colors=v.Split('|').ToList();
                var brush=new LinearGradientBrush{StartPoint=new(0,0),EndPoint=new(1,0)};
                var swatches=new WrapPanel();
                for(int i=0;i<colors.Count;i++)
                {
                    int j=i;var col=colors[i];
                    brush.GradientStops.Add(new(Values.Parse(col),i/(double)Math.Max(1,colors.Count-1)));
                    var b=ColorButton(col,s=>{colors[j]=s;Change(string.Join('|',colors));},false);
                    b.MouseRightButtonUp+=(_,ev)=>{
                        if(colors.Count<=2)return;
                        ev.Handled=true;colors.RemoveAt(j);Change(string.Join('|',colors));};
                    swatches.Put(b.Space(0,0,6));
                }
                if(colors.Count<10)swatches.Put(Tool("e140","Додати колір",()=>{colors.Add("#FFFFFF");Change(string.Join('|',colors));}));
                var band=Box(null,brush);band.Height=30;
                return Stack(Text(p.Label),band.Space(0,6,0,6),swatches);
            default:
                var ids=v.Split('|',StringSplitOptions.RemoveEmptyEntries).ToList();
                var all=(def.Textures??[]).ToList();
                foreach(string id in ids)if(!all.Any(t=>t.Id==id)&&_lib.Resolve(id) is ImageSource image)all.Add(new(id,T("Моя текстура"),image));
                var wrap=new WrapPanel();
                void Choose(string id)
                {
                    if(p.Type==Field.Texture){Change(id);return;}
                    if(ids.Contains(id)){if(ids.Count>1)ids.Remove(id);}
                    else ids.Add(id);
                    Change(string.Join('|',ids));
                }
                foreach(var tex in all)
                {
                    bool picked=ids.Contains(tex.Id);
                    var b=Btn("",()=>Choose(tex.Id));
                    b.Width=50;b.Height=50;b.Padding=new(4);b.ToolTip=tex.Name;
                    b.Background=tex.Image is BitmapSource?Hex("#DDE1E4"):Dark;b.BorderBrush=picked?Accent:Line;
                    var box=new Grid();box.Put(new Image{Source=tex.Image,Width=40,Height=39,Stretch=Stretch.Uniform});
                    if(picked){var check=box.Put(Icon("e225",15,Accent));check.HorizontalAlignment=HorizontalAlignment.Right;check.VerticalAlignment=VerticalAlignment.Top;}
                    b.Content=box;wrap.Put(b.Space(0,0,6,5));
                }
                var plus=Tool("e140","Імпорт текстури",()=>{});
                plus.Width=47;plus.Height=50;plus.BorderBrush=Line;
                plus.Click+=async(_,_)=>{
                    if(ImageFile() is not string path)return;
                    try{var key=await _lib.AddImage(path);if(_edit.Layers.Contains(l))Choose(key);}catch(Exception ex){Alert(ex.Message);}
                };
                wrap.Put(plus);
                return p.Label==p.Group?wrap:Stack(Text(p.Label,13,Sub).Space(0,0,0,6),wrap);
        }
    }
    Button ColorButton(string value,Action<string> apply,bool label)
    {
        var b=Btn("",()=>{});
        var swatch=Box(null,Hex(value),Line);swatch.Width=label?59:26;swatch.Height=25;
        b.Content=label?Row(swatch,Text(value,13).Space(9)):swatch;b.Padding=new(1);
        b.Click+=(_,_)=>ColorDialog(value,apply);
        return b;
    }
    void ColorDialog(string value,Action<string> apply)
    {
        var c=Values.Parse(value);
        var box=new TextBox{Text=value};
        var sw=Box(null,Hex(value));sw.Height=48;
        var panel=Stack(sw,box.Space(0,10,0,10));
        var d=Dialog(this,"Колір",panel,380);
        var sliders=new List<Slider>();
        bool sync=false;
        void Set(Color color)
        {
            c=color;sync=true;
            byte[] vals=[c.R,c.G,c.B,c.A];
            for(int j=0;j<4;j++)sliders[j].Value=vals[j];
            box.Text=c.ToString();sw.Background=Paint.Ink(c);sync=false;
        }
        foreach(string label in new[]{"R","G","B","A"})
        {
            var row=GridOf([26,-1,46]);
            row.Put(Text(label));var sl=new Slider{Maximum=255,IsSnapToTickEnabled=true};
            var txt=Text("");sliders.Add(sl);
            row.Put(sl,0,1);row.Put(txt.Space(10),0,2);
            sl.ValueChanged+=(_,_)=>{
                txt.Text=Number(sl.Value);
                if(!sync)Set(Color.FromArgb((byte)sliders[3].Value,(byte)sliders[0].Value,(byte)sliders[1].Value,(byte)sliders[2].Value));};
            panel.Put(row);
        }
        Set(c);
        box.LostFocus+=(_,_)=>{try{Set((Color)ColorConverter.ConvertFromString(box.Text));}catch{Set(c);}};
        var actions=GridOf([0,-1]);
        actions.Put(Tool("e13e","Піпетка",()=>{
            d.Cursor=Cursors.Cross;d.CaptureMouse();
        }));
        d.PreviewMouseLeftButtonDown+=(_,ev)=>{
            if(!d.IsMouseCaptured)return;
            try
            {
                var point=System.Windows.Forms.Cursor.Position;
                using var bmp=new System.Drawing.Bitmap(1,1);
                using var graphics=System.Drawing.Graphics.FromImage(bmp);
                graphics.CopyFromScreen(point,System.Drawing.Point.Empty,new System.Drawing.Size(1,1));
                var px=bmp.GetPixel(0,0);Set(Color.FromArgb(c.A,px.R,px.G,px.B));
            }
            finally{d.ReleaseMouseCapture();d.Cursor=null;ev.Handled=true;}
        };
        actions.Put(Btn("Застосувати",()=>d.DialogResult=true,primary:true),0,1);panel.Put(actions.Space(0,12));
        if(d.ShowDialog()==true)apply(c.ToString());
    }
}
