// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System;
using UnityEngine;

namespace MdlUnityImporter
{
    [Serializable]
    public sealed class SourceDmxAudioCue
    {
        public AudioSource source;
        [Min(0f)] public float startSeconds;
        [Min(0f)] public float sourceOffsetSeconds;
        [Min(0f)] public float durationSeconds;
        [Range(0f, 1f)] public float volume = 1f;
    }

    [Serializable]
    public sealed class SourceDmxShotMarker
    {
        public string name;
        public int startFrame;
        public int endFrame;
        public float startSeconds;
        public float durationSeconds;
    }

    /// <summary>
    /// Runtime playback helper for an imported SFM session. It drives the generated Animator state
    /// and schedules imported sound clips against the same seconds-based timeline.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SourceDmxSessionTimeline : MonoBehaviour
    {
        public Animator animator;
        public string animatorState = "SFM Session";
        [Min(1f)] public float frameRate = 24f;
        [Min(0f)] public float durationSeconds;
        public int startFrame;
        public int endFrame;
        public SourceDmxShotMarker[] shots = new SourceDmxShotMarker[0];
        public SourceDmxAudioCue[] audioCues = new SourceDmxAudioCue[0];

        [SerializeField] private float currentTime;
        [SerializeField] private bool playing;
        private double playbackStartDsp;
        private float playbackStartTimelineTime;

        public float CurrentTime { get { return currentTime; } }
        public bool IsPlaying { get { return playing; } }

        private void Update()
        {
            if (!playing) return;
            // Use the audio DSP clock when possible so video animation and scheduled sounds
            // do not slowly drift apart during long SFM sessions.
            double elapsed = AudioSettings.dspTime - playbackStartDsp;
            currentTime = playbackStartTimelineTime + (float)Math.Max(0.0, elapsed);
            if (durationSeconds > 0f && currentTime >= durationSeconds)
            {
                currentTime = durationSeconds;
                PausePlayback();
            }
        }

        public void Play()
        {
            PlayFrom(currentTime);
        }

        public void PlayFrom(float seconds)
        {
            currentTime = Mathf.Clamp(seconds, 0f, Mathf.Max(0f, durationSeconds));
            StopAudio();

            if (animator != null && animator.runtimeAnimatorController != null)
            {
                animator.enabled = true;
                animator.speed = 1f;
                float normalized = durationSeconds > 0.0001f ? currentTime / durationSeconds : 0f;
                animator.Play(animatorState, 0, Mathf.Clamp01(normalized));
                animator.Update(0f);
            }

            ScheduleAudioFrom(currentTime);
            playbackStartDsp = AudioSettings.dspTime;
            playbackStartTimelineTime = currentTime;
            playing = true;
        }

        public void PausePlayback()
        {
            playing = false;
            if (animator != null) animator.speed = 0f;
            PauseAudio();
        }

        public void ResumePlayback()
        {
            PlayFrom(currentTime);
        }

        public void StopPlayback()
        {
            playing = false;
            currentTime = 0f;
            StopAudio();
            if (animator != null)
            {
                animator.speed = 0f;
                animator.Rebind();
                if (animator.runtimeAnimatorController != null)
                {
                    animator.Play(animatorState, 0, 0f);
                    animator.Update(0f);
                }
            }
        }

        public void Seek(float seconds)
        {
            bool resume = playing;
            currentTime = Mathf.Clamp(seconds, 0f, Mathf.Max(0f, durationSeconds));
            StopAudio();
            if (animator != null && animator.runtimeAnimatorController != null)
            {
                animator.speed = 0f;
                float normalized = durationSeconds > 0.0001f ? currentTime / durationSeconds : 0f;
                animator.Play(animatorState, 0, Mathf.Clamp01(normalized));
                animator.Update(0f);
            }
            if (resume) PlayFrom(currentTime);
        }

        private void ScheduleAudioFrom(float timelineTime)
        {
            if (audioCues == null) return;
            double dspNow = AudioSettings.dspTime;
            for (int i = 0; i < audioCues.Length; i++)
            {
                SourceDmxAudioCue cue = audioCues[i];
                if (cue == null || cue.source == null || cue.source.clip == null) continue;
                float eventEnd = cue.durationSeconds > 0f
                    ? cue.startSeconds + cue.durationSeconds
                    : cue.startSeconds + Mathf.Max(0f, cue.source.clip.length - cue.sourceOffsetSeconds);
                if (timelineTime >= eventEnd) continue;

                float elapsedIntoCue = Mathf.Max(0f, timelineTime - cue.startSeconds);
                float clipTime = Mathf.Clamp(cue.sourceOffsetSeconds + elapsedIntoCue, 0f, cue.source.clip.length);
                cue.source.Stop();
                cue.source.loop = false;
                cue.source.volume = Mathf.Clamp01(cue.volume);
                cue.source.time = clipTime;
                double delay = Math.Max(0.0, cue.startSeconds - timelineTime);
                double scheduledStart = dspNow + delay;
                cue.source.PlayScheduled(scheduledStart);

                float remaining = Mathf.Min(eventEnd - timelineTime, cue.source.clip.length - clipTime);
                if (remaining > 0.001f)
                    cue.source.SetScheduledEndTime(scheduledStart + remaining);
            }
        }

        private void PauseAudio()
        {
            if (audioCues == null) return;
            for (int i = 0; i < audioCues.Length; i++)
                if (audioCues[i] != null && audioCues[i].source != null)
                    audioCues[i].source.Pause();
        }

        private void StopAudio()
        {
            if (audioCues == null) return;
            for (int i = 0; i < audioCues.Length; i++)
                if (audioCues[i] != null && audioCues[i].source != null)
                    audioCues[i].source.Stop();
        }
    }
}
