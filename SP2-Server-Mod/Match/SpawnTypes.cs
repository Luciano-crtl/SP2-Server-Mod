using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace SP2ServerMod
{
    // Where a type's vehicles move: it warns about a ship spawn on land, and sets the speed a velocity arrow starts with.
    internal enum SpawnDomain
    {
        Air,
        Water,
        Ground
    }

    // One spawn type: what a spawn is for, and what a vehicle is.
    internal sealed class SpawnType
    {
        public string Id = "";          // in the files and over the network: letters, digits and '-'
        public string Name = "";
        public string Icon = "star";    // a built-in drawing (KindShapes) or "file:name.png" in the mod's icons folder
        public SpawnDomain Domain;

        public SpawnType Clone()
        {
            return (SpawnType)MemberwiseClone();
        }
    }

    // The organizer's list of spawn types. It starts with four, and each can be changed or deleted and others made. Nothing from the game in
    // here (it is tested outside it); whoever calls gives the file's path.
    internal static class SpawnTypes
    {
        public const int Max = 12;
        public const int MaxName = 24;
        public const string Fighter = "fighter";    // what a file made before the types means
        public const string FileName = "spawntypes.xml";

        private static List<SpawnType> list = Defaults();

        public static IList<SpawnType> All
        {
            get { return list; }
        }

        public static List<SpawnType> Defaults()
        {
            return new List<SpawnType>
            {
                new SpawnType { Id = Fighter, Name = "Fighter", Icon = "fighter", Domain = SpawnDomain.Air },
                new SpawnType { Id = "bomber", Name = "Bomber", Icon = "bomber", Domain = SpawnDomain.Air },
                new SpawnType { Id = "ship", Name = "Ship", Icon = "ship", Domain = SpawnDomain.Water },
                new SpawnType { Id = "land", Name = "Land vehicle", Icon = "tank", Domain = SpawnDomain.Ground },
            };
        }

        public static void Reset()
        {
            list = Defaults();
        }

        public static SpawnType Find(string id)
        {
            foreach (SpawnType type in list)
                if (type.Id == id) return type;
            return null;
        }

        // The type a file means when it names none: fighter, or (if that was deleted) the first of the list.
        public static string Fallback
        {
            get { return Find(Fighter) != null ? Fighter : list[0].Id; }
        }

        public static string CleanId(string text)
        {
            StringBuilder clean = new StringBuilder();
            foreach (char c in (text ?? string.Empty).Trim().ToLowerInvariant())
            {
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-') clean.Append(c);
                else if (c == ' ' && clean.Length > 0 && clean[clean.Length - 1] != '-') clean.Append('-');
                if (clean.Length >= MaxName) break;
            }
            return clean.ToString().Trim('-');
        }

        // The type id written in a file or sent over the network ("" when there is none). "aircraft" was the first name of fighter.
        public static string Parse(string text)
        {
            string id = CleanId(text);
            return id == "aircraft" ? Fighter : id;
        }

        // A name made safe for a message or a button.
        public static string CleanName(string text)
        {
            return CraftList.CleanLabel(text);
        }

        public static string NameOf(string id)
        {
            SpawnType type = Find(id);
            return type != null ? type.Name : id;
        }

        public static SpawnDomain DomainOf(string id)
        {
            SpawnType type = Find(id);
            return type != null ? type.Domain : SpawnDomain.Air;
        }

        // A new type at the end of the list, with an id of its own. Null when the list is full.
        public static SpawnType Add(string name, string icon, SpawnDomain domain)
        {
            if (list.Count >= Max) return null;
            string clean = CleanName(name);
            if (clean.Length == 0) clean = "New type";
            string wanted = CleanId(clean);
            if (wanted.Length == 0 || wanted == "aircraft") wanted = "type";
            string id = wanted;
            for (int n = 2; Find(id) != null; n++) id = wanted + n.ToString(CultureInfo.InvariantCulture);

            SpawnType type = new SpawnType { Id = id, Name = clean, Icon = icon, Domain = domain };
            list.Add(type);
            return type;
        }

        // The last type cannot go: every spawn has one.
        public static bool Remove(string id)
        {
            SpawnType type = Find(id);
            if (type == null || list.Count < 2) return false;
            list.Remove(type);
            return true;
        }

        // A type that came with a match file (from another computer, say): joins the list when its id is new. True when it did.
        public static bool Import(SpawnType type)
        {
            if (type == null || type.Id.Length == 0 || Find(type.Id) != null || list.Count >= Max) return false;
            list.Add(type.Clone());
            return true;
        }

        // ---- As XML: in the library file, in a match file and in the activity's <Data> ----------

        public static XElement ToXml(SpawnType type, string element)
        {
            return new XElement(element,
                new XAttribute("id", type.Id),
                new XAttribute("name", type.Name),
                new XAttribute("icon", type.Icon),
                new XAttribute("domain", type.Domain.ToString().ToLowerInvariant()));
        }

        // Cleaned (it may come over the network); null without a usable id.
        public static SpawnType From(XElement element)
        {
            string id = Parse((string)element.Attribute("id"));
            if (id.Length == 0) return null;

            string name = CleanName((string)element.Attribute("name"));
            string icon = ((string)element.Attribute("icon") ?? "").Trim();
            string domain = ((string)element.Attribute("domain") ?? "").Trim().ToLowerInvariant();
            return new SpawnType
            {
                Id = id,
                Name = name.Length > 0 ? name : id,
                Icon = icon.Length > 0 ? icon : "star",
                Domain = domain == "water" ? SpawnDomain.Water : domain == "ground" ? SpawnDomain.Ground : SpawnDomain.Air,
            };
        }

        // The definitions under `parent` with this element name, once per id.
        public static List<SpawnType> Read(XElement parent, string element)
        {
            List<SpawnType> read = new List<SpawnType>();
            if (parent == null) return read;
            foreach (XElement child in parent.Elements(element))
            {
                SpawnType type = From(child);
                if (type == null || read.Count >= Max) continue;
                bool there = false;
                foreach (SpawnType other in read)
                    if (other.Id == type.Id) there = true;
                if (!there) read.Add(type);
            }
            return read;
        }

        // A type as an activity carries it (the organizer's definition), or else as this computer knows it. Never null.
        public static SpawnType In(XElement data, string id)
        {
            foreach (SpawnType type in Read(data, "SpawnType"))
                if (type.Id == id) return type;
            return Find(id) ?? new SpawnType { Id = id, Name = id };
        }

        // ---- The library's file ----------------------------------------------------------

        // No file: the four the mod starts with. A file that cannot be read is kept aside (under another name), so that saving does not lose it.
        // Returns what went wrong, or null.
        public static string Load(string path)
        {
            list = Defaults();
            if (!File.Exists(path)) return null;
            try
            {
                List<SpawnType> read = Read(XDocument.Load(path).Root, "Type");
                if (read.Count == 0) throw new InvalidDataException("it has no <Type>");
                list = read;
                return null;
            }
            catch (Exception e)
            {
                string kept = path + ".broken-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
                try { File.Move(path, kept); }
                catch (Exception) { kept = "(it could not be moved)"; }
                return "The spawn types' file could not be read (" + e.Message + "); it was kept as " + kept;
            }
        }

        public static void Save(string path)
        {
            XElement root = new XElement("SpawnTypes");
            foreach (SpawnType type in list) root.Add(ToXml(type, "Type"));

            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + ".tmp";
            XmlWriterSettings settings = new XmlWriterSettings { Indent = true, Encoding = new UTF8Encoding(false) };
            using (XmlWriter writer = XmlWriter.Create(temp, settings))
                new XDocument(root).Save(writer);
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }
    }
}
