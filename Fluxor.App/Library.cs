using System.IO;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Fluxor.Core;
using Fluxor.Effects;

namespace Fluxor.App;

internal sealed partial class Library
{
    readonly string _root;
    string SettingsFile=>Path.Combine(_root,"settings.json");
    public Preferences Settings {get;private set;}=new();
    public Dictionary<string,IEffect> Effects {get;}=[];
    public Dictionary<string,string> Providers {get;}=[];
    public List<string> Errors {get;}=[];
    readonly Dictionary<string,ImageSource> _images=[];
    public Library(string root)
    {
        _root=root;
        Directory.CreateDirectory(root);
        if(File.Exists(SettingsFile))try
        {
            var s=JsonSerializer.Deserialize<Preferences>(File.ReadAllText(SettingsFile))!;
            if(s==null || s.Profiles==null || s.Plugins==null || s.Favorites==null || s.Presets==null ||
               s.Recent==null || s.Profiles.Any(p=>p?.Layers==null || p.Application==null || p.Layers.Any(l=>l?.Parameters==null || string.IsNullOrEmpty(l.Effect))))
                throw new JsonException();
            Settings=s;
            s.Opacity=Math.Clamp(s.Opacity,0,1);
        }
        catch(Exception ex)
        {
            File.Copy(SettingsFile,SettingsFile+".invalid-"+DateTime.UtcNow.Ticks);
            Errors.Add(ex.Message);
        }
        foreach(var factory in Stock.All())Effects.Add(factory.Info.Id,factory);
        foreach(var pair in Settings.Plugins.Where(e=>e.Value!="off").OrderBy(e=>IsPack(e.Key)))
            if(!Disabled(pair.Key)&&Path.GetFileName(pair.Key)==pair.Key)Load(Path.Combine(root,"Plugins",pair.Key),pair.Value);
        if(Settings.Profiles.Count==0)SeedProfiles();
        if(!Settings.Profiles.Any(p=>p.Id==Settings.Active))Settings.Active=Settings.Profiles.First().Id;
    }
    void SeedProfiles()
    {
        Layer Use(string key,string name,double alpha,params (string Key,string Value)[] edits)
        {
            var layer=Layer.Create(Effects[key].Info);
            layer.Name=name;layer.Opacity=alpha;
            foreach(var pair in edits)layer.Parameters[pair.Key]=pair.Value;
            return layer;
        }
        Settings.Profiles.Add(new Profile{Layers=[Layer.Create(Effects["silk"].Info)]});
        Settings.Profiles.Add(new Profile{Name="Polar Night",Layers=[
            Use("frost","Glacier",.92),Use("glow","Ice light",.6,("color","#82BFFF"),("size","28"))]});
        Settings.Profiles.Add(new Profile{Name="Ember",Layers=[
            Use("firefly","Sparks",.9,("color","#FFCB6C")),Use("brush","Copper",.9,("size","20")),
            Use("ripple","Amber",.8,("color","#FFB74E"),("size","51"))]});
        Settings.Profiles.Add(new Profile{Name="Presentation",Layers=[
            Use("ripple","Click",1,("size","59")),Use("basic","Trace",.86,("size","6"),("life","0.45")),
            Use("glow","Focus",.69,("size","32"))
        ],Fps=60});
        Settings.Profiles.Add(new Profile{Name="Eco",Layers=[
            Use("basic","Clean",.9,("glow","false"),("size","5"),("life","0.3"))
        ],Fps=30});
    }
    public Profile Active=>Settings.Profiles.First(p=>p.Id==Settings.Active);
    public Scene Create(Profile profile)=>new(profile.Layers,Effects,Resolve);
    public void Save()
    {
        File.WriteAllText(SettingsFile+".tmp",JsonSerializer.Serialize(Settings,new JsonSerializerOptions{WriteIndented=true}));
        File.Move(SettingsFile+".tmp",SettingsFile,true);
    }
    public static string Inspect(byte[] data)
    {
        using var pe=new PEReader(new MemoryStream(data));
        var meta=pe.GetMetadataReader();
        var reference=meta.AssemblyReferences.Select(meta.GetAssemblyReference)
            .FirstOrDefault(r=>meta.GetString(r.Name)=="Fluxor.Core");
        if(reference.Name.IsNil || reference.Version.Major!=0 || reference.Version.Minor!=3)
            throw new InvalidDataException("Потрібна DLL для Fluxor API 0.3");
        return Convert.ToHexString(SHA256.HashData(data));
    }
    static bool IsPack(string path)=>path.EndsWith(".fluxorpack",StringComparison.OrdinalIgnoreCase);
    public bool Disabled(string name)=>Settings.DisabledPlugins.Contains(name);
    public void TogglePlugin(string name)
    {
        if(!Settings.DisabledPlugins.Add(name))Settings.DisabledPlugins.Remove(name);
        Save();
    }
    public bool Install(string path,Func<string,bool> confirm)
    {
        if(!IsPack(path)&&!path.EndsWith(".dll",StringComparison.OrdinalIgnoreCase) || new FileInfo(path).Length>67108864)
            throw new InvalidDataException("DLL · 64 MB");
        byte[] bytes=File.ReadAllBytes(path);
        string name=Path.GetFileName(path),hash=IsPack(path)?Convert.ToHexString(SHA256.HashData(bytes)):Inspect(bytes);
        if(!IsPack(path)&&!confirm(name+"\nSHA-256: "+hash))return false;
        bool update=Providers.ContainsValue(name);
        if(IsPack(path))RegisterPack(bytes,name,update);
        else if(!update)Register(bytes,name);
        else Validate(bytes,name);
        string folder=Path.Combine(_root,"Plugins");
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Combine(folder,name),bytes);
        Settings.DisabledPlugins.Remove(name);
        Settings.Plugins[name]=hash;
        Save();
        return !update;
    }
    void Load(string path,string hash)
    {
        try
        {
            byte[] data=File.ReadAllBytes(path);
            if(IsPack(path))
            {
                if(Convert.ToHexString(SHA256.HashData(data))!=hash)throw new InvalidDataException("Changed pack");
                RegisterPack(data,Path.GetFileName(path),false);return;
            }
            if(Inspect(data)!=hash)throw new InvalidDataException("DLL змінилася після імпорту");
            Register(data,Path.GetFileName(path));
        }
        catch(Exception ex){Errors.Add(Path.GetFileName(path)+": "+ex.Message);}
    }
    void Register(byte[] bytes,string file)
    {
        foreach(var (id,e) in Validate(bytes,file)){Effects.Add(id,e); Providers[id]=file;}
    }
    Dictionary<string,IEffect> Validate(byte[] bytes,string file)
    {
        var pending=new Dictionary<string,IEffect>();
        foreach(var type in Assembly.Load(bytes).GetTypes().Where(t=>typeof(IFluxorPlugin).IsAssignableFrom(t)&&!t.IsAbstract))
        {
            var plugin=(IFluxorPlugin)Activator.CreateInstance(type)!;
            if(plugin.ApiVersion!=3)throw new InvalidDataException("API");
            foreach(var e in plugin.CreateEffects())
            {
                var info=e.Info;
                if(string.IsNullOrWhiteSpace(info.Id)||(Effects.ContainsKey(info.Id)&&Providers.GetValueOrDefault(info.Id)!=file) || info.Properties.Select(p=>p.Key).Distinct().Count()!=info.Properties.Length)
                    throw new InvalidDataException(info.Id);
                foreach(var p in info.Properties)
                {
                    if(string.IsNullOrEmpty(p.Key) || string.IsNullOrEmpty(p.Label) || string.IsNullOrEmpty(p.Group) ||
                       p.Type==Field.Choice && p.Choices is not {Length:>0} ||
                       (p.Type is Field.Number or Field.Curve) && (p.Max<=p.Min || p.Step<=0 ||
                        !double.TryParse(p.Default,System.Globalization.CultureInfo.InvariantCulture,out double n) || !double.IsFinite(n)))
                        throw new InvalidDataException(p.Key);
                }
                _=new Values(info,new Layer(),Resolve);
                pending.Add(info.Id,e);
            }
        }
        if(pending.Count==0)throw new InvalidDataException("IFluxorPlugin");
        return pending;
    }
    public async Task<string> AddImage(string path)
    {
        if(new FileInfo(path).Length>16777216)throw new InvalidDataException("16 MB");
        var data=await File.ReadAllBytesAsync(path);
        string key=Convert.ToHexString(SHA256.HashData(data));
        var bmp=await Task.Run(()=>Decode(data));
        string dir=Directory.CreateDirectory(Path.Combine(_root,"Textures")).FullName;
        await File.WriteAllBytesAsync(Path.Combine(dir,key),data);
        _images[key]=bmp;
        return key;
    }
    public ImageSource? Resolve(string key)
    {
        if(key.Length!=64||!key.All(Uri.IsHexDigit))return null;
        if(_images.TryGetValue(key,out var existing))return existing;
        try{return _images[key]=Decode(File.ReadAllBytes(Path.Combine(_root,"Textures",key)));}
        catch(Exception){return null;}
    }
    static BitmapSource Decode(byte[] data)
    {
        using var stream=new MemoryStream(data);
        var decoder=BitmapDecoder.Create(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
        int width=decoder.Frames[0].PixelWidth,height=decoder.Frames[0].PixelHeight;
        if(width<=0 || height<=0 || (long)width*height>32_000_000)throw new InvalidDataException("32 MP");
        stream.Position=0;
        var bmp=new BitmapImage();
        bmp.BeginInit();bmp.CacheOption=BitmapCacheOption.OnLoad;bmp.StreamSource=stream;
        if(width>=height)bmp.DecodePixelWidth=Math.Min(512,width);else bmp.DecodePixelHeight=Math.Min(512,height);
        bmp.EndInit();
        bmp.Freeze(); return bmp;
    }
}
