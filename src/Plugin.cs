using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Photon.Pun;
using Zorro.Core;

[BepInPlugin("KilnLavaControl", "Kiln Lava Control", "2.0.0")]
public partial class Plugin : BaseUnityPlugin
{
	internal static ManualLogSource? Log;
	internal static ConfigEntry<float>? KilnLavaWaitTime;
	internal static ConfigEntry<float>? KilnLavaSpeedMultiplier;
	internal static ConfigEntry<float>? KilnLavaUpdateRate;
	internal static ConfigEntry<float>? CitadelGloomWaitTime;
	internal static ConfigEntry<float>? CitadelGloomSpeedMultiplier;
	internal static ConfigEntry<float>? CitadelGloomUpdateRate;
	internal static ConfigEntry<float>? NadirSoulWaitTime;
	internal static ConfigEntry<float>? NadirSoulSpeedMultiplier;
	internal static ConfigEntry<float>? NadirSoulUpdateRate;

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

		CitadelGloomWaitTime = Config.Bind("Citadel", "CitadelGloomWaitTime", 90.0f, new ConfigDescription(
			"How long the gloom fog waits when the Citadel loads before starting to rise.",
			new AcceptableValueRange<float>(0.0f, 3600.0f)
        ));
		CitadelGloomSpeedMultiplier = Config.Bind("Citadel", "CitadelGloomSpeedMultiplier", 2.0f, new ConfigDescription(
			"Multiplies the speed of the Citadel fog. 1.0 is normal speed.",
			new AcceptableValueRange<float>(-10.0f, 10.0f)
        ));
		CitadelGloomUpdateRate = Config.Bind("Citadel", "CitadelGloomUpdateRate", 0.1f, new ConfigDescription(
			"Seconds between updating Citadel fog speed to clients. 15 seconds is the vanilla rate. Lower values cause more lag.",
			new AcceptableValueRange<float>(0.01f, 15.0f)
        ));

		NadirSoulWaitTime = Config.Bind("Nadir", "NadirSoulWaitTime", 90.0f, new ConfigDescription(
			"How long the souls wait when Nadir loads before starting to rise.",
			new AcceptableValueRange<float>(0.0f, 3600.0f)
        ));
		NadirSoulSpeedMultiplier = Config.Bind("Nadir", "NadirSoulSpeedMultiplier", 2.0f, new ConfigDescription(
			"Multiplies the speed of the rising souls. 1.0 is normal speed.",
			new AcceptableValueRange<float>(-10.0f, 10.0f)
        ));
		NadirSoulUpdateRate = Config.Bind("Nadir", "NadirSoulUpdateRate", 0.1f, new ConfigDescription(
			"Seconds between updating rising souls speed to clients. 15 seconds is the vanilla rate. Lower values cause more lag.",
			new AcceptableValueRange<float>(0.01f, 15.0f)
        ));
	}

	[HarmonyPatch(typeof(LavaRising), "Update")]
	internal static class LavaSpeedPatch
	{
		internal static float cachedWaitTime;

		internal static int cachedSegment = -1;

		internal static ConfigEntry<float>? WaitTime;
		internal static ConfigEntry<float>? SpeedMultiplier;
		internal static ConfigEntry<float>? UpdateRate;

		internal static void Prefix(LavaRising __instance)
		{
			int currentSegment = Singleton<MapHandler>.Instance.currentSegment;
			if (cachedSegment != currentSegment) {
				Biome.BiomeType currentBiome = Singleton<MapHandler>.Instance.segments[currentSegment].biome;

				switch (currentBiome) {
					case Biome.BiomeType.Volcano:
						WaitTime = KilnLavaWaitTime;
						SpeedMultiplier = KilnLavaSpeedMultiplier;
						UpdateRate = KilnLavaUpdateRate;
						break;
					case Biome.BiomeType.Swamp:
						WaitTime = CitadelGloomWaitTime;
						SpeedMultiplier = CitadelGloomSpeedMultiplier;
						UpdateRate = CitadelGloomUpdateRate;
						break;
					case Biome.BiomeType.Void:
						WaitTime = NadirSoulWaitTime;
						SpeedMultiplier = NadirSoulSpeedMultiplier;
						UpdateRate = NadirSoulUpdateRate;
						break;
				}
				cachedSegment = currentSegment;
			}

			__instance.initialWaitTime = WaitTime?.Value ?? 180f;
			cachedWaitTime = __instance.timeTraveled;
		}

		internal static void Postfix(LavaRising __instance)
		{
			if (!PhotonNetwork.IsMasterClient)
				return;

			// If the lava is already maxed out and we set the multiplier to be negative,
			// unset the ended flag so we can make it rise again
			// Really only useful if you're showing off to everyone at the top.
			if ((SpeedMultiplier?.Value ?? 1.0f) < 0.0f)
				__instance.ended = false;

			if (!__instance.started || __instance.ended)
				return;
			
			float timeTraveledDelta = __instance.timeTraveled - cachedWaitTime;
			__instance.timeTraveled += timeTraveledDelta * (-1.0f + SpeedMultiplier?.Value ?? 1.0f);

			// Probably a good idea not to let the lava go below its starting value, haven't tested
			if (__instance.timeTraveled < 0.0f)
				__instance.timeTraveled = 0.0f;

			if (UpdateRate != null && __instance.syncTime > UpdateRate.Value) {
				__instance.syncTime = 0.0f;
				__instance.photonView.RPC("RPC_SyncLava", RpcTarget.Others, __instance.started, __instance.ended, __instance.timeTraveled, __instance.secondsWaitedToStart);
			}
		}
	}
}
