using System;
using HarmonyLib;
using Ironhide.Legends.Model.Metagame;
using Ironhide.Legends.View.Game.Units;

namespace LokrPatch.Patches
{
	/// <summary>Skips cinematic helper calls whose unit view is null so a missing <c>cinematicId</c> cannot abort the sequence (and leave skip-fade stuck on black).</summary>
	/// <remarks>
	/// Base-game bug (see docs/api/base-game/Ironhide/Legends/Model/Metagame/CinematicHelper.html
	/// remarks: "Missing cinematic ids usually warn+null then NullReferenceException on .GetUnit()").
	/// <c>FindCinematicUnit</c>/<c>FindCinematicUnitOptional</c> already log a warning and return null
	/// when a <c>cinematicId</c> string doesn't resolve to a live unit; several I-methods then
	/// dereference that null with no check. The generated CinematicItem wrappers still set
	/// <c>isDone</c> after calling the I-method regardless of what it does internally, so skipping
	/// the body here lets the rest of the cinematic sequence continue rather than aborting the
	/// whole thing.
	///
	/// Confirmed in-game 2026-08-17 against a real campaign fight
	/// (docs/roadmaps/started/vanilla-encounter-edit.md Phase 5): a locked room's OnStart cinematic
	/// referencing a decoration's cinematicId the Lab import doesn't preserve (see
	/// docs/roadmaps/not-started/encounter-fidelity-gaps.md item 2) hit exactly this NRE on
	/// <c>OverrideAnimationI</c>. Disabling LevelManager.runCinematics entirely was tried first as a
	/// workaround and made things worse -- it also silently skipped whatever normally dismisses the
	/// campaign fight loading screen, producing the same infinite-loading symptom already tracked in
	/// docs/issues/resolved/campaign-fight-loading-stuck.md. This narrower fix lets cinematics run
	/// (and the loading screen dismiss normally) while only no-op'ing the one broken step, so
	/// runCinematics no longer needs to be touched at all.
	///
	/// 2026-08-24: the same family on <c>PlayInstantAnimation</c> (both overloads) plus a Finalizer
	/// on <c>CinematicItemLuaInstant.Run</c>. Skipping WolfRoad's opening cinematic fades the skip
	/// overlay to black, then remaining Instant Lua looks up <c>wulf02</c>/<c>wulf04</c>; a null
	/// view NREs inside Instant, aborts <c>RunCinematicCoroutine</c> before <c>FinishSkip</c>, and
	/// the fade never comes back. Swallowing that Instant throw lets FinishSkip run.
	/// </remarks>
	[HarmonyPatch(typeof(CinematicHelper), nameof(CinematicHelper.OverrideAnimationI))]
	internal static class CinematicOverrideAnimationNullUnitPatch
	{
		/// <summary>No-ops <c>OverrideAnimationI</c> when the resolved unit view is null.</summary>
		private static bool Prefix(UnitViewComponent unitView, string animation)
		{
			return SkipIfNull(unitView, "OverrideAnimationI", animation);
		}

		/// <summary>Returns true to run the original when <paramref name="unitView"/> is live; otherwise logs and skips.</summary>
		private static bool SkipIfNull(UnitViewComponent unitView, string method, string animation)
		{
			if (unitView != null)
			{
				return true;
			}

			LokrPatchPlugin.Log.LogWarning(
				"CinematicHelper." + method + ": unitView is null (unresolved cinematicId) for animation '"
				+ animation + "'; skipped.");
			return false;
		}

		/// <summary>No-ops the two-arg Instant animation when the view is null.</summary>
		[HarmonyPatch(typeof(CinematicHelper), nameof(CinematicHelper.PlayInstantAnimation), typeof(UnitViewComponent), typeof(string))]
		private static class PlayInstantAnimationPatch
		{
			/// <summary>Prefix skip when <paramref name="unitViewComponent"/> is null.</summary>
			private static bool Prefix(UnitViewComponent unitViewComponent, string anim)
			{
				return SkipIfNull(unitViewComponent, "PlayInstantAnimation", anim);
			}
		}

		/// <summary>No-ops the Instant animation-plus-fx overload when the view is null.</summary>
		[HarmonyPatch(typeof(CinematicHelper), nameof(CinematicHelper.PlayInstantAnimation), typeof(UnitViewComponent), typeof(string), typeof(string))]
		private static class PlayInstantAnimationFxPatch
		{
			/// <summary>Prefix skip when <paramref name="unitViewComponent"/> is null.</summary>
			private static bool Prefix(UnitViewComponent unitViewComponent, string anim)
			{
				return SkipIfNull(unitViewComponent, "PlayInstantAnimation", anim);
			}
		}

		/// <summary>Lets <c>RunCinematicCoroutine</c> reach <c>FinishSkip</c> when Instant Lua still throws after the helper guards.</summary>
		[HarmonyPatch(typeof(CinematicItemLuaInstant), nameof(CinematicItemLuaInstant.Run))]
		private static class LuaInstantRunGuard
		{
			/// <summary>Swallows an Instant-step exception so skip-fade can dismiss instead of sticking at alpha 1.</summary>
			[HarmonyFinalizer]
			private static Exception Finalizer(Exception __exception)
			{
				if (__exception == null)
				{
					return null;
				}

				LokrPatchPlugin.Log.LogWarning(
					"CinematicItemLuaInstant.Run threw; continuing so the cinematic runner can finish. "
					+ __exception.GetType().Name + ": " + __exception.Message);
				return null;
			}
		}
	}
}
