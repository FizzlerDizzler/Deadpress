using System;
using System.Collections;
using UnityEngine;

namespace Deadpress.ArtAudio
{
    /// <summary>
    /// Static easing curves and unscaled-time coroutine helpers for UI and tactile press motion.
    /// Defaults to Time.unscaledDeltaTime so transitions stay crisp even during pause or hitstop.
    /// </summary>
    public static class Ease
    {
        private const float DefaultBackOvershoot = 1.70158f;
        private const float TwoPiThirds = (2f * Mathf.PI) / 3f;

        public static float Clamp01(float t)
        {
            if (t <= 0f) return 0f;
            if (t >= 1f) return 1f;
            return t;
        }

        public static float LerpUnclamped(float a, float b, float t)
        {
            return a + (b - a) * t;
        }

        public static float InQuad(float t)
        {
            float x = Clamp01(t);
            return x * x;
        }

        public static float OutQuad(float t)
        {
            float x = Clamp01(t);
            float inv = 1f - x;
            return 1f - inv * inv;
        }

        public static float OutCubic(float t)
        {
            float x = Clamp01(t);
            float inv = 1f - x;
            return 1f - inv * inv * inv;
        }

        public static float InOutCubic(float t)
        {
            float x = Clamp01(t);
            if (x < 0.5f)
            {
                return 4f * x * x * x;
            }
            float k = -2f * x + 2f;
            return 1f - (k * k * k) * 0.5f;
        }

        public static float OutBack(float t)
        {
            return OutBack(t, DefaultBackOvershoot);
        }

        public static float OutBack(float t, float overshoot)
        {
            float x = Clamp01(t);
            float c3 = overshoot + 1f;
            float u = x - 1f;
            return 1f + c3 * u * u * u + overshoot * u * u;
        }

        public static float OutElastic(float t)
        {
            float x = Clamp01(t);
            if (x <= 0f) return 0f;
            if (x >= 1f) return 1f;
            return Mathf.Pow(2f, -10f * x) * Mathf.Sin((x * 10f - 0.75f) * TwoPiThirds) + 1f;
        }

        /// <summary>
        /// Smooth 0 -> 1 -> 0 impulse curve across [0, 1].
        /// </summary>
        public static float Pulse(float t)
        {
            float x = Clamp01(t);
            return Mathf.Sin(x * Mathf.PI);
        }

        public static float Pulse(float t, float sharpness)
        {
            float s = Pulse(t);
            float exp = sharpness < 0.01f ? 0.01f : sharpness;
            return Mathf.Pow(s, exp);
        }

        public static float DeltaTime(bool useUnscaledTime = true)
        {
            return useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
        }

        /// <summary>
        /// Advances an elapsed accumulator and returns normalized [0, 1] progress.
        /// </summary>
        public static float Step(ref float elapsed, float duration, bool useUnscaledTime = true)
        {
            if (duration <= 0f)
            {
                elapsed = 0f;
                return 1f;
            }
            elapsed += DeltaTime(useUnscaledTime);
            return Clamp01(elapsed / duration);
        }

        public static IEnumerator Wait(float duration, bool useUnscaledTime = true)
        {
            if (duration <= 0f)
            {
                yield break;
            }
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += DeltaTime(useUnscaledTime);
                yield return null;
            }
        }

        public static IEnumerator Tween(
            float duration,
            Action<float> onUpdate,
            Func<float, float> easing = null,
            bool useUnscaledTime = true,
            Action onComplete = null)
        {
            if (duration <= 0f)
            {
                if (onUpdate != null) onUpdate(1f);
                if (onComplete != null) onComplete();
                yield break;
            }

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += DeltaTime(useUnscaledTime);
                float raw = Clamp01(elapsed / duration);
                float value = easing != null ? easing(raw) : raw;
                if (onUpdate != null) onUpdate(value);
                yield return null;
            }

            if (onUpdate != null) onUpdate(1f);
            if (onComplete != null) onComplete();
        }
    }
}
