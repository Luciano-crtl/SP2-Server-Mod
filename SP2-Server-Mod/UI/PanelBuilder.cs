using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using Assets.Scripts.UI;
using Assets.Scripts.UI.Controls;
using Jundroo.Juicy.Widgets;

namespace SP2ServerMod.UI
{
    // One thing in a row: a text or a button, `Span` of the row's 12 columns wide.
    internal sealed class Cell
    {
        public int Span;
        public string Text = "";
        public Action Click;                  // null: not a button
        public string Style = "btn-default";  // of a button
        public string Tooltip;
        public string Color;                  // of a text
        public bool Trash;                    // a button with the delete icon instead of a text
        public string IconName;               // a button with this icon of a spawn type (and the text beside it, if any)

        public static Cell Icon(string icon, string text, int span, Action click, string style = "btn-default", string tooltip = null)
        {
            return new Cell { IconName = icon, Text = text, Span = span, Click = click, Style = style, Tooltip = tooltip };
        }

        public static Cell Button(string text, int span, Action click, string style = "btn-default", string tooltip = null)
        {
            return new Cell { Text = text, Span = span, Click = click, Style = style, Tooltip = tooltip };
        }

        public static Cell Label(string text, int span, string tooltip = null, string color = null)
        {
            return new Cell { Text = text, Span = span, Tooltip = tooltip, Color = color };
        }

        public static Cell Delete(int span, Action click, string tooltip)
        {
            return new Cell { Span = span, Click = click, Tooltip = tooltip, Trash = true };
        }

        public static Cell Gap(int span)
        {
            return new Cell { Span = span };
        }
    }

    // Creates the game's own controls (headers, text rows, toggles, sliders, buttons) inside a parent widget. The controls come from templates
    // the game defines in its "Xml/Styles" file. (Adapted from the Armor Mod's panel, which is known to work in the game.)
    // Texts that the player typed (names, craft labels) are set on the widgets after they are made: in a layout attribute a leading "@" would be
    // read as one of the stylesheet's constants.
    internal sealed class PanelBuilder
    {
        public const string Gray = "#AAAAAA";
        public const string Orange = "#FFAE00";

        // Which sections the player collapsed. Kept between openings of the windows.
        private static readonly Dictionary<string, bool> CollapsedSections = new Dictionary<string, bool>();

        public Widget Parent { get; private set; }

        public PanelBuilder(Widget parent)
        {
            Parent = parent;
        }

        private Widget Template(string templateId, string label = null, string tooltip = null, string unit = null)
        {
            List<XAttribute> attributes = new List<XAttribute>();
            if (label != null) attributes.Add(new XAttribute("label", label));
            if (!string.IsNullOrEmpty(tooltip)) attributes.Add(new XAttribute("tooltip", tooltip));
            if (unit != null) attributes.Add(new XAttribute("unit", unit));
            return Parent.Context.CreateWidgetFromTemplate(templateId, Parent, attributes);
        }

        private Widget Create(XElement element)
        {
            return Parent.Context.CreateWidget(element, Parent, Parent.Stylesheet);
        }

        // Side by side columns of equal width, each as tall as what is put in it. sectionBreak: a collapsed header above does not hide them.
        public PanelBuilder[] Columns(int count, bool sectionBreak = false)
        {
            XElement layout = new XElement("HorizontalLayout",
                new XAttribute("spacing", "16"),
                new XAttribute("childControlWidth", "true"),
                new XAttribute("childControlHeight", "true"),
                new XAttribute("childForceExpandWidth", "false"),
                new XAttribute("childForceExpandHeight", "false"),
                new XAttribute("childAlignment", "UpperLeft"));
            if (sectionBreak) layout.Add(new XAttribute("class", "control-header-break"));

            for (int i = 0; i < count; i++)
            {
                layout.Add(new XElement("VerticalLayout",
                    new XAttribute("useLayoutElement", "true"),
                    new XAttribute("preferredWidth", "0"),
                    new XAttribute("flexibleWidth", "1"),
                    new XAttribute("spacing", "8"),
                    new XAttribute("childControlWidth", "true"),
                    new XAttribute("childControlHeight", "true"),
                    new XAttribute("childForceExpandWidth", "true"),
                    new XAttribute("childForceExpandHeight", "false"),
                    new XAttribute("childAlignment", "UpperLeft")));
            }
            return Create(layout).Widgets.Select(column => new PanelBuilder(column)).ToArray();
        }

