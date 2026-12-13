namespace TyperMan.Core;
// Tracks maximum excursion, so dragging away and back can never become a click.
public sealed class ClickGesture(double horizontalThreshold,double verticalThreshold)
{
    private double _x,_y;
    public bool Pending {get;private set;}
    public bool Dragged {get;private set;}
    public void Begin(double x,double y){_x=x;_y=y;Pending=true;Dragged=false;}
    public bool Move(double x,double y)
    {
        if(Pending && (Math.Abs(x-_x)>=horizontalThreshold || Math.Abs(y-_y)>=verticalThreshold))Dragged=true;
        return Pending && Dragged;
    }
    public bool End(double x,double y){Move(x,y);bool click=Pending&&!Dragged;Cancel();return click;}
    public void Cancel()=>Pending=false;
}
