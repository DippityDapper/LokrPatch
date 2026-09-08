using System;
using System.Collections.Generic;
using HarmonyLib;
using Ironhide.Legends.Model.Metagame;
using Ironhide.Legends.Model.Metagame.Map;
using Ironhide.Legends.View.Map.Screens.Darkness;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LokrPatch.Patches
{
	/// <summary>Spawns a map <see cref="DarknessBar"/> (missing from every shipped scene) and makes <c>OpenPanel</c> show it.</summary>
	/// <remarks>
	/// The C# class and Lua <c>PunchEye</c> / <c>ChangeDarkness</c> path shipped; the
	/// GameObject did not (AssetStudio: <c>krlegendsmap_roguelike</c> has <c>StarsBar</c>
	/// under MapHeroBar and no DarknessBar MonoScript). Vanilla OpenPanel also
	/// <c>SetActive(false)</c>, so perk-panel restore would hide a spawned bar.
	/// Procedural sprites because no darkness HUD art exists in the bundles.
	/// </remarks>
	internal static class DarknessBarMapHudPatch
	{
		[HarmonyPatch(typeof(StarsBar), "Start")]
		private static class SpawnOnMapPatch
		{
			/// <summary>Builds the bar once the map HUD canvas exists.</summary>
			private static void Postfix(StarsBar __instance)
			{
				DarknessBarMapHud.Ensure(__instance);
			}
		}

		[HarmonyPatch(typeof(DarknessBar), "OpenPanel")]
		private static class OpenPanelPatch
		{
			/// <summary>Activates bar content. Vanilla OpenPanel hid it.</summary>
			private static bool Prefix(DarknessBar __instance)
			{
				if (__instance.content != null)
				{
					__instance.content.gameObject.SetActive(true);
				}

				return false;
			}
		}
	}

	/// <summary>Builds the missing campaign-map darkness HUD under the map SafeArea.</summary>
	internal static class DarknessBarMapHud
	{
		internal const float TopPadding = 32f;
		internal const float BarWidth = 280f;
		internal const float BarHeight = 48f;
		internal const float FillMaxWidth = 110f;
		internal const float FillHeight = 14f;
		internal const float EyeSize = 36f;

		/// <summary>Parents a DarknessBar to the map SafeArea when the scene has none.</summary>
		internal static void Ensure(StarsBar starsBar)
		{
			if (starsBar == null || UnityEngine.Object.FindObjectOfType<DarknessBar>() != null)
			{
				return;
			}

			try
			{
				Spawn(starsBar);
			}
			catch (Exception ex)
			{
				LokrPatchPlugin.Log.LogWarning("DarknessBar map HUD spawn failed: " + ex.Message);
			}
		}

		private static void Spawn(StarsBar starsBar)
		{
			Transform parent = FindSafeArea(starsBar.transform);
			if (parent == null)
			{
				Canvas canvas = starsBar.GetComponentInParent<Canvas>();
				parent = canvas != null ? canvas.transform : starsBar.transform.parent;
			}

			if (parent == null)
			{
				throw new InvalidOperationException("no map canvas parent");
			}

			GameObject root = new GameObject("DarknessBar", typeof(RectTransform));
			root.layer = parent.gameObject.layer;
			root.transform.SetParent(parent, false);
			root.transform.SetAsLastSibling();

			RectTransform rootRt = (RectTransform)root.transform;
			rootRt.anchorMin = new Vector2(0.5f, 1f);
			rootRt.anchorMax = new Vector2(0.5f, 1f);
			rootRt.pivot = new Vector2(0.5f, 1f);
			rootRt.sizeDelta = new Vector2(BarWidth, BarHeight);
			rootRt.anchoredPosition = new Vector2(0f, -TopPadding);

			GameObject content = new GameObject("Content", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
			content.layer = root.layer;
			content.transform.SetParent(root.transform, false);
			Stretch((RectTransform)content.transform);
			Image hit = content.GetComponent<Image>();
			hit.sprite = MakeSolidSprite(Color.white);
			hit.color = new Color(0f, 0f, 0f, 0.01f);

			Sprite fillSprite = MakeSolidSprite(Color.white);
			Image track = MakeImage(content.transform, "Track", fillSprite);
			Stretch(track.rectTransform, 8f, 14f);
			track.color = new Color(0.18f, 0.12f, 0.2f, 0.92f);
			track.raycastTarget = false;

			Image left = MakeFilledBar(content.transform, "BarLeft", fillSprite, true);
			Image right = MakeFilledBar(content.transform, "BarRight", fillSprite, false);
			RectTransform leftRt = left.rectTransform;
			RectTransform rightRt = right.rectTransform;

			List<Sprite> eyeSprites = new List<Sprite>(6);
			for (int i = 0; i < 6; i++)
			{
				eyeSprites.Add(MakeEyeSprite(i));
			}

			Image eye = MakeImage(content.transform, "Eye", eyeSprites[0]);
			eye.raycastTarget = false;
			RectTransform eyeRt = eye.rectTransform;
			eyeRt.anchorMin = new Vector2(0.5f, 0.5f);
			eyeRt.anchorMax = new Vector2(0.5f, 0.5f);
			eyeRt.pivot = new Vector2(0.5f, 0.5f);
			eyeRt.anchoredPosition = Vector2.zero;
			eyeRt.sizeDelta = new Vector2(EyeSize, EyeSize);

			DarknessBar bar = root.AddComponent<DarknessBar>();
			bar.content = content.transform;
			bar.barLeft = leftRt;
			bar.barRight = rightRt;
			bar.eye = eye;
			bar.eyes = eyeSprites;
			bar.maxWidth = FillMaxWidth;

			TextMeshProUGUI label = MakeLevelLabel(content.transform, starsBar);
			bar.darknessLevelText = label;

			DarknessBarRuntimeHost host = root.AddComponent<DarknessBarRuntimeHost>();
			host.Bar = bar;
			host.LeftFill = left;
			host.RightFill = right;
			List<Sprite> owned = new List<Sprite>(eyeSprites) { hit.sprite, fillSprite };
			host.OwnedSprites = owned.ToArray();

			content.SetActive(true);
			LokrPatchPlugin.Log.LogInfo("DarknessBar map HUD spawned at top center.");
		}

		private static Transform FindSafeArea(Transform start)
		{
			for (Transform t = start; t != null; t = t.parent)
			{
				if (t.name == "SafeArea")
				{
					return t;
				}
			}

			return null;
		}

		private static void Stretch(RectTransform rt, float xInset = 0f, float yInset = 0f)
		{
			rt.anchorMin = Vector2.zero;
			rt.anchorMax = Vector2.one;
			rt.pivot = new Vector2(0.5f, 0.5f);
			rt.offsetMin = new Vector2(xInset, yInset);
			rt.offsetMax = new Vector2(-xInset, -yInset);
		}

		private static Image MakeFilledBar(Transform parent, string name, Sprite sprite, bool growLeft)
		{
			Image image = MakeImage(parent, name, sprite);
			image.color = new Color(0.82f, 0.22f, 0.55f, 1f);
			image.raycastTarget = false;
			RectTransform rt = image.rectTransform;
			rt.anchorMin = new Vector2(0.5f, 0.5f);
			rt.anchorMax = new Vector2(0.5f, 0.5f);
			rt.pivot = growLeft ? new Vector2(1f, 0.5f) : new Vector2(0f, 0.5f);
			float offset = EyeSize * 0.5f + 6f;
			rt.anchoredPosition = new Vector2(growLeft ? -offset : offset, 0f);
			rt.sizeDelta = new Vector2(0f, FillHeight);
			return image;
		}

		private static TextMeshProUGUI MakeLevelLabel(Transform parent, StarsBar starsBar)
		{
			GameObject labelGo = new GameObject("Level", typeof(RectTransform));
			labelGo.layer = parent.gameObject.layer;
			labelGo.transform.SetParent(parent, false);
			RectTransform labelRt = (RectTransform)labelGo.transform;
			labelRt.anchorMin = new Vector2(1f, 0.5f);
			labelRt.anchorMax = new Vector2(1f, 0.5f);
			labelRt.pivot = new Vector2(0f, 0.5f);
			labelRt.anchoredPosition = new Vector2(8f, 0f);
			labelRt.sizeDelta = new Vector2(72f, BarHeight);
			TextMeshProUGUI label = labelGo.AddComponent<TextMeshProUGUI>();
			if (starsBar != null && starsBar.text != null)
			{
				label.font = starsBar.text.font;
				label.fontSharedMaterial = starsBar.text.fontSharedMaterial;
			}

			label.fontSize = 22f;
			label.alignment = TextAlignmentOptions.MidlineLeft;
			label.color = new Color(1f, 0.9f, 0.45f, 1f);
			label.outlineWidth = 0.35f;
			label.outlineColor = Color.black;
			label.raycastTarget = false;
			label.text = "0";
			return label;
		}

		private static Image MakeImage(Transform parent, string name, Sprite sprite)
		{
			GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
			go.layer = parent.gameObject.layer;
			go.transform.SetParent(parent, false);
			Image image = go.GetComponent<Image>();
			image.sprite = sprite;
			return image;
		}

		private static Sprite MakeSolidSprite(Color color)
		{
			Texture2D texture = new Texture2D(1, 1, TextureFormat.RGBA32, false)
			{
				filterMode = FilterMode.Point,
				wrapMode = TextureWrapMode.Clamp,
				name = "LokrPatchDarknessSolid"
			};
			texture.SetPixel(0, 0, color);
			texture.Apply(false, false);
			return Sprite.Create(texture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
		}

		private static Sprite MakeEyeSprite(int level)
		{
			const int size = 64;
			Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
			{
				filterMode = FilterMode.Bilinear,
				wrapMode = TextureWrapMode.Clamp,
				name = "LokrPatchDarknessEye" + level
			};
			Color[] pixels = new Color[size * size];
			float cx = (size - 1) * 0.5f;
			float cy = (size - 1) * 0.5f;
			float outer = size * 0.46f;
			float iris = size * (0.22f + 0.035f * level);
			float pupil = size * (0.08f + 0.022f * level);
			Color irisColor = Color.Lerp(
				new Color(0.85f, 0.72f, 0.22f, 1f),
				new Color(0.28f, 0.04f, 0.08f, 1f),
				level / 5f);
			for (int y = 0; y < size; y++)
			{
				for (int x = 0; x < size; x++)
				{
					float dx = x - cx;
					float dy = y - cy;
					float d = Mathf.Sqrt(dx * dx + dy * dy);
					Color pixel;
					if (d > outer)
					{
						pixel = Color.clear;
					}
					else if (d > iris)
					{
						pixel = Color.white;
					}
					else if (d > pupil)
					{
						pixel = irisColor;
					}
					else
					{
						pixel = Color.black;
					}

					if (d > outer - 1.5f && d <= outer)
					{
						pixel.a *= (outer - d) / 1.5f;
					}

					pixels[y * size + x] = pixel;
				}
			}

			texture.SetPixels(pixels);
			texture.Apply(false, false);
			return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
		}
	}

	/// <summary>Writes the darkness level label, sizes the fill from counter/width, and frees procedural sprites when the map unloads.</summary>
	/// <remarks>
	/// Vanilla <c>DarknessBar.Update</c> already sets <c>sizeDelta</c> from that ratio.
	/// An earlier <c>Image.Type.Filled</c> pass stretched the rect back to full width;
	/// a 1x1 sprite does not clip, so the bar looked maxed at level 0.
	/// </remarks>
	internal sealed class DarknessBarRuntimeHost : MonoBehaviour
	{
		/// <summary>The vanilla bar this host keeps in sync.</summary>
		internal DarknessBar Bar;

		/// <summary>Left fill Image. Width is the current band's counter/width ratio.</summary>
		internal Image LeftFill;

		/// <summary>Right fill Image. Same width math as <see cref="LeftFill"/>.</summary>
		internal Image RightFill;

		/// <summary>Sprites created for this HUD instance.</summary>
		internal Sprite[] OwnedSprites;

		private void LateUpdate()
		{
			if (Bar == null)
			{
				return;
			}

			MetagameManager metagame = MetagameManager.instance;
			if (metagame == null || metagame.MapManager == null)
			{
				return;
			}

			float fill = FillRatio(metagame.MapManager);
			ApplyFill(LeftFill, fill);
			ApplyFill(RightFill, fill);

			if (Bar.darknessLevelText != null)
			{
				Bar.darknessLevelText.text = metagame.MapManager.DarknessLevel.ToString();
			}
		}

		/// <summary>Share of the current darkness band, or full when the last (zero-width) band is active.</summary>
		private static float FillRatio(IMapManager map)
		{
			int width = map.DarknessLevelWidth;
			if (width > 0)
			{
				return Mathf.Clamp01((float)map.DarknessCounter / width);
			}

			int[] bands = map.DarknessLevels;
			bool atMax = bands != null && bands.Length > 0 && map.DarknessLevel >= bands.Length - 1;
			return atMax ? 1f : 0f;
		}

		private static void ApplyFill(Image image, float fill)
		{
			if (image == null)
			{
				return;
			}

			image.rectTransform.sizeDelta = new Vector2(
				DarknessBarMapHud.FillMaxWidth * fill,
				DarknessBarMapHud.FillHeight);
		}

		private void OnDestroy()
		{
			if (OwnedSprites == null)
			{
				return;
			}

			for (int i = 0; i < OwnedSprites.Length; i++)
			{
				Sprite sprite = OwnedSprites[i];
				if (sprite == null)
				{
					continue;
				}

				if (sprite.texture != null)
				{
					UnityEngine.Object.Destroy(sprite.texture);
				}

				UnityEngine.Object.Destroy(sprite);
			}

			OwnedSprites = null;
		}
	}
}