        // A row of texts and buttons.
        public void Row(int height, params Cell[] cells)
        {
            XElement row = new XElement("Row", new XAttribute("height", height), new XAttribute("spacing", "8"));
            foreach (Cell cell in cells)
            {
                XElement element;
                if (cell.Trash)
                {
                    element = new XElement("Button", new XAttribute("class", "btn btn-danger list-item-delete-button"), new XElement("Image"));
                }
                else if (cell.Click != null && cell.IconName != null)
                {
                    // Alone, the icon is in the middle; with a text it sits at the left.
                    XElement icon = new XElement("Image", new XAttribute("width", height - 12), new XAttribute("height", height - 12),
                        new XAttribute("anchor", cell.Text.Length > 0 ? "MiddleLeft" : "MiddleCenter"),
                        new XAttribute("position", cell.Text.Length > 0 ? "10 0" : "0 0"));
                    element = new XElement("Button", new XAttribute("class", "btn " + cell.Style), icon);
                    // The text keeps clear of the icon (margin: top right bottom left).
                    if (cell.Text.Length > 0)
                        element.Add(new XElement("Text", new XAttribute("text", ""), new XAttribute("margin", "5 8 5 " + (height + 2))));
                }
                else if (cell.Click != null)
                {
                    element = new XElement("Button", new XAttribute("class", "btn " + cell.Style), new XElement("Text", new XAttribute("text", "")));
                }
                else if (cell.Text.Length > 0)
                {
                    element = new XElement("Text",
                        new XAttribute("class", "label-text"),
                        new XAttribute("alignment", "Left"),
                        new XAttribute("wordWrapping", "false"),
                        new XAttribute("overflow", "Ellipsis"),
                        new XAttribute("raycastTarget", cell.Tooltip != null ? "true" : "false"),
                        new XAttribute("text", ""));
                    if (cell.Color != null) element.Add(new XAttribute("color", cell.Color));
                }
                else element = new XElement("Empty");
                element.Add(new XAttribute("colSpan", cell.Span));
                // The game's button style is 48 high; in a lower row the button would stick out of it.
                if (element.Name == "Button") element.Add(new XAttribute("height", height));
                row.Add(element);
            }

            Widget created = Create(row);
            for (int i = 0; i < cells.Length && i < created.Widgets.Count; i++)
            {
                Cell cell = cells[i];
                Widget widget = created.Widgets[i];
                if (cell.Tooltip != null) widget.Tooltip = cell.Tooltip;
                if (cell.IconName != null) KindIcons.Show(widget.Widgets.OfType<ImageWidget>().FirstOrDefault(), cell.IconName);
                if (cell.Text.Length > 0)
                {
                    TextWidget text = widget as TextWidget ?? widget.Widgets.OfType<TextWidget>().FirstOrDefault();
                    if (text != null)
                    {
                        // The game's text style is taller than a low row, and then "Ellipsis" draws nothing at all.
                        if (cell.Click == null && height < 40) text.TextMeshPro.overflowMode = TMPro.TextOverflowModes.Overflow;
                        text.Text = cell.Text;
                    }
                }
                if (cell.Click != null)
                {
                    Action click = cell.Click;
                    widget.Clicked += (Widget w) => Run(click);
                }
            }
        }

        // A title of a part of a window.
        public void Title(string text, string color)
        {
            Widget row = Create(new XElement("Row", new XAttribute("height", "34"),
                new XElement("Text",
                    new XAttribute("colSpan", "12"),
                    new XAttribute("alignment", "Left"),
                    new XAttribute("fontSize", "22"),
                    new XAttribute("fontStyle", "Bold"),
                    new XAttribute("color", color),
                    new XAttribute("text", ""))));
            TextWidget label = row.Widgets.OfType<TextWidget>().FirstOrDefault();
            if (label != null) label.Text = text;
        }

        // A line of text across the whole width.
        public void Line(string text, string color = Gray, string tooltip = null)
        {
            Row(26, Cell.Label(text, 12, tooltip, color));
        }

