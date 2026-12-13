using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Controls;
namespace TyperMan.Tests;
internal static partial class Program
{
    private static int FontSmoke()
    {
        // Initialise the real application resources without starting gameplay or opening windows.
        var app=new App();app.InitializeComponent();
        Test("HandwritingFont resolves through StaticResource to the embedded OTF",()=>
        {
            var text=(TextBlock)XamlReader.Parse("<TextBlock xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' FontFamily='{StaticResource HandwritingFont}' Text='TyperMan' />");
            Equal(((FontFamily)app.FindResource("HandwritingFont")).Source,text.FontFamily.Source);
            foreach(var f in Fonts.GetFontFamilies(new Uri("pack://application:,,,/TyperMan;component/Assets/Fonts/"))) Console.WriteLine("FAMILY: "+f.Source+" "+string.Join(",",f.FamilyNames.Values));
            var typeface=new Typeface(text.FontFamily,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal);
            Check(typeface.TryGetGlyphTypeface(out var glyph));
            Console.WriteLine("FONT: "+string.Join(",",glyph.FamilyNames.Values)+" URI: "+glyph.FontUri);
            Check(glyph.FamilyNames.Values.Contains("Handwriting"));
            Check(glyph.FontUri.Scheme=="pack" && glyph.FontUri.ToString().EndsWith("Handwriting-Regular.otf",StringComparison.OrdinalIgnoreCase));
            foreach(char character in "TyperMan")Check(glyph.CharacterToGlyphMap.ContainsKey(character));
            var intro=new TyperMan.Views.PrivacyWindow();
            Equal(text.FontFamily.Source,intro.FontFamily.Source);
        });
        app.Shutdown();
        Console.WriteLine($"{_passed} passed; {_failed} failed.");return _failed==0?0:1;
    }
}
