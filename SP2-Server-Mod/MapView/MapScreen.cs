using System.Collections.Generic;
using System.Xml.Linq;
using Assets.Scripts.UI;
using Jundroo.Juicy;
using Jundroo.Juicy.Widgets;
using SP2ServerMod.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SP2ServerMod.MapView
{
    // What is on the screen while the map is open: the map's picture and, over it, the marks and the windows. The windows, their buttons and
    // the texts are the game's own interface, on a canvas of the map's so that they are over everything else. Positions given to the marks are
    // in screen pixels from the bottom left corner.
    internal sealed class MapScreen
    {
        private readonly GameObject root;
        private readonly Canvas canvas;
        private readonly Canvas gameCanvas;
        private readonly WidgetContext context;
        private readonly Widget page;           // the whole screen: the windows are its children
        private readonly RawImage picture;
        private readonly RectTransform marks;
        private readonly Image scaleBar;
        private readonly TextWidget scaleText;

        private readonly List<Image> images = new List<Image>();
        private readonly List<TextWidget> texts = new List<TextWidget>();
        private readonly List<RaycastResult> hits = new List<RaycastResult>();
        private int imagesUsed, textsUsed;

        private static Sprite disc, triangle, rose, area;

        public MapBarScript Bar { get; private set; }
        public MapTypesScript Types { get; private set; }
        public MapStatusScript Status { get; private set; }
        public MapMenuScript Menu { get; private set; }

        private Vector2 menuAt;

        // Screen pixels in one unit of the game's interface (its size setting).
        public float Scale
        {
            get { return canvas.scaleFactor; }
        }

        public MapScreen()
        {
            UserInterface ui = Assets.Scripts.Game.Instance.UserInterface;
            gameCanvas = ui.Transform != null ? ui.Transform.GetComponentInParent<Canvas>() : null;

            root = new GameObject("SP2SM map", typeof(RectTransform));
            canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30000;
            canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.Normal |
                                              AdditionalCanvasShaderChannels.Tangent;
            if (gameCanvas != null)
            {
                canvas.referencePixelsPerUnit = gameCanvas.referencePixelsPerUnit;
                canvas.additionalShaderChannels |= gameCanvas.additionalShaderChannels;
            }
            root.AddComponent<GraphicRaycaster>();
            FollowScale();

            GameObject back = new GameObject("picture", typeof(RectTransform));
            back.transform.SetParent(root.transform, false);
            Stretch((RectTransform)back.transform);
            picture = back.AddComponent<RawImage>();

            context = ui.CreateContext((RectTransform)root.transform, null);
            page = context.LoadWidgetFromXml(XElement.Parse(
                "<Xml><Stylesheets><Stylesheet path='Xml/Styles' /></Stylesheets><Widgets><Empty anchor='Stretch' /></Widgets></Xml>"), null);
            Stretch(page.Rect);

            GameObject layer = new GameObject("marks", typeof(RectTransform), typeof(LayoutElement));
            layer.GetComponent<LayoutElement>().ignoreLayout = true;
            marks = (RectTransform)layer.transform;
            marks.SetParent(page.Rect, false);
            Stretch(marks);

            scaleBar = NewImage("scale");
            scaleText = NewText();
            scaleText.TextMeshPro.alignment = TMPro.TextAlignmentOptions.BottomLeft;

            Bar = Window<MapBarScript>(ServerPanel.MapBarPath);
            Types = Window<MapTypesScript>(ServerPanel.MapTypesPath);
            Status = Window<MapStatusScript>(ServerPanel.MapStatusPath);
        }

        public void Destroy()
        {
            Object.Destroy(root);
        }

        // Every frame: the interface's own animations and tooltips, and its size setting.
        public void Update()
        {
            FollowScale();
            context.LateUpdate();
            PlaceMenu();
        }

        public void Picture(Texture map)
        {
            if (picture.texture != map) picture.texture = map;
        }

        public void ShowTypes(bool show)
        {
            if (show == TypesShown) return;
            if (show) Types = Window<MapTypesScript>(ServerPanel.MapTypesPath);
            else Types.Close();
        }

        public bool TypesShown
        {
            get { return Types != null && !Types.IsClosed; }
        }

        // The small window of a right click, its corner at the mouse.
        public void OpenMenu(Vector2 at)
        {
            CloseMenu();
            menuAt = at;
            Menu = Window<MapMenuScript>(ServerPanel.MapMenuPath);
            PlaceMenu();
        }

        public void CloseMenu()
        {
            if (Menu != null && !Menu.IsClosed) Menu.Close();
            Menu = null;
        }

        // Is the mouse over one of the windows (and not over the map itself)?
        public bool OverWindows(Vector2 screen)
        {
            EventSystem system = EventSystem.current;
            if (system == null) return false;
            hits.Clear();
            system.RaycastAll(new PointerEventData(system) { position = screen }, hits);
            return hits.Count > 0 && hits[0].gameObject != picture.gameObject;
        }

        private T Window<T>(string path) where T : ModDialogScript
        {
            Widget widget = context.LoadWidgetFromXml(path, page);
            return widget.GetComponentInChildren<T>(true);
        }

        private void PlaceMenu()
        {
            if (Menu == null || Menu.IsClosed || Menu.Panel == null) return;
            RectTransform rect = Menu.Panel.Rect;   // the window itself: what holds it covers the whole screen
            float width = Screen.width / Scale, height = Screen.height / Scale;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(0f, 1f);
            Vector2 at = menuAt / Scale;
            float x = Mathf.Clamp(at.x + 8f, 4f, Mathf.Max(4f, width - rect.rect.width - 4f));
            float y = Mathf.Clamp(at.y, Mathf.Min(height - 4f, rect.rect.height + 4f), height - 4f);
            rect.anchoredPosition = new Vector2(x, y);
        }

        private void FollowScale()
        {
            canvas.scaleFactor = gameCanvas != null ? gameCanvas.scaleFactor : Mathf.Max(0.5f, Screen.height / 1080f);
        }

        // ---- The marks: placed again each frame from a pool ----------------------------------

        public void BeginMarks()
        {
            imagesUsed = 0;
            textsUsed = 0;
        }

        public void Disc(Vector2 at, float diameter, Color color)
        {
            Image image = NextImage(disc != null ? disc : disc = MakeDisc());
            Set(image.rectTransform, at, new Vector2(diameter, diameter), 0f);
            image.color = color;
        }

        // An arrow head pointing along "direction".
        public void Triangle(Vector2 at, float size, Vector2 direction, Color color)
        {
            Image image = NextImage(triangle != null ? triangle : triangle = MakeTriangle());
            Set(image.rectTransform, at, new Vector2(size, size), Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f);
            image.color = color;
        }

        // A spawn type's icon. The player's own pictures keep their colours.
        public void Icon(Vector2 at, float size, string icon, Color color)
        {
            Image image = NextImage(KindIcons.Get(icon));
            image.preserveAspect = true;
            Set(image.rectTransform, at, new Vector2(size, size), 0f);
            image.color = KindIcons.IsOwn(icon) ? Color.white : color;
        }

        // A see-through circle with a clear rim (flattened by the caller when the view is tilted).
        public void Area(Vector2 at, Vector2 size, Color color)
        {
            Image image = NextImage(area != null ? area : area = MakeArea());
            Set(image.rectTransform, at, size, 0f);
            image.color = color;
        }

        // The compass rose, turned with the view (heading: what is up on the screen, 0 = north).
        public void Rose(Vector2 at, float size, float heading, Color tint)
        {
            Image image = NextImage(rose != null ? rose : rose = MakeRose());
            Set(image.rectTransform, at, new Vector2(size, size), heading);
            image.color = tint;
        }

        public void Line(Vector2 from, Vector2 to, float width, Color color)
        {
            Image image = NextImage(null);
            Vector2 d = to - from;
            Set(image.rectTransform, (from + to) * 0.5f, new Vector2(d.magnitude, width), Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            image.color = color;
        }

        // size: in the interface's units, like the game's texts.
        public void Write(Vector2 at, string text, float size, Color color, bool centered, bool bold = false)
        {
            if (textsUsed == texts.Count) texts.Add(NewText());
            TextWidget label = texts[textsUsed++];
            label.gameObject.SetActive(true);
            label.transform.SetAsLastSibling();
            label.Text = text;
            label.TextMeshPro.fontSize = size;
            label.TextMeshPro.fontStyle = bold ? TMPro.FontStyles.Bold : TMPro.FontStyles.Normal;
            label.TextMeshPro.color = color;
            label.TextMeshPro.alignment = centered ? TMPro.TextAlignmentOptions.Center : TMPro.TextAlignmentOptions.Left;
            RectTransform rect = label.Rect;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(centered ? 0.5f : 0f, 0.5f);
            rect.sizeDelta = new Vector2(260f, 26f);
            rect.anchoredPosition = at / Scale;
        }

        public void EndMarks()
        {
            for (int i = imagesUsed; i < images.Count; i++) images[i].gameObject.SetActive(false);
            for (int i = textsUsed; i < texts.Count; i++) texts[i].gameObject.SetActive(false);
        }

        // The line that says how long a distance on the map is, at the bottom left.
        public void SetScale(float pixels, string label)
        {
            RectTransform bar = scaleBar.rectTransform;
            bar.anchorMin = bar.anchorMax = bar.pivot = Vector2.zero;
            bar.anchoredPosition = new Vector2(20f, 16f);
            bar.sizeDelta = new Vector2(pixels / Scale, 4f);

            RectTransform text = scaleText.Rect;
            text.anchorMin = text.anchorMax = text.pivot = Vector2.zero;
            text.anchoredPosition = new Vector2(20f, 22f);
            text.sizeDelta = new Vector2(200f, 26f);
            scaleText.Text = label;
        }

        private Image NextImage(Sprite sprite)
        {
            if (imagesUsed == images.Count) images.Add(NewImage("mark"));
            Image image = images[imagesUsed++];
            image.gameObject.SetActive(true);
            image.transform.SetAsLastSibling();   // drawn in the order they are asked for
            image.sprite = sprite;
            image.preserveAspect = false;
            return image;
        }

        private Image NewImage(string name)
        {
            GameObject made = new GameObject(name, typeof(RectTransform));
            made.transform.SetParent(marks, false);
            Image image = made.AddComponent<Image>();
            image.raycastTarget = false;
            return image;
        }

        // A text in the game's own style.
        private TextWidget NewText()
        {
            Widget made = context.CreateWidget(new XElement("Text", new XAttribute("text", "")), page, page.Stylesheet);
            TextWidget text = (TextWidget)made;
            text.Rect.SetParent(marks, false);
            text.TextMeshPro.raycastTarget = false;
            text.TextMeshPro.richText = false;   // names of places are shown as they are
            text.TextMeshPro.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            text.TextMeshPro.overflowMode = TMPro.TextOverflowModes.Overflow;
            return text;
        }

        private void Set(RectTransform rect, Vector2 at, Vector2 size, float angle)
        {
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size / Scale;
            rect.anchoredPosition = at / Scale;
            rect.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static Sprite MakeArea()
        {
            const int size = 256;
            Texture2D made = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            Color32[] pixels = new Color32[size * size];
            float half = size * 0.5f;
            for (int j = 0; j < size; j++)
                for (int i = 0; i < size; i++)
                {
                    float d = Vector2.Distance(new Vector2(i + 0.5f, j + 0.5f), new Vector2(half, half));
                    float alpha = d > half - 5f ? 0.95f : 0.3f;
                    alpha *= Mathf.Clamp01(half - d);      // the smooth edge
                    pixels[j * size + i] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            made.SetPixels32(pixels);
            made.Apply();
            return Sprite.Create(made, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        private static Sprite MakeRose()
        {
            const int size = 256;
            Texture2D made = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            Color32[] pixels = new Color32[size * size];
            for (int j = 0; j < size; j++)
                for (int i = 0; i < size; i++)
                    pixels[j * size + i] = CompassRose.Pixel(i, j, size);
            made.SetPixels32(pixels);
            made.Apply();
            return Sprite.Create(made, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        // A white disc with a dark edge (tinted by the image's colour).
        private static Sprite MakeDisc()
        {
            return Draw((x, y) =>
            {
                float r = Mathf.Sqrt(x * x + y * y);
                float alpha = Mathf.Clamp01((1f - r) * 24f);
                float shade = r > 0.78f ? 0.15f : 1f;
                return new Color(shade, shade, shade, alpha);
            });
        }

        // An arrow head pointing up.
        private static Sprite MakeTriangle()
        {
            return Draw((x, y) =>
            {
                float side = (0.9f - y) * 0.5f - Mathf.Abs(x);       // inside the two slanted edges
                float inside = Mathf.Min(side, y + 0.8f);
                float alpha = Mathf.Clamp01(inside * 24f);
                float shade = inside < 0.1f ? 0.15f : 1f;
                return new Color(shade, shade, shade, alpha);
            });
        }

        // x and y from -1 to 1.
        private static Sprite Draw(System.Func<float, float, Color> color)
        {
            const int size = 64;
            Texture2D made = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            Color32[] pixels = new Color32[size * size];
            for (int j = 0; j < size; j++)
                for (int i = 0; i < size; i++)
                    pixels[j * size + i] = color((i + 0.5f) / size * 2f - 1f, (j + 0.5f) / size * 2f - 1f);
            made.SetPixels32(pixels);
            made.Apply();
            return Sprite.Create(made, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }
    }
}
