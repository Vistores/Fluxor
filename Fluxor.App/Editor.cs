using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Fluxor.Core;
using static Fluxor.App.Ui;
namespace Fluxor.App;
internal sealed partial class Shell
{
    internal Profile Draft=>_edit;
    Layer Current=>_edit.Layers[_index];
    Button? _back,_forward;
    TextBlock? _mark;
    void Snapshot()
    {
        if(_undo.Count>=80)
        {
            var keep=_undo.Take(60).Reverse().ToArray();_undo.Clear();
            foreach(var state in keep)_undo.Push(state);
        }
        _undo.Push(_edit.Copy());_redo.Clear();_dirty=true;
        if(_back!=null)_back.IsEnabled=true;
        if(_forward!=null)_forward.IsEnabled=false;
        if(_mark!=null){_mark.Text=T("Є зміни");_mark.Foreground=Hex("#F7BE6C");}
    }
    void History(bool redo)
    {
        if(_page!=1)return;
        var source=redo?_redo:_undo;
        if(!source.TryPop(out var state))return;
        (redo?_undo:_redo).Push(_edit);
        var settings=_lib.Active;
        state.Name=settings.Name;state.Application=settings.Application;state.Monitor=settings.Monitor;
        state.Fps=settings.Fps;state.Disabled=settings.Disabled;
        _edit=state;_dirty=true;_preview.Solo=null;
        Refresh();
    }
    double? _layerHeight;
    internal void InsertLayer(Layer layer)
    {
        Snapshot();
        _edit.Layers.Insert(0,layer);
        _preview.Solo=null;
        _index=0;
        ShowPage(1);
    }
    void QuickAdd(Button anchor)
    {
        var menu=new ContextMenu{PlacementTarget=anchor,Placement=System.Windows.Controls.Primitives.PlacementMode.Top,
            MaxHeight=Math.Min(470,ActualHeight*.6),Width=310,VerticalOffset=-4};
        var library=new MenuItem{Header=Row(Icon("e104",17,Accent),Text("Відкрити бібліотеку",14,Accent,true).Space(10))};
        library.Click+=(_,_)=>{_add=true;ShowPage(0);};
        menu.Items.Add(library);
        foreach(var effect in _lib.Effects.Values)
        {
            var row=GridOf([58,-1,22]);
            row.Put(new Image{Source=Thumb(effect),Height=31});
            row.Put(Text(effect.Info.Name).Space(12),0,1);
            row.Put(Icon("e140",15,Sub),0,2);
            var entry=new MenuItem{Header=row};
            entry.Click+=(_,_)=>InsertLayer(Layer.Create(effect.Info));
            menu.Items.Add(entry);
        }
        anchor.ContextMenu=menu;
        menu.Closed+=(_,_)=>anchor.ContextMenu=null;
        menu.IsOpen=true;
    }
    UIElement Editor()
    {
        _index=Math.Clamp(_index,0,Math.Max(0,_edit.Layers.Count-1));
        var all=GridOf([-1],[56,-1]);
        var back=Btn("Бібліотека",()=>ShowPage(0),"e04c");
        _back=Tool("e2a0","Скасувати зміну",()=>History(false));_back.IsEnabled=_undo.Count>0;
        _forward=Tool("e29f","Повернути зміну",()=>History(true));_forward.IsEnabled=_redo.Count>0;
        _mark=Text(_dirty?"Є зміни":"Застосовано",13,_dirty?Warm:Success);
        var title=Text(_edit.Layers.Count>0?Current.Name:"Студія",16,White,true);
        title.MaxWidth=185;title.ToolTip=title.Text;
        var apply=Btn("Застосувати",Apply,"e070",primary:true);
        apply.Height=36;apply.Padding=new(22,4,22,4);apply.ToolTip=T("Застосувати до профілю")+": "+_edit.Name;
        var bar=Pair(Row(back,Icon("e073",14,Sub),title.Space(13),_mark.Space(14)),
            Row(_back,_forward,Divider().Space(8,0,12),apply));
        all.Put(Box(bar.Space(8,0,16),PanelBg,Line,0));
        var grid=GridOf([-69,-31]);grid.ColumnDefinitions[1].MinWidth=344;grid.ColumnDefinitions[1].MaxWidth=480;
        double height=_layerHeight??Math.Clamp(_edit.Layers.Count*58+52,111,225);
        var left=GridOf([-1],[-1,7,height]);
        left.RowDefinitions[0].MinHeight=226;left.RowDefinitions[2].MinHeight=107;
        void Constrain()=>left.RowDefinitions[2].MaxHeight=Math.Max(107,left.ActualHeight-233);
        left.SizeChanged+=(_,_)=>Constrain();
        left.Put(Player().Space(16,3,16,2));
        var splitter=new GridSplitter{HorizontalAlignment=HorizontalAlignment.Stretch,VerticalAlignment=VerticalAlignment.Stretch,
            Background=Base,ResizeDirection=GridResizeDirection.Rows,ResizeBehavior=GridResizeBehavior.PreviousAndNext};
        splitter.DragCompleted+=(_,_)=>_layerHeight=left.RowDefinitions[2].ActualHeight;
        splitter.MouseDoubleClick+=(_,_)=>{_layerHeight=null;Refresh();};
        left.Put(splitter,1);
        left.Put(new Border{Background=Hex("#4D5356"),Width=42,Height=3,CornerRadius=new(2),IsHitTestVisible=false},1);
        var layerGrid=GridOf([-1],[46,-1]);
        var add=Btn("Додати шар",()=>{},"e140",true);
        add.Background=Active;add.BorderBrush=Line;
        add.Name="AddLayer";
        add.Height=33;add.VerticalAlignment=VerticalAlignment.Center;
        add.Click+=(_,_)=>QuickAdd(add);
        var visible=Text(_edit.Layers.Count.ToString(),13,Accent,true);
        layerGrid.Put(Pair(Row(Icon("e52d",16,Sub),Text("Шари",16,White,true).Space(9),visible.Space(9)),add).Space(16,0,12));
        var layers=Stack();
        for(int i=0;i<_edit.Layers.Count;i++)layers.Put(LayerRow(i));
        var layerScroll=Scroll(layers);
        layerScroll.Loaded+=(_,_)=>{if(_edit.Layers.Count>0)layerScroll.ScrollToVerticalOffset(Math.Max(0,(_index+1)*58-layerScroll.ViewportHeight));};
        layerGrid.Put(layerScroll,1);
        left.Put(Box(layerGrid,PanelBg,Line,0),2);
        grid.Put(left);grid.Put(Box(Inspector(),PanelBg,Line,0),0,1);
        all.Put(grid,1);return all;
    }
    Border LayerRow(int i)
    {
        var l=_edit.Layers[i];
        var g=GridOf([28,39,73,-1,38,38,38],[58]);
        var grip=g.Put(Icon("e0ee",18,Sub)); grip.Cursor=Cursors.SizeAll;
        grip.MouseLeftButtonDown+=(_,e)=>{e.Handled=true;DragDrop.DoDragDrop(grip,new DataObject("FluxorLayer",i),DragDropEffects.Move);};
        g.Put(Tool(l.Visible?"e0be":"e0bf","Видимість",()=>{Snapshot();l.Visible=!l.Visible;Refresh();}),0,1);
        var effect=_lib.Effects.GetValueOrDefault(l.Effect);
        if(effect!=null)g.Put(new Image{Source=Thumb(effect),Height=38},0,2);
        var name=Text(l.Name,14,l.Visible?White:Sub,true);name.ToolTip=l.Name;
        g.Put(Stack(name,Text(effect?.Info.Category??"Недоступний",12,Sub)).Space(12,8),0,3);
        g.Put(Tool("e348","Лише цей шар",()=>{_preview.Solo=_preview.Solo==l.Id?null:l.Id;Refresh();},_preview.Solo==l.Id),0,4);
        var more=Tool("e0ba","Дії",()=>{});
        more.Click+=(_,_)=>Menu(more,[("Дублювати",()=>Duplicate(i)),
            ("Перейменувати",()=>{if(Prompt(this,"Назва",l.Name) is string s){Snapshot();l.Name=s;Refresh();}}),
            ("Експорт .fluxorpack",()=>{
                var dlg=new Microsoft.Win32.SaveFileDialog{Filter="Fluxor|*.fluxorpack",FileName=l.Name,DefaultExt=".fluxorpack"};
                if(dlg.ShowDialog(this)!=true)return;
                try{_lib.Export(l,dlg.FileName);}catch(Exception ex){Alert(ex.Message);}
            }),
            ("Вище",()=>Move(i,i-1)),("Нижче",()=>Move(i,i+1)),
            ("Видалити",()=>{Snapshot();_edit.Layers.RemoveAt(i);_preview.Solo=null;Refresh();})]);
        g.Put(Tool("e0a2","Дублювати",()=>Duplicate(i)),0,5);
        g.Put(more,0,6);
        var wrap=Box(g.Space(7,0,8),_index==i?Active:Base,null,0);
        wrap.BorderThickness=new Thickness(3,0,0,0);wrap.BorderBrush=_index==i?Accent:System.Windows.Media.Brushes.Transparent;
        wrap.Focusable=true;wrap.Cursor=Cursors.Hand;wrap.AllowDrop=true;
        wrap.KeyDown+=(_,ev)=>{if(ev.Key==Key.Enter){_index=i;Refresh();ev.Handled=true;}};
        wrap.Drop+=(_,e)=>{if(e.Data.GetData("FluxorLayer") is int src){Move(src,i);e.Handled=true;}};
        wrap.MouseLeftButtonUp+=(_,e)=>{if(!e.Handled){_index=i;Refresh();}};
        return wrap;
    }
    internal void Duplicate(int i)
    {
        Snapshot();var l=_edit.Layers[i].Copy(true);l.Name+=" 2";
        _edit.Layers.Insert(i,l);_index=i;Refresh();
    }
    void Move(int src,int target)
    {
        if(target<0||target>=_edit.Layers.Count||src==target)return;
        Snapshot();var l=_edit.Layers[src];_edit.Layers.RemoveAt(src);_edit.Layers.Insert(target,l);_index=target;Refresh();
    }
    void SavePreset()
    {
        if(_edit.Layers.Count==0||!_lib.Effects.ContainsKey(Current.Effect))return;
        var l=Current;
        if(Prompt(this,"Назва пресета",l.Name+" 2") is not string title)return;
        if(!Prefs.Presets.TryGetValue(l.Effect,out var list))Prefs.Presets[l.Effect]=list=[];
        if(_lib.Effects[l.Effect].Info.Presets.Any(p=>p.Name==title)){Alert("Виберіть іншу назву");return;}
        if(list.Any(p=>p.Name==title)&&!Confirm("Замінити пресет?"))return;
        list.RemoveAll(p=>p.Name==title);
        list.Add(new(title,new(l.Parameters)));Snapshot();l.Preset=title;Save();Refresh();
    }
    readonly HashSet<string> _folded=[];
    UIElement Inspector()
    {
        if(_edit.Layers.Count==0)return Btn("Додати шар",()=>{_add=true;ShowPage(0);},"e140");
        var l=Current;
        if(!_lib.Effects.TryGetValue(l.Effect,out var e))return Text("Недоступний").Space(20);
        var info=e.Info;
        var g=GridOf([-1],[55,-1]);
        var heading=GridOf([62,-1]);
        heading.Put(Box(new Image{Source=Thumb(e),Height=28},Dark,Line,4).Space(0,11,10,11));heading.Put(Text(info.Name,19,White,true),0,1);
        heading.ToolTip=info.Name;
        var head=Pair(heading,Tool("e14b","Скинути",()=>{
            Snapshot();l.Parameters.Clear();l.Preset=info.Presets.FirstOrDefault()?.Name??info.Name;l.Opacity=1;Refresh();}));
        g.Put(head.Space(16,0,14));
        var panel=Stack();
        var options=info.Presets.Concat(Prefs.Presets.GetValueOrDefault(info.Id,[])).ToList();
        if(options.Count>0)
        {
            var preset=Select(l.Preset,options.Select(p=>p.Name),s=>{
                if(s==l.Preset && options.First(p=>p.Name==s).Values.SequenceEqual(l.Parameters))return;
                Snapshot();l.Parameters=new(options.First(p=>p.Name==s).Values);l.Preset=s;Refresh();},s=>PresetColor(info,options,s));
            preset.Name="PresetPicker";
            preset.Height=38;
            panel.Put(Text("Пресет",13,Sub,true).Space(0,0,0,5));
            var save=Tool("e23c","Зберегти пресет",SavePreset);
            save.BorderBrush=Line;save.Height=38;save.Width=38;
            panel.Put(Pair(preset,save.Space(6)).Space(0,0,0,12));
        }
        panel.Put(Numeric(Property.Number("opacity","Прозорість шару","",100,0,100,1,"%"),l.Opacity*100,
            n=>{l.Opacity=n/100;UpdateScene();}));
        foreach(var group in info.Properties.GroupBy(p=>p.Group))
        {
            string key=info.Id+":"+group.Key;
            bool open=!_folded.Contains(key);
            var section=Btn(group.Key,()=>{
                if(!_folded.Add(key))_folded.Remove(key);
                Refresh();
            },open?"e071":"e073");
            section.Content=Pair(Row(new Border{Width=3,Height=14,Background=open?Streak:Line,CornerRadius=new(1)},Text(group.Key,15,White,true).Space(8)),Icon(open?"e074":"e071",15,Sub));
            section.HorizontalContentAlignment=HorizontalAlignment.Stretch;section.Padding=new(1,7,3,7);
            panel.Put(Rule().Space(0,10,0,4));panel.Put(section);
            if(!open)continue;
            foreach(var p in group)
            {
                if(p.Requires!=null && (l.Parameters.GetValueOrDefault(p.Requires)??info.Properties.FirstOrDefault(prop=>prop.Key==p.Requires)?.Default)!="true")continue;
                var field=ControlFor(info,l,p);
                field.MouseRightButtonUp+=(_,ev)=>{ev.Handled=true;Menu(field,[("Скинути",()=>{Snapshot();l.Parameters.Remove(p.Key);Refresh();})]);};
                panel.Put(field.Space(0,4,0,4));
            }
        }
        var scroller=Scroll(panel.Space(16,0,14,16));
        scroller.Loaded+=(_,_)=>scroller.ScrollToVerticalOffset(_offsets.GetValueOrDefault(l.Id));
        scroller.ScrollChanged+=(_,ev)=>{if(ev.VerticalChange!=0)_offsets[l.Id]=ev.VerticalOffset;};
        g.Put(scroller,1);return g;
    }
    readonly Dictionary<Guid,double> _offsets=[];
}
