using System;
using System.Runtime.CompilerServices;
using Assets.Scripts.Flight;

namespace SP2ServerMod
{
    // A line in the log and, in a flight, a message on the player's own screen.
    internal static class Notifier
    {
        // The last message and when it was said: the map covers the game's messages, so it shows this one itself.
        public static string LastText { get; private set; } = "";
        public static float LastAt { get; private set; } = -100f;

        public static void Say(string text)
        {
            LastText = text;
            SP2ServerModPlugin.Log.LogInfo(text);
            try
            {
                Show(text);
            }
            catch (Exception)
            {
                // not in a flight (or not in the game at all): the log line is enough
            }
        }

        // Apart, so that the game's clock is only touched here.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Show(string text)
        {
            LastAt = UnityEngine.Time.unscaledTime;
            FlightSceneScript scene = FlightSceneScript.Instance;
            if (scene != null && scene.FlightUI != null) scene.FlightUI.ShowMessage(text, 5f, false);
        }
    }
}
