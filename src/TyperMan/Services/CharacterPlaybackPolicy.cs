using TyperMan.Animation;
using TyperMan.Core;
namespace TyperMan.Services;

public static class CharacterPlaybackPolicy
{
    public static AnimationClip Configure(CharacterState state, AnimationClip source, CharacterAnimationConfig config)
    {
        int? duration = state switch
        {
            CharacterState.Idle => (int)Math.Round(1000 / config.IdleFramesPerSecond),
            CharacterState.Celebration => (int)Math.Round(1000 / config.CelebrationFramesPerSecond),
            CharacterState.Sleeping => config.SleepingFrameDurationMs,
            CharacterState.Resting => config.RestingFrameDurationMs,
            _ => null
        };
        return new AnimationClip
        {
            FrameSize = source.FrameSize,
            LoopMode = state switch
            {
                CharacterState.Celebration => AnimationLoopMode.HoldLastFrame,
                CharacterState.Sleeping or CharacterState.Resting => source.LoopMode,
                _ => AnimationLoopMode.Loop
            },
            Frames = source.Frames.Select(frame => new AnimationFrame
            { Resource = frame.Resource, DurationMs = duration ?? frame.DurationMs }).ToList()
        };
    }
}
