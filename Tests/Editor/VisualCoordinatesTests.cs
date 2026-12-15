// Copyright (C) Funplay. Licensed under MIT.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;
using Funplay.Editor.MCP.Server;
using Funplay.Editor.State;
using Funplay.Editor.Tools.Builtins;
using Funplay.Editor.Tools.Helpers;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Funplay.Editor.Tests
{
    public sealed class VisualCoordinatesTests
    {
        [TestCase(1080, 2340, 1080, 2340, true)]
        [TestCase(930, 1476, 1080, 2340, false)]
        [TestCase(1080, 2340, 930, 1476, false)]
        public void OverlayPointRequiresConsistentDisplay(int width, int height, int canvasW, int canvasH, bool safe)
        {
            var g = new VisualGeometry { render_width = 1080, render_height = 2340, output_width = 1080, output_height = 2340 };
            Assert.IsTrue(VisualCoordinates.TryConvert(987, 2043.43f, "render_pixels", "bottom_left", g, out var point, out _));
            Assert.AreEqual(new Vector2(987, 2043.43f), point);
            foreach (bool hit in new[] { false, true })
                Assert.AreEqual(safe, UiPointProbe.MatchesDisplay(width, height, g, new[] { new Rect(0, 0, canvasW, canvasH) }, point, hit));
        }

        [UnityTest] public IEnumerator TopControlIsMeasuredInThePlayerFrameAndRefusesOutOfScreenInput()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-funplayOwnedTestSession") < 0)
                Assert.Ignore("Requires an isolated Play Mode session.");
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
            yield return new EnterPlayMode();
            yield return CheckTopControl();
            yield return new ExitPlayMode();
        }
        private static IEnumerator CheckTopControl()
        {
            var canvas = new GameObject("TopOverlay", typeof(Canvas), typeof(GraphicRaycaster));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var events = new GameObject("TestEvents", typeof(EventSystem));
            var go = new GameObject("Close", typeof(RectTransform), typeof(Image), typeof(Button));
            var rect = (RectTransform)go.transform;
            rect.SetParent(canvas.transform, false);
            var anchor = new Vector2(987f / 1080, 2043.43f / 2340);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = Vector2.zero;
            int clicks = 0;
            go.GetComponent<Button>().onClick.AddListener(() => clicks++);
            string id = ObjectIdHelper.GetSerializableId(go);
            JObject receipt = null;
            void OnFrame(PlayerClockSample sample)
            {
                if (receipt != null) return;
                receipt = JObject.FromObject(InputInteractionFunctions.SimulateMouseClick(
                    anchor.x, anchor.y, coordinate_space: "normalized", input_route: "ui_eventsystem", target_id: id));
            }
            try
            {
                yield return null; Canvas.ForceUpdateCanvases();
                PlayerLoopWitness.OnPlayerFrame += OnFrame;
                double deadline = PlayerLoopWitness.Wall + 5;
                while (receipt == null) { Assert.Less(PlayerLoopWitness.Wall, deadline); yield return null; }
                Assert.IsTrue((bool)receipt["success"], receipt.ToString());
                Assert.AreEqual(id, (string)receipt["data"]["probe"]["click_receiver_id"]);
                Assert.AreEqual(1, clicks);
                var g = VisualCoordinates.Current();
                var outside = new Vector2(g.render_width * anchor.x, g.render_height * anchor.y);
                if (outside.x > Screen.width || outside.y > Screen.height)
                {
                    foreach (string route in new[] { "ui_eventsystem", "direct_button", "auto" })
                    {
                        var refused = JObject.FromObject(InputInteractionFunctions.SimulateMouseClick(outside.x, outside.y, input_route: route));
                        Assert.AreEqual("UI_COORDINATE_MISMATCH", (string)refused["code"], refused.ToString());
                        Assert.IsFalse((bool)refused["data"]["dispatched"]);
                    }
                    Assert.AreEqual(1, clicks);
                }
            }
            finally
            {
                PlayerLoopWitness.OnPlayerFrame -= OnFrame;
                Object.DestroyImmediate(canvas); Object.DestroyImmediate(events);
            }
        }

        [UnityTest] public IEnumerator OwnedTopButtonUsesLiveRaycastRegardlessOfCreationOrder()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-funplayOwnedTestSession") < 0)
                Assert.Ignore("Requires an isolated Play Mode session.");
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
            yield return new EnterPlayMode();
            var canvas = new GameObject("TestOverlay", typeof(Canvas), typeof(GraphicRaycaster));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var events = new GameObject("TestEvents", typeof(EventSystem));
            var anchor = new Vector2(.2f, .25f); // inside both the dock and Game View
            GameObject Create(string name)
            {
                var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
                var rect = (RectTransform)go.transform;
                rect.SetParent(canvas.transform, false);
                rect.anchorMin = rect.anchorMax = anchor;
                rect.sizeDelta = new Vector2(48, 48);
                rect.anchoredPosition = Vector2.zero;
                return go;
            }
            try
            {
                var a = Create("Close"); var b = Create("Retry");
                foreach (var top in new[] { b, a })
                {
                    var bottom = top == a ? b : a;
                    top.transform.SetAsLastSibling();
                    int topCount = 0, bottomCount = 0;
                    var button = top.GetComponent<Button>();
                    button.onClick.AddListener(() => topCount++);
                    bottom.GetComponent<Button>().onClick.AddListener(() => bottomCount++);
                    yield return null; Canvas.ForceUpdateCanvases();
                    var topId = ObjectIdHelper.GetSerializableId(top);
                    var bottomId = ObjectIdHelper.GetSerializableId(bottom);
                    var ray = JObject.Parse(UIFunctions.RaycastAtPoint(anchor.x, anchor.y, normalized: true));
                    Assert.IsTrue((bool)ray["data"]["mapping_valid"], ray.ToString());
                    Assert.AreEqual(topId, (string)ray["data"]["click_receiver"]["object_id"]);
                    var bounds = JObject.FromObject(VisualInspectionFunctions.GetObjectScreenBounds(bottomId, "by_id"));
                    Assert.IsFalse((bool)bounds["data"]["center_raycast"]["top_is_target_or_child"]);
                    JObject Click(string route, string expected = null) => JObject.FromObject(
                        InputInteractionFunctions.SimulateMouseClick(anchor.x, anchor.y, coordinate_space: "normalized",
                            input_route: route, target_id: expected));
                    foreach (var route in new[] { "auto", "direct_button", "ui_eventsystem" })
                        Assert.AreEqual("UI_TARGET_MISMATCH", (string)Click(route, bottomId)["code"]);
                    Assert.AreEqual(0, topCount);
                    Assert.IsTrue((bool)Click("direct_button")["data"]["button_callback_invoked"]);
                    Assert.IsTrue((bool)Click("direct_button", topId)["data"]["button_callback_invoked"]);
                    Assert.IsTrue((bool)Click("ui_eventsystem", topId)["data"]["pointer_click_dispatched"]);
                    button.interactable = false;
                    Assert.AreEqual("UI_TARGET_NOT_INTERACTABLE", (string)Click("direct_button")["code"]);
                    button.interactable = true;
                    var shield = Create("Shield");
                    Object.DestroyImmediate(shield.GetComponent<Button>());
                    yield return null; Canvas.ForceUpdateCanvases();
                    var blocked = Click("direct_button");
                    Assert.AreEqual("NO_TOP_BUTTON", (string)blocked["code"], blocked.ToString());
                    Assert.IsFalse((bool)Click("auto")["data"]["dispatched"]);
                    Assert.AreEqual(3, topCount);
                    Assert.AreEqual(0, bottomCount);
                    Object.DestroyImmediate(shield);
                    var clip = new GameObject("OutsideViewport", typeof(RectTransform), typeof(RectMask2D));
                    var clipRect = (RectTransform)clip.transform;
                    clipRect.SetParent(canvas.transform, false);
                    clipRect.anchorMin = clipRect.anchorMax = new Vector2(.9f, .9f);
                    clipRect.sizeDelta = new Vector2(20, 20);
                    clipRect.anchoredPosition = Vector2.zero;
                    top.transform.SetParent(clipRect, true);
                    Canvas.ForceUpdateCanvases();
                    var clipped = JObject.FromObject(VisualInspectionFunctions.GetObjectScreenBounds(topId, "by_id"));
                    Assert.AreEqual("RectMask2D", (string)clipped["data"]["center_mask_blockers"][0]["mask"]);
                    Assert.IsFalse((bool)Click("direct_button", topId)["data"]["dispatched"]);
                    Assert.AreEqual(3, topCount); Assert.AreEqual(0, bottomCount);
                    top.transform.SetParent(canvas.transform, true);
                    Object.DestroyImmediate(clip);
                    button.onClick.RemoveAllListeners();
                    bottom.GetComponent<Button>().onClick.RemoveAllListeners();
                }
            }
            finally { Object.DestroyImmediate(canvas); Object.DestroyImmediate(events); }
            yield return new ExitPlayMode();
        }

        private VisualGeometry Geometry() => new VisualGeometry {
            capture_id = "test", surface = "game_view", interactive = true, render_width = 1000, render_height = 500,
            output_width = 500, output_height = 250, viewport = new VisualRect { width = 500, height = 250 },
            editor_epoch = "epoch", view_id = "view", scene_signature = "scene", camera_signature = "camera", is_playing = true
        };
        [TestCase("image_pixels", "top_left", 125f, 50f, 250f, 400f)]
        [TestCase("image_pixels", "bottom_left", 125f, 50f, 250f, 100f)]
        [TestCase("normalized", "top_left", .25f, .2f, 250f, 400f)]
        [TestCase("normalized", "bottom_left", .25f, .2f, 250f, 100f)]
        [TestCase("render_pixels", "bottom_left", 125f, 50f, 125f, 50f)]
        public void CoordinateSpacesShareOneMapping(string space, string origin, float x, float y, float expectedX, float expectedY)
        {
            Assert.IsTrue(VisualCoordinates.TryConvert(x, y, space, origin, Geometry(), out var point, out var error), error);
            Assert.AreEqual(expectedX, point.x, .001f); Assert.AreEqual(expectedY, point.y, .001f);
        }
        [Test] public void LetterboxedImageViewportIsExplicitAndBarsAreRejected()
        {
            var g = Geometry(); g.output_height = 300; g.viewport.y = 25;
            Assert.IsTrue(VisualCoordinates.TryConvert(250, 150, "image_pixels", "top_left", g, out var p, out _));
            Assert.AreEqual(new Vector2(500, 250), p);
            Assert.IsFalse(VisualCoordinates.TryConvert(250, 10, "image_pixels", "top_left", g, out _, out var error));
            Assert.AreEqual("POINT_OUTSIDE_RENDER_VIEWPORT", error);
        }
        [TestCase("render_pixels", "bad", 1f, 1f)]
        [TestCase("bad", "bottom_left", 1f, 1f)]
        [TestCase("normalized", "bottom_left", 2f, 1f)]
        [TestCase("image_pixels", "top_left", -1f, 1f)]
        public void InvalidCoordinatesAreNotClampedToAnotherTarget(string space, string origin, float x, float y)
            => Assert.IsFalse(VisualCoordinates.TryConvert(x, y, space, origin, Geometry(), out _, out _));
        [Test] public void NonFiniteCoordinatesAreRejected()
        {
            Assert.IsFalse(VisualCoordinates.TryConvert(float.NaN, 0, "render_pixels", "bottom_left", Geometry(), out _, out _));
            Assert.IsFalse(VisualCoordinates.TryConvert(float.PositiveInfinity, 0, "render_pixels", "bottom_left", Geometry(), out _, out _));
        }
        [TestCase("editor_epoch")][TestCase("view_id")][TestCase("scene_signature")][TestCase("camera_signature")]
        public void CaptureContextChangeInvalidatesInteraction(string field)
        {
            var capture = Geometry(); var current = Geometry(); typeof(VisualGeometry).GetField(field).SetValue(current, "changed");
            Assert.AreEqual("CAPTURE_GEOMETRY_CHANGED", VisualCoordinates.Validate(capture, current, 1));
        }
        [Test] public void ResizeAndPlayModeChangeInvalidateCapture()
        {
            var capture = Geometry(); var current = Geometry(); current.render_width++;
            Assert.AreEqual("CAPTURE_GEOMETRY_CHANGED", VisualCoordinates.Validate(capture, current, 1));
            current = Geometry(); current.is_playing = false;
            Assert.AreEqual("CAPTURE_GEOMETRY_CHANGED", VisualCoordinates.Validate(capture, current, 1));
        }
        [Test] public void StaleAndNonInteractiveReceiptsAreRejected()
        {
            var g = Geometry(); Assert.IsNull(VisualCoordinates.Validate(g, Geometry(), 1));
            Assert.AreEqual("STALE_CAPTURE", VisualCoordinates.Validate(g, Geometry(), 31));
            Assert.AreEqual("STALE_CAPTURE", VisualCoordinates.Validate(g, Geometry(), -1));
            g.interactive = false; Assert.AreEqual("CAPTURE_NOT_INTERACTIVE", VisualCoordinates.Validate(g, Geometry(), 1));
        }
        [Test] public void ImageProjectionRoundTrips()
        {
            var g = Geometry(); var render = new Vector2(321, 123); var image = VisualCoordinates.ToImage(render, g, "top_left");
            Assert.IsTrue(VisualCoordinates.TryConvert(image.x, image.y, "image_pixels", "top_left", g, out var actual, out _));
            Assert.AreEqual(render.x, actual.x, .001); Assert.AreEqual(render.y, actual.y, .001);
        }
        [Test] public void CameraProjectionIncludesViewportOffset()
        {
            var go = new GameObject("CoordinateCamera", typeof(Camera));
            try
            {
                var camera = go.GetComponent<Camera>(); camera.transform.position = new Vector3(0, 0, -10);
                camera.rect = new Rect(.25f, .25f, .5f, .5f);
                var point = VisualCoordinates.WorldToRender(Vector3.zero, camera, Geometry());
                Assert.AreEqual(500, point.x, .1); Assert.AreEqual(250, point.y, .1);
            }
            finally { Object.DestroyImmediate(go); }
        }
        [Test] public void CaptureReceiptKeepsNativeMcpImageAndStructuredMetadataWithoutBase64InLog()
        {
            var response = JsonConvert.SerializeObject(Response.Success("captured", new { geometry = Geometry(), inline_image = "data:image/png;base64,iVBORw0KGgo=" }, new { funplay_capture = 1 }));
            var handler = FormatterServices.GetUninitializedObject(typeof(MCPRequestHandler));
            var method = typeof(MCPRequestHandler).GetMethod("BuildContentFromResult", BindingFlags.NonPublic | BindingFlags.Instance);
            var content = (List<Dictionary<string, object>>)method.Invoke(handler, new object[] { response });
            Assert.AreEqual("image", content[0]["type"]); Assert.AreEqual("iVBORw0KGgo=", content[0]["data"]);
            var receipt = JObject.Parse((string)content[1]["text"]);
            Assert.AreEqual("test", (string)receipt["data"]["geometry"]["capture_id"]); Assert.IsNull(receipt["data"]["inline_image"]);
            Assert.IsFalse(VisualCoordinates.WithoutInlineImage(response).Contains("iVBORw0KGgo="));
        }
        [Test] public void OrdinaryToolJsonIsNotReinterpretedAsImage()
        {
            var ordinary = "{\"data\":{\"inline_image\":\"abc\"}}";
            Assert.AreEqual(ordinary, VisualCoordinates.WithoutInlineImage(ordinary));
        }
    }
}
