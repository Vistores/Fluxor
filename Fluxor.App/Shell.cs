using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;
using Fluxor.Core;
using Fluxor.Rendering;
using static Fluxor.App.Ui;
using Forms=System.Windows.Forms;

namespace Fluxor.App;

internal sealed partial class Shell : Window
{
    readonly Library _lib;
    Preferences Prefs=>_lib.Settings;
    readonly Grid _layout=GridOf([-1],[64,-1]);
    readonly Border _body=Box(null);
    readonly Preview _preview=new();
    readonly DispatcherTimer _timer=new(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(1000d/48)};
    Desktop? _desktop;
    readonly System.Drawing.Icon _trayIcon=TrayIcon();
    Forms.NotifyIcon? _tray;
    readonly Dictionary<string,ImageSource> _thumbs=[];
    readonly Stack<Profile> _undo=[],_redo=[];
    Profile _edit,_before;
    string _id,_category="Усі",_search="";
    int _page,_index,_preset;
    bool _hearts,_dirty,_full,_closing,_seeking;
    double _prevTick,_hoverTick;
    Slider? _seek;
    Button? _play,_record;
    Image? _hover;
    Scene? _hoverScene;
    RenderTargetBitmap? _hoverBitmap;
    readonly bool _qa;
    public Shell(Library library,bool qa=false)
    {
        _lib=library;_qa=qa;
        English=Prefs.English;
        _before=library.Active.Copy();_edit=_before.Copy();
        var first=_edit.Layers.FirstOrDefault(l=>library.Effects.ContainsKey(l.Effect));
        _id=first?.Effect??library.Effects.Keys.First();
        _preset=Math.Max(0,Presets().FindIndex(p=>p.Name==first?.Preset));
        var area=SystemParameters.WorkArea;
        Width=Math.Min(area.Width,1360);Height=Math.Min(area.Height,860);
        MinWidth=Math.Min(910,area.Width);MinHeight=Math.Min(560,area.Height);
        base.Icon=Mark(64);Title="Fluxor 0.3.0";FontFamily=new("Segoe UI");FontSize=14;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;Background=Base;
        TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
        UseLayoutRounding=true;
        WindowChrome.SetWindowChrome(this,new WindowChrome {CaptionHeight=0,ResizeBorderThickness=new(6),
            CornerRadius=new(0),GlassFrameThickness=new(0),UseAeroCaptionButtons=false});
        Content=_layout;_layout.Put(_body,1);
        _preview.Changed=SyncPlayback;
        _preview.MouseEnter+=(_,_)=>UpdateTimer();
        _preview.MouseLeave+=(_,_)=>UpdateTimer();
        Activated+=(_,_)=>UpdateTimer();
        Deactivated+=(_,_)=>UpdateTimer();
        _timer.Tick+=Tick;
        AllowDrop=true;
        Drop+=(_,e)=>{if(e.Data.GetData(DataFormats.FileDrop) is string[] files)foreach(var f in files)Import(f);};
        PreviewKeyDown+=KeyPressed;
        Loaded+=(_,_)=>{
            if(!_qa)
            {
                _desktop=new(Prefs,_lib.Create);
                _tray=new(){Text=Title,Icon=_trayIcon,Visible=true};
                var menu=new Forms.ContextMenuStrip();
                menu.Items.Add("Fluxor",null,(_,_)=>RestoreWindow());
                menu.Items.Add(T("Пауза"),null,(_,_)=>Pause());
                menu.Items.Add(T("Вихід"),null,(_,_)=>{_closing=true;Close();});
                _tray.ContextMenuStrip=menu;
                _tray.DoubleClick+=(_,_)=>RestoreWindow();
                UpdateTimer();
            }
        };
        Closing+=(_,e)=>{if(!_qa&&!_closing){e.Cancel=true;Hide();}};
        Closed+=(_,_)=>{_timer.Stop();_desktop?.Dispose();_tray?.Dispose();_trayIcon.Dispose();};
        IsVisibleChanged+=(_,_)=>UpdateTimer();
        StateChanged+=(_,_)=>UpdateTimer();
        ShowPage(0);
    }
    void UpdateTimer()
    {
        if(_qa)return;
        bool visible=IsVisible && WindowState!=WindowState.Minimized && _page!=2;
        if(_desktop!=null)_desktop.PreviewActive=visible && _preview.IsMouseOver;
        bool interactive=IsActive || _preview.Live || _hover!=null;
        var interval=TimeSpan.FromMilliseconds(1000d/(interactive?48:10));
        if(_timer.Interval!=interval)_timer.Interval=interval;
        if(!_timer.IsEnabled)_prevTick=Motion.Clock;
        _timer.IsEnabled=visible && (_preview.Playing || _preview.Live || _hover!=null);
    }
    public void RestoreWindow(){Show();WindowState=WindowState.Normal;Activate();}
    void ToggleMax()=>WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;
    void Tick(object? sender,EventArgs args)
    {
        double now=Motion.Clock;
        _preview.Advance(Math.Min(.16,now-_prevTick));_prevTick=now;
        SyncTime();
        if(_hover!=null&&_hoverScene!=null && now-_hoverTick>.065)
        {
            _hoverTick=now;
            _hoverBitmap??=new(320,174,96,96,PixelFormats.Pbgra32);
            _hover.Source=Preview.Thumb(_hoverScene,now,_hoverBitmap);
        }
    }
    void KeyPressed(object sender,KeyEventArgs e)
    {
        if(e.Key==Key.Escape && _full){_full=false;Refresh();return;}
        if(e.Key==Key.Escape && _add && !(_findBox?.IsKeyboardFocused==true && _search.Length>0)){ShowPage(1);e.Handled=true;return;}
        if(Keyboard.Modifiers==ModifierKeys.Control && e.Key is Key.D1 or Key.D2 or Key.D3)
        {ShowPage((int)e.Key-(int)Key.D1);e.Handled=true;return;}
        if(Keyboard.Modifiers==ModifierKeys.Control && e.Key==Key.F)
        {
            if(_page!=0)ShowPage(0);
            _findBox?.Focus();_findBox?.SelectAll();e.Handled=true;return;
        }
        if(Keyboard.FocusedElement is TextBox)return;
        if(Keyboard.Modifiers==ModifierKeys.Control)
        {
            if(e.Key==Key.Z)History(false);
            if(e.Key==Key.Y)History(true);
            if(e.Key==Key.S)Apply();
        }
        else if(e.Key==Key.Space && _page!=2 && Keyboard.FocusedElement is not Button){Play();e.Handled=true;}
    }
    internal void ShowPage(int index)
    {
        _page=index;_full=false;
        if(index!=0)_add=false;
        if(index==0)_preview.Compare=false;
        _preview.Solo=null;
        Refresh();
    }
    void Refresh()
    {
        _hover=null;_hoverScene=null;
        _syncCatalog=null;_findBox=null;_seek=null;_play=null;_record=null;
        if(_desktop!=null)_desktop.PreviewActive=false;
        if(_preview.Parent is Border host)host.Child=null;
        if(_layout.Children.Count>1)_layout.Children.RemoveAt(1);
        _layout.RowDefinitions[0].Height=new GridLength(_full?0:64);
        if(!_full)_layout.Put(Header());
        _body.Child=_full?Player():_page switch {0=>Catalog(),1=>Editor(),_=>Profiles()};
        if(_syncCatalog==null)UpdateScene();
        UpdateTimer();
    }
    Profile Choice()
    {
        var p=_lib.Active.Copy();p.Layers=[Layer.Create(Selected.Info)];
        var preset=Presets().ElementAtOrDefault(_preset);
        if(preset!=null){p.Layers[0].Parameters=new(preset.Values);p.Layers[0].Preset=preset.Name;}
        return p;
    }
    IEffect Selected=>_lib.Effects[_id];
    static string? PresetColor(Definition info,List<Preset> presets,string name)
    {
        var property=info.Properties.FirstOrDefault(p=>p.Type is Field.Color or Field.Gradient);
        if(property==null)return null;
        return presets.FirstOrDefault(p=>p.Name==name)?.Values.GetValueOrDefault(property.Key)??property.Default;
    }
    List<Preset> Presets()=>[..Selected.Info.Presets,..Prefs.Presets.GetValueOrDefault(_id,[])];
    Profile? _originalSource;
    void UpdateScene()
    {
        if(_page==2)return;
        _preview.Draft=_lib.Create(_page==0?Choice():_edit);
        if(!ReferenceEquals(_originalSource,_before))
        {
            _preview.Original=_lib.Create(_before);
            _originalSource=_before;
        }
        _preview.InvalidateVisual();
    }
    internal void OpenEffect(string id)
    {
        if(_preview.Recording)_preview.Record();
        _id=id;_preset=0;
        _preview.Time=Math.Min(1.47,_preview.Duration);
        _preview.Playing=true;
        if(_syncCatalog!=null){_syncCatalog();return;}
        Refresh();
    }
    internal void EditSelected()
    {
        if(_dirty&&!Confirm("Замінити чернетку?"))return;
        _edit=Choice();_before=_lib.Active.Copy();_index=0;_dirty=true;
        _undo.Clear();_redo.Clear();ShowPage(1);
    }
    internal void Apply()
    {
        if(_page==2)return;
        if(_page==0 && _add){AddChosenLayer();return;}
        if(_page==0 && _dirty&&!Confirm("Замінити чернетку?"))return;
        if(_page==0 && _lib.Active.Layers.Count>1 && !Confirm("Замінити всі шари профілю одним ефектом?"))return;
        var chosen=_page==0?Choice():_edit.Copy();
        if(chosen.Layers.Any(l=>!_lib.Effects.ContainsKey(l.Effect)) && !Confirm("Є недоступні шари. Продовжити?"))return;
        Prefs.Profiles[Prefs.Profiles.IndexOf(_lib.Active)]=chosen;
        foreach(var layer in chosen.Layers)
        {
            Prefs.Recent.Remove(layer.Effect);Prefs.Recent.Insert(0,layer.Effect);
        }
        Save();
        _desktop?.Apply();_before=chosen.Copy();_edit=chosen.Copy();_dirty=false;
        _undo.Clear();_redo.Clear();_preview.Solo=null;
        Refresh();
    }
    void Save()
    {
        try{_lib.Save();}catch(Exception ex){Alert(ex.Message);}
    }
    bool Confirm(string message)=>MessageBox.Show(this,T(message),Title,MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes;
    void Alert(string message)=>MessageBox.Show(this,T(message),Title,MessageBoxButton.OK,MessageBoxImage.Information);
    void Pause()
    {
        if(_desktop==null)return;
        _desktop.Paused=!_desktop.Paused;Refresh();
    }
    void Play(){_preview.Playing=!_preview.Playing;SyncPlayback();}
    void SyncTime()
    {
        if(_seek==null || _seek.IsMouseCaptureWithin)return;
        double fraction=_preview.Time/_preview.Duration;
        if(_seek.Value==fraction)return;
        _seeking=true;_seek.Value=fraction;_seeking=false;
    }
    void SyncPlayback()
    {
        UpdateTimer();
        SyncTime();
        if(_play!=null)_play.Content=Icon(_preview.Playing?"e131":"e13f");
        if(_record!=null)_record.Content=Icon(_preview.Recording?"e16a":"e07a",17,Hex("#FF6168"));
        _preview.InvalidateVisual();
    }
    Grid Player()
    {
        var p=GridOf([-1],[0,-1,46]);
        var actions=Row();
        if(_page==1)
        {
            var compare=Btn("A/B",()=>{_preview.Compare=!_preview.Compare;Refresh();},"e09c");
            compare.Background=_preview.Compare?Active:Brushes.Transparent;
            compare.ToolTip=T("Порівняти");actions.Put(compare);
        }
        var bg=Tool("e0a1","Тло",()=>{});
        bg.Click+=(_,_)=>Menu(bg,[("Темне",()=>BackgroundChoice(0)),("Світле",()=>BackgroundChoice(1)),
            ("Сіре",()=>BackgroundChoice(2)),("Зображення",PickBackground)]);
        actions.Put(bg);
        actions.Put(Tool(_full?"e11d":"e219","На весь екран",()=>{_full=!_full;Refresh();}));
        p.Put(Pair(Row(Icon("e120",16,Accent),Text("Перегляд",15,White,true).Space(8)),actions).Space(6,3,4,4));
        p.Put(Box(_preview,Dark,Line,5).Space(0,0,0,1),1);
        _play=Tool("e131","Пуск / пауза",Play);
        _record=Tool("e07a","Записати рух",()=>{_preview.Record();Refresh();});
        string[] modes=["Хвиля","Вісімка","Зигзаг","Коло","Запис"];
        var choose=Select(modes[_preview.Mode],modes.Take(_preview.HasRecording?5:4),s=>{
            _preview.Mode=Array.IndexOf(modes,s);_preview.Time=0;_preview.Playing=true;Refresh();});
        choose.BorderBrush=Brushes.Transparent;
        var tools=GridOf([0,-1,0]);
        var left=Row(_play,Tool("e14c","Спочатку",()=>{_preview.Time=0;_preview.Playing=true;SyncPlayback();}));
        left.Put(choose);
        tools.Put(left);
        _seek=new Slider{Minimum=0,Maximum=1,Value=_preview.Time/_preview.Duration};
        _seek.ValueChanged+=(_,_)=>{if(!_seeking)_preview.Seek(_seek.Value*_preview.Duration);};
        tools.Put(_seek.Space(9,0,9));
        Grid.SetColumn(_seek,1);
        var speed=Select(_preview.Rate.ToString(System.Globalization.CultureInfo.InvariantCulture)+"×",["0.25×","0.5×","1×","2×"],s=>{
            _preview.Rate=double.Parse(s[..^1],System.Globalization.CultureInfo.InvariantCulture);Refresh();});
        speed.BorderBrush=Brushes.Transparent;
        var right=Row(speed);
        if(_page==1)
        {
            right.Put(Tool("e162","Назад на кадр",()=>_preview.Seek(_preview.Time-1d/60)));
            right.Put(Tool("e163","На кадр",()=>_preview.Seek(_preview.Time+1d/60)));
            right.Put(_record);
        }
        tools.Put(right,0,2);p.Put(tools,2);
        SyncPlayback();return p;
    }
    void BackgroundChoice(int i){_preview.BackgroundIndex=i;_preview.InvalidateVisual();}
    async void PickBackground()
    {
        if(ImageFile() is not string path)return;
        try{_preview.Backdrop=_lib.Resolve(await _lib.AddImage(path));BackgroundChoice(3);}catch(Exception e){Alert(e.Message);}
    }
    string? ImageFile()
    {
        var dlg=new Microsoft.Win32.OpenFileDialog{Filter="Image|*.png;*.jpg;*.jpeg;*.bmp;*.webp"};
        return dlg.ShowDialog(this)==true?dlg.FileName:null;
    }
}
