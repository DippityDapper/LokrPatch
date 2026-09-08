using System.Collections.Generic;
using HarmonyLib;
using Ironhide.Legends.Model.Metagame;
using Ironhide.Legends.Model.Metagame.Map;
using Ironhide.Legends.Model.Metagame.Map.Quests;
using Ironhide.Legends.View.Map;
using Ironhide.Legends.View.Map.Screens.Darkness;
using UnityEngine;

namespace LokrPatch.Patches
{
	/// <summary>Assigns the shipped darkness Lua globals that every adventure's <c>globalQuests</c> list comments out.</summary>
	/// <remarks>
	/// <c>darkness_cost</c> / <c>darkness_effects</c> / <c>check_darkness_rising</c> still
	/// register via <c>helper.AddQuest</c>, but live adventure configs never create a
	/// <c>MapQuestStatus</c> for them. <c>DispatchEvent("afterProcessingNode")</c> iterates
	/// statuses, not definitions, so walking nodes never called <c>ChangeDarkness</c>.
	/// Inject after map Start so both new runs and mid-adventure saves pick them up;
	/// skip the metagame-transition early-return (no map spawned).
	/// </remarks>
	[HarmonyPatch(typeof(NewMapManagerComponent), "Start")]
	internal static class DarknessGlobalQuestsPatch
	{
		/// <summary>Lua quest ids that every adventure comments out of <c>globalQuests</c>.</summary>
		internal static readonly string[] QuestIds =
		{
			"darkness_cost",
			"check_darkness_rising",
			"darkness_effects"
		};

		/// <summary>Creates missing darkness global quest statuses after the map is live.</summary>
		private static void Postfix(NewMapManagerComponent __instance)
		{
			if (__instance == null || __instance.map == null)
			{
				return;
			}

			EnsureAssigned();
		}

		/// <summary>Adds a status for each darkness global whose Lua definition is loaded and not already present.</summary>
		internal static void EnsureAssigned()
		{
			MetagameManager metagame = MetagameManager.instance;
			if (metagame == null || metagame.MapManager == null)
			{
				return;
			}

			IMapManager map = metagame.MapManager;
			List<string> added = new List<string>();
			for (int i = 0; i < QuestIds.Length; i++)
			{
				if (EnsureOne(map, QuestIds[i]))
				{
					added.Add(QuestIds[i]);
				}
			}

			if (added.Count > 0)
			{
				LokrPatchPlugin.Log.LogInfo(
					"Assigned global darkness quests: " + string.Join(", ", added.ToArray()));
			}
		}

		private static bool EnsureOne(IMapManager map, string questName)
		{
			if (HasStatus(map, questName))
			{
				return false;
			}

			MapQuestDefinition definition = map.GetMapQuestDefinition(questName);
			if (definition == null)
			{
				LokrPatchPlugin.Log.LogWarning(
					"Darkness global quest '" + questName + "' has no loaded definition; skipped.");
				return false;
			}

			MapQuestStatus status = MapQuestStatus.Create(questName, null);
			map.AddQuestStatus(status);
			if (status.quest == null)
			{
				LokrPatchPlugin.Log.LogWarning(
					"Darkness global quest '" + questName + "' status bound no definition; skipped QuestAssigned.");
				return false;
			}

			map.QuestAssigned(definition);
			if (definition.added != null)
			{
				definition.added(status);
			}

			return true;
		}

		private static bool HasStatus(IMapManager map, string questName)
		{
			List<MapQuestStatus> statuses = map.GetAllQuestStatuses();
			if (statuses == null)
			{
				return false;
			}

			for (int i = 0; i < statuses.Count; i++)
			{
				MapQuestStatus status = statuses[i];
				if (status != null && status.questName == questName)
				{
					return true;
				}
			}

			return false;
		}
	}

	/// <summary>Spawns the map darkness HUD if Lua asks for it before <c>StarsBar.Start</c>.</summary>
	[HarmonyPatch(typeof(CinematicMapHelper), nameof(CinematicMapHelper.DarknessBar))]
	internal static class DarknessBarLookupPatch
	{
		/// <summary>Ensures a bar exists so <c>PunchEye</c> does not NRE on a null FindObjectOfType result.</summary>
		private static void Postfix(ref DarknessBar __result)
		{
			if (__result != null)
			{
				return;
			}

			DarknessBarMapHud.Ensure(Object.FindObjectOfType<StarsBar>());
			__result = Object.FindObjectOfType<DarknessBar>();
		}
	}
}