        // A centered line whose text changes while the window is open.
        public TextWidget LiveLine(string text, string color = Gray)
        {
            // As high as Line(): in a lower row the game's text style does not fit, and with "Ellipsis" nothing at all is drawn.
            Widget row = Create(new XElement("Row", new XAttribute("height", "26"),
                new XElement("Text",
                    new XAttribute("class", "label-text"),
                    new XAttribute("colSpan", "12"),
                    new XAttribute("alignment", "Center"),
                    new XAttribute("wordWrapping", "false"),
                    new XAttribute("color", color),
                    new XAttribute("text", ""))));
            TextWidget label = row.Widgets.OfType<TextWidget>().FirstOrDefault();
            if (label != null)
            {
                label.TextMeshPro.overflowMode = TMPro.TextOverflowModes.Overflow;
                label.Text = text;
            }
            return label;
        }

        // A long text, broken into lines of about `width` characters.
        public void Paragraph(string text, int width, string color = Gray)
        {
            string line = "";
            foreach (string word in text.Split(' '))
            {
                if (line.Length > 0 && line.Length + 1 + word.Length > width)
                {
                    Line(line, color);
                    line = word;
                }
                else line = line.Length == 0 ? word : line + " " + word;
            }
            if (line.Length > 0) Line(line, color);
        }

        // A row of a list like the game's aircraft selector: a name, a short mark on the right, a line of details and a warning under it.
        public void ListItem(string name, string mark, string details, string warning, Action click)
        {
            Widget item = Template("craft-list-item");

            // The template has the selector's rename and delete buttons: not ours.
            foreach (string id in new[] { "rename-button", "delete-button" })
            {
                Widget button = item.FindWidget(id);
                if (button != null) button.Destroy();
            }

            SetText(item, "item-name", name);
            SetText(item, "item-details", mark);
            SetText(item, "item-tags", details);
            SetText(item, "item-path", warning);
            if (warning.Length > 0)
            {
                TextWidget text = item.FindWidget<TextWidget>("item-path");
                if (text != null) text.SetStyle("color", Orange);
            }
            item.Clicked += (Widget w) => Run(click);
        }

        // A list row for a spawn type: the list's own look, with the type's icon at the left. `selected`: its part is open below it.
        public void TypeItem(string iconName, string name, string mark, string details, bool selected, Action click)
        {
            Widget item = Template("craft-list-item");
            foreach (string id in new[] { "rename-button", "delete-button" })
            {
                Widget button = item.FindWidget(id);
                if (button != null) button.Destroy();
            }

            SetText(item, "item-name", name);
            SetText(item, "item-details", mark);
            SetText(item, "item-tags", details);
            SetText(item, "item-path", "");

            // Room for the icon: the name and the line under it move to the right.
            TextWidget title = item.FindWidget<TextWidget>("item-name");
            if (title != null) title.SetStyle("margin", "0 60 0 80");
            TextWidget tags = item.FindWidget<TextWidget>("item-tags");
            if (tags != null && tags.Parent != null) tags.Parent.SetStyle("padding", "0 15 0 80");

            Widget icon = item.Context.CreateWidget(XElement.Parse("<Image anchor='MiddleLeft' position='18 0' width='46' height='46' />"),
                item, item.Stylesheet);
            KindIcons.Show(icon, iconName);

            item.EnableClass("list-item-selected", selected);
            item.Clicked += (Widget w) => Run(click);
        }

        // A click on one of the row's texts must reach the row, not stop at the text.
        private static void SetText(Widget parent, string id, string value)
        {
            TextWidget text = parent.FindWidget<TextWidget>(id);
            if (text == null) return;
            text.Text = value;
            text.TextMeshPro.raycastTarget = false;
        }

        // A clickable section title. Everything added after it, up to the next header, is hidden when the player collapses it.
        public void Header(string title, bool collapsed = false)
        {
            HeaderScript header = Template("control-header").GetComponentInChildren<HeaderScript>();
            header.LabelText = title;

            bool wasCollapsed;
            header.StartCollapsed = CollapsedSections.TryGetValue(title, out wasCollapsed) ? wasCollapsed : collapsed;
            header.CollapsedStateChanged += (object sender, HeaderScript.CollapsedStateChangedEventArgs e) =>
            {
                CollapsedSections[title] = e.IsCollapsed;
            };
        }

        public TextControl Text(string label, string value)
        {
            TextControl control = new TextControl(Template("control-text"));
            control.LabelText = label;
            control.ValueText.Text = value;
            return control;
        }

