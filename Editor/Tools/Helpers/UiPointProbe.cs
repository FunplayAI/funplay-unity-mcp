// Copyright (C) Funplay. Licensed under MIT.
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Funplay.Editor.Tools.Helpers
{
    // A render point is not necessarily a valid EventSystem position. In particular,
    // GraphicRaycaster clips primary overlay hits to Screen before testing graphics.
    // Take one sample for observation and dispatch; never try a second scaled point.
    internal sealed class UiPointProbe
    {
        internal readonly List<RaycastResult> Hits = new List<RaycastResult>();
        internal readonly PointerEventData Pointer;
        internal readonly GameObject Receiver;
        internal readonly string Error;
        internal readonly object Evidence;
        internal readonly int ScreenWidth, ScreenHeight;
        internal GameObject Top => Hits.Count == 0 ? null : Hits[0].gameObject;

        internal UiPointProbe(VisualGeometry geometry, Vector2 point, PointerEventData.InputButton button = PointerEventData.InputButton.Left,
            GameObject inspected = null, Vector2? scroll = null)
        {
            ScreenWidth = Screen.width;
            ScreenHeight = Screen.height;
            var events = EventSystem.current;
            var frame = Time.frameCount;
            if (events != null && events.isActiveAndEnabled)
            {
                Pointer = new PointerEventData(events) {
                    position = point, pressPosition = point, button = button, scrollDelta = scroll ?? Vector2.zero };
                events.RaycastAll(Pointer, Hits);
            }
            Receiver = Handler(Top);
            var canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)
                .Where(c => c.isActiveAndEnabled && c.isRootCanvas && c.targetDisplay == 0 &&
                    c.renderMode == RenderMode.ScreenSpaceOverlay).ToArray();
            var target = inspected != null ? inspected : Top;
            var relevant = target != null ? target.GetComponentInParent<Canvas>()?.rootCanvas : null;
            bool sameSize = ScreenWidth == geometry.render_width && ScreenHeight == geometry.render_height;
            // Editor callbacks frequently report a docked window's Screen size. A
            // primary Overlay still tests the unscaled point inside the common
            // extent. Require a real hit there, not a rectangle-based guess.
            var hitCanvas = Top != null ? Top.GetComponentInParent<Canvas>()?.rootCanvas : null;
            bool confirmedOverlay = hitCanvas != null && hitCanvas.renderMode == RenderMode.ScreenSpaceOverlay &&
                hitCanvas.targetDisplay == 0 && Matches(hitCanvas.pixelRect, geometry) &&
                Hits[0].module is GraphicRaycaster && Hits[0].screenPosition == point;
            Error = !MatchesDisplay(ScreenWidth, ScreenHeight, geometry, canvases.Select(c => c.pixelRect), point, confirmedOverlay) ||
                relevant != null && relevant.targetDisplay != 0
                ? "UI_COORDINATE_MISMATCH" : Pointer == null ? "NO_EVENT_SYSTEM" : null;
            Evidence = new {
                frame, position = new { x = point.x, y = point.y },
                screen_matches_render = sameSize, unscaled_overlay_hit = confirmedOverlay,
                screen_size = new { width = ScreenWidth, height = ScreenHeight },
                render_size = new { width = geometry.render_width, height = geometry.render_height },
                canvas = Describe(relevant), overlay_count = canvases.Length,
                overlays = canvases.OrderBy(c => Matches(c.pixelRect, geometry)).Take(4).Select(Describe).ToArray(),
                hit_count = Hits.Count, top_id = Id(Top), click_receiver_id = Id(Receiver),
                inspected_id = Id(inspected), top_is_target_or_child = inspected != null && Top != null && Top.transform.IsChildOf(inspected.transform),
                target_in_chain = inspected != null && Hits.Any(hit => hit.gameObject != null && hit.gameObject.transform.IsChildOf(inspected.transform)),
                error = Error, hint = Error == "UI_COORDINATE_MISMATCH"
                    ? "Screen, render or primary overlay coordinates disagree. Inspect Game View/display, wait for layout and recapture. No scaling or fallback."
                    : null
            };
        }

        internal static bool MatchesDisplay(int width, int height, VisualGeometry g, IEnumerable<Rect> overlays,
            Vector2 point, bool confirmedOverlay) =>
            overlays.All(r => Matches(r, g)) && (width == g.render_width && height == g.render_height ||
                confirmedOverlay && point.x >= 0 && point.y >= 0 && point.x < width && point.y < height);
        private static bool Matches(Rect r, VisualGeometry g) => Mathf.Abs(r.x) < .5f && Mathf.Abs(r.y) < .5f &&
            Mathf.Abs(r.width - g.render_width) < .5f && Mathf.Abs(r.height - g.render_height) < .5f;
        private static object Describe(Canvas canvas) => canvas == null ? null : new {
            id = Id(canvas.gameObject), mode = canvas.renderMode.ToString(), display = canvas.targetDisplay,
            x = canvas.pixelRect.x, y = canvas.pixelRect.y, width = canvas.pixelRect.width, height = canvas.pixelRect.height };
        private static string Id(GameObject go) => go == null ? null : ObjectIdHelper.GetSerializableId(go);
        private static GameObject Handler(GameObject go) => go == null ? null : ExecuteEvents.GetEventHandler<IPointerClickHandler>(go);

        internal string CheckReceiver(string expectedId, bool direct, out Button button)
        {
            button = null;
            if (Error != null) return Error;
            if (expectedId != null && (Receiver == null || Id(Receiver) != expectedId)) return "UI_TARGET_MISMATCH";
            if (Hits.Count > 0 && Top == null) return "UI_TARGET_LOST";
            if (Receiver == null) return direct ? "NO_TOP_BUTTON" : null;
            if (direct || expectedId != null)
            {
                // Equal sorting keys from separate canvases can leave registration
                // order as the tie-break. It isn't a safe basis for a direct call.
                var first = Hits[0];
                foreach (var hit in Hits.Skip(1))
                    if (hit.sortingLayer == first.sortingLayer && hit.sortingOrder == first.sortingOrder &&
                        hit.depth == first.depth && Mathf.Approximately(hit.distance, first.distance) &&
                        Handler(hit.gameObject) != Receiver) return "AMBIGUOUS_UI_TARGET";
            }
            var selectable = Receiver.GetComponent<Selectable>();
            if (selectable != null && (!selectable.isActiveAndEnabled || !selectable.IsInteractable()))
                return "UI_TARGET_NOT_INTERACTABLE";
            if (!direct) return null;
            if (Pointer.button != PointerEventData.InputButton.Left) return "DIRECT_BUTTON_REQUIRES_LEFT";
            var buttons = Receiver.GetComponents<Button>();
            if (buttons.Length != 1 || !(Hits[0].module is GraphicRaycaster)) return "NO_TOP_BUTTON";
            button = buttons[0];
            return button.isActiveAndEnabled && button.IsInteractable() ? null : "UI_TARGET_NOT_INTERACTABLE";
        }
    }
}
