// The installed apps: LocalFolder/apps/<package>/ holds app.apk, label, version, icon and data/.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text;
using System.Threading.Tasks;
using Windows.Storage;

namespace Droid
{
    sealed class InstalledApp
    {
        public string Package, Label, Version, Dir;
        public string ApkPath { get { return Path.Combine(Dir, "app.apk"); } }
        public byte[] Apk() { return File.ReadAllBytes(ApkPath); }
        public byte[] Icon() { return Store.Read(Path.Combine(Dir, "icon")); }
        public long Size() { return Store.SizeOf(Dir); }
    }

    static class Store
    {
        public const long MaxApk = 100L * 1024 * 1024;     // the whole APK is held in memory

        static string Root { get { return Path.Combine(ApplicationData.Current.LocalFolder.Path, "apps"); } }

        public static List<InstalledApp> List()
        {
            var all = new List<InstalledApp>();
            if (!Directory.Exists(Root)) return all;
            foreach (var dir in Directory.GetDirectories(Root))
            {
                var app = Open(Path.GetFileName(dir));
                if (app != null) all.Add(app);
            }
            all.Sort((a, b) => string.Compare(a.Label, b.Label, StringComparison.CurrentCultureIgnoreCase));
            return all;
        }

        public static InstalledApp Open(string package)
        {
            var dir = Path.Combine(Root, Safe(package));
            if (!File.Exists(Path.Combine(dir, "app.apk"))) return null;
            var label = Text(Path.Combine(dir, "label"));
            return new InstalledApp
            {
                Package = package, Dir = dir,
                Label = label.Length > 0 ? label : package,
                Version = Text(Path.Combine(dir, "version"))
            };
        }

        public static async Task<byte[]> ReadAsync(StorageFile file)
        {
            var props = await file.GetBasicPropertiesAsync();
            if (props.Size > MaxApk) throw new IOException("APK grande demais (" + Human((long)props.Size) + ").");
            var buffer = await FileIO.ReadBufferAsync(file);
            return buffer.ToArray();
        }

        /// <summary>Installs or updates; an update keeps data/.</summary>
        public static void Install(byte[] apk, string package, string label, string version, byte[] icon)
        {
            if (string.IsNullOrEmpty(package)) throw new IOException("APK sem nome de pacote.");
            var dir = Path.Combine(Root, Safe(package));
            Directory.CreateDirectory(Path.Combine(dir, "data"));
            Write(Path.Combine(dir, "label"), Encoding.UTF8.GetBytes(label ?? ""));
            Write(Path.Combine(dir, "version"), Encoding.UTF8.GetBytes(version ?? ""));
            Write(Path.Combine(dir, "icon"), icon);
            Write(Path.Combine(dir, "app.apk"), apk);      // last: the app exists once this is there
        }

        public static void Remove(string package)
        {
            var dir = Path.Combine(Root, Safe(package));
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }

        public static long SizeOf(string dir)
        {
            long total = 0;
            foreach (var f in Directory.GetFiles(dir)) total += new FileInfo(f).Length;
            foreach (var d in Directory.GetDirectories(dir)) total += SizeOf(d);
            return total;
        }

        public static string Human(long bytes)
        {
            if (bytes < 1024) return bytes + " B";
            if (bytes < 1024 * 1024) return (bytes / 1024.0).ToString("0.#") + " KB";
            return (bytes / 1048576.0).ToString("0.#") + " MB";
        }

        // ---- the app's private files: synchronous, safe on the UI thread

        public static byte[] LoadData(InstalledApp app, string name) { return Read(DataPath(app, name)); }

        public static void SaveData(InstalledApp app, string name, byte[] data) { Write(DataPath(app, name), data); }

        static string DataPath(InstalledApp app, string name)
        {
            var path = Path.Combine(app.Dir, "data");
            foreach (var part in (name ?? "").Split('/', '\\'))
                if (part.Length > 0) path = Path.Combine(path, Safe(part));
            return path;
        }

        // One path component that cannot climb out of its folder.
        static string Safe(string name)
        {
            var b = new StringBuilder(name ?? "");
            var bad = Path.GetInvalidFileNameChars();
            for (int i = 0; i < b.Length; i++)
                if (Array.IndexOf(bad, b[i]) >= 0 || b[i] == '/' || b[i] == '\\' || b[i] == ':') b[i] = '_';
            var s = b.ToString();
            return s.Trim('.', ' ').Length == 0 ? "_" : s;
        }

        static string Text(string path)
        {
            var data = Read(path);
            return data == null ? "" : Encoding.UTF8.GetString(data, 0, data.Length);
        }

        public static byte[] Read(string path)
        {
            if (File.Exists(path)) return File.ReadAllBytes(path);
            // a write was cut between removing the old file and renaming the new one
            if (File.Exists(path + "~new")) return File.ReadAllBytes(path + "~new");
            return null;
        }

        // Through a temporary file; null removes.
        static void Write(string path, byte[] data)
        {
            var temp = path + "~new";
            if (data == null)
            {
                File.Delete(temp);
                if (File.Exists(path)) File.Delete(path);
                return;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(temp, data);
            if (File.Exists(path)) File.Delete(path);
            File.Move(temp, path);
        }
    }
}
