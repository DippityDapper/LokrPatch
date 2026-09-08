using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using LokrModAPI;
using LokrModAPI.Input;
using LokrPatch.Patches;
using UnityEngine;

namespace LokrPatch
{
	/// <summary>Base-game bug fixes and quality-of-life patches that are not tied to mod content loading.</summary>
	[BepInPlugin(Guid, Name, Version)]
	[BepInDependency(LokrModAPIPlugin.Guid)]
	public class LokrPatchPlugin : BaseUnityPlugin
	{
		/// <summary>This plugin's BepInEx GUID.</summary>
		public const string Guid = "com.lokrmodding.patch";
		/// <summary>This plugin's display name.</summary>
		public const string Name = "LoKR Patch";
		/// <summary>This plugin's version string.</summary>
		public const string Version = "1.0.20";

		/// <summary>Shared log source for patch diagnostics.</summary>
		internal static ManualLogSource Log;

		/// <summary>Primary key that toggles the vanilla DebugPanel (Lab Sandbox cheats).</summary>
		internal static ConfigEntry<KeyCode> ToggleDebugPanelKey;

		/// <summary>When true, Control must be held with <see cref="ToggleDebugPanelKey"/>.</summary>
		internal static ConfigEntry<bool> ToggleDebugPanelControl;

		/// <summary>When true, Shift must be held with <see cref="ToggleDebugPanelKey"/>.</summary>
		internal static ConfigEntry<bool> ToggleDebugPanelShift;

		/// <summary>When true, Alt must be held with <see cref="ToggleDebugPanelKey"/>.</summary>
		internal static ConfigEntry<bool> ToggleDebugPanelAlt;

		private Harmony harmony;

		private void Awake()
		{
			Log = Logger;

			ToggleDebugPanelKey = Config.Bind(
				"Hotkeys",
				"ToggleDebugPanel",
				KeyCode.F8,
				"Toggles the vanilla DebugPanel (same CheatDebugController.DEBUG_PANEL_ENABLED flag Lab Sandbox uses). Chord with the modifier toggles below; Ctrl+Shift avoids Proton stealing bare F-keys.");
			ToggleDebugPanelControl = Config.Bind(
				"Hotkeys",
				"ToggleDebugPanelControl",
				true,
				"Require Control held with ToggleDebugPanel.");
			ToggleDebugPanelShift = Config.Bind(
				"Hotkeys",
				"ToggleDebugPanelShift",
				true,
				"Require Shift held with ToggleDebugPanel.");
			ToggleDebugPanelAlt = Config.Bind(
				"Hotkeys",
				"ToggleDebugPanelAlt",
				false,
				"Require Alt held with ToggleDebugPanel.");

			GameInputPoll.Register(
				"ToggleSrDebuggerOptions",
				new KeyBinding(KeyCode.F3, control: true, shift: true),
				VanillaCheatsPatch.ToggleSrDebuggerOptions);

			harmony = new Harmony(Guid);
			harmony.PatchAll();
			VanillaCheatsPatch.EnsureCheatOptions();

			Log.LogInfo(string.Format(
				"{0} v{1} loaded — {2} method(s) patched. Debug panel: Ctrl+Shift+F8; SRDebugger Options: Ctrl+Shift+F3 (GameInputPoll).",
				Name, Version, harmony.GetPatchedMethods().Count()));
		}

		private void Update()
		{
			VanillaCheatsPatch.PollDebugPanelHotkey();
		}
	}
}
