using System;
using System.Collections.Generic;
using System.IO;
using Jundroo.Juicy.Widgets;
using UnityEngine;

namespace SP2ServerMod.UI
{
    // The spawn types' icons as sprites. The built-in ones are white drawings made from KindShapes, tinted by whoever shows them. The player's
    // own are picture files (PNG or JPG) in the mod's icons folder, shown in their own colours.
    internal static class KindIcons
    {
        public const string FilePrefix = "file:";
        private const int Size = 64;
        private const long MaxFileSize = 4 * 1024 * 1024;

        private static readonly Dictionary<string, Sprite> Sprites = new Dictionary<string, Sprite>();
        private static readonly HashSet<string> Missing = new HashSet<string>();

        public static string Folder
        {
            get { return Path.Combine(MatchStore.Folder, "icons"); }
        }

        public static bool IsOwn(string icon)
        {
            return icon != null && icon.StartsWith(FilePrefix, StringComparison.Ordinal);
        }

        // Never null: a picture that is not on this computer shows as a star.
        public static Sprite Get(string icon)
        {
            if (IsOwn(icon))
            {
                Sprite own = Own(icon);
                if (own != null) return own;
                icon = "star";
            }
            else if (!KindShapes.IsBuiltIn(icon)) icon = "star";

            Sprite made;
            if (Sprites.TryGetValue(icon, out made) && made != null) return made;

            Texture2D texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            Color32[] pixels = new Color32[Size * Size];
            for (int j = 0; j < Size; j++)
                for (int i = 0; i < Size; i++)
                    pixels[j * Size + i] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(KindShapes.Coverage(icon, i, j, Size) * 255f));
            texture.SetPixels32(pixels);
            texture.Apply();
            return Keep(icon, texture);
        }

        private static Sprite Keep(string icon, Texture2D texture)
        {
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f));
            sprite.hideFlags = HideFlags.HideAndDontSave;
            Sprites[icon] = sprite;
            return sprite;
        }

        private static Sprite Own(string icon)
        {
            Sprite made;
            if (Sprites.TryGetValue(icon, out made) && made != null) return made;
            if (Missing.Contains(icon)) return null;

            try
            {
                // Only a file name: it may come from the network.
                Texture2D texture = Load(Path.Combine(Folder, Path.GetFileName(icon.Substring(FilePrefix.Length))));
                if (texture != null) return Keep(icon, texture);
            }
            catch (Exception e)
            {
                SP2ServerModPlugin.Log.LogWarning("Icon '" + icon + "' could not be read: " + e.Message);
            }
            Missing.Add(icon);
            return null;
        }

        private static Texture2D Load(string path)
        {
            if (!File.Exists(path) || new FileInfo(path).Length > MaxFileSize) return null;
            Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            if (texture.LoadImage(File.ReadAllBytes(path))) return texture;
            UnityEngine.Object.Destroy(texture);
            return null;
        }

        // The player's pictures, as icon names.
        public static List<string> OwnIcons()
        {
            List<string> icons = new List<string>();
            try
            {
                if (!Directory.Exists(Folder)) return icons;
                foreach (string path in Directory.GetFiles(Folder))
                {
                    string extension = Path.GetExtension(path).ToLowerInvariant();
                    if (extension == ".png" || extension == ".jpg" || extension == ".jpeg") icons.Add(FilePrefix + Path.GetFileName(path));
                }
                icons.Sort(StringComparer.OrdinalIgnoreCase);
            }
            catch (Exception e)
            {
                SP2ServerModPlugin.Log.LogWarning("The icons folder could not be read: " + e.Message);
            }
            return icons;
        }

        // Copies a picture the player named into the icons folder. Returns its icon name, or null and why not.
        public static string AddOwn(string typedPath, out string error)
        {
            error = null;
            string path = (typedPath ?? "").Trim().Trim('"').Trim();   // "Copy as path" puts quotes around it
            try
            {
                string extension = Path.GetExtension(path).ToLowerInvariant();
                if (extension != ".png" && extension != ".jpg" && extension != ".jpeg") error = "The picture must be a .png or .jpg file";
                else if (!File.Exists(path)) error = "There is no file at " + path;
                else if (new FileInfo(path).Length > MaxFileSize) error = "The picture is too large (4 MB is the most)";
                if (error != null) return null;

                Texture2D test = Load(path);
                if (test == null)
                {
                    error = "That file could not be read as a picture";
                    return null;
                }
                UnityEngine.Object.Destroy(test);

                Directory.CreateDirectory(Folder);
                string name = Path.GetFileName(path);
                string target = Path.Combine(Folder, name);
                if (!string.Equals(Path.GetFullPath(path), Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase)) File.Copy(path, target, true);
                Forget();
                return FilePrefix + name;
            }
            catch (Exception e)
            {
                error = "Could not copy the picture: " + e.Message;
                return null;
            }
        }

        // Read the player's pictures again (one was replaced, or put in the folder).
        public static void Forget()
        {
            Missing.Clear();
            List<string> own = new List<string>();
            foreach (string icon in Sprites.Keys)
                if (IsOwn(icon)) own.Add(icon);
            foreach (string icon in own)
            {
                Destroy(Sprites[icon]);
                Sprites.Remove(icon);
            }
        }

        // Shows the icon in one of the game's image widgets. A player's own picture keeps its colours (the widget's tint is taken off).
        public static void Show(Widget widget, string icon)
        {
            ImageWidget image = widget as ImageWidget;
            if (image == null) return;
            image.Image.sprite = Get(icon);
            image.Image.preserveAspect = true;
            image.Image.raycastTarget = false;   // a click on the icon is a click on what holds it
            if (IsOwn(icon)) image.Image.color = Color.white;
        }

        public static void Shutdown()
        {
            foreach (Sprite sprite in Sprites.Values) Destroy(sprite);
            Sprites.Clear();
            Missing.Clear();
        }

        private static void Destroy(Sprite sprite)
        {
            if (sprite == null) return;
            UnityEngine.Object.Destroy(sprite.texture);
            UnityEngine.Object.Destroy(sprite);
        }
    }
}
