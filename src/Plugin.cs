using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Photon.Pun;
using UnityEngine;

[BepInPlugin("KilnLavaControl", "Kiln Lava Control", "1.2.0")]
public partial class Plugin : BaseUnityPlugin
{
	internal static ManualLogSource? Log;
	internal static ConfigEntry<float>? KilnLavaWaitTime;
	internal static ConfigEntry<float>? KilnLavaSpeedMultiplier;
	internal static ConfigEntry<float>? KilnLavaUpdateRate;

	private void Awake()
	{
		Harmony val = new Harmony("KilnLavaControl");
		val.PatchAll();
		Log = Logger;
		Log?.LogInfo("Plugin KilnLavaControl is loaded!");

        KilnLavaWaitTime = Config.Bind("Kiln Lava", "KilnLavaWaitTime", 90.0f, new ConfigDescription(
			"How long the lava waits when the Kiln loads before starting to rise.",
			new AcceptableValueRange<float>(0.0f, 3600.0f)
        ));
		KilnLavaSpeedMultiplier = Config.Bind("Kiln Lava", "KilnLavaSpeedMultiplier", 2.0f, new ConfigDescription(
			"Multiplies the speed of the Kiln lava. 1.0 is normal speed.",
			new AcceptableValueRange<float>(-10.0f, 10.0f)
        ));
		KilnLavaUpdateRate = Config.Bind("Kiln Lava", "KilnLavaUpdateRate", 0.1f, new ConfigDescription(
			"Seconds between updating kiln lava speed to clients. 15 seconds is the vanilla rate. Lower values cause more lag.",
			new AcceptableValueRange<float>(0.01f, 15.0f)
        ));
	}

	[HarmonyPatch(typeof(LavaRising), "Update")]
	internal static class LavaSpeedPatch
	{
		internal static float cachedWaitTime;
		internal static void Prefix(LavaRising __instance)
		{
			__instance.initialWaitTime = KilnLavaWaitTime?.Value ?? 180f;
			cachedWaitTime = __instance.timeTraveled;
		}

		internal static void Postfix(LavaRising __instance)
		{
			if (!PhotonNetwork.IsMasterClient)
				return;

			// If the lava is already maxed out and we set the multiplier to be negative,
			// unset the ended flag so we can make it rise again
			// Really only useful if you're showing off to everyone at the top.
			if ((KilnLavaSpeedMultiplier?.Value ?? 1.0f) < 0.0f)
				__instance.ended = false;

			if (!__instance.started || __instance.ended)
				return;
			
			float timeTraveledDelta = __instance.timeTraveled - cachedWaitTime;
			__instance.timeTraveled += timeTraveledDelta * (-1.0f + KilnLavaSpeedMultiplier?.Value ?? 1.0f);

			// Probably a good idea not to let the lava go below its starting value, haven't tested
			if (__instance.timeTraveled < 0.0f)
				__instance.timeTraveled = 0.0f;

			if (KilnLavaUpdateRate != null && __instance.syncTime > KilnLavaUpdateRate.Value) {
				__instance.syncTime = 0.0f;
				GameUtils.instance.SyncLava(__instance.started, __instance.ended, __instance.timeTraveled, __instance.secondsWaitedToStart);
			}
		}
	}
}
