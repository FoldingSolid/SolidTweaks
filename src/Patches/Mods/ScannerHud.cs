using System;
using UnityEngine;
using UnityEngine.UI;

namespace SolidPatches.Patches.Mods
{
    // Only borrow visual assets. Cloning BatteryUI would also register a second gameplay singleton.
    internal sealed class ScannerHud : MonoBehaviour
    {
        private Color accent;
        private Color empty;

        private CanvasGroup meter;
        private RawImage[] cells;
        private Image ring;
        private RechargeStyle style;
        private Func<float> remaining;
        private float duration, readyAt;

        private static RectTransform Rect(string name, Transform parent, float w, float h, float x = 0, float y = 0)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.sizeDelta = new Vector2(w, h);
            rect.anchoredPosition = new Vector2(x, y);
            return rect;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        internal static ScannerHud Create(Transform parent)
        {
            var root = Rect("SolidPatches Scanner", parent, 0, 0);
            Stretch(root);
            return root.gameObject.AddComponent<ScannerHud>();
        }

        internal void Play(RechargeStyle next, RechargePosition position, float seconds, Func<float> getRemaining, Color tint)
        {
            duration = Mathf.Max(seconds, 0f);
            remaining = getRemaining;
            readyAt = -1f;
            if (duration <= 0f) next = RechargeStyle.None;

            if (tint != accent || next != style || (next != RechargeStyle.None && !meter))
            {
                if (meter)
                {
                    meter.gameObject.SetActive(false);
                    Destroy(meter.gameObject);
                }
                meter = null;
                ring = null;
                cells = null;
                style = next;
                accent = tint;
                empty = Color.Lerp(new Color32(14, 20, 24, 255), tint, 0.21f);
                if (next != RechargeStyle.None)
                {
                    var root = Rect("Scan recharge", transform, 0, 0);
                    meter = root.gameObject.AddComponent<CanvasGroup>();
                    meter.interactable = meter.blocksRaycasts = false;
                    if (next != RechargeStyle.OverchargeRing || !BuildRing()) BuildBattery();
                }
            }
            if (meter)
            {
                // Reposition a reused meter too. The ring can fall back to the battery.
                var rect = (RectTransform)meter.transform;
                float inset = 5f + (ring ? 11f : 5f);
                var (anchor, offset) = position switch
                {
                    RechargePosition.Bottom => (0f, inset),
                    RechargePosition.NearCursor => (0.5f, -42f),
                    _ => (1f, -inset)
                };
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, anchor);
                rect.anchoredPosition = new Vector2(0f, offset);
                meter.gameObject.SetActive(true);
            }
            enabled = true;
            Update();
        }

        private static RawImage Part(RectTransform rect, RawImage source, Color tint)
        {
            var part = rect.gameObject.AddComponent<RawImage>();
            part.raycastTarget = false;
            if (source)
            {
                part.texture = source.texture;
                part.uvRect = source.uvRect;
            }
            part.color = tint;
            return part;
        }

        private void BuildBattery()
        {
            var visual = BatteryUI.instance ? BatteryUI.instance.batteryVisualLogic : null;
            var prefab = visual && visual.batteryBarPrefab ? visual.batteryBarPrefab.GetComponent<RawImage>() : null;
            var border = visual ? visual.batteryBorderMain : null;
            var parent = meter.transform;
            int count = visual && visual.batteryBars > 0 ? Mathf.Clamp(visual.batteryBars, 4, 16) : 8;
            float width = count * 4 + 4;
            Part(Rect("Shadow", parent, width, 10, 1, -1), visual ? visual.batteryBorderShadow : null, Color.black);
            Part(Rect("Frame", parent, width, 10), border, accent);
            Part(Rect("Well", parent, width - 2, 8), visual ? visual.batteryBackground : null, new Color32(6, 18, 24, 255));
            if (!border || !border.texture) Part(Rect("Cap", parent, 2, 4, width / 2 + 1), null, accent);
            cells = new RawImage[count];
            for (int i = 0; i < count; i++)
                cells[i] = Part(Rect("Cell", parent, 3, 6, (i - (count - 1) * 0.5f) * 4f), prefab, empty);
        }

        private bool BuildRing()
        {
            var source = GetComponentInParent<HUDCanvas>().GetComponentInChildren<OverchargeRoundBarUI>(true);
            if (!source) source = UnityEngine.Object.FindFirstObjectByType<OverchargeRoundBarUI>(FindObjectsInactive.Include);
            if (!source || !source.roundBar || !source.roundBar.sprite)
            {
                Plugin.LogVerbose("Overcharge ring unavailable. Using the battery meter.");
                return false;
            }
            var track = Rect("Track", meter.transform, 22, 22).gameObject.AddComponent<Image>();
            track.sprite = source.roundBarBG && source.roundBarBG.sprite ? source.roundBarBG.sprite : source.roundBar.sprite;
            track.color = empty;
            track.raycastTarget = false;
            ring = Rect("Charge", meter.transform, 22, 22).gameObject.AddComponent<Image>();
            ring.sprite = source.roundBar.sprite;
            ring.type = Image.Type.Filled;
            ring.fillMethod = source.roundBar.fillMethod;
            ring.fillOrigin = source.roundBar.fillOrigin;
            ring.fillClockwise = source.roundBar.fillClockwise;
            ring.raycastTarget = false;
            return true;
        }

        private void Update()
        {
            float now = Time.time;
            if (meter && meter.gameObject.activeSelf)
            {
                float left = remaining();
                float charge = Mathf.Clamp01(1f - left / duration);
                var tint = left <= 0f ? Color.Lerp(accent, Color.white, 0.3f) : accent;
                if (ring)
                {
                    ring.fillAmount = charge;
                    ring.color = tint;
                }
                else if (cells != null)
                {
                    for (int i = 0; i < cells.Length; i++)
                        cells[i].color = Color.Lerp(empty, tint, charge * cells.Length - i);
                }

                if (left <= 0f && readyAt < 0f) readyAt = now;
                meter.alpha = readyAt < 0f ? 1f : Mathf.Clamp01((readyAt + 0.8f - now) / 0.35f);
                if (meter.alpha <= 0f) meter.gameObject.SetActive(false);
            }
            if (!meter || !meter.gameObject.activeSelf) enabled = false;
        }
    }
}
