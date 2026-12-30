using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Fluxor.Core;
using static Fluxor.App.Ui;
namespace Fluxor.App;

internal partial class Shell
{
    string _sort="Усі";
    bool _add;
    TextBox? _findBox;
    Action? _syncCatalog;
    void AddChosenLayer()=>InsertLayer(Choice().Layers[0]);
    double _catalogOffset;
    UIElement Catalog()
    {
        var g=GridOf([-54,-46],[-1,44]);
        var left=GridOf([-1],[54,44,52,-1]).Space(18,9,18,8);
        var count=Text("",13,Accent,true);
        var heading=Row(Text(_add?"Додати шар":"Мої ефекти",23,White,true),
            Box(count,Active,null,5,4).Space(10,3));
        left.Put(Pair(heading,
            Row(Tool("e29b","Доповнення",PluginDialog),Btn("Імпорт",()=>Import(null),"e19d",true).Space(7))));
        var search=new TextBox{Text=_search,BorderThickness=new(0),Background=Brushes.Transparent};
        _findBox=search;
        var find=GridOf([0,-1,0,0]);
        find.Put(Icon("e154",17,Sub).Space(12));
        var hint=Text("Знайти ефект",14,Sub);hint.IsHitTestVisible=false;
        find.Put(search,0,1);find.Put(hint.Space(8),0,1);
        var clearSearch=Tool("e1b1","Очистити пошук",()=>{search.Clear();search.Focus();});
        find.Put(clearSearch,0,2);
        var filter=Tool("e299","Фільтри",()=>{},_sort!="Усі");
        filter.Click+=(_,_)=>Menu(filter,new[]{"Усі","Вбудовані","Доповнення","Нещодавні"}.Select(key=>(key,(Action)(()=>{_sort=key;Refresh();}))),_sort);
        find.Put(filter,0,3);
        left.Put(Box(find,PanelBg,Line).Space(0,4,0,2),1);
        var tabs=Row();
        foreach(var c in new[]{"Усі","Шлейфи","Частинки","Кліки","Орбіти"})
        {
            var b=Btn(c,()=>{if(_category!=c){_category=c;_catalogOffset=0;Refresh();}});
            b.Padding=new Thickness(8,3,8,3);b.FontWeight=_category==c?FontWeights.SemiBold:FontWeights.Normal;b.Background=_category==c?Active:Brushes.Transparent;b.Foreground=_category==c?Accent:Sub;
            tabs.Put(b);
        }
        left.Put(Pair(tabs,Tool("e0f5","Обране",()=>{_hearts=!_hearts;Refresh();},_hearts)),2);
        var cards=GridOf([-1,-1,-1]);
        var tiles=new List<(string Id,Border Card,Border Caption)>();
        void Highlight()
        {
            foreach(var tile in tiles)
            {
                bool on=tile.Id==_id;
                tile.Card.BorderBrush=on?Accent:tile.Card.IsMouseOver?Primary:Line;
                tile.Caption.Background=on?Active:PanelBg;
            }
        }
        void Fill()
        {
            cards.Children.Clear();cards.RowDefinitions.Clear();
            tiles.Clear();_hover=null;_hoverScene=null;
            clearSearch.Visibility=search.Text==""?Visibility.Collapsed:Visibility.Visible;
            hint.Visibility=search.Text==""?Visibility.Visible:Visibility.Hidden;
            var order=new[]{"silk","frost","brush","basic","firefly","ripple","glow"};
            int Rank(string id)
            {
                int i=_sort=="Нещодавні"?Prefs.Recent.IndexOf(id):Array.IndexOf(order,id);
                return i<0?1000:i;
            }
            int i=0;
            foreach(var e in _lib.Effects.Values.OrderBy(e=>Rank(e.Info.Id)))
            {
                var d=e.Info;string id=d.Id;
                if((_hearts&&!Prefs.Favorites.Contains(id))||(_category!="Усі"&&_category!=d.Category)
                   || !($"{d.Name} {d.Author} {T(d.Category)}").Contains(_search,StringComparison.CurrentCultureIgnoreCase)
                   ||(_sort=="Нещодавні"&&!Prefs.Recent.Contains(id))
                   ||(_sort=="Доповнення"&&!_lib.Providers.ContainsKey(id))||(_sort=="Вбудовані"&&_lib.Providers.ContainsKey(id)))continue;
                if(i%3==0)cards.RowDefinitions.Add(new(){Height=GridLength.Auto});
                var content=GridOf([-1],[0,38]);
                var img=new Image{Source=Thumb(e),Stretch=Stretch.Uniform,IsHitTestVisible=false};
                content.Put(img);
                if(!_lib.Active.Disabled && _lib.Active.Layers.Any(l=>l.Visible && l.Effect==id))
                {
                    var used=Box(Icon("e225",15,Success),PanelBg,null,4,3);
                    used.HorizontalAlignment=HorizontalAlignment.Left;
                    used.VerticalAlignment=VerticalAlignment.Top;
                    used.ToolTip=T("В активному профілі")+": "+_lib.Active.Name;
                    content.Put(used.Space(4,4));
                }
                var fav=Tool("e0f5","Обране",()=>{
                    if(!Prefs.Favorites.Add(id))Prefs.Favorites.Remove(id);
                    Save();Fill();_syncCatalog?.Invoke();
                },Prefs.Favorites.Contains(id));
                var caption=Box(Pair(Text(d.Name,14,White,true).Space(9),fav),PanelBg,null,4);
                content.Put(caption,1);
                var card=Box(content,Dark,Line,7,2).Space(3,3,4,5);
                tiles.Add((id,card,caption));
                card.ToolTip=d.Author+"  ·  "+T(d.Category);
                card.Focusable=true;
                card.PreviewKeyDown+=(_,args)=>{
                    if(args.OriginalSource!=card)return;
                    if(args.Key==System.Windows.Input.Key.Enter){args.Handled=true;OpenEffect(id);return;}
                    int delta=args.Key switch{
                        System.Windows.Input.Key.Right=>1,System.Windows.Input.Key.Left=>-1,
                        System.Windows.Input.Key.Down=>3,System.Windows.Input.Key.Up=>-3,_=>0};
                    if(delta==0)return;
                    args.Handled=true;
                    int next=tiles.FindIndex(t=>t.Card==card)+delta;
                    if(next<0||next>=tiles.Count)return;
                    var item=tiles[next];
                    item.Card.Focus();item.Card.BringIntoView();OpenEffect(item.Id);
                };
                card.GotKeyboardFocus+=(_,_)=>card.BorderBrush=Accent;
                card.LostKeyboardFocus+=(_,_)=>card.BorderBrush=_id==id?Accent:Line;
                card.Cursor=System.Windows.Input.Cursors.Hand;
                card.MouseLeftButtonUp+=(_,args)=>{if(!args.Handled){card.Focus();OpenEffect(id);}};
                card.MouseEnter+=(_,_)=>{_hover=img;_hoverScene=new Scene([Layer.Create(d)],_lib.Effects,_lib.Resolve);card.BorderBrush=Accent;UpdateTimer();};
                card.MouseLeave+=(_,_)=>{if(_hover==img){_hover=null;_hoverScene=null;UpdateTimer();}img.Source=Thumb(e);card.BorderBrush=id==_id?Accent:Line;};
                cards.Put(card,i/3,i%3);
                i++;
            }
            count.Text=i.ToString();
            Highlight();
            if(i==0)
            {
                var clear=Btn("Скинути фільтри",()=>{_search="";_category=_sort="Усі";_hearts=false;Refresh();},outline:true);
                cards.Put(clear.Space(4,20));Grid.SetColumnSpan(clear,3);
            }
        }
        search.TextChanged+=(_,_)=>{_search=search.Text;Fill();};
        search.KeyDown+=(_,ev)=>{
            if(ev.Key==System.Windows.Input.Key.Escape && search.Text.Length>0){search.Clear();ev.Handled=true;}
            if(ev.Key is System.Windows.Input.Key.Down or System.Windows.Input.Key.Enter && tiles.Count>0)
            {
                ev.Handled=true;
                var first=tiles[0];first.Card.Focus();first.Card.BringIntoView();OpenEffect(first.Id);
            }
        };
        Fill();
        var catalog=Scroll(cards);
        catalog.Loaded+=(_,_)=>catalog.ScrollToVerticalOffset(_catalogOffset);
        catalog.ScrollChanged+=(_,ev)=>{if(ev.VerticalChange!=0)_catalogOffset=ev.VerticalOffset;};
        left.Put(catalog,3);
        g.Put(left);
        var right=GridOf([-1],[0,-1,0,0]).Space(20,18,20,20);
        var title=Text("",26,White,true);
        var byline=Text("",13,Sub);
        var badge=Text("",12,Accent,true);
        var star=Tool("e0f5","Обране",()=>{
            if(!Prefs.Favorites.Add(_id))Prefs.Favorites.Remove(_id);
            Save();Fill();_syncCatalog?.Invoke();
        });
        var meta=GridOf([0,-1]);
        meta.Put(Box(badge,Active,null,4,4));meta.Put(byline.Space(9),0,1);
        right.Put(Pair(Stack(title,meta.Space(0,5,0,8)),star));
        right.Put(Player(),1);
        var line=GridOf([82,-1]);
        line.Put(Text("Пресет",14,Sub,true));
        var field=Box(null);
        line.Put(field,0,1);
        right.Put(line.Space(0,10,0,16),2);
        _syncCatalog=()=>{
            Highlight();
            var info=Selected.Info;
            title.Text=info.Name;
            badge.Text=T(info.Category);
            byline.Text=info.Author+"   /   "+T(_lib.Providers.ContainsKey(info.Id)?"Плагін":"Вбудований");
            bool favorite=Prefs.Favorites.Contains(_id);
            star.Background=favorite?Active:Brushes.Transparent;
            star.Content=Icon("e0f5",18,favorite?Accent:White);
            var choices=Presets();
            line.Visibility=choices.Count>0?Visibility.Visible:Visibility.Collapsed;
            if(choices.Count>0)
            {
                _preset=Math.Clamp(_preset,0,choices.Count-1);
                var pick=Select(choices[_preset].Name,choices.Select(c=>c.Name),s=>{
                    _preset=choices.FindIndex(c=>c.Name==s);
                    _syncCatalog?.Invoke();
                },s=>PresetColor(info,choices,s));
                pick.Name="LibraryPreset";
                pick.Height=39;
                field.Child=pick;
            }
            else field.Child=null;
            SyncPlayback();
            UpdateScene();
        };
        _syncCatalog();
        var buttons=GridOf(_add?[-1,10,-1]:[-1,10,-1,10,44],[42]);
        buttons.Put(Btn(_add?"Скасувати":"У студію",()=>{if(_add)ShowPage(1);else EditSelected();},_add?"e04c":"e299",true));
        buttons.Put(Btn(_add?"Додати шар":"Застосувати",Apply,_add?"e140":"e070",primary:true),0,2);
        if(!_add)
        {
            var add=Tool("e140","Додати шар у Студію",AddChosenLayer);
            add.BorderBrush=Line;add.Width=44;
            buttons.Put(add,0,4);
        }
        right.Put(buttons,3);
        var detail=Box(right,PanelBg,Line,0);
        g.Put(detail,0,1);Grid.SetRowSpan(detail,2);
        var status=Pair(Row(Icon("e225",16,Success),Text("В активному профілі",13,Sub).Space(8),
            _lib.Errors.Count==0?Text(""):Tool("e192","Помилки",PluginDialog)),
            Btn("© 2026 Dokzya_dev",About,"e0fe"));
        g.Put(Box(status.Space(20,0,10),null,Line,0),1);
        return g;
    }
    ImageSource Thumb(IEffect effect)
    {
        if(!_thumbs.TryGetValue(effect.Info.Id,out var src))
            _thumbs[effect.Info.Id]=src=Preview.Thumb(new Scene([Layer.Create(effect.Info)],_lib.Effects,_lib.Resolve));
        return src;
    }
}
