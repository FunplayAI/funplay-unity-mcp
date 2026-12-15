// Copyright (C) Funplay. Licensed under MIT.

using System;
using System.Collections.Generic;
using System.Linq;
using System.ComponentModel;
using Funplay.Editor.Tools.Helpers;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Funplay.Editor.Tools.Builtins
{
    [ToolProvider("InputSimulation")]
    internal static class InputInteractionFunctions
    {
        [Description("Drag across real Play Mode frames using an owned New Input System mouse or single touch: press, hold, interpolate, hold at target, then release. Briefly waits; longer gestures return an input task for get_task. Completion is not proof of a successful drop/merge. Cancel through this tool. Requires Dynamic input updates; legacy polling is unsupported. No manual input updates, hardware control, game-code callbacks or silent fallback.")]
        public static object SimulateMouseDrag(
            [ToolParam("Start X; required for start, omitted for cancel", Required = false)] float start_x = -1,
            [ToolParam("Start Y; required for start, omitted for cancel", Required = false)] float start_y = -1,
            [ToolParam("End X; required for start, omitted for cancel", Required = false)] float end_x = -1,
            [ToolParam("End Y; required for start, omitted for cancel", Required = false)] float end_y = -1,
            [ToolParam("Actual movement duration in unscaled wall-clock seconds, 0.05..10", Required = false)] float duration = 0.5f,
            [ToolParam("left, right or middle; touch requires left", Required = false)] string button = "left",
            [ToolParam("render_pixels, image_pixels or normalized", Required = false)] string coordinate_space = "render_pixels",
            [ToolParam("bottom_left or top_left", Required = false)] string origin = "bottom_left",
            [ToolParam("Fresh Game View capture ID; required for image_pixels", Required = false)] string capture_id = null,
            [ToolParam("new_input_system only; legacy_polling returns an explicit unsupported error", Required = false)] string input_route = "new_input_system",
            [ToolParam("mouse or touch (single finger), matched to the game's actual input bindings", Required = false)] string pointer_device = "mouse",
            [ToolParam("Hold at start before movement, seconds 0..5", Required = false)] float press_hold = 0.1f,
            [ToolParam("Hold at destination before release, seconds 0..5", Required = false)] float end_hold = 0.1f,
            [ToolParam("Optional active verification scope to own cleanup", Required = false)] string verification_id = null,
            [ToolParam("Optional idempotency key, <=128 characters; recover a lost response with get_task(kind=input, request_key=...). Reusing with different arguments fails.", Required = false)] string request_key = null,
            [ToolParam("start or cancel; status is read-only through get_task", Required = false)] string action = "start",
            [ToolParam("For cancel: this tool's input:<id> task or raw job ID. Coordinates are ignored.", Required = false)] string task_id = null,
            [ToolParam("MCP bounded wait 0..30 seconds; zero returns the initial receipt", Required = false)] int wait_seconds = 2)
        {
            var waitError = State.TaskStatusService.ValidateWait(wait_seconds); if (waitError != null) return waitError;
            action = (action ?? "start").Trim().ToLowerInvariant();
            if (action == "cancel")
            {
                var id = task_id != null && task_id.StartsWith("input:", StringComparison.Ordinal) ? task_id.Substring(6) : task_id;
                if (!Guid.TryParseExact(id, "N", out _)) return Response.Error("INVALID_INPUT_TASK_ID");
                return State.TaskStatusService.Attach("input", State.InputFrameJob.Cancel(id, "simulate_mouse_drag"));
            }
            if (action != "start") return Response.Error("INVALID_INPUT_ACTION");
            input_route = (input_route ?? "new_input_system").Trim().ToLowerInvariant();
            if (input_route == "legacy_polling") return Response.Error("LEGACY_POLLING_INJECTION_UNSUPPORTED", new {
                dispatched = false, hint = "Synthetic New Input System devices do not inject UnityEngine.Input mouse/touch polling. No fallback or game-code patch was attempted." });
            if (input_route != "new_input_system") return Response.Error("INVALID_INPUT_ROUTE");
            button = (button ?? "left").Trim().ToLowerInvariant(); pointer_device = (pointer_device ?? "mouse").Trim().ToLowerInvariant();
            var error = State.InputFrameJob.ValidateDrag(duration, button, pointer_device, press_hold, end_hold);
            if (error != null) return Response.Error(error);
            if (!EditorApplication.isPlaying || EditorApplication.isPaused) return Response.Error("UNPAUSED_PLAY_MODE_REQUIRED");
            if (!VisualCoordinates.TryResolve(start_x, start_y, coordinate_space, origin, capture_id, out var start, out var geometry, out error) ||
                !VisualCoordinates.TryResolve(end_x, end_y, coordinate_space, origin, capture_id, out var end, out _, out error)) return Response.Error(error);
            return State.TaskStatusService.Attach("input", State.InputFrameJob.StartDrag(start, end, duration, button, geometry,
                pointer_device, press_hold, end_hold, verification_id, request_key));
        }

        [Description("Dispatch one UI scroll event at a validated screen/image point in Play Mode. Uses the top raycast hit's IScrollHandler (no click-through). Deltas are uGUI wheel units, not pixels; ScrollRect sensitivity belongs to the project. Records a timeline marker when recording is active.")]
        public static object SimulateUiScroll(
            [ToolParam("X coordinate")] float x,
            [ToolParam("Y coordinate")] float y,
            [ToolParam("Vertical wheel delta; negative normally scrolls down")] float delta_y,
            [ToolParam("Horizontal wheel delta", Required = false)] float delta_x = 0,
            [ToolParam("render_pixels, image_pixels or normalized", Required = false)] string coordinate_space = "render_pixels",
            [ToolParam("bottom_left or top_left", Required = false)] string origin = "bottom_left",
            [ToolParam("Fresh screenshot ID; required for image_pixels", Required = false)] string capture_id = null)
        {
            if (!EditorApplication.isPlaying) return Response.Error("PLAY_MODE_REQUIRED");
            if (float.IsNaN(delta_x) || float.IsNaN(delta_y) || float.IsInfinity(delta_x) || float.IsInfinity(delta_y) ||
                Mathf.Abs(delta_x) > 1000 || Mathf.Abs(delta_y) > 1000) return Response.Error("INVALID_SCROLL_DELTA");
            if (!VisualCoordinates.TryResolve(x, y, coordinate_space, origin, capture_id, out var point, out var geometry, out var error)) return Response.Error(error);
            var probe = new UiPointProbe(geometry, point, scroll: new Vector2(delta_x, delta_y));
            if (probe.Error != null) return Response.Error(probe.Error, new { dispatched = false, probe = probe.Evidence, geometry });
            var data = probe.Pointer;
            var hits = probe.Hits;
            var target = probe.Top != null ? ExecuteEvents.GetEventHandler<IScrollHandler>(probe.Top) : null;
            if (target == null) return Response.Error("NO_SCROLL_HANDLER", new { geometry, top_hit = hits.Count > 0 ? ObjectsHelper.GetGameObjectPath(hits[0].gameObject) : null });
            VideoRecordingFunctions.RecordMarker("scroll", "UI wheel delta " + data.scrollDelta.ToString(), point, geometry: geometry);
            ExecuteEvents.Execute(target, data, ExecuteEvents.scrollHandler);
            return Response.Success("Scroll event dispatched; capture/record to verify the resulting layout.", new
            { target_id = ObjectIdHelper.GetSerializableId(target), target_path = ObjectsHelper.GetGameObjectPath(target),
                point = new { x = point.x, y = point.y }, delta_x, delta_y, geometry });
        }

        [Description("Click in Play Mode. UI routes use the current top raycast only; inconsistent Screen/render/overlay mapping blocks dispatch. direct_button invokes only the verified Button.onClick; neither dispatch nor callback proves application acceptance.")]
        public static object SimulateMouseClick(
            [ToolParam("X coordinate (pixels by default)")] float x,
            [ToolParam("Y coordinate (pixels by default)")] float y,
            [ToolParam("Mouse button: left, right, or middle", Required = false)] string button = "left",
            [ToolParam("render_pixels (legacy default), image_pixels, or normalized", Required = false)] string coordinate_space = "render_pixels",
            [ToolParam("bottom_left (legacy default) or top_left", Required = false)] string origin = "bottom_left",
            [ToolParam("Screenshot capture ID; required for image_pixels. Rejects changed geometry/mode or captures older than 30 seconds.", Required = false)] string capture_id = null,
            [ToolParam("auto (UI then physics), ui_eventsystem, direct_button, physics, new_input_system or legacy_polling. Explicit routes never silently fall back.", Required = false)] string input_route = "auto",
            [ToolParam("Allow auto physics fallback only on a verified empty UI raycast", Required = false)] bool allow_fallback = true,
            [ToolParam("Actual PlayerLoop hold frames for new_input_system, 2..30", Required = false)] int hold_frames = 2,
            [ToolParam("Optional active verification scope to own the input job", Required = false)] string verification_id = null,
            [ToolParam("Exact expected click receiver GameObject ID from raycast_at_point. UI routes only; mismatch blocks all dispatch.", Required = false)] string target_id = null)
        {
            if (!EditorApplication.isPlaying)
                return Response.Error("PLAY_MODE_REQUIRED", new { message = "SimulateMouseClick only works in Play Mode." });

            try
            {
                input_route = (input_route ?? "auto").Trim().ToLowerInvariant();
                if (!new[] { "auto", "ui_eventsystem", "direct_button", "physics", "new_input_system", "legacy_polling" }.Contains(input_route))
                    return Response.Error("INVALID_INPUT_ROUTE");
                var ownershipError = State.VerificationScope.ValidateOwner(verification_id);
                if (ownershipError != null) return Response.Error(ownershipError);
                if (input_route == "legacy_polling") return Response.Error("LEGACY_POLLING_INJECTION_UNSUPPORTED", new {
                    input_route, dispatched = false, hint = "UI handlers and physics messages do not create UnityEngine.Input Down/Held/Up. No fallback, focus change or game-code patch was attempted." });
                if (!TryParseButton(button, out var inputButton))
                {
                    return Response.Error("INVALID_MOUSE_BUTTON", new
                    {
                        button,
                        allowed = new[] { "left", "right", "middle" }
                    });
                }

                if (!VisualCoordinates.TryResolve(x, y, coordinate_space, origin, capture_id, out var uiPosition, out var geometry, out var coordinateError))
                    return Response.Error(coordinateError, new { hint = "Capture a fresh Game View and pass its capture_id for image coordinates." });
                var viewportPosition = new Vector2(uiPosition.x / geometry.render_width, uiPosition.y / geometry.render_height);
                var uiMessage = "Converted to bottom-left render pixels using the visual coordinate contract.";
                var viewportMessage = "Normalized full-render coordinates; camera rect is applied by physics dispatch.";

                var attempts = new List<ClickOutcome>();
                if (target_id != null && (input_route == "physics" || input_route == "new_input_system"))
                    return Response.Error("TARGET_ID_REQUIRES_UI_ROUTE", new { dispatched = false });
                if (input_route == "new_input_system")
                    return State.TaskStatusService.Attach("input", State.InputFrameJob.Start(uiPosition, inputButton.ToString().ToLowerInvariant(), geometry, hold_frames, verification_id));
                UiPointProbe probe = null;
                var uiOutcome = ClickOutcome.Miss("ui-eventsystem", "not requested");
                if (input_route != "physics")
                {
                    Canvas.ForceUpdateCanvases();
                    probe = new UiPointProbe(geometry, uiPosition, inputButton);
                    var error = probe.CheckReceiver(target_id, input_route == "direct_button", out var direct);
                    if (error != null) return Response.Error(error, new {
                        input_route, target_id, dispatched = false, hit = false, geometry, probe = probe.Evidence,
                        pointer_click_dispatched = false, button_callback_invoked = false, application_accepted = (bool?)null });
                    if (direct != null)
                    {
                        var target = CreateTargetSnapshot(direct.gameObject);
                        direct.onClick.Invoke();
                        uiOutcome = new ClickOutcome { Strategy = "ui-direct-button", Hit = true, Target = target,
                            Detail = "Invoked top Button.onClick only; no pointer event dispatched." };
                        attempts.Add(uiOutcome);
                    }
                    else if (probe.Top != null)
                        uiOutcome = DispatchUiClick(probe.Top, probe.Hits[0], probe.Pointer, attempts);
                    else
                    {
                        uiOutcome = ClickOutcome.Miss("ui-eventsystem", "no UI element at position");
                        attempts.Add(uiOutcome);
                    }
                }
                ClickOutcome winner = uiOutcome.Hit ? uiOutcome : null;

                // Match normal input precedence: UI gets first refusal. A raycast blocker
                // prevents click-through even when it has no click handler.
                if (winner == null && !uiOutcome.BlocksFurtherDispatch && (input_route == "physics" || input_route == "auto" && allow_fallback))
                {
                    var physicsOutcome = PerformPhysicsClick(viewportPosition, attempts);
                    if (physicsOutcome.Hit)
                        winner = physicsOutcome;
                }

                var hit = winner != null;
                if (hit) VideoRecordingFunctions.RecordMarker("click", button + " click via " + winner.Strategy, uiPosition, geometry: geometry);

                var attempted = new List<object>();
                foreach (var attempt in attempts)
                {
                    attempted.Add(new
                    {
                        strategy = attempt.Strategy,
                        hit = attempt.Hit,
                        blocked = attempt.BlocksFurtherDispatch,
                        target = BuildTargetPayload(attempt.Target),
                        blockedBy = BuildTargetPayload(attempt.BlockedBy),
                        detail = attempt.Detail
                    });
                }

                ClickTargetSnapshot blockedBy = null;
                foreach (var attempt in attempts)
                {
                    if (attempt.BlockedBy != null)
                    {
                        blockedBy = attempt.BlockedBy;
                        break;
                    }
                }

                var data = new
                {
                    hit,
                    input_route, target_id, dispatched = hit, natural_legacy_input = false, application_accepted = (bool?)null,
                    pointer_click_dispatched = winner?.Strategy == "ui-eventsystem",
                    button_callback_invoked = winner?.Strategy == "ui-direct-button" ? true : (bool?)null,
                    probe = probe?.Evidence,
                    geometry,
                    strategy = hit ? winner.Strategy : null,
                    target = BuildTargetPayload(hit ? winner.Target : null),
                    blockedBy = BuildTargetPayload(blockedBy),
                    requested = new
                    {
                        x,
                        y,
                        coordinate_space, origin, capture_id,
                        button = inputButton.ToString().ToLowerInvariant()
                    },
                    attempted,
                    mapping = new
                    {
                        ui = new { x = uiPosition.x, y = uiPosition.y, detail = uiMessage },
                        viewport = new
                        {
                            x = viewportPosition.x,
                            y = viewportPosition.y,
                            detail = viewportMessage
                        }
                    }
                };

                var message = hit
                    ? $"Mouse {button} click at ({x}, {y}) hit '{winner.Target.Name}' via {winner.Strategy}"
                    : blockedBy != null
                        ? $"Mouse {button} click at ({x}, {y}) was blocked by '{blockedBy.Name}' with no click handler"
                        : $"Mouse {button} click at ({x}, {y}) hit no target ({attempts.Count} strategies tried)";

                return Response.Success(message, data);
            }
            catch (Exception ex)
            {
                return Response.Error("MOUSE_CLICK_FAILED", new
                {
                    message = ex.Message,
                    exception_type = ex.GetType().FullName
                });
            }
        }

        internal sealed class ClickTargetSnapshot
        {
            public string Name;
            public string InstanceId;
            public string Path;
        }

        internal sealed class ClickOutcome
        {
            public string Strategy;
            public bool Hit;
            public bool BlocksFurtherDispatch;
            public ClickTargetSnapshot Target;
            public ClickTargetSnapshot BlockedBy;
            public string Detail;

            public static ClickOutcome Miss(
                string strategy,
                string detail,
                bool blocksFurtherDispatch = false,
                ClickTargetSnapshot blockedBy = null)
            {
                return new ClickOutcome
                {
                    Strategy = strategy,
                    Hit = false,
                    BlocksFurtherDispatch = blocksFurtherDispatch,
                    BlockedBy = blockedBy,
                    Detail = detail
                };
            }
        }

        internal static ClickOutcome DispatchUiClick(
            GameObject target,
            RaycastResult raycast,
            PointerEventData pointerData,
            List<ClickOutcome> attempts)
        {
            if (target == null)
            {
                var missing = ClickOutcome.Miss("ui-eventsystem", "raycast target was destroyed before dispatch");
                attempts.Add(missing);
                return missing;
            }

            var raycastTarget = CreateTargetSnapshot(target);
            var enterReceiver = ExecuteEvents.GetEventHandler<IPointerEnterHandler>(target);
            var downReceiver = ExecuteEvents.GetEventHandler<IPointerDownHandler>(target);
            var upReceiver = ExecuteEvents.GetEventHandler<IPointerUpHandler>(target);
            var clickReceiver = ExecuteEvents.GetEventHandler<IPointerClickHandler>(target);
            var clickReceiverSnapshot = CreateTargetSnapshot(clickReceiver);

            pointerData.pointerCurrentRaycast = raycast;
            pointerData.pointerPressRaycast = raycast;
            if (enterReceiver != null)
                ExecuteEvents.Execute(enterReceiver, pointerData, ExecuteEvents.pointerEnterHandler);
            if (downReceiver != null)
                ExecuteEvents.Execute(downReceiver, pointerData, ExecuteEvents.pointerDownHandler);
            if (upReceiver != null)
                ExecuteEvents.Execute(upReceiver, pointerData, ExecuteEvents.pointerUpHandler);

            var clickDispatched = clickReceiver != null;
            if (clickDispatched)
                ExecuteEvents.Execute(clickReceiver, pointerData, ExecuteEvents.pointerClickHandler);

            if (!clickDispatched)
            {
                var detail = clickReceiverSnapshot == null
                    ? $"top UI hit '{raycastTarget.Name}' has no IPointerClickHandler in its parent chain"
                    : $"click receiver '{clickReceiverSnapshot.Name}' was destroyed before pointerClick dispatch";
                var blocked = ClickOutcome.Miss(
                    "ui-eventsystem",
                    detail,
                    blocksFurtherDispatch: true,
                    blockedBy: raycastTarget);
                attempts.Add(blocked);
                return blocked;
            }

            var outcome = new ClickOutcome
            {
                Strategy = "ui-eventsystem",
                Hit = true,
                Target = clickReceiverSnapshot,
                Detail = $"dispatched pointerClick to '{clickReceiverSnapshot.Name}'"
            };
            attempts.Add(outcome);
            return outcome;
        }

        private static ClickOutcome PerformPhysicsClick(Vector2 viewportPosition, List<ClickOutcome> attempts)
        {
            var mainCamera = Camera.main;
            if (mainCamera == null)
            {
                var miss = ClickOutcome.Miss("physics-raycast", "no Main Camera found");
                attempts.Add(miss);
                return miss;
            }

            Physics.SyncTransforms();
            var cameraRect = mainCamera.rect;
            if (!cameraRect.Contains(viewportPosition) || cameraRect.width <= 0 || cameraRect.height <= 0)
            {
                var outside = ClickOutcome.Miss("physics-raycast", "point is outside the Main Camera viewport");
                attempts.Add(outside); return outside;
            }
            var ray = mainCamera.ViewportPointToRay(new Vector3((viewportPosition.x - cameraRect.x) / cameraRect.width, (viewportPosition.y - cameraRect.y) / cameraRect.height, 0f));
            if (Physics.Raycast(ray, out var hit, 1000f))
            {
                var hitObject = hit.collider.gameObject;
                var target = CreateTargetSnapshot(hitObject);
                hitObject.SendMessage("OnMouseDown", SendMessageOptions.DontRequireReceiver);
                if (hitObject != null)
                    hitObject.SendMessage("OnMouseUp", SendMessageOptions.DontRequireReceiver);

                var outcome = new ClickOutcome
                {
                    Strategy = "physics-raycast",
                    Hit = true,
                    Target = target,
                    Detail = $"dispatched OnMouseDown/OnMouseUp to '{target.Name}'"
                };
                attempts.Add(outcome);
                return outcome;
            }

            var noHit = ClickOutcome.Miss("physics-raycast", "no 3D object hit");
            attempts.Add(noHit);
            return noHit;
        }

        private static ClickTargetSnapshot CreateTargetSnapshot(GameObject target)
        {
            if (target == null)
                return null;

            return new ClickTargetSnapshot
            {
                Name = target.name,
                InstanceId = ObjectIdHelper.GetSerializableId(target),
                Path = ObjectsHelper.GetGameObjectPath(target)
            };
        }

        private static object BuildTargetPayload(ClickTargetSnapshot target)
        {
            return target == null
                ? null
                : new
                {
                    name = target.Name,
                    instanceId = target.InstanceId,
                    path = target.Path
                };
        }

        private static bool TryParseButton(string button, out PointerEventData.InputButton inputButton)
        {
            switch ((button ?? "left").Trim().ToLowerInvariant())
            {
                case "left":
                    inputButton = PointerEventData.InputButton.Left;
                    return true;
                case "right":
                    inputButton = PointerEventData.InputButton.Right;
                    return true;
                case "middle":
                    inputButton = PointerEventData.InputButton.Middle;
                    return true;
                default:
                    inputButton = PointerEventData.InputButton.Left;
                    return false;
            }
        }
    }
}
