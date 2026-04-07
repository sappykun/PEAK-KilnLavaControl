using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection.Emit;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Photon.Pun;
using pworld.Scripts.Extensions;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI.Extensions;
using Zorro.Core;


[BepInPlugin("KilnLavaControl", "Kiln Lava Control", "1.0.0")]
public partial class Plugin : BaseUnityPlugin
{
	internal static ManualLogSource? Log;
	internal static ConfigEntry<bool>? KilnLavaEnabled;
	internal static ConfigEntry<float>? KilnLavaWaitTime;
	internal static ConfigEntry<float>? KilnLavaSpeedMultiplier;
	internal static ConfigEntry<float>? KilnLavaUpdateRate;
	//internal static bool

	private void Awake()
	{
		Harmony val = new Harmony("KilnLavaControl");
		val.PatchAll();
		Log = Logger;
		Log?.LogInfo("Plugin KilnLavaControl is loaded!");

		KilnLavaEnabled = Config.Bind("Kiln Lava", "KilnLavaEnabled", true, "If enabled, Kiln lava will start sooner and rise faster.");
        KilnLavaWaitTime = Config.Bind("Kiln Lava", "KilnLavaWaitTime", 90.0f, new ConfigDescription(
			"How long the lava waits when the Kiln loads before starting to rise.",
			new AcceptableValueRange<float>(0.0f, 3600.0f)
        ));
		KilnLavaSpeedMultiplier = Config.Bind("Kiln Lava", "KilnLavaSpeedMultiplier", 2.0f, new ConfigDescription(
			"Multiplies the speed of the Kiln lava. 1.0 is normal speed.",
			new AcceptableValueRange<float>(0.01f, 10.0f)
        ));
		KilnLavaUpdateRate = Config.Bind("Kiln Lava", "KilnLavaUpdateRate", 0.1f, new ConfigDescription(
			"Seconds between updating kiln lava speed to clients. 15 seconds is the vanilla rate. Lower values cause more lag.",
			new AcceptableValueRange<float>(0.01f, 15.0f)
        ));
	}

	[HarmonyPatch(typeof(LavaRising), "Update")]
	internal static class LavaSpeedPatch
	{
		internal static void Postfix(LavaRising __instance)
		{
			if (KilnLavaEnabled is { Value: false } || !PhotonNetwork.IsMasterClient)
				return;

			if (KilnLavaWaitTime != null)
				__instance.initialWaitTime = KilnLavaWaitTime.Value;

			if (!__instance.started || __instance.ended)
				return;

			if (KilnLavaSpeedMultiplier != null && KilnLavaSpeedMultiplier.Value > 0.0f)
				__instance.timeTraveled += __instance.travelTime / (1200.0f / KilnLavaSpeedMultiplier.Value) * Time.deltaTime;

			if (KilnLavaUpdateRate != null && __instance.syncTime > KilnLavaUpdateRate.Value) {
				__instance.syncTime = 0.0f;
				GameUtils.instance.SyncLava(__instance.started, __instance.ended, __instance.timeTraveled, __instance.secondsWaitedToStart);
			}
		}
	}
}