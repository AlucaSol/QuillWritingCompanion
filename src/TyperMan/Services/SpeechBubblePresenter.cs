using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using TyperMan.Core;
namespace TyperMan.Services;

// One presenter, shared by thoughts and welcome messages. No timer runs when inactive.
public sealed class SpeechBubblePresenter : IDisposable
{
    private readonly SpeechBubbleService _speech;
    private readonly FrameworkElement _bubble;
    private readonly TextBlock _text;
    private readonly Action _position;
    private readonly DispatcherTimer _welcome=new(DispatcherPriority.Background);
    private bool _disposed;
    public SpeechBubblePresenter(SpeechBubbleService speech,FrameworkElement bubble,TextBlock text,Action position)
    {
        _speech=speech;_bubble=bubble;_text=text;_position=position;
        speech.Changed+=Refresh;_welcome.Tick+=WelcomeTick;
    }
    public void SetAvailable(bool available)
    {
        if(_disposed)return;_speech.SetAvailable(available);ScheduleWelcome();
    }
    private void ScheduleWelcome()
    {
        _welcome.Stop();if(_disposed || _speech.WelcomeWait is not {} wait)return;
        _welcome.Interval=wait<TimeSpan.FromMilliseconds(1)?TimeSpan.FromMilliseconds(1):wait;_welcome.Start();
    }
    private void WelcomeTick(object? sender,EventArgs e){_welcome.Stop();_speech.TryWelcome();ScheduleWelcome();}
    private void Refresh()
    {
        _bubble.BeginAnimation(UIElement.OpacityProperty,null);
        if(_speech.Text is not {} text){_bubble.Visibility=Visibility.Collapsed;ScheduleWelcome();return;}
        _text.Text=text;_bubble.Opacity=1;_bubble.Visibility=Visibility.Visible;_position();
        var fade=new DoubleAnimation(1,0,SpeechConfig.FadeDuration){BeginTime=SpeechConfig.VisibleDuration,FillBehavior=FillBehavior.Stop};
        fade.Completed+=(_,_)=>{if(!_disposed){_speech.Dismiss();ScheduleWelcome();}};
        _bubble.BeginAnimation(UIElement.OpacityProperty,fade);ScheduleWelcome();
    }
    public void Dispose()
    {
        if(_disposed)return;_disposed=true;_welcome.Stop();_welcome.Tick-=WelcomeTick;_speech.Changed-=Refresh;
        _speech.SetAvailable(false);_bubble.BeginAnimation(UIElement.OpacityProperty,null);_bubble.Visibility=Visibility.Collapsed;
    }
}
