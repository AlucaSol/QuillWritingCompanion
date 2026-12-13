using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TyperMan.Views;
namespace TyperMan.Tests;
internal static partial class Program
{
    private static int IconSmoke()
    {
        var app=new Application {ShutdownMode=ShutdownMode.OnExplicitShutdown};
        app.Resources.MergedDictionaries.Add(new ResourceDictionary {Source=new Uri("/TyperMan;component/Resources/Styles.xaml",UriKind.Relative)});
        app.Resources.MergedDictionaries.Add(new ResourceDictionary {Source=new Uri("/TyperMan;component/Assets/Character/Placeholder.xaml",UriKind.Relative)});
        app.Resources["HandwritingFont"]=new FontFamily("pack://application:,,,/TyperMan;component/Assets/Fonts/#Handwriting");
        Test("embedded Quill icon contains six transparent resolutions",()=>
        {
            using var stream=Application.GetResourceStream(new Uri("pack://application:,,,/TyperMan;component/Assets/Icons/Quill.ico"))!.Stream;
            var decoder=new IconBitmapDecoder(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
            Check(decoder.Frames.Select(f=>f.PixelWidth).Order().SequenceEqual(new[]{16,32,48,64,128,256}));
            foreach(var frame in decoder.Frames)
            {
                Equal(frame.PixelWidth,frame.PixelHeight);
                var pixels=new FormatConvertedBitmap(frame,PixelFormats.Bgra32,null,0);var bytes=new byte[pixels.PixelWidth*pixels.PixelHeight*4];pixels.CopyPixels(bytes,pixels.PixelWidth*4,0);
                Equal((byte)0,bytes[3]);Check(Enumerable.Range(0,bytes.Length/4).Any(i=>bytes[i*4+3]>=250));
            }
        });
        Test("all application windows use the embedded Quill icon",()=>
        {
            Window[] windows=[new MainWindow(),new SettingsWindow(),new PrivacyWindow(),new NewManuscriptWindow(),new ResetWindow()];
            foreach(var window in windows){Check(window.Icon is BitmapFrame);Check(window.Icon.ToString()!.Contains("Quill.ico",StringComparison.OrdinalIgnoreCase));}
        });
        app.Shutdown();Console.WriteLine($"{_passed} passed; {_failed} failed.");return _failed==0?0:1;
    }
}
