using System;
using System.Collections.Generic;
using System.Linq;
using Assets.Scripts.Flight;
using Assets.Scripts.Flight.UI;
using Assets.Scripts.UI;
using Assets.Scripts.UI.Controls;
using Jundroo.Juicy.Widgets;
using UnityEngine;

namespace SP2ServerMod.UI
{
    // What the mod's windows share. The game creates each from a layout in ServerPanel and calls OnWidgetInitialized once its widgets exist.
    // They do not block the game (you keep flying), disappear with the flight UI, build their rows in Build() and build them again when the
    // matches change or one of their own buttons asks for it.
    public abstract class ModDialogScript : PanelDialogScript
    {
        private const float RefreshInterval = 0.5f;

        private Widget content;

        // Small functions that refresh the live rows.
        private readonly List<Action> refreshers = new List<Action>();

        private float nextRefresh;
        private bool rebuildRequested;
        private bool visible = true;
        private int builtVersion = -1;       // the MatchRegistry.Version the rows were made from
        private string builtSignature = "";  // what Signature() said then

        public override bool IsModal
        {
            get { return false; }
        }

        public override void OnWidgetInitialized(Widget widget)
        {
            base.OnWidgetInitialized(widget);

            widget.FindWidget("sp2sm-close-button").Clicked += (Widget w) => Close();
            content = widget.FindWidget("sp2sm-content");

            BuildContent();
        }

        private protected abstract void Build(PanelBuilder builder);

        // What, besides the list of matches, the rows show: they are built again when it changes.
        private protected virtual string Signature()
        {
            return "";
        }

        // The rows are built again at the next frame, not inside the click that asked for it.
        private protected void Rebuild()
        {
            rebuildRequested = true;
        }

        private protected void OnRefresh(Action refresh)
        {
            refreshers.Add(refresh);
        }

        // A label and a value that is refreshed every half second.
        private protected void Live(PanelBuilder builder, string label, Func<string> getText)
        {
            TextControl row = builder.Text(label, getText());
            OnRefresh(() =>
            {
                string text = getText();
                if (row.ValueText.Text != text) row.ValueText.Text = text;
            });
        }

        private void BuildContent()
        {
            foreach (Widget child in content.Widgets.ToList())
                child.Destroy();
            refreshers.Clear();
            builtVersion = MatchRegistry.Version;

            try
            {
                builtSignature = Signature();
                Build(new PanelBuilder(content));
            }
            catch (Exception e)
            {
                SP2ServerModPlugin.Log.LogError("Couldn't build the SP2 Server Mod window: " + e);
            }
        }

        protected void Update()
        {
            if (IsClosed) return;   // still on screen while it shrinks away
            UpdateVisibility();

            // The list of matches changed (read again, one added or deleted): show the new rows.
            if (MatchRegistry.Version != builtVersion) rebuildRequested = true;

            if (rebuildRequested)
            {
                rebuildRequested = false;
                BuildContent();
                return;
            }

            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + RefreshInterval;

            try
            {
                // An edit changed what the rows say: show it.
                if (Signature() != builtSignature)
                {
                    BuildContent();
                    return;
                }
                foreach (Action refresh in refreshers) refresh();
            }
            catch (Exception e)
            {
                SP2ServerModPlugin.Log.LogWarning("Menu refresh failed: " + e.Message);
            }
        }

        // Hide the window together with the rest of the flight UI (for clean screenshots).
        private void UpdateVisibility()
        {
            FlightUIScript flightUI = FlightSceneScript.Instance != null ? FlightSceneScript.Instance.FlightUI : null;
            bool show = flightUI == null || flightUI.Visible;
            if (show == visible) return;
            visible = show;

            CanvasGroup group = Widget.gameObject.GetComponent<CanvasGroup>();
            if (group == null) group = Widget.gameObject.AddComponent<CanvasGroup>();
            group.alpha = show ? 1f : 0f;
            group.interactable = show;
            group.blocksRaycasts = show;
        }
    }
}
