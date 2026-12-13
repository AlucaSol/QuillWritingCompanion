using System.Windows.Threading;
using Microsoft.Win32;
using TyperMan.Core;
namespace TyperMan.Services;
public sealed class EditorialScheduler : IDisposable
{
    private readonly EditorialService _service;
    private readonly Dispatcher _dispatcher=Dispatcher.CurrentDispatcher;
    private readonly DispatcherTimer _timer=new(DispatcherPriority.Background);
    private bool _disposed;
    public EditorialScheduler(EditorialService service)
    {
        _service=service;_timer.Tick+=Tick;service.Changed+=Schedule;
        SystemEvents.PowerModeChanged+=PowerChanged;service.Check();
    }
    public void Schedule()
    {
        _timer.Stop();if(_disposed || _service.NextDeadline is not {} next)return;
        _timer.Interval=TimeSpan.FromMilliseconds(Math.Clamp((next-DateTimeOffset.UtcNow).TotalMilliseconds,1,TimeSpan.FromHours(24).TotalMilliseconds));_timer.Start();
    }
    private void Tick(object? sender,EventArgs e){_timer.Stop();if(!_disposed)_service.Check();}
    private void PowerChanged(object sender,PowerModeChangedEventArgs e){if(e.Mode==PowerModes.Resume)_dispatcher.BeginInvoke(()=>{if(!_disposed)_service.Check();});}
    public void Dispose(){_disposed=true;_timer.Stop();_timer.Tick-=Tick;_service.Changed-=Schedule;SystemEvents.PowerModeChanged-=PowerChanged;}
}
