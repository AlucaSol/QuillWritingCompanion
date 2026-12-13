using System.Windows.Controls;
using TyperMan.Core;
using TyperMan.Services;
using TyperMan.ViewModels;
using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using TyperMan.Animation;

namespace TyperMan.Views;
public partial class HomeView : UserControl
{
    private readonly SpritePlayer _player = new();
    private CharacterState? _playingState;
    internal bool IsSpriteRunning => _player.IsRunning;
    private MainViewModel? _model;
    private SpeechBubblePresenter? _speech;
    public HomeView()
    {
        InitializeComponent();
        _player.FrameChanged += () => Character.Source = _player.CurrentFrame;
        DataContextChanged += (_, _) =>
        {
            _speech?.Dispose();_speech=null;
            if (_model is not null) { _model.PropertyChanged -= Changed; _model.CelebrationRequested -= Celebrate; _model.Character.WritingPulse -= AdvanceTyping; }
            _model = DataContext as MainViewModel;
            AttachSpeech();
            if (_model is not null) { _model.PropertyChanged += Changed; _model.CelebrationRequested += Celebrate; _model.Character.WritingPulse += AdvanceTyping; UpdateCharacter(); }
        };
        IsVisibleChanged += (_, _) =>
        {
            if (!IsVisible) { CancelEffects(); _player.Stop(); _playingState=null; }
            else UpdateCharacter();
            UpdateSpeechAvailability();
        };
        Unloaded += (_, _) => { _speech?.Dispose();_speech=null; _player.Stop(); _playingState=null; CancelEffects(); };
        Loaded += (_, _) => {UpdateCharacter();AttachSpeech();UpdateSpeechAvailability();};
        SizeChanged+=(_,_)=>PositionSpeech();
    }
    private void Changed(object? sender, PropertyChangedEventArgs e)
    {
        if(e.PropertyName==nameof(MainViewModel.CanSpeak))UpdateSpeechAvailability();
        if (e.PropertyName == nameof(MainViewModel.CharacterState)) { _playingState = null; UpdateCharacter(); }
    }
    private void AdvanceTyping()
    {
        if (IsVisible && _model is not null && CharacterAnimationConfig.IsKeypressDriven(_model.CharacterState)) _player.AdvanceOnInput();
    }
    private void UpdateCharacter()
    {
        if (_model is null) return;
        if (IsVisible && _playingState != _model.CharacterState)
        {
            var animation=AnimationResourceService.Shared.Resolve(_model.CharacterState);
            var clip = CharacterPlaybackPolicy.Configure(_model.CharacterState, animation.Clip, _model.Character.Config);
            _player.Play(clip,animation.Frames, inputDriven: CharacterAnimationConfig.IsKeypressDriven(_model.CharacterState)); _playingState=_model.CharacterState;
        }
        else if (Character.Source is null)
            Character.Source=AnimationResourceService.Shared.Resolve(_model.CharacterState).Frames[0];
        if (_model.CharacterState != CharacterState.Celebration) CancelEffects();
    }
    private void CancelEffects()
    {
        foreach (Shape particle in Sparkles.Children)
        {
            particle.BeginAnimation(OpacityProperty, null);
            ((TranslateTransform)particle.RenderTransform).BeginAnimation(TranslateTransform.YProperty, null);
        }
        Sparkles.Children.Clear();
    }
    private void Celebrate()
    {
        CancelEffects();
        if (!IsVisible || _model?.CharacterState != CharacterState.Celebration) return;
        var duration = TimeSpan.FromMilliseconds(Math.Min(GameplayConfig.SparkleMilliseconds, _model.Character.Config.CelebrationDurationMs));
        for (int i = 0; i < GameplayConfig.CelebrationParticles; i++)
        {
            var particle = new System.Windows.Shapes.Path { Data = Geometry.Parse("M 4,0 L 5,3 8,4 5,5 4,8 3,5 0,4 3,3 Z"),
                Fill = Brushes.Goldenrod, RenderTransform = new TranslateTransform(), IsHitTestVisible = false };
            Canvas.SetLeft(particle, 55 + i * 25); Canvas.SetTop(particle, 65 + (i % 3) * 17);
            Sparkles.Children.Add(particle);
            var fade = new DoubleAnimation(0.8, 0, duration) { FillBehavior = FillBehavior.Stop };
            fade.Completed += (_, _) =>
            {
                particle.BeginAnimation(OpacityProperty, null);
                ((TranslateTransform)particle.RenderTransform).BeginAnimation(TranslateTransform.YProperty, null);
                Sparkles.Children.Remove(particle);
            };
            particle.BeginAnimation(OpacityProperty, fade);
            ((TranslateTransform)particle.RenderTransform).BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, -24, duration) { FillBehavior = FillBehavior.Stop });
        }
    }
    private void AttachSpeech()
    {
        if(_model is not null && _speech is null)_speech=new SpeechBubblePresenter(_model.Speech,SpeechBubble,SpeechText,PositionSpeech);
        UpdateSpeechAvailability();
    }
    private void UpdateSpeechAvailability()=>_speech?.SetAvailable(IsVisible && _model?.CanSpeak==true);
    private void PositionSpeech()
    {
        if(!IsVisible || SpeechBubble.Visibility!=Visibility.Visible)return;
        SpeechBubble.Width=Math.Min(260,Math.Max(1,SpeechLayer.ActualWidth-4));
        SpeechBubble.Measure(new Size(SpeechBubble.Width,double.PositiveInfinity));
        var head=Character.TranslatePoint(new Point(Character.ActualWidth*0.59,Character.ActualHeight*0.22),SpeechLayer);
        Canvas.SetLeft(SpeechBubble,Math.Clamp(head.X-SpeechBubble.Width/2,2,Math.Max(2,SpeechLayer.ActualWidth-SpeechBubble.Width-2)));
        Canvas.SetTop(SpeechBubble,Math.Max(2,head.Y-SpeechBubble.DesiredSize.Height-3));
    }
    internal bool IsQuillAt(Point point)
    {
        if(!IsVisible || Character.Source is not System.Windows.Media.Imaging.BitmapSource frame)return false;
        var p=TranslatePoint(point,Character);double x=p.X/Character.ActualWidth,y=p.Y/Character.ActualHeight;
        // Head/cap and torso regions, excluding the laptop, desk, chair and plant.
        bool cap=Math.Pow((x-.59)/.27,2)+Math.Pow((y-.43)/.22,2)<=1;
        bool body=Math.Pow((x-.59)/.13,2)+Math.Pow((y-.67)/.10,2)<=1;
        if(!(cap||body) || x<0 || y<0 || x>=1 || y>=1)return false;
        var rgba=new System.Windows.Media.Imaging.FormatConvertedBitmap(frame,PixelFormats.Bgra32,null,0);
        var pixel=new byte[4];rgba.CopyPixels(new Int32Rect((int)(x*frame.PixelWidth),(int)(y*frame.PixelHeight),1,1),pixel,4,0);
        return pixel[3]>32;
    }
    internal void QuillClicked(){if(_model is not null && _model.CanSpeak)_model.Speech.TryThought(_model.CharacterState,_model.IsPinned);}}
