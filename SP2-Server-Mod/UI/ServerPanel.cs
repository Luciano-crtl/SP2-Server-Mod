using System;
using System.Linq;
using System.Xml.Linq;
using Assets.Scripts.Flight.UI.Panels;
using Jundroo.Juicy.Widgets;

namespace SP2ServerMod.UI
{
    // Opens and closes the mod's windows (only one at a time: the main one, the match editor or the spawn bar), adds the button to the
    // flight menu and provides the windows' layouts.
    internal static class ServerPanel
    {
        // The paths the game "loads" for the windows. UiPatches hands out our own XML for them.
        private const string MainPath = "Mods/SP2ServerMod/Panel";
        private const string EditorPath = "Mods/SP2ServerMod/Editor";

        // The map's windows are made by the map itself, on its own canvas (MapView/MapScreen).
        internal const string MapBarPath = "Mods/SP2ServerMod/MapBar";
        internal const string MapTypesPath = "Mods/SP2ServerMod/MapTypes";
        internal const string MapStatusPath = "Mods/SP2ServerMod/MapStatus";
        internal const string MapMenuPath = "Mods/SP2ServerMod/MapMenu";

        public const string ButtonId = "sp2-server-mod-menu-button";

        private const string ButtonColor = "#3A8FE8";
        private const string ButtonColorActive = "#1F63B0";

        private static ModDialogScript window;
        private static string matchId;
        private static ButtonWidget menuButton;
        private static float attachAt = -1f;

        public static bool IsOpen
        {
            get { return window != null && !window.IsClosed; }
        }

        // The match the editor is showing (null once it is gone from the list). Looked up by id: reading the files again
        // makes new objects.
        public static MatchDefinition CurrentMatch
        {
            get { return MatchRegistry.Loaded.FirstOrDefault(match => match.Id == matchId); }
        }

        // The match of the editor while it is open, else null (for the map).
        public static string EditedMatchId
        {
            get { return IsOpen && window is MatchEditorScript ? matchId : null; }
        }

        // Called each time the flight menu is built.
        public static void AddMenuButton(Widget menu)
        {
            if (menu.FindWidget(ButtonId) != null) return;

            XElement element = new XElement("Button",
                new XAttribute("id", ButtonId),
                new XAttribute("class", "btn btn-default menu-tooltip"),
                new XAttribute("color", ButtonColor),
                new XAttribute("tooltip", "Matches: teams, spawns and crafts."),
                new XElement("Text", new XAttribute("text", "SP2 Server Mod")));

            ButtonWidget button = (ButtonWidget)menu.Context.CreateWidget(element, menu, menu.Stylesheet);
            button.Clicked += (Widget w) => Toggle();

            menuButton = button;
            UpdateButtonColor();
        }

        // A copy of the plugin loaded while a flight is on (a reload with F6) missed the moment the game built the flight menu, so it adds
        // its button to the menu that is already there. Called once, a moment after loading, so the copy it replaces has taken its own
        // button out first.
        public static void Tick()
        {
            if (attachAt < 0f) attachAt = UnityEngine.Time.unscaledTime + 1.5f;
            if (attachAt == 0f || UnityEngine.Time.unscaledTime < attachAt) return;
            attachAt = 0f;
            AttachToExistingMenus();
        }

        private static void AttachToExistingMenus()
        {
            foreach (MenuPanelScript script in UnityEngine.Object.FindObjectsByType<MenuPanelScript>(
                         UnityEngine.FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None))
            {
                Widget widget = script != null ? script.Widget : null;
                if (widget != null) AddMenuButton(widget);
            }
        }

        // The plugin is being unloaded: the window is closed and the button leaves the flight menu.
        public static void Shutdown()
        {
            ButtonWidget button = menuButton;
            menuButton = null;   // so that closing the window does not try to paint the button

            Close();
            if (button != null) button.Destroy();
        }

        public static void Toggle()
        {
            if (IsOpen) Close();
            else OpenMain();
        }

        public static void OpenMain()
        {
            Show<ServerPanelScript>(MainPath);
        }

        public static void OpenEditor(string id)
        {
            matchId = id;
            Show<MatchEditorScript>(EditorPath);
        }

