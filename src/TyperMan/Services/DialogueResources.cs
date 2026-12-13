using System.Resources;
using System.Text.Json;
using TyperMan.Core;
namespace TyperMan.Services;
public static class DialogueResources
{
    private static readonly Lazy<DialogueCatalogue> Cached=new(()=>
    {
        using var stream=typeof(DialogueResources).Assembly.GetManifestResourceStream("TyperMan.g.resources");
        if(stream is null)return new();using var resources=new ResourceReader(stream);var entries=resources.GetEnumerator();
        while(entries.MoveNext())if((string)entries.Key=="assets/generated/dialogue/catalogue.json" && entries.Value is System.IO.Stream json)
            return JsonSerializer.Deserialize<DialogueCatalogue>(json)??new();
        return new();
    });
    public static DialogueCatalogue Catalogue=>Cached.Value;
}
