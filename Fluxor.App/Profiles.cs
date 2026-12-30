using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Fluxor.Core;
using Fluxor.Platform.Services;
using static Fluxor.App.Ui;
namespace Fluxor.App;
internal sealed partial class Shell
{
    void Import(string? file)
    {
        if(file==null)
        {
            var dlg=new Microsoft.Win32.OpenFileDialog{Filter="Fluxor 0.3.0|*.dll;*.fluxorpack"};
            if(dlg.ShowDialog(this)!=true)return;
            file=dlg.FileName;
        }
        try
        {
            bool accepted=false;
            bool ok=_lib.Install(file,s=>accepted=Confirm(T("DLL виконує код на вашому комп’ютері. Довіряєте автору?")+"\n"+s));
            if(ok)
            {
                _category=_sort="Усі";_search="";_hearts=false;
                _profileShots.Clear();_originalSource=null;
                ShowPage(0);
                OpenEffect(_lib.Providers.Last().Key);
            }
            else if(accepted||file.EndsWith(".fluxorpack",StringComparison.OrdinalIgnoreCase))Alert("Зміни набудуть чинності після перезапуску");
        }
        catch(Exception ex){Alert(ex.Message);}
    }
    void PluginDialog()
    {
        var list=Stack();
        var page=Scroll(list);page.MaxHeight=440;
        var d=Dialog(this,"Доповнення",page,510);
        foreach(string name in _lib.Providers.Values.Union(Prefs.Plugins.Keys).Union(Prefs.DisabledPlugins))
        {
            var row=Text(name,14);
            bool off=_lib.Disabled(name);
            var b=Btn(off?"Відновити":"Вимкнути",()=>{
                _lib.TogglePlugin(name); d.Close();Alert("Зміни набудуть чинності після перезапуску");
            },outline:true);
            list.Put(Pair(row,b).Space(0,4,0,6));
        }
        foreach(var err in _lib.Errors)
        {
            var msg=Text(err,13,Hex("#FFA88A"));msg.TextWrapping=TextWrapping.Wrap;list.Put(msg);
        }
        list.Put(Btn("Імпорт",()=>{d.Close();Import(null);},"e140",true).Space(0,16));
        d.ShowDialog();
    }
    readonly System.Runtime.CompilerServices.ConditionalWeakTable<List<Layer>,System.Windows.Media.ImageSource> _profileShots=new();
    UIElement Profiles()
    {
        var g=GridOf([-1,332],[60,-1]).Space(22,12,22,18);
        var head=Pair(Text("Профілі",24,White,true),Btn("Новий профіль",()=>{
            if(Prompt(this,"Назва") is not string title)return;
            var p=_edit.Copy(true);p.Name=title;p.Application="";
            Prefs.Profiles.Add(p);Save();Refresh();
        },"e140",true));
        g.Put(head.Space(0,8,26,10));
        var list=Stack();
        foreach(var p in Prefs.Profiles)
        {
            var active=p.Id==Prefs.Active;
            var row=GridOf([122,-1,0]);
            // Applied drafts replace the layer list, so cached previews expire with it.
            var shot=_profileShots.GetValue(p.Layers,_=>Preview.Thumb(_lib.Create(p)));
            var picture=new Image{Source=shot,Width=104,Height=57};
            row.Put(Box(picture,Dark,Line,5,2).Space(0,0,12));
            var name=GridOf([0,-1]);
            name.Put(Icon(active?"e225":"e52d",16,active?Success:Sub));
            name.Put(Text(p.Name,16,White,true).Space(8),0,1);
            string layers=string.Join(" + ",p.Layers.Where(l=>l.Visible).Select(l=>l.Name));
            var summary=Text(layers,13,Sub);summary.ToolTip=layers;
            row.Put(Stack(name,summary.Space(0,4),Text($"{p.Fps} FPS    {p.Application}",12,active?Accent:Sub).Space(0,4)).Space(0,0,10),0,1);
            var menu=Tool("e0ba","Дії",()=>{});
            menu.Click+=(_,_)=>Menu(menu,[("Перейменувати",()=>{
                if(Prompt(this,"Назва",p.Name) is not string title)return;
                p.Name=title;if(active)_edit.Name=title;Save();Refresh();}),
                ("Дублювати",()=>{var clone=p.Copy(true);clone.Name+=" 2";clone.Application="";Prefs.Profiles.Add(clone);Save();Refresh();}),
                ("Видалити",()=>{
                    if(active){Alert("Спочатку оберіть інший профіль");return;}
                    if(Confirm("Видалити профіль?")){Prefs.Profiles.Remove(p);Save();Refresh();}
                })]);
            row.Put(Row(Btn(active?"У студію":"Застосувати",()=>{
                if(active){ShowPage(1);return;}
                ActivateProfile(p);},outline:!active,primary:active),menu),0,2);
            list.Put(Box(row,active?Active:PanelBg,active?Accent:Line,6,12).Space(0,0,6,10));
        }
        g.Put(Scroll(list).Space(0,0,18),1);
        g.Put(Row(Icon("e299",18,Accent),Text("Активний профіль",18,White,true).Space(9)),0,1);
        var a=_lib.Active;
        void Sync()
        {
            _edit.Application=a.Application;_edit.Monitor=a.Monitor;_edit.Fps=a.Fps;_edit.Disabled=a.Disabled;
            Save();_desktop?.Apply();
        }
        var monitors=new MonitorService().GetMonitors();
        var map=monitors.Select((m,i)=>(name:$"{i+1}   ·   {m.PhysicalBounds.Width} × {m.PhysicalBounds.Height}",m.Id)).ToList();
        map.Insert(0,(T("Усі монітори"),""));
        var exe=new TextBox{Text=a.Application};
        var panel=Stack(Text(a.Name,17,White,true),Rule().Space(0,12,0,16),Text("Монітори",14,Sub),Select(map.FirstOrDefault(x=>x.Id==a.Monitor).name??map[0].name,map.Select(x=>x.name),
            s=>{a.Monitor=map.First(x=>x.name==s).Id;Sync();Refresh();}).Space(0,8,0,20),
            Text("Частота кадрів",14,Sub),Select(a.Fps+" FPS",new[]{"30 FPS","60 FPS","90 FPS","120 FPS","144 FPS","165 FPS","240 FPS"},
                s=>{a.Fps=int.Parse(s.Split(' ')[0]);Sync();Refresh();}).Space(0,8,0,20),
            Pair(Text("Без ефектів"),Toggle(a.Disabled,b=>{a.Disabled=b;Sync();})),
            Rule().Space(0,14,0,16),Text("Застосунок (.exe)",14,Sub),
            Pair(exe,Tool("e070","Застосувати",()=>{
                a.Application=System.IO.Path.GetFileNameWithoutExtension(exe.Text.Trim());Sync();Refresh();
            })).Space(0,8,0,12),
            Pair(Text("Автоперемикання"),Toggle(Prefs.AutoProfiles,b=>{Prefs.AutoProfiles=b;Sync();})),
            Pair(Text("Пауза на весь екран"),Toggle(Prefs.PauseFullscreen,b=>{Prefs.PauseFullscreen=b;Sync();})));
        g.Put(Scroll(panel.Space(0,0,7)),1,1);
        return g;
    }
    void SettingsDialog()
    {
        var panel=Stack();
        var d=Dialog(this,"Налаштування",panel);
        var opacity=new Slider{Minimum=.05,Maximum=1,Value=Prefs.Opacity};
        var label=Text(Prefs.Opacity.ToString("P0"));
        opacity.ValueChanged+=(_,_)=>{Prefs.Opacity=opacity.Value;label.Text=opacity.Value.ToString("P0");};
        panel.Put(Pair(Text("Загальна прозорість"),label));panel.Put(opacity.Space(0,6,0,12));
        panel.Put(Pair(Text("Мова"),Select(English?"English":"Українська",["Українська","English"],s=>{
            English=Prefs.English=s=="English";d.Close();Refresh();
        })));
        panel.Put(Rule().Space(0,14,0,14));
        panel.Put(Pair(Btn("Про програму",()=>{d.Close();About();},"e0fe"),Btn("Вихід",()=>{_closing=true;d.Close();Close();},"e143",true)));
        d.ShowDialog();Save();
    }
    void Stats()
    {
        var status=Text("",14,Accent);
        var list=Stack();
        var d=Dialog(this,"Діагностика",Stack(status,list));
        var t=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(500)};
        void Poll()
        {
            if(_desktop==null)return;
            status.Text=$"{_desktop.Fps} FPS   ·   {_desktop.Samples} "+T("точок")+"   ·   "+_desktop.Name;
            list.Children.Clear();
            if(_desktop.Scene!=null)foreach(var layer in _desktop.Scene.Items)
                list.Put(Pair(Text(layer.Layer.Name),Text(layer.Fault??$"{layer.DrawMs:0.00} ms")).Space(0,12));
        }
        Poll();t.Tick+=(_,_)=>Poll();t.Start();d.ShowDialog();t.Stop();
    }
}
