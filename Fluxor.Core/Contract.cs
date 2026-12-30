using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Fluxor.Core;

public enum Field { Number, Toggle, Color, Choice, Texture, Textures, Gradient, Curve }
public record Property(string Key, string Label, string Group, Field Type, string Default,
    double Min = 0, double Max = 1, double Step = 1, string Unit = "", string[]? Choices = null,
    string? Requires = null)
{
    public static Property Number(string key, string label, string group, double value,
        double min, double max, double step = 1, string unit = "") =>
        new(key, label, group, Field.Number, value.ToString(CultureInfo.InvariantCulture), min, max, step, unit);
}
public record Texture(string Id, string Name, ImageSource Image);
public record Preset(string Name, Dictionary<string,string> Values);
public record Definition(string Id, string Name, string Author, string Category,
    Property[] Properties, Preset[] Presets, Texture[]? Textures = null, bool Continuous = false);

public interface IFluxorPlugin
{
    int ApiVersion => 3;
    IEnumerable<IEffect> CreateEffects();
}

// Implementations must be deterministic and reentrant: one timeline may be sampled
// at multiple positions by thumbnails, comparison views and desktop layers.
public interface IEffect
{
    Definition Info { get; }
    void Draw(DrawingContext dc, Frame frame, Values properties);
}

public sealed class Values
{
    readonly Dictionary<string,string> _raw = [];
    readonly Dictionary<string,double> _numbers = [];
    readonly Dictionary<string,Color[]> _colors = [];
    readonly Dictionary<string,ImageSource[]> _images = [];
    public Values(Definition schema, Layer layer, Func<string,ImageSource?> resolve)
    {
        foreach (var p in schema.Properties)
        {
            string v = layer.Parameters.GetValueOrDefault(p.Key) ?? p.Default;
            _raw[p.Key]=v;
            if (p.Type is Field.Number or Field.Curve)
            {
                if (!double.TryParse(v, CultureInfo.InvariantCulture, out var number) || !double.IsFinite(number))
                    number=double.Parse(p.Default, CultureInfo.InvariantCulture);
                _numbers[p.Key]=Math.Clamp(number,p.Min,p.Max);
            }
            if (p.Type is Field.Texture or Field.Textures)
            {
                ImageSource[] Images(string s) => s.Split('|',StringSplitOptions.RemoveEmptyEntries)
                    .Select(k => schema.Textures?.FirstOrDefault(t => t.Id==k)?.Image ?? resolve(k)).OfType<ImageSource>().ToArray();
                var images=Images(v);
                _images[p.Key]=images.Length>0?images:Images(p.Default);
            }
            if (p.Type is Field.Color or Field.Gradient)
                _colors[p.Key]=v.Split('|').Select(Parse).ToArray();
        }
    }
    public static Color Parse(string s)
    {
        try { return (Color)ColorConverter.ConvertFromString(s)!; } catch { return Colors.White; }
    }
    public string this[string k] => _raw.GetValueOrDefault(k,"");
    public double N(string k, double fallback=0) => _numbers.GetValueOrDefault(k,fallback);
    public bool On(string k) => this[k]=="true";
    public Color C(string k="color") => _colors[k][0];
    public Color[] Palette(string k="palette") => _colors[k];
    public ImageSource[] Images(string k="texture") => _images.GetValueOrDefault(k,[]);
}
public sealed class Layer
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Effect { get; set; } = "";
    public string Name { get; set; } = "";
    public string Preset { get; set; } = "";
    public bool Visible { get; set; } = true;
    public double Opacity { get; set; } = 1;
    public Dictionary<string,string> Parameters { get; set; } = [];
    public Layer Copy(bool duplicate=false) => new() { Id=duplicate?Guid.NewGuid():Id, Effect=Effect, Name=Name,
        Visible=Visible, Opacity=Opacity, Parameters=new(Parameters), Preset=Preset };
    public static Layer Create(Definition def, int preset=0)
    {
        var option=def.Presets.ElementAtOrDefault(preset);
        return new Layer { Effect=def.Id, Name=def.Name, Preset=option?.Name??def.Name,
            Parameters=option==null?[]:new(option.Values) };
    }
}

public sealed class Profile
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "Робочий стіл";
    public List<Layer> Layers { get; set; } = [];
    public string Monitor { get; set; } = "";
    public string Application { get; set; } = "";
    public bool Disabled { get; set; }
    public int Fps { get; set; } = 120;
    public Profile Copy(bool duplicate=false) => new() { Id=duplicate?Guid.NewGuid():Id, Name=Name,
        Layers=Layers.Select(l=>l.Copy(duplicate)).ToList(), Monitor=Monitor,
        Application=Application, Disabled=Disabled, Fps=Fps };
}
public sealed class Preferences
{
    public List<Profile> Profiles { get; set; }=[];
    public Guid Active { get; set; }
    public HashSet<string> Favorites { get; set; }=[];
    public Dictionary<string,List<Preset>> Presets { get; set; }=[];
    public Dictionary<string,string> Plugins { get; set; }=[];
    public HashSet<string> DisabledPlugins {get;set;}=[];
    public List<string> Recent { get; set; }=[];
    public bool PauseFullscreen { get; set; }
    public bool English { get; set; } = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName!="uk";
    public bool AutoProfiles { get; set; }=true;
    public double Opacity { get; set; }=1;
}
