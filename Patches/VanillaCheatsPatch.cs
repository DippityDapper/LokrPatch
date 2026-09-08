using System;
using System.ComponentModel;
using System.Linq;
using HarmonyLib;
using Ironhide.Legends;
using Ironhide.Legends.Model.Metagame;
using Ironhide.Legends.Model.Metagame.Map;
using Ironhide.Legends.Utils;
using SRDebugger;
using SRDebugger.Internal;
using SRDebugger.Services.Implementation;
using UnityEngine;

namespace LokrPatch.Patches
{
	/// <summary>Registers null-safe MapCheats in SRDebugger and toggles the in-game DebugPanel from any scene.</summary>
	/// <remarks>
	/// Registering vanilla <c>DefaultContainer</c> broke Ctrl+Shift+F3: Options reads every
	/// property on open, and <c>DarknessLevel</c> NREs when <c>MetagameManager</c> is missing
	/// (title / atlas / menus). Pinning the console is runtime-only and is not saved.
	/// Registration tracks the specific <c>OptionsServiceImpl</c> instance it last succeeded
	/// against (1.0.19), not a one-shot flag: <c>SRDebugService</c>'s own constructor can NRE
	/// right after ours runs (SRDebugger's own bug, at game boot), which discards that
	/// instance and leaves a fresh one with no container once Options actually opens. A
	/// permanent flag would skip the retry hooks (ctor postfix, trigger-start postfix,
	/// hotkey) forever after the first, doomed instance.
	/// </remarks>
	internal static class VanillaCheatsPatch
	{
		private static readonly LokrPatchCheatOptions CheatOptions = new LokrPatchCheatOptions();
		private static OptionsServiceImpl registeredInstance;
		private static int lastToggleFrame = -1;

		/// <summary>Adds the safe cheat options as soon as SRDebugger's options service exists.</summary>
		[HarmonyPatch(typeof(OptionsServiceImpl), MethodType.Constructor)]
		private static class OptionsCtorPatch
		{
			private static void Postfix(OptionsServiceImpl __instance)
			{
				RegisterWith(__instance);
			}
		}

		/// <summary>Retries registration on scenes that spawn the SRDebugger trigger.</summary>
		[HarmonyPatch(typeof(SRDebuggerTriggerHelper), "Start")]
		private static class TriggerStartPatch
		{
			private static void Postfix()
			{
				EnsureCheatOptions();
			}
		}

		/// <summary>Polls the debug-panel chord from the game's input Update.</summary>
		[HarmonyPatch(typeof(InputManagerBehaviour), "Update")]
		private static class InputPollPatch
		{
			private static void Postfix()
			{
				PollDebugPanelHotkey();
			}
		}

		/// <summary>Polls the debug-panel chord from SRDebugger's shortcut listener as a Proton fallback.</summary>
		[HarmonyPatch(typeof(KeyboardShortcutListenerService), "Update")]
		private static class ShortcutPollPatch
		{
			private static void Postfix()
			{
				PollDebugPanelHotkey();
			}
		}

		/// <summary>Adds the null-safe MapCheats container to SRDebugger Options if needed.</summary>
		internal static void EnsureCheatOptions()
		{
			if (SRDebug.Instance == null)
			{
				return;
			}

			RegisterWith(null);
		}

		private static void RegisterWith(OptionsServiceImpl optionsService)
		{
			OptionsServiceImpl target = optionsService ?? Service.Options as OptionsServiceImpl;
			if (target == null)
			{
				return;
			}

			if (ReferenceEquals(target, registeredInstance))
			{
				return;
			}

			registeredInstance = target;

			try
			{
				target.AddContainer(CheatOptions);
				LokrPatchPlugin.Log.LogInfo(
					"Registered null-safe MapCheats in SRDebugger Options (DarknessLevel / DarknessCounter).");
			}
			catch (Exception ex)
			{
				LokrPatchPlugin.Log.LogWarning("SROptions cheat registration: " + ex.Message);
			}
		}

		/// <summary>Checks the configured debug-panel chord. Safe to call from any Update.</summary>
		internal static void PollDebugPanelHotkey()
		{
			if (!HotkeyDown())
			{
				return;
			}

			int frame = Time.frameCount;
			if (lastToggleFrame == frame)
			{
				return;
			}

			lastToggleFrame = frame;
			ToggleDebugPanel();
		}

		private static bool HotkeyDown()
		{
			if (LokrPatchPlugin.ToggleDebugPanelKey == null
				|| !Input.GetKeyDown(LokrPatchPlugin.ToggleDebugPanelKey.Value))
			{
				return false;
			}

			bool controlHeld = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
			bool shiftHeld = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
			bool altHeld = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
			return controlHeld == LokrPatchPlugin.ToggleDebugPanelControl.Value
				&& shiftHeld == LokrPatchPlugin.ToggleDebugPanelShift.Value
				&& altHeld == LokrPatchPlugin.ToggleDebugPanelAlt.Value;
		}

