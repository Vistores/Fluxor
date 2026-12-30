using System.Windows;
using Button=System.Windows.Controls.Button;
using MenuItem=System.Windows.Controls.MenuItem;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.IO;
using Fluxor.App;
using Fluxor.Core;
class Tests
{
    static void Check(bool value,string label)
    {
        if(!value)throw new Exception(label);
        Console.WriteLine("OK "+label);
    }
    [STAThread] static void Main(string[] args)
    {
        var app=new App{TestHost=true};app.InitializeComponent();app.ShutdownMode=ShutdownMode.OnExplicitShutdown;
        if(args.Contains("--probe")){OverlayProbe.Run();return;}
        var output=Directory.CreateDirectory("QA").FullName;
        string root=Path.Combine(output,Guid.NewGuid().ToString("N"));
        var lib=new Library(root);
        lib.Settings.English=!args.Contains("--uk");
        if(args.Contains("--bench")){Bench.Measure(lib);return;}
        Check(lib.Effects.Keys.Order().SequenceEqual(new[]{"basic","brush","firefly","frost","glow","ripple","silk"}),"exactly seven stock effects");
        Check(lib.Providers.Count==0 && lib.Settings.Profiles.All(p=>p.Layers.All(l=>lib.Effects.ContainsKey(l.Effect))),"stock profiles need no add-ons");
        var hand=new Motion();
        hand.Add(new(12,80),0);hand.Add(new(160,20),.014);hand.Add(new(280,100),.021);
        var bounds=new Rect(-1000,-1000,4000,4000);
        var initial=new Frame(hand,.025,bounds).Path(.82);
        hand.Add(new(279,100),.040);hand.Add(new(281,101),.060,true);hand.Add(new(280,99),.106);
        Check(hand.Moves.Count==3 && hand.Clicks[0].P==new Point(281,101),"stationary noise suppressed, click exact");
        hand.Add(new(292,-210),.124);hand.Add(new(2410,-315),.131);
        var extended=new Frame(hand,.134,bounds).Path(.82);
        Check(initial.Select(k=>(k.P,k.Normal,k.Distance)).SequenceEqual(
            extended.Take(initial.Count).Select(k=>(k.P,k.Normal,k.Distance))),"fixed knots across pause and turn");
        var aging=new Frame(hand,.832,bounds).Path(.82);
        Check(aging.Skip(1).All(k=>extended.Any(j=>k.P==j.P && k.Normal==j.Normal && k.Distance==j.Distance)),"tail trim preserves grid");
        hand.Add(new(400,220),1.25);
        Check(new Frame(hand,1.255,bounds).Path(.82).Count==0,"no bridge to expired stroke");
        var small=new Motion();
        for(int i=0;i<30;i++)small.Add(new Point(i,25),i*.008);
        Check(small.Moves.Count>=9 && small.Moves[^1].P.X>=27,"slow movement not lost");
        foreach(double speed in new[]{1000,3000,6000,10000})
        {
            var motion=new Motion();
            for(int i=0;i<80;i++)motion.Add(new(speed*i*.008,20),i*.008);
            var f=new Frame(motion,.632,new(0,0,8000,100));
            var p=f.Path(.289);
            Check((p[^1].P-motion.Cursor).Length<.001 && Math.Abs(p[0].P.X-speed*(.632-.289))<.01,"continuous 289ms at "+speed);
        }
        foreach(double pause in new[]{.024,.025,.026,.033,.05,.10})
        {
            var m=new Motion();m.Add(new(10,45),0);m.Add(new(110,45),.008);
            m.Trim(.008+pause);m.Add(new(410,45),pause+.016);m.Add(new(510,45),pause+.024);
            var f=new Frame(m,pause+.025,new(0,0,540,100));
            var scene=lib.Create(lib.Active);
            var v=new DrawingVisual();
            using(var dc=v.RenderOpen())scene.Draw(dc,f);
            var bmp=new RenderTargetBitmap(540,100,96,96,PixelFormats.Pbgra32);
            bmp.Render(v);int[] a=new int[54000];bmp.CopyPixels(a,2160,0);
            Check(Enumerable.Range(107,305).All(x=>Enumerable.Range(22,46).Any(y=>a[y*540+x]!=0)),"no ink gap "+pause);
        }
        var sh=new Shell(lib,true){ShowInTaskbar=false,Left=-12000,Top=-12000,WindowStartupLocation=WindowStartupLocation.Manual};
        sh.Show();
        void Capture(string name,int w=1360,int h=860)
        {
            sh.Width=w;sh.Height=h;
            sh.UpdateLayout();sh.Dispatcher.Invoke(()=>{},DispatcherPriority.ApplicationIdle);
            RenderControl(sh,name);
        }
        void RenderControl(FrameworkElement el,string name)
        {
            el.UpdateLayout();el.Dispatcher.Invoke(()=>{},DispatcherPriority.ApplicationIdle);
            var bmp=new RenderTargetBitmap((int)Math.Ceiling(el.ActualWidth),(int)Math.Ceiling(el.ActualHeight),96,96,PixelFormats.Pbgra32);
            bmp.Render(el);
            var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
            using var stream=File.Create(Path.Combine(output,name+".png"));enc.Save(stream);
        }
        static IEnumerable<FrameworkElement> Children(DependencyObject node)
        {
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)
            {
                var child=VisualTreeHelper.GetChild(node,i);
                if(child is FrameworkElement el)yield return el;
                foreach(var c in Children(child))yield return c;
            }
        }
        void CheckMenu(string name,bool choose)
        {
            var picker=Children(sh).OfType<Button>().Single(b=>b.Name=="PresetPicker");
            picker.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var menu=picker.ContextMenu!;
            RenderControl(menu,name);
            Check(menu.IsOpen && menu.Items.Count==3 && Math.Abs(picker.ActualWidth-menu.ActualWidth)<2,"preset popup width "+name);
            var selected=(MenuItem)menu.Items[0];
            Check(selected.IsChecked && selected.ActualWidth>=picker.ActualWidth-14,"selected preset fills popup");
            if(!choose)
            {
                // A WPF popup has its own presentation source, separate from the window.
                var origin=picker.TranslatePoint(new Point(0,picker.ActualHeight+menu.VerticalOffset),sh);
                var view=new DrawingVisual();
                using(var dc=view.RenderOpen())
                {
                    dc.DrawRectangle(new VisualBrush(sh),null,new Rect(sh.RenderSize));
                    dc.DrawRectangle(new VisualBrush(menu),null,new Rect(origin,menu.RenderSize));
                }
                var shot=new RenderTargetBitmap((int)sh.ActualWidth,(int)sh.ActualHeight,96,96,PixelFormats.Pbgra32);
                shot.Render(view);
                var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(shot));
                using var file=File.Create(Path.Combine(output,"StudioMenu.png"));png.Save(file);
            }
            var option=(MenuItem)menu.Items[1];
            menu.IsOpen=false;
            if(choose)
            {
                option.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Check(sh.Draft.Layers[0].Preset=="Rose" && sh.Draft.Layers[1].Preset=="Silk Wave","preset only changes selected layer");
            }
        }
        Capture("Library");
        var search=Children(sh).OfType<System.Windows.Controls.TextBox>().Single();
        var catalogPreview=Children(sh).OfType<Preview>().Single();
        sh.OpenEffect("frost");
        sh.UpdateLayout();
        Check(Children(sh).OfType<System.Windows.Controls.TextBox>().Single()==search
            && Children(sh).OfType<Preview>().Single()==catalogPreview
            && catalogPreview.Draft!.Items[0].Layer.Effect=="frost","selection retains search and preview controls");
        var libPick=Children(sh).OfType<Button>().Single(b=>b.Name=="LibraryPreset");
        Check(Children(libPick).OfType<System.Windows.Shapes.Ellipse>().Count()==1,"Frost preset color");
        sh.OpenEffect("silk");
        Capture("Compact",910,560);
        var about=sh.AboutWindow();
        about.WindowStartupLocation=WindowStartupLocation.Manual;about.Left=-10000;about.Top=-10000;
        about.Show();RenderControl(about,"About");about.Close();
        Capture("Small",960,600);
        sh.ShowPage(1);
        Capture("StudioDark");
        CheckMenu("Presets",false);
        sh.Duplicate(0);
        sh.Draft.Layers[0].Parameters["size"]="53";
        Check(!sh.Draft.Layers[1].Parameters.ContainsKey("size"),"independent cloned layer");
        sh.Draft.Layers[1].Visible=false;
        sh.ShowPage(1);
        var preview=(Preview)typeof(Shell).GetField("_preview",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(sh)!;
        sh.Draft.Layers[0].Parameters["color"]="#FF618B";
        sh.ShowPage(1);
        preview.Compare=true;preview.BackgroundIndex=0;preview.Time=1.39;
        Capture("Studio");
        Capture("StudioSmall",940,590);
        CheckMenu("PresetsSmall",true);
        preview.Compare=false;preview.BackgroundIndex=0;
        sh.Draft.Layers[0]=Layer.Create(lib.Effects["frost"].Info);
        sh.ShowPage(1);Capture("Frost");
        sh.ShowPage(2);Capture("Profiles");
        Capture("ProfilesSmall",910,560);
        sh.ShowPage(1);sh.Apply();
        sh.ShowPage(0);sh.OpenEffect("brush");
        Check(lib.Active.Layers[0].Effect=="frost","browsing without changing desktop");
        sh.EditSelected();
        Check(preview.Original?.Items.Single(i=>i.Layer.Visible).Layer.Effect=="frost"
            && preview.Draft?.Items.Single(i=>i.Layer.Visible).Layer.Effect=="brush","A/B keeps applied profile on the left");
        sh.Apply();
        Check(lib.Active.Layers[0].Effect=="brush","apply draft to desktop profile");
        sh.Duplicate(0);sh.Draft.Layers[1].Visible=false;
        sh.Apply();
        var reloaded=new Library(root);
        Check(reloaded.Active.Layers.Count==2&&!reloaded.Active.Layers[1].Visible,"profile round trip");
        var add=Children(sh).OfType<Button>().Single(b=>b.Name=="AddLayer");
        add.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var quick=add.ContextMenu!;
        RenderControl(quick,"AddLayer");
        Check(quick.IsOpen && quick.Items.Count==lib.Effects.Count+1,"all effects in quick add");
        var firstEffect=(MenuItem)quick.Items[1];
        quick.IsOpen=false;
        firstEffect.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Check(sh.Draft.Layers.Count==3 && lib.Active.Layers.Count==2,"quick add only modifies draft");
        foreach(var e in lib.Effects.Values)
        {
            var m=new Motion();
            for(int i=0;i<125;i++)m.Add(new Point(i*4,120+80*Math.Sin(i*.13)),i*.008,i==88);
            var scene=new Scene([Layer.Create(e.Info)],lib.Effects,lib.Resolve);
            using(var ctx=new DrawingVisual().RenderOpen())scene.Draw(ctx,new Frame(m,1,new(0,0,600,300)));
            Check(scene.Items[0].Fault==null,e.Info.Name+" "+scene.Items[0].Fault);
        }
        if(args.Contains("--overlay"))
        {
            using var overlay=new Fluxor.Rendering.Desktop(lib.Settings,lib.Create);
            var frame=new DispatcherFrame();
            int tick=0;
            var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(200)};
            timer.Tick+=(_,_)=>{
                if(tick==1)overlay.Paused=true;
                if(tick==2)Check(overlay.Samples==0,"pause clears desktop");
                if(tick==3)overlay.Paused=false;
                if(++tick==6)frame.Continue=false;
            };
            timer.Start();Dispatcher.PushFrame(frame);timer.Stop();
            Check(overlay.Scene?.Items.Count==2,"desktop host initialized");
        }
        var pack=Path.Combine(root,"Test.fluxorpack");
        var brush=Layer.Create(lib.Effects["brush"].Info);
        brush.Parameters["color"]="#ECEDEF";
        lib.Export(brush,pack);
        var standalone=new Library(Path.Combine(root,"standalone"));
        Check(standalone.Install(pack,_=>throw new Exception("Pack must not run code")),"data pack round trip");
        var imported=standalone.Effects.Values.Single(e=>e.Info.Id.StartsWith("pack."));
        Check(imported.Info.Presets.Single().Values["color"]=="#ECEDEF","imported custom color");
        standalone.TogglePlugin("Test.fluxorpack");
        var disabled=new Library(Path.Combine(root,"standalone"));
        Check(disabled.Effects.Count==7,"disabled pack not loaded");
        disabled.TogglePlugin("Test.fluxorpack");
        Check(new Library(Path.Combine(root,"standalone")).Effects.Count==8,"restored pack");
        sh.Close();
    }
}
