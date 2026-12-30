using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Controls.Primitives;
using Fluxor.Core;
namespace Fluxor.App;

internal static class Ui
{
    internal static bool English;
    public static string T(string s)=>English?Words.Map.GetValueOrDefault(s,s):s;
    public static SolidColorBrush Hex(string s)=>Paint.Ink(Values.Parse(s));
    public static readonly Brush Base=Hex("#101115"), Line=Hex("#30343D"), Sub=Hex("#AEB5C2"),
        Active=Hex("#142C4B"), PanelBg=Hex("#181A20"), Accent=Hex("#6ACBFF"), White=Hex("#F6F8FC"), Dark=Hex("#080A0E"),
        Primary=Hex("#1861DF"), Success=Hex("#74E0BA"), Warm=Hex("#FFBC70");
    public static readonly Brush Streak=TrailBrush();
    static Brush TrailBrush()
    {
        var b=new LinearGradientBrush(Color.FromRgb(51,105,255),Color.FromRgb(92,228,255),0);
        b.Freeze();
        return b;
    }
    static readonly FontFamily Icons=new(new Uri("pack://application:,,,/Fluxor.App;component/"),"./#lucide");
    public static TextBlock Text(string s,double size=14,Brush? color=null,bool bold=false)=>new()
    {
        Text=T(s),FontSize=size,Foreground=color??White,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
        VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis
    };
    public static TextBlock Icon(string code,double size=17,Brush? color=null)
    {
        var t=Text(char.ConvertFromUtf32(Convert.ToInt32(code,16)),size,color);t.FontFamily=Icons;return t;
    }
    public static StackPanel Stack(params UIElement[] elements)
    {
        var s=new StackPanel();
        foreach(var e in elements)s.Children.Add(e);
        return s;
    }
    public static StackPanel Row(params UIElement[] elements)
    {
        var s=Stack(elements);s.Orientation=Orientation.Horizontal;s.VerticalAlignment=VerticalAlignment.Center;return s;
    }
    public static TElement Space<TElement>(this TElement e,double l=0,double t=0,double r=0,double b=0) where TElement:FrameworkElement
    {e.Margin=new Thickness(l,t,r,b);return e;}
    public static TElement Put<TElement>(this Panel p,TElement child,int row=0,int col=0) where TElement:UIElement
    {Grid.SetRow(child,row);Grid.SetColumn(child,col);p.Children.Add(child);return child;}
    static GridLength Size(double v)=>v<0?new(-v,GridUnitType.Star):v==0?GridLength.Auto:new(v);
    public static Grid GridOf(double[] cols,double[]? rows=null)
    {
        var g=new Grid();foreach(double v in cols)g.ColumnDefinitions.Add(new(){Width=Size(v)});
        foreach(double v in rows??[-1])g.RowDefinitions.Add(new(){Height=Size(v)});
        return g;
    }
    public static Grid Pair(UIElement left,UIElement right)
    {var g=GridOf([-1,0]);g.Put(left);g.Put(right,0,1);return g;}
    public static Border Box(UIElement? content,Brush? bg=null,Brush? border=null,double radius=5,double padding=0)=>
        new(){Child=content,Background=bg??Brushes.Transparent,BorderBrush=border??Brushes.Transparent,
            BorderThickness=new(border==null?0:1),CornerRadius=new(radius),Padding=new(padding)};
    public static Border Rule()=>new(){Height=1,Background=Line};
    public static ScrollViewer Scroll(UIElement e)=>new(){Content=e,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
    public static Button Btn(string label,Action action,string? icon=null,bool outline=false,bool primary=false)
    {
        var b=new Button {HorizontalContentAlignment=HorizontalAlignment.Center,
            Content=icon==null?T(label):label==""?Icon(icon):Row(Icon(icon,16).Space(0,0,8),Text(label)),
            Background=primary?Primary:Brushes.Transparent,BorderBrush=outline?Hex("#54565A"):Brushes.Transparent,
            Foreground=White,FontWeight=primary?FontWeights.SemiBold:FontWeights.Normal };
        b.Click+=(_,_)=>action();
        if(label.Length>0)System.Windows.Automation.AutomationProperties.SetName(b,T(label));
        return b;
    }
    public static Button Tool(string icon,string tip,Action action,bool selected=false)
    {
        var b=Btn("",action,icon);
        b.Width=34;b.Padding=new(2);b.ToolTip=T(tip);
        System.Windows.Automation.AutomationProperties.SetName(b,T(tip));
        if(selected){b.Content=Icon(icon,17,Accent);b.Background=Active;}
        return b;
    }
    public static ContextMenu Menu(FrameworkElement target,IEnumerable<(string Name,Action Action)> options,
        string? selected=null,bool stretch=false,Func<string,string?>? colors=null)
    {
        double width=stretch?Math.Max(160,target.ActualWidth):190;
        var m=new ContextMenu{PlacementTarget=target,Placement=PlacementMode.Bottom,MinWidth=width,
            MaxWidth=Math.Max(390,width),MaxHeight=358,VerticalOffset=4,UseLayoutRounding=true};
        if(stretch && target.ActualWidth>=160)m.Width=target.ActualWidth;
        MenuItem? current=null;
        foreach(var opt in options)
        {
            bool active=selected==opt.Name;
            FrameworkElement label=Text(opt.Name,14,active?Accent:White,active);
            if(colors?.Invoke(opt.Name) is string tint)label=WithSwatch(tint,label);
            FrameworkElement row=active?Pair(label,Icon("e070",16,Accent).Space(12)):label;
            var item=new MenuItem{Header=row,IsChecked=active};
            System.Windows.Automation.AutomationProperties.SetName(item,T(opt.Name));
            item.Click+=(_,_)=>opt.Action();
            if(active)current=item;
            m.Items.Add(item);
        }
        m.Opened+=(_,_)=>current?.BringIntoView();
        m.IsOpen=true;
        return m;
    }
    static Grid WithSwatch(string color,FrameworkElement text)
    {
        var g=GridOf([0,-1]);
        g.Put(Swatch(color));g.Put(text,0,1);
        return g;
    }
    public static Button Select(string label,IEnumerable<string> options,Action<string> action,Func<string,string?>? colors=null)
    {
        var b=Btn("",()=>{},outline:true);b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        b.Background=Hex("#101217");b.BorderBrush=Hex("#383E43");b.MinHeight=35;
        var title=Text(label).Space(0,0,9);
        b.Content=Pair(colors?.Invoke(label) is string color?WithSwatch(color,title):title,Icon("e071",15,Sub));
        System.Windows.Automation.AutomationProperties.SetName(b,T(label));
        void Open()
        {
            var menu=Menu(b,options.Select(s=>(s,(Action)(()=>action(s)))),label,true,colors);
            b.BorderBrush=Accent;
            b.ContextMenu=menu;
            menu.Closed+=(_,_)=>{b.ContextMenu=null;b.BorderBrush=Hex("#383E43");};
        }
        b.Click+=(_,_)=>Open();
        b.PreviewKeyDown+=(_,e)=>{
            if(e.Key is System.Windows.Input.Key.Down or System.Windows.Input.Key.Up)
            {e.Handled=true;Open();}
        };
        return b;
    }
    public static FrameworkElement Swatch(string colors)
    {
        var row=Row();
        foreach(var value in colors.Split('|').Take(3))
        {
            var dot=new System.Windows.Shapes.Ellipse{Width=13,Height=13,Fill=Hex(value),Stroke=Dark,StrokeThickness=1};
            row.Put(dot.Space(row.Children.Count==0?0:-3));
        }
        return row.Space(0,0,9);
    }
    public static Button Toggle(bool on,Action<bool> apply)
    {
        var b=Btn("",()=>{});b.Padding=new(1);
        void Draw()=>b.Content=Box(new System.Windows.Shapes.Ellipse{Width=15,Height=15,Fill=White,
            HorizontalAlignment=on?HorizontalAlignment.Right:HorizontalAlignment.Left},on?Primary:Hex("#48494E"),null,12,3);
        b.Width=44;b.HorizontalContentAlignment=HorizontalAlignment.Stretch;Draw();b.Click+=(_,_)=>{on=!on;Draw();apply(on);};return b;
    }
    public static Window Dialog(Window parent,string title,FrameworkElement page,double width=430)
    {
        return new Window {Owner=parent,Icon=parent.Icon,Title=T(title),Content=page.Space(18,16,18,16),Background=Base,
            Width=width,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,
            ResizeMode=ResizeMode.NoResize,FontFamily=new("Segoe UI"),FontSize=14,ShowInTaskbar=false};
    }
    public static string? Prompt(Window owner,string label,string initial="")
    {
        var input=new TextBox{Text=initial};
        var s=Stack(input);var d=Dialog(owner,label,s);
        var ok=Btn("OK",()=>d.DialogResult=true,primary:true);ok.IsDefault=true;
        s.Put(ok.Space(0,12));d.Loaded+=(_,_)=>{input.Focus();input.SelectAll();};
        return d.ShowDialog()==true && !string.IsNullOrWhiteSpace(input.Text)?input.Text.Trim():null;
    }
}