        public ToggleControl Toggle(string label, string tooltip, bool value, Action<bool> changed)
        {
            ToggleControl control = new ToggleControl(Template("control-toggle", label, tooltip));
            control.LabelText = label;
            control.IsOn = value;   // set before listening, so it doesn't count as a change
            control.ValueChanged += (bool x) => Run(() => changed(x));
            return control;
        }

        // A row with a label and a box where text can be typed (the game's own "control-spinner-input-label" with a plain text box). changed runs
        // when the typing is finished (Enter, or the box loses the focus) and only if the text is different from what it was.
        public TMPro.TMP_InputField TextInput(string label, string tooltip, string value, int maxLength, Action<string> changed)
        {
            List<XAttribute> attributes = new List<XAttribute>
            {
                new XAttribute("label", label),
                new XAttribute("contentType", "Standard"),
                new XAttribute("placeholderText", "Enter text..."),
            };
            if (!string.IsNullOrEmpty(tooltip)) attributes.Add(new XAttribute("tooltip", tooltip));
            Widget row = Parent.Context.CreateWidgetFromTemplate("control-spinner-input-label", Parent, attributes);
            TMPro.TMP_InputField field = row != null ? row.GetComponentInChildren<TMPro.TMP_InputField>(true) : null;
            if (field == null) return null;
            field.text = value ?? "";
            field.characterLimit = maxLength;
            string typedFrom = field.text;
            field.onSelect.AddListener(text => typedFrom = field.text);
            field.onEndEdit.AddListener(text =>
            {
                if (text != typedFrom) Run(() => changed(text));
            });
            return field;
        }

        // For long texts: the label on a line and, under it, a box of several lines as wide as the column. Enter starts a new line; changed runs
        // when the box loses the focus and only if the text is different from what it was.
        public TMPro.TMP_InputField LongTextInput(string label, string tooltip, string value, int maxLength, int height, Action<string> changed)
        {
            Line(label, "#F0F0F0", tooltip);
            Widget box = Create(new XElement("Empty", new XAttribute("height", height),
                new XElement("Input", new XAttribute("anchor", "Stretch"), new XAttribute("height", height),
                    new XAttribute("lineType", "MultiLineNewline"), new XAttribute("alignment", "TopLeft"),
                    new XAttribute("wordWrapping", "true"), new XAttribute("placeholderText", "Enter text..."))));
            TMPro.TMP_InputField field = box.GetComponentInChildren<TMPro.TMP_InputField>(true);
            if (field == null) return null;
            field.characterLimit = maxLength;
            field.text = value ?? "";
            string typedFrom = field.text;
            field.onSelect.AddListener(text => typedFrom = field.text);
            field.onEndEdit.AddListener(text =>
            {
                if (text != typedFrom) Run(() => changed(text));
            });
            return field;
        }

        // The game's slider with a box beside it where the value can be typed in.
        // steps: how many positions the slider has (0 = smooth). changed: while dragging or typing. released: when the mouse is let go, or the typing is done.
        public SliderControl Slider(string label, string tooltip, float min, float max, int steps,
                                    float value, string unit, Func<float, string> format,
                                    Action<float> changed, Action<float> released)
        {
            SliderControl control = new SliderControl(Template("control-slider-text", label, tooltip, unit ?? ""));
            control.LabelText = label;
            control.SetRange(min, max, steps);
            control.ValueFormatter = format;
            control.SetValue(value);

            // Listen only after the first SetValue, or opening the panel would "change" the setting.
            control.OnValueChanged += (float oldValue, float x) => Run(() => changed(x));
            if (released != null)
            {
                control.OnRelease += (float oldValue, float x) => Run(() => released(x));
                if (control.ValueInput != null && control.ValueInput.Input != null)
                {
                    float typedFrom = value;
                    control.ValueInput.Input.onSelect.AddListener(text => typedFrom = control.Value);
                    control.ValueInput.Input.onEndEdit.AddListener(text =>
                    {
                        if (control.Value != typedFrom) Run(() => released(control.Value));
                    });
                }
            }
            return control;
        }

        // A mistake in one control's code must not break the whole panel.
        private static void Run(Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                SP2ServerModPlugin.Log.LogError(e);
            }
        }
    }
}
