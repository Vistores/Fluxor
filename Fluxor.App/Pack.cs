using System.IO;
using System.IO.Compression;
using System.Text.Json;
using System.Windows.Media;
using Fluxor.Core;

namespace Fluxor.App;

// A data pack is an alias of an existing renderer with its own defaults, assets
// and presets. Never extract paths or load assemblies from the archive.
internal sealed record Pack(string Id,string Name,string Author,string Renderer,Preset[] Presets,
    Dictionary<string,string>? Textures=null);

internal sealed partial class Library
{
    internal sealed class Variant(Definition info,IEffect renderer) : IEffect
    {
        public Definition Info=>info;
        public void Draw(DrawingContext dc,Frame frame,Values values)=>renderer.Draw(dc,frame,values);
    }
    void RegisterPack(byte[] bytes,string file,bool update)
    {
        using var zip=new ZipArchive(new MemoryStream(bytes));
        if(zip.Entries.Count>40 || zip.Entries.Any(e=>e.Length>8*1024*1024 ||
            !new[]{".json",".png",".jpg",".jpeg",".webp"}.Contains(Path.GetExtension(e.Name).ToLowerInvariant())) ||
            zip.Entries.Sum(e=>e.Length)>32*1024*1024)throw new InvalidDataException("Invalid pack");
        using var manifest=zip.GetEntry("manifest.json")?.Open()??throw new InvalidDataException("manifest.json");
        var pack=JsonSerializer.Deserialize<Pack>(manifest)??throw new InvalidDataException();
        if(!Effects.TryGetValue(pack.Renderer,out var source) || source is Variant)
            throw new InvalidDataException("Missing renderer: "+pack.Renderer);
        if(string.IsNullOrWhiteSpace(pack.Id) || string.IsNullOrWhiteSpace(pack.Name) ||
            Effects.ContainsKey(pack.Id)&&Providers.GetValueOrDefault(pack.Id)!=file ||
            pack.Presets is not {Length:>0 and <=50})throw new InvalidDataException("ID / presets");
        var info=source.Info;
        List<Texture> images=[..info.Textures??[]];
        foreach(var (id,path) in pack.Textures??[])
        {
            if(id.Contains('|') || images.Any(t=>t.Id==id))throw new InvalidDataException(id);
            using var stream=zip.GetEntry(path)?.Open()??throw new InvalidDataException(path);
            using var buffer=new MemoryStream();stream.CopyTo(buffer);
            images.Add(new(id,id,Decode(buffer.ToArray())));
        }
        foreach(var preset in pack.Presets)
        foreach(var (key,value) in preset.Values)
        {
            var p=info.Properties.FirstOrDefault(p=>p.Key==key)??throw new InvalidDataException(key);
            if(value==null || value.Length>512 || p.Type is Field.Number or Field.Curve &&
                (!double.TryParse(value,System.Globalization.CultureInfo.InvariantCulture,out double n) ||
                 !double.IsFinite(n) || n<p.Min || n>p.Max))throw new InvalidDataException(key);
        }
        if(update)return;
        var definition=info with {Id=pack.Id,Name=pack.Name,Author=pack.Author,Presets=pack.Presets,Textures=images.ToArray()};
        Effects.Add(pack.Id,new Variant(definition,source));Providers[pack.Id]=file;
    }
    public void Export(Layer layer,string path)
    {
        if(!Effects.TryGetValue(layer.Effect,out var source)||source is Variant)throw new InvalidOperationException("Select the original renderer");
        var textures=new Dictionary<string,string>();
        using var buffer=new MemoryStream();
        using(var zip=new ZipArchive(buffer,ZipArchiveMode.Create,true))
        {
            foreach(var p in source.Info.Properties.Where(p=>p.Type is Field.Texture or Field.Textures))
            foreach(var id in layer.Parameters.GetValueOrDefault(p.Key,"").Split('|'))
            {
                if(id.Length!=64||!id.All(Uri.IsHexDigit)||textures.ContainsKey(id))continue;
                string src=Path.Combine(_root,"Textures",id);
                if(!File.Exists(src))throw new FileNotFoundException(id);
                string name="textures/"+id+".png";
                var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();
                encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create((System.Windows.Media.Imaging.BitmapSource)Resolve(id)!));
                using var stream=zip.CreateEntry(name).Open();
                using var image=new MemoryStream();encoder.Save(image);image.Position=0;image.CopyTo(stream);textures[id]=name;
            }
            var pack=new Pack("pack."+Guid.NewGuid().ToString("N"),Path.GetFileNameWithoutExtension(path),
                "Custom",layer.Effect,[new(layer.Preset,new(layer.Parameters))],textures);
            using var output=zip.CreateEntry("manifest.json").Open();
            JsonSerializer.Serialize(output,pack,new JsonSerializerOptions{WriteIndented=true});
        }
        File.WriteAllBytes(path,buffer.ToArray());
    }
}