		/// <summary>Toggles <c>DEBUG_PANEL_ENABLED</c> and shows or hides the vanilla DebugPanel when this scene has one.</summary>
		internal static void ToggleDebugPanel()
		{
			bool enable = !CheatDebugController.DEBUG_PANEL_ENABLED;
			CheatDebugController.DEBUG_PANEL_ENABLED = enable;

			DebugPanelController panel = DebugPanelController.GetDebugPanel();
			if (panel == null)
			{
				LokrPatchPlugin.Log.LogInfo(
					"Debug panel cheats " + (enable ? "on" : "off") + " (no DebugPanel in this scene).");
				return;
			}

			if (panel.visibilityButton != null)
			{
				panel.visibilityButton.gameObject.SetActive(enable);
			}

			if (panel.rootContent != null)
			{
				panel.rootContent.SetActive(enable);
			}

			LokrPatchPlugin.Log.LogInfo("Debug panel cheats " + (enable ? "on" : "off") + ".");
		}

		/// <summary>Toggles SRDebugger Options — same as vanilla Ctrl+Shift+F3, via <see cref="LokrModAPI.Input.GameInputPoll"/>.</summary>
		internal static void ToggleSrDebuggerOptions()
		{
			EnsureCheatOptions();
			if (SRDebug.Instance == null)
			{
				LokrPatchPlugin.Log.LogWarning("SRDebugger Options hotkey: SRDebug.Instance is null.");
				return;
			}

			try
			{
				LogRegisteredOptions();
				DefaultTabs tab = DefaultTabs.Options;
				DefaultTabs? activeTab = Service.Panel.ActiveTab;
				if (Service.Panel.IsVisible && activeTab != null && activeTab.Value == tab)
				{
					SRDebug.Instance.HideDebugPanel();
					LokrPatchPlugin.Log.LogInfo("SRDebugger Options closed (GameInputPoll).");
					return;
				}

				SRDebug.Instance.ShowDebugPanel(tab, true);
				LokrPatchPlugin.Log.LogInfo("SRDebugger Options opened (GameInputPoll).");
			}
			catch (Exception ex)
			{
				LokrPatchPlugin.Log.LogWarning("SRDebugger Options hotkey failed: " + ex.Message);
			}
		}

		/// <summary>Logs the categories and option names SRDebugger currently knows about.</summary>
		private static void LogRegisteredOptions()
		{
			if (Service.Options == null || Service.Options.Options == null)
			{
				LokrPatchPlugin.Log.LogWarning("SRDebugger Options service is missing.");
				return;
			}

			string summary = string.Join(
				" | ",
				Service.Options.Options
					.GroupBy(option => option.Category)
					.Select(group => group.Key + ": " + string.Join(", ", group.Select(option => option.Name).ToArray()))
					.ToArray());
			LokrPatchPlugin.Log.LogInfo("SRDebugger option categories: " + summary);
		}
	}

	/// <summary>SRDebugger Options bag whose getters never touch a missing metagame.</summary>
	internal sealed class LokrPatchCheatOptions
	{
		/// <summary>Current darkness band (0-5). 0 when not on a map.</summary>
		[Category("MapCheats")]
		public int DarknessLevel
		{
			get
			{
				IMapManager map = TryMap();
				return map == null ? 0 : map.DarknessLevel;
			}
			set
			{
				IMapManager map = TryMap();
				if (map != null)
				{
					map.DarknessLevel = value;
				}
			}
		}

		/// <summary>Progress inside the current darkness band. 0 when not on a map.</summary>
		[Category("MapCheats")]
		public int DarknessCounter
		{
			get
			{
				IMapManager map = TryMap();
				return map == null ? 0 : map.DarknessCounter;
			}
			set
			{
				IMapManager map = TryMap();
				if (map != null)
				{
					map.DarknessCounter = value;
				}
			}
		}

		/// <summary>Vanilla map skip-fight / dice-reroll toolbar flag.</summary>
		[Category("MapCheats")]
		public bool ChallengeCheats
		{
			get
			{
				return SROptions.Current != null && SROptions.Current.DefaultContainer != null
					&& SROptions.Current.DefaultContainer.ChallengeCheats;
			}
			set
			{
				if (SROptions.Current != null && SROptions.Current.DefaultContainer != null)
				{
					SROptions.Current.DefaultContainer.ChallengeCheats = value;
				}
			}
		}

		/// <summary>Same toggle as Ctrl+Shift+F8 (Lab Sandbox debug panel flag).</summary>
		[Category("MapCheats")]
		public void ToggleDebugPanel()
		{
			VanillaCheatsPatch.ToggleDebugPanel();
		}

		private static IMapManager TryMap()
		{
			try
			{
				MetagameManager metagame = MetagameManager.instance;
				return metagame == null ? null : metagame.MapManager;
			}
			catch (Exception)
			{
				return null;
			}
		}
	}
}
