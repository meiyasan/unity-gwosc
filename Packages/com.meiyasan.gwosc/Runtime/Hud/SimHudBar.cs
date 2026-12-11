using UnityEngine;

namespace Gwosc
{
    /// <summary>
    /// A simulation that can do more with its time than Unity's time scale does: pause on its own clock, and step
    /// back as well as forward. A component of the scene that has it is what the bar's buttons drive.
    /// (The player bar's <see cref="IHudTransport"/>.)
    /// </summary>
    public interface ISimTransport : IHudTransport { }

    /// <summary>A simulation whose view can be put back where it is best seen from: the bar's camera button
    /// (the player bar's <see cref="IHudView"/>).</summary>
    public interface ISimView : IHudView { }

    /// <summary>
    /// The game's own bar over the merger: Forge Toolkit's player bar (<see cref="HudPlayerBar"/>, embedded in this
    /// package): step back, play or pause, step on, the best view, Learn (the scene's tour, an open book) and the
    /// HUD's panels; its Keep boxes remembered as they were. A scene with a HUD and no bar is given this one in Play.
    /// </summary>
    [DisallowMultipleComponent, DefaultExecutionOrder(10000)]
    [AddComponentMenu("GWOSC/HUD Bar")]
    public sealed class SimHudBar : HudPlayerBar
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Given() => AutoBar = typeof(SimHudBar);

        protected override string KeepKey => "Gwosc.Keep";
    }
}
