using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Diagnostics;
using Fluxor.Core;
using static Fluxor.App.Ui;
namespace Fluxor.App;

internal partial class Shell
{
    static readonly Uri MarkUrl=new("pack://application:,,,/Fluxor.App;component/FluxorStudio.ico");
    static readonly BitmapDecoder Marks=BitmapDecoder.Create(MarkUrl,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
    static BitmapSource Mark(int size)=>Marks.Frames.OrderBy(f=>Math.Abs(f.PixelWidth-size)).First();
    static System.Drawing.Icon TrayIcon()
    {
        using var resource=Application.GetResourceStream(MarkUrl).Stream;
        using var bytes=new System.IO.MemoryStream();
        resource.CopyTo(bytes);
        bytes.Position=0;
        return new System.Drawing.Icon(bytes,System.Windows.Forms.SystemInformation.SmallIconSize);
    }
    static Image Logo(int size)=>new(){Source=Mark(size*2),Width=size,Height=size,Stretch=Stretch.Uniform};
    static Border Divider()=>new(){Width=1,Height=22,Background=Line,VerticalAlignment=VerticalAlignment.Center};
    Button ProfileSwitch()
    {
        var b=Btn("",()=>{});
        b.Width=158;b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        var grid=GridOf([24,-1,18]);
        grid.Put(Ui.Icon("e120",17,Accent));
        grid.Put(Text(_lib.Active.Name,14,White,true),0,1);
        grid.Put(Ui.Icon("e071",14,Sub),0,2);
        b.Content=grid;
        b.ToolTip=T("Активний профіль")+": "+_lib.Active.Name;
        b.Background=PanelBg;b.BorderBrush=Line;
        b.Click+=(_,_)=>{
            var entries=Prefs.Profiles.Select(p=>(p.Name,(Action)(()=>ActivateProfile(p)))).ToList();
            entries.Add(("Керувати профілями",()=>ShowPage(2)));
            Menu(b,entries,_lib.Active.Name);
        };
        return b;
    }
    void ActivateProfile(Profile p)
    {
        if(p.Id==Prefs.Active)return;
        if(_dirty&&!Confirm("Замінити чернетку?"))return;
        Prefs.Active=p.Id;
        _edit=p.Copy();_before=p.Copy();_dirty=false;_undo.Clear();_redo.Clear();
        _index=0;_preview.Solo=null;
        if(p.Layers.FirstOrDefault(l=>_lib.Effects.ContainsKey(l.Effect)) is Layer first)
        {
            _id=first.Effect;_preset=Math.Max(0,Presets().FindIndex(x=>x.Name==first.Preset));
        }
        Save();_desktop?.Apply();Refresh();
    }
    Grid Header()
    {
        var header=GridOf([0,-1,0]);
        header.Background=Hex("#0C0D11");
        var identity=Btn("",About);identity.Padding=new(2);
        identity.ToolTip=T("Про програму");
        var brand=Text("Fluxor",23,White,true);brand.FontFamily=new("Segoe UI Variable Display");brand.FontWeight=FontWeights.Bold;
        identity.Content=Row(Logo(42),brand.Space(9));
        var nav=Row(identity,Divider().Space(17,0,13));
        string[] labels=["Бібліотека","Студія","Профілі"];
        string[] glyphs=["e104","e299","e52d"];
        for(int i=0;i<labels.Length;i++)
        {
            int k=i;
            bool active=_page==i;
            var tab=Btn(labels[k],()=>ShowPage(k));
            tab.Height=37;tab.Padding=new(11,0,11,0);tab.ToolTip=T(labels[i])+"  Ctrl+"+(i+1);
            tab.Content=Row(Ui.Icon(glyphs[i],16,active?Accent:Sub),Text(labels[i],15,active?White:Sub,active).Space(8));
            if(active)tab.Background=Active;
            tab.VerticalAlignment=VerticalAlignment.Center;
            nav.Put(tab.Space(2,0,2));
        }
        header.Put(nav.Space(16));
        // Buttons consume their own mouse-down events; the rest of the strip is draggable.
        header.MouseLeftButtonDown+=(_,e)=>{
            if(e.ClickCount==2)ToggleMax();
            else if(e.LeftButton==System.Windows.Input.MouseButtonState.Pressed)DragMove();
        };
        var paused=_desktop?.Paused==true;
        var tools=Row(ProfileSwitch(),Tool(paused?"e085":"e084",paused?"Відновити ефекти":"Призупинити ефекти",Pause,paused).Space(4),
            Tool("e038","Діагностика",Stats),Tool("e157","Налаштування",SettingsDialog),
            Divider().Space(6,0,6),Tool("e11f","Згорнути",()=>WindowState=WindowState.Minimized),
            Tool("e16a","Розгорнути",ToggleMax),Tool("e1b1","Згорнути в трей",Close));
        header.Put(tools.Space(0,0,8),0,2);
        header.Put(Rule()).VerticalAlignment=VerticalAlignment.Bottom;
        Grid.SetColumnSpan(header.Children[^1],3);
        header.Put(new Border{Background=Streak,Height=2,Width=114,VerticalAlignment=VerticalAlignment.Bottom,
            HorizontalAlignment=HorizontalAlignment.Left,Margin=new(19,0,0,0)});
        return header;
    }

    static void Visit(string url)=>Process.Start(new ProcessStartInfo(url){UseShellExecute=true});
    internal Window AboutWindow()
    {
        var meta=FileVersionInfo.GetVersionInfo(typeof(Shell).Assembly.Location);
        var page=Stack(Row(Logo(74),Stack(Text("Fluxor",24,White,true),Text(meta.ProductVersion?.Split('+')[0]??"0.3.0",14,Accent)).Space(14,10)));
        page.Put(new Border{Height=2,Background=Streak}.Space(4,14,4));
        page.Put(Text("© 2026 Dokzya_dev",16,White,true).Space(4,17));
        page.Put(Text("Усі права захищено.",14,Sub).Space(4,3));
        var links=Row(Btn("itch.io",()=>Visit("https://dokzya.itch.io/fluxor"),"e0bd",true),
            Btn("GitHub",()=>Visit("https://github.com/Vistores/Fluxor"),"e0e9",true).Space(8));
        page.Put(links.Space(4,16));
        page.Put(Rule().Space(0,18,0,15));
        page.Put(Text("Подяки та ліцензії",15,White,true));
        page.Put(Text("Lucide / Feather   ·   ISC / MIT",13,Sub).Space(0,8));
        return Dialog(this,"Про програму",page,412);
    }
    void About()=>AboutWindow().ShowDialog();
}
