using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fishapocalypse.Fishing
{
    /// <summary>Coordinates tutorial and platform pauses without resuming another owner's pause.</summary>
    public static class FishingGameplayPause
    {
        private static readonly HashSet<PauseHandle> handles = new HashSet<PauseHandle>();
        private static float previousTimeScale;
        private static bool previousAudioPause;

        public static bool IsPaused => handles.Count > 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => handles.Clear();

        public static IDisposable Pause()
        {
            if (!IsPaused)
            {
                previousTimeScale = Time.timeScale;
                previousAudioPause = AudioListener.pause;
            }

            var handle = new PauseHandle();
            handles.Add(handle);
            Time.timeScale = 0f;
            AudioListener.pause = true;
            return handle;
        }

        private sealed class PauseHandle : IDisposable
        {
            public void Dispose()
            {
                if (!handles.Remove(this) || IsPaused) return;
                Time.timeScale = previousTimeScale;
                AudioListener.pause = previousAudioPause;
            }
        }
    }
}
