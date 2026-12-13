using TyperMan.ViewModels;
namespace TyperMan;
public static class NavigationLayout
{
    public const double Height=40, Gap=6, BackWidth=60;
    public static double Width(MainViewModel? model)=>model?.IsHome==false?BackWidth+Gap+WidgetDimensions.CogSize:WidgetDimensions.CogSize;
    public static double Top(MainViewModel? model,double height)=>model?.IsLetters==true?WidgetDimensions.CogMargin:height-(model?.IsHome!=false?94:48);
}
