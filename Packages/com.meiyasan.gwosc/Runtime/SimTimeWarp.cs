using System;
using UnityEngine;

namespace Gwosc
{
    /// <summary>
    /// A clock that does not run evenly: its speed is a curve over its own time, so a story slows right down where
    /// milliseconds matter (a merger, a wave crossing the Earth) and runs on where nothing does. Unity's own time
    /// scale is left alone: the camera and the panel stay at full rate. <see cref="Advance"/> moves it by a frame;
    /// the speed eases toward the curve, so a change of pace is felt rather than cut.
    /// </summary>
    [Serializable]
    public class SimTimeWarp
    {
        [Tooltip("The clock's speed (its seconds a real second) against its own time, in seconds.")]
        public AnimationCurve speed = AnimationCurve.Constant(0f, 1f, 1f);
        [Tooltip("How fast the speed follows the curve, a second (0: at once).")] [Min(0f)] public float ease = 8f;

        /// <summary>The clock's time, in its own seconds.</summary>
        public double Time { get; private set; }
        /// <summary>Its speed now: its seconds a real second.</summary>
        public float Speed { get; private set; } = 1f;

        public void Reset(double time) { Time = time; Speed = Mathf.Max(0f, speed.Evaluate((float)time)); }

        /// <summary>The clock moved on by a real frame of <paramref name="dt"/> seconds.</summary>
        public void Advance(float dt)
        {
            float target = Mathf.Max(0f, speed.Evaluate((float)Time));
            // It gathers speed with ease but slows at once: a slow stretch may be far shorter, in the clock's own
            // seconds, than what the clock would run through while easing down, and it would be over before seen.
            Speed = ease <= 0f || target < Speed ? target : Mathf.Lerp(Speed, target, 1f - Mathf.Exp(-ease * dt));
            Time += dt * (double)Speed;
        }

        /// <summary>The clock moved on at one speed whatever the curve says (its seconds a real second): no slowing down.</summary>
        public void AdvanceEvenly(float dt, float atSpeed)
        {
            Speed = Mathf.Max(0f, atSpeed);
            Time += dt * (double)Speed;
        }

        /// <summary>The clock put at a time (a cursor dragged), its speed left as it is.</summary>
        public void Seek(double time) { Time = time; }

        /// <summary>A curve from pairs of (time, speed), flat between its keys' neighbours: no overshoot under zero.</summary>
        public static AnimationCurve Curve(params (float time, float speed)[] keys)
        {
            var curve = new AnimationCurve();
            foreach (var (time, s) in keys) curve.AddKey(new Keyframe(time, s, 0f, 0f));
            return curve;
        }
    }
}
