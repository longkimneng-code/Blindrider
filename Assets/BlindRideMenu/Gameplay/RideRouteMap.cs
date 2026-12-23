using System.Collections;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace BlindRide.Gameplay
{
    // A north-up map photographed from the real city. The car and exit are UI
    // markers, so they remain readable without continuously rendering the city.
    public sealed class RideRouteMap : MonoBehaviour
    {
        private static readonly Color PanelColor = new Color32(18, 25, 39, 247);
        private static readonly Color Muted = new Color32(181, 195, 211, 255);
        private static readonly Color CarColor = new Color32(255, 181, 46, 255);
        private static readonly Color ExitColor = new Color32(76, 218, 146, 255);

        private Transform car;
        private Vector3 exitPosition;
        private RectTransform panel, mapRect, carMarker, exitMarker, exitCaption;
        private TextMeshProUGUI title, hint, distance, north;
        private RenderTexture mapTexture;
        private Camera mapCamera;
        private Texture2D arrowTexture;
        private Bounds world;
        private float aspect;
        private int lastDistance = -1;

        public bool Expanded { get; private set; }

        public bool Build(Transform canvas, TMP_FontAsset font, Transform vehicle, RideParkingTarget exit)
        {
            if (vehicle == null || exit == null) return false;
            var city = vehicle.gameObject.scene.GetRootGameObjects().FirstOrDefault(root => root.name == "CityMap");
            if (city == null) return false;
            var roads = city.transform.Find("RoadNetwork");
            var parking = city.transform.Find("ParkingAreas");
            if (roads == null || parking == null) return false;
            var renderers = roads.GetComponentsInChildren<Renderer>().Concat(parking.GetComponentsInChildren<Renderer>()).ToArray();
            if (renderers.Length == 0) return false;

            car = vehicle;
            exitPosition = exit.GetComponent<BoxCollider>().bounds.center;
            world = renderers[0].bounds;
            foreach (var renderer in renderers) world.Encapsulate(renderer.bounds);
            world.Encapsulate(car.position);
            world.Encapsulate(exitPosition);
            world.Expand(new Vector3(24, 0, 24));
            aspect = world.size.x / Mathf.Max(1, world.size.z);

            panel = Rect(canvas, "Mute passenger route map");
            var background = panel.gameObject.AddComponent<Image>();
            background.color = PanelColor;
            background.raycastTarget = false;
            title = Label(panel, font, "Map title", "MARKET CIRCUIT", 20, Color.white, TextAlignmentOptions.MidlineLeft);
            hint = Label(panel, font, "Map key", "M  EXPAND", 17, Muted, TextAlignmentOptions.MidlineRight);
            mapRect = Rect(panel, "City map");
            var mapImage = mapRect.gameObject.AddComponent<RawImage>();
            mapImage.raycastTarget = false;

            mapTexture = new RenderTexture(1200, Mathf.Max(1, Mathf.RoundToInt(1200 / aspect)), 24, RenderTextureFormat.ARGB32)
            { name = "Market Circuit map", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            mapTexture.Create();
            mapImage.texture = mapTexture;

            var cameraObject = new GameObject("Route map capture camera", typeof(Camera));
            mapCamera = cameraObject.GetComponent<Camera>();
            mapCamera.enabled = false;
            mapCamera.transform.SetPositionAndRotation(new Vector3(world.center.x, world.max.y + 180f, world.center.z), Quaternion.Euler(90, 0, 0));
            mapCamera.orthographic = true;
            mapCamera.orthographicSize = world.extents.z;
            mapCamera.aspect = aspect;
            mapCamera.nearClipPlane = .1f;
            mapCamera.farClipPlane = 500f;
            mapCamera.clearFlags = CameraClearFlags.SolidColor;
            mapCamera.backgroundColor = new Color32(38, 61, 49, 255);
            mapCamera.cullingMask = ~(1 << LayerMask.NameToLayer("BlindDriverView"));
            mapCamera.allowHDR = false;
            mapCamera.allowMSAA = false;
            mapCamera.targetTexture = mapTexture;
            var cameraData = mapCamera.GetUniversalAdditionalCameraData();
            cameraData.renderPostProcessing = false;
            cameraData.renderShadows = false;

            north = Label(mapRect, font, "North compass", "N", 18, Color.white, TextAlignmentOptions.Center);
            var northBg = north.gameObject.AddComponent<Outline>();
            northBg.effectColor = Color.black;
            northBg.effectDistance = new Vector2(1, -1);

            exitMarker = Rect(mapRect, "Exit parking marker");
            var exitIcon = exitMarker.gameObject.AddComponent<Image>();
            exitIcon.color = ExitColor;
            exitIcon.raycastTarget = false;
            var exitLetter = Label(exitMarker, font, "Parking letter", "P", 21, PanelColor, TextAlignmentOptions.Center);
            exitLetter.rectTransform.anchorMin = Vector2.zero;
            exitLetter.rectTransform.anchorMax = Vector2.one;
            exitLetter.rectTransform.offsetMin = exitLetter.rectTransform.offsetMax = Vector2.zero;
            exitCaption = Rect(mapRect, "Exit label backing");
            var exitBacking = exitCaption.gameObject.AddComponent<Image>();
            exitBacking.color = PanelColor;
            exitBacking.raycastTarget = false;
            var exitLabel = Label(exitCaption, font, "Exit label", "EXIT PARK", 20, ExitColor, TextAlignmentOptions.Center);
            exitLabel.rectTransform.anchorMin = Vector2.zero;
            exitLabel.rectTransform.anchorMax = Vector2.one;
            exitLabel.rectTransform.offsetMin = exitLabel.rectTransform.offsetMax = Vector2.zero;

            carMarker = Rect(mapRect, "Live car marker");
            var arrow = carMarker.gameObject.AddComponent<RawImage>();
            arrowTexture = CreateArrow();
            arrow.texture = arrowTexture;
            arrow.raycastTarget = false;

            distance = Label(panel, font, "Exit distance", "", 17, ExitColor, TextAlignmentOptions.MidlineRight);
            Label(panel, font, "Car legend", "YOU  /  CAR", 17, CarColor, TextAlignmentOptions.MidlineLeft);
            SetExpanded(false);
            StartCoroutine(CaptureMap());
            return true;
        }

        private IEnumerator CaptureMap()
        {
            // Wait for scene spawning and camera setup to finish. Exclude the car
            // from the static image since its live marker supplies the position.
            yield return null;
            var visible = car.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
            foreach (var renderer in visible) renderer.enabled = false;
            try
            {
                var request = new UniversalRenderPipeline.SingleCameraRequest { destination = mapTexture };
                if (RenderPipeline.SupportsRenderRequest(mapCamera, request))
                    RenderPipeline.SubmitRenderRequest(mapCamera, request);
                else
                    mapCamera.Render();
            }
            finally
            {
                foreach (var renderer in visible) if (renderer != null) renderer.enabled = true;
            }
        }

        public void SetExpanded(bool expanded)
        {
            if (panel == null) return;
            Expanded = expanded;
            float maxWidth = expanded ? 1110f : 320f;
            float maxHeight = expanded ? 505f : 210f;
            float width = Mathf.Min(maxWidth, maxHeight * aspect);
            float height = width / aspect;
            float panelWidth = width + 24f;
            panel.anchorMin = panel.anchorMax = expanded ? new Vector2(.5f, .5f) : Vector2.one;
            panel.pivot = expanded ? new Vector2(.5f, .5f) : Vector2.one;
            panel.anchoredPosition = expanded ? new Vector2(0, 40) : new Vector2(-30, -140);
            panel.sizeDelta = new Vector2(panelWidth, height + 74);
            Place(title.rectTransform, new Vector2(0,1),new Vector2(0,1),new Vector2(12,-5),new Vector2(panelWidth*.62f-12,32));
            Place(hint.rectTransform, new Vector2(1,1),new Vector2(1,1),new Vector2(-12,-5),new Vector2(panelWidth*.38f,32));
            title.fontSize = expanded ? 25 : 19;
            hint.fontSize = expanded ? 20 : 17;
            hint.text = expanded ? "M  CLOSE MAP" : "M  EXPAND";
            Place(mapRect,new Vector2(.5f,1),new Vector2(.5f,1),new Vector2(0,-40),new Vector2(width,height));
            Place(north.rectTransform,new Vector2(0,1),new Vector2(0,1),new Vector2(6,-4),new Vector2(28,26));
            Place(distance.rectTransform,new Vector2(1,0),new Vector2(1,0),new Vector2(-12,2),new Vector2(panelWidth*.55f,29));
            var legend = (RectTransform)panel.Find("Car legend");
            Place(legend,new Vector2(0,0),new Vector2(0,0),new Vector2(12,2),new Vector2(panelWidth*.45f,29));
            float carSize = expanded ? 38 : 25;
            carMarker.sizeDelta = new Vector2(carSize, carSize);
            float exitSize = expanded ? 34 : 25;
            exitMarker.sizeDelta = new Vector2(exitSize, exitSize);
            exitCaption.gameObject.SetActive(expanded);
            UpdateMarkers();
        }

        public void Hide()
        {
            if (panel == null) return;
            Expanded = false;
            panel.gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            if (panel != null && panel.gameObject.activeSelf) UpdateMarkers();
        }

        private void UpdateMarkers()
        {
            if (car == null) return;
            SetMarker(carMarker, car.position, 13);
            Vector3 forward = car.forward;
            carMarker.localRotation = Quaternion.Euler(0, 0, -Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg);
            SetMarker(exitMarker, exitPosition, 13);
            // Keep the parking label inside the view, to the left of the eastern exit.
            Vector2 exitPoint = exitMarker.anchoredPosition;
            exitCaption.anchorMin = exitCaption.anchorMax = new Vector2(.5f, .5f);
            exitCaption.pivot = new Vector2(1, .5f);
            exitCaption.sizeDelta = new Vector2(130, 30);
            exitCaption.anchoredPosition = exitPoint - new Vector2(exitMarker.sizeDelta.x * .5f + 4, 0);
            float metres = Vector2.Distance(new Vector2(car.position.x, car.position.z), new Vector2(exitPosition.x, exitPosition.z));
            int rounded = Mathf.RoundToInt(metres);
            if (rounded != lastDistance)
            {
                lastDistance = rounded;
                distance.text = "EXIT  " + rounded + " m";
            }
        }

        private void SetMarker(RectTransform marker, Vector3 position, float padding)
        {
            Vector2 size = mapRect.sizeDelta;
            float x = (position.x - world.min.x) / world.size.x - .5f;
            float y = (position.z - world.min.z) / world.size.z - .5f;
            marker.anchorMin = marker.anchorMax = marker.pivot = new Vector2(.5f, .5f);
            marker.anchoredPosition = new Vector2(Mathf.Clamp(x * size.x, -size.x*.5f+padding, size.x*.5f-padding),
                Mathf.Clamp(y * size.y, -size.y*.5f+padding, size.y*.5f-padding));
        }

        private static Texture2D CreateArrow()
        {
            const int size = 48;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Car heading arrow", filterMode = FilterMode.Bilinear };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float px = Mathf.Abs(x - (size - 1) * .5f);
                float half = Mathf.Max(0, (43 - y) * .50f);
                bool outside = y < 4 || y > 43 || px > half || (y < 13 && px < 7-y*.4f);
                if (outside) continue;
                bool border = y < 7 || y > 39 || px > half - 2.5f;
                pixels[y * size + x] = border ? new Color32(22, 29, 36, 255) : (Color32)CarColor;
            }
            texture.SetPixels32(pixels);texture.Apply();
            return texture;
        }

        private static RectTransform Rect(Transform parent, string name)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        private static void Place(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = anchor; rect.pivot = pivot;
            rect.anchoredPosition = position; rect.sizeDelta = size;
        }

        private static TextMeshProUGUI Label(Transform parent, TMP_FontAsset font, string name, string value, float size, Color color, TextAlignmentOptions alignment)
        {
            var rect = Rect(parent, name);
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = font; text.text = value; text.fontSize = size; text.fontStyle = FontStyles.Bold;
            text.color = color; text.alignment = alignment; text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            return text;
        }

        private void OnDestroy()
        {
            if (mapCamera != null) Destroy(mapCamera.gameObject);
            if (mapTexture != null) { mapTexture.Release(); Destroy(mapTexture); }
            if (arrowTexture != null) Destroy(arrowTexture);
        }
    }
}
