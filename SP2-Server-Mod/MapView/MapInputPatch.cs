using Assets.Scripts.UI;
using HarmonyLib;

namespace SP2ServerMod.MapView
{
    // With the map open the game does not read the keyboard: 1 and 2 would fire the craft's activation groups, and the wheel would zoom the
    // flight camera behind the map.
    [HarmonyPatch(typeof(UserInterface), nameof(UserInterface.AllowKeyboardInputs), MethodType.Getter)]
    internal static class MapInputPatch
    {
        private static void Postfix(ref bool __result)
        {
            if (SpawnMap.IsOpen) __result = false;
        }
    }
}
