using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;
using MUD.Modules.Box;

namespace MUD.Modules.Box.Renderer.UIToolkit.Tests
{
    public sealed class CapabilityMatrixTests
    {
        private const BindingFlags PrivateInstance = BindingFlags.NonPublic | BindingFlags.Instance;

        private static BoxSnapshot VisibleWorldSnapshot()
            => new BoxSnapshot
            {
                Rect = new BoxRectData { State = BoxState.Dragging, Space = BoxSpace.WorldXZ, Rect = new Rect(-1f, -1f, 2f, 2f) },
                Style = BoxStyle.DefaultWorld,
                Layering = BoxLayering.Default,
            };

        [Test]
        public void Supports_Exact_Matrix()
        {
            var go = new GameObject("SelectionBoxCapabilityTest");
            var r = go.AddComponent<UIToolkitSelectionBoxRenderer>();
            try
            {
                var expected = new[]
                {
                    BoxFeature.Screen,
                    BoxFeature.WorldXZ,
                    BoxFeature.Fill,
                    BoxFeature.Stroke,
                    BoxFeature.CornerRadius,
                    BoxFeature.ScreenPixelStroke,
                    BoxFeature.WorldUnitStroke,
                    BoxFeature.DashedStroke,
                    BoxFeature.AnimatedDash,
                    BoxFeature.DashShape,
                    BoxFeature.StrokeOffset,
                };

                foreach (BoxFeature f in System.Enum.GetValues(typeof(BoxFeature)))
                {
                    if (f == BoxFeature.None) continue;
                    bool want = System.Array.IndexOf(expected, f) >= 0;
                    Assert.AreEqual(want, r.Supports(f), f.ToString());
                }

                Assert.IsTrue(r.Supports(BoxFeature.Screen | BoxFeature.Stroke));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void Visibility_Follows_Snapshot_And_SetVisible_Gate()
        {
            var go = new GameObject("UIToolkitSelectionBoxRendererTest");
            var r = go.AddComponent<UIToolkitSelectionBoxRenderer>();
            try
            {
                var visible = new BoxSnapshot
                {
                    Rect = new BoxRectData { State = BoxState.Dragging, Space = BoxSpace.Screen, Rect = new Rect(0f, 0f, 10f, 10f) },
                    Style = BoxStyle.DefaultScreen,
                    Layering = BoxLayering.Default,
                };
                Assert.IsFalse(r.IsSupported);
                Assert.IsFalse(r.IsVisible);
                r.Apply(visible);
                Assert.IsTrue(r.IsVisible);
                r.SetVisible(false);
                Assert.IsFalse(r.IsVisible);
                r.SetVisible(true);
                Assert.IsTrue(r.IsVisible);
                r.Apply(BoxSnapshot.Hidden);
                Assert.IsFalse(r.IsVisible);
                r.SetVisible(true);
                Assert.IsFalse(r.IsVisible);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void LateUpdate_Refreshes_WorldRect_AfterCameraMoves()
        {
            var host = new GameObject("UIToolkitSelectionBoxRendererRefreshTest");
            var docGo = new GameObject("UIToolkitSelectionBoxRendererRefreshTestDoc", typeof(RectTransform));
            var camGo = new GameObject("UIToolkitSelectionBoxRendererRefreshTestCamera");
            var panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
            panelSettings.scaleMode = PanelScaleMode.ConstantPixelSize;
            var doc = docGo.AddComponent<UIDocument>();
            doc.panelSettings = panelSettings;
            doc.enabled = false;
            doc.enabled = true;
            var r = host.AddComponent<UIToolkitSelectionBoxRenderer>();
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5f;
            cam.transform.position = new Vector3(0f, 0f, -10f);
            try
            {
                var t = typeof(UIToolkitSelectionBoxRenderer);
                t.GetField("uiDocument", PrivateInstance).SetValue(r, doc);
                r.ConfigureWorld(cam, 0f);

                r.Apply(VisibleWorldSnapshot());
                var box = doc.rootVisualElement.Q<VisualElement>("selection-box");
                Assert.IsNotNull(box);
                var before = box.style.left.value.value;
                cam.transform.position = new Vector3(1f, 0f, -10f);
                t.GetMethod("LateUpdate", PrivateInstance).Invoke(r, null);
                var after = box.style.left.value.value;

                Assert.Greater(Mathf.Abs(before - after), 0.5f);
            }
            finally
            {
                r.Dispose();
                Object.DestroyImmediate(host);
                Object.DestroyImmediate(docGo);
                Object.DestroyImmediate(camGo);
                Object.DestroyImmediate(panelSettings);
            }
        }

        [Test]
        public void Dispose_DoesNotDestroyHost_And_RemovesOwnedElement()
        {
            var host = new GameObject("UIToolkitSelectionBoxRendererDisposeTest");
            var docGo = new GameObject("UIToolkitSelectionBoxRendererDisposeTestDoc", typeof(RectTransform));
            var panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
            panelSettings.scaleMode = PanelScaleMode.ConstantPixelSize;
            var doc = docGo.AddComponent<UIDocument>();
            doc.panelSettings = panelSettings;
            doc.enabled = false;
            doc.enabled = true;
            var r = host.AddComponent<UIToolkitSelectionBoxRenderer>();
            try
            {
                var t = typeof(UIToolkitSelectionBoxRenderer);
                t.GetField("uiDocument", PrivateInstance).SetValue(r, doc);

                r.Apply(VisibleWorldSnapshot());
                var root = doc.rootVisualElement;
                Assert.IsNotNull(root.Q<VisualElement>("selection-box"));

                r.Dispose();

                Assert.IsTrue(host != null, "Dispose must not destroy the host GameObject");
                Assert.IsFalse(r.IsVisible);
                Assert.IsNull(root.Q<VisualElement>("selection-box"));
            }
            finally
            {
                Object.DestroyImmediate(host);
                Object.DestroyImmediate(docGo);
                Object.DestroyImmediate(panelSettings);
            }
        }

        [Test]
        public void Dispose_PreservesDocumentOwnedElement()
        {
            var host = new GameObject("UIToolkitSelectionBoxRendererOwnedTest");
            var docGo = new GameObject("UIToolkitSelectionBoxRendererOwnedTestDoc", typeof(RectTransform));
            var panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
            panelSettings.scaleMode = PanelScaleMode.ConstantPixelSize;
            var doc = docGo.AddComponent<UIDocument>();
            doc.panelSettings = panelSettings;
            doc.enabled = false;
            doc.enabled = true;
            var r = host.AddComponent<UIToolkitSelectionBoxRenderer>();
            try
            {
                var root = doc.rootVisualElement;
                var predefined = new VisualElement { name = "selection-box" };
                root.Add(predefined);
                var t = typeof(UIToolkitSelectionBoxRenderer);
                t.GetField("uiDocument", PrivateInstance).SetValue(r, doc);

                r.Apply(VisibleWorldSnapshot());
                Assert.AreSame(predefined, root.Q<VisualElement>("selection-box"));

                r.Dispose();

                Assert.IsTrue(host != null, "Dispose must not destroy the host GameObject");
                Assert.IsFalse(r.IsVisible);
                var kept = root.Q<VisualElement>("selection-box");
                Assert.AreSame(predefined, kept);
                Assert.AreEqual(DisplayStyle.None, kept.style.display.value);
            }
            finally
            {
                Object.DestroyImmediate(host);
                Object.DestroyImmediate(docGo);
                Object.DestroyImmediate(panelSettings);
            }
        }
    }
}
