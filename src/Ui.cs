using System.Windows.Markup;

namespace Dlss5Pilot;

// Keys follow Section.Name in data/strings.json. Only substitute numbered
// fields from the original template, never interpret edits as XAML or code.
static class Ui
{
    static readonly Regex Field = new(@"\{[0-9]+\}", RegexOptions.CultureInvariant);
    static readonly Dictionary<string,string> Defaults = Read(
        typeof(Ui).Assembly.GetManifestResourceStream("Pilot.strings.json")!);
    static Dictionary<string,string> current = Defaults;
    internal static string? Problem {get; private set;}
    static Ui() => Reload();

    static Dictionary<string,string> Read(Stream source)
    {
        using(source)
        using(var doc=JsonDocument.Parse(source,new JsonDocumentOptions {
            AllowTrailingCommas=true, CommentHandling=JsonCommentHandling.Skip }))
        {
            var entries=new Dictionary<string,string>();
            if(doc.RootElement.ValueKind!=JsonValueKind.Object)throw new JsonException("Expected sections.");
            foreach(var group in doc.RootElement.EnumerateObject())
            {
                if(group.Value.ValueKind!=JsonValueKind.Object)throw new JsonException(group.Name);
                foreach(var item in group.Value.EnumerateObject())
                {
                    string key=group.Name+"."+item.Name;
                    if(item.Value.ValueKind!=JsonValueKind.String||!entries.TryAdd(key,item.Value.GetString()!))
                        throw new JsonException(key);
                }
            }
            return entries;
        }
    }

    internal static void Reload(string? path=null)
    {
        Problem=null;
        path??=Path.Combine(Local.Data,"strings.json");
        if(!File.Exists(path)){current=Defaults;return;}
        try
        {
            var changes=Read(File.OpenRead(path));
            var next=new Dictionary<string,string>(Defaults);
            static string Fields(string s)=>string.Join(",",Field.Matches(s).Select(m=>m.Value).Order());
            foreach(var (key,value) in changes)
            {
                if(!Defaults.TryGetValue(key,out var original))continue;
                if(string.IsNullOrWhiteSpace(value)||Fields(value)!=Fields(original))
                {
                    Problem??="Check strings.json · "+key+" uses its default text.";
                    continue;
                }
                next[key]=value;
            }
            current=next;
        }
        catch(Exception e) when(e is IOException or UnauthorizedAccessException or JsonException)
        {
            Problem="Could not reload strings.json · "+e.Message;
        }
    }

    internal static string Get(string key,params object?[] values)
    {
        string text=current[key];
        return values.Length==0?text:Field.Replace(text,m=>values[int.Parse(m.Value[1..^1],CultureInfo.InvariantCulture)]?.ToString()??"");
    }
}

public sealed class LabelExtension(string key) : MarkupExtension
{
    public override object ProvideValue(IServiceProvider serviceProvider)=>Ui.Get(key);
}