        private static void Close()
        {
            ModDialogScript open = window;
            window = null;
            if (open != null && !open.IsClosed) open.Close();
            UpdateButtonColor();
        }

        private static void Show<T>(string path) where T : ModDialogScript
        {
            try
            {
                Close();
                T opened = Assets.Scripts.Game.Instance.UserInterface.CreateDialog<T>(path);
                opened.Closed += (Assets.Scripts.UI.IDialog d) =>
                {
                    if (!ReferenceEquals(window, d)) return;   // another window has taken its place already
                    window = null;
                    UpdateButtonColor();
                };
                window = opened;
            }
            catch (Exception e)
            {
                SP2ServerModPlugin.Log.LogError("Couldn't open the SP2 Server Mod window: " + e);
                window = null;
            }
            UpdateButtonColor();
        }

        private static void UpdateButtonColor()
        {
            if (menuButton != null)
                menuButton.SetStyle("color", IsOpen ? ButtonColorActive : ButtonColor);
        }

        // The layout of one of our windows, or null when the path is not ours. The same kind of window as the Armor Mod's; the main one sits on
        // the other side of the screen so both can be open.
        public static XElement BuildLayout(string path)
        {
            switch (path)
            {
                case MainPath: return Layout(typeof(ServerPanelScript), "sp2sm-main", 520, "SP2 Server Mod", "TopRight", "-25 -25");
                case EditorPath: return Layout(typeof(MatchEditorScript), "sp2sm-editor", 1040, "Match", "MiddleCenter", "0 0");
                case MapBarPath: return Layout(typeof(MapView.MapBarScript), "sp2sm-map-bar", 600, "Map", "TopCenter", "0 -10");
                case MapTypesPath: return Layout(typeof(MapView.MapTypesScript), "sp2sm-map-types", 600, "Spawn types", "TopRight", "-10 -10");
                case MapStatusPath: return Layout(typeof(MapView.MapStatusScript), "sp2sm-map-status", 860, "", "BottomCenter", "0 10");
                case MapMenuPath: return Layout(typeof(MapView.MapMenuScript), "sp2sm-map-menu", 380, "Spawn", "BottomLeft", "0 0");
                default: return null;
            }
        }

        // Single quotes keep the C# string readable.
        private static XElement Layout(Type script, string name, int width, string title, string anchor, string position)
        {
            string xml = @"
<Xml>
   <Stylesheets>
      <Stylesheet path='Xml/Styles' />
      <Stylesheet>
         <Styles>
            <Style class='{NAME}' width='{WIDTH}' maxHeightPercent='90' />
         </Styles>
      </Stylesheet>
   </Stylesheets>
   <Widgets>
      <Instance id='{NAME}' templateId='dialog' class='{NAME}' contentPadding='7 7 7 7'
                anchor='{ANCHOR}' position='{POSITION}' script='{SCRIPT}' title='{TITLE}'
                backerVisible='false' buttonRowVisible='false' spacerVisible='false'>
         <Section sectionId='title-buttons'>
            <Button id='sp2sm-close-button' class='btn btn-danger' width='35' height='35' anchor='MiddleRight'>
               <Image sprite='Sprites/Common/IconButtonClose' />
            </Button>
         </Section>
         <Section sectionId='content'>
            <ScrollView fitContentHeight='true' verticalScrollbarVisibility='AutoHideAndExpandViewport'>
               <VerticalLayout id='sp2sm-content' class='vertical-layout'
                               padding='@HalfSpacing @Spacing @HalfSpacing @HalfSpacing' spacing='@Spacing'
                               childControlWidth='true' childControlHeight='true' childForceExpandWidth='true' childForceExpandHeight='false' />
            </ScrollView>
         </Section>
      </Instance>
   </Widgets>
</Xml>";
            return XElement.Parse(xml.Replace("{SCRIPT}", script.FullName).Replace("{NAME}", name).Replace("{TITLE}", title)
                .Replace("{WIDTH}", width.ToString(System.Globalization.CultureInfo.InvariantCulture))
                .Replace("{ANCHOR}", anchor).Replace("{POSITION}", position));
        }
    }
}
