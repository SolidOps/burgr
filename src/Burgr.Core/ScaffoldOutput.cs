using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SolidOps.Burgr.Core
{
    public enum ScaffoldRewrite
    {
        None,
        // only the files of burgr.output still as burgr wrote them
        Unchanged,
        // the files of burgr.output, edited by hand or not
        Force,
    }

    public enum ScaffoldReset
    {
        None,
        // only the files of burgr.output still as burgr wrote them
        Unchanged,
        // the files of burgr.output, edited by hand or not
        Force,
    }

    // burgr.output, next to burgr.json: the files scaffolding wrote and the hash of what it
    // wrote, so that --rewrite touches only them, and leaves those edited by hand alone. A file
    // with custom regions is hashed with their default bodies, and its skeleton (bodies emptied)
    // tells --rewrite whether it was edited outside of them.
    public class ScaffoldOutput
    {
        public const string FileName = "burgr.output";

        private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true, NewLine = "\r\n" };

        private readonly string path;
        private readonly string buildingDirectory;
        private readonly SortedDictionary<string, string> files;
        private readonly SortedDictionary<string, string> skeletons;

        private ScaffoldOutput(string path, string buildingDirectory, SortedDictionary<string, string> files, SortedDictionary<string, string> skeletons)
        {
            this.path = path;
            this.buildingDirectory = buildingDirectory;
            this.files = files;
            this.skeletons = skeletons;
        }

        public static ScaffoldOutput Read(string path, string buildingDirectory)
        {
            var files = new SortedDictionary<string, string>(StringComparer.Ordinal);
            var skeletons = new SortedDictionary<string, string>(StringComparer.Ordinal);
            if (File.Exists(path))
            {
                var content = JsonSerializer.Deserialize<ScaffoldOutputContent>(File.ReadAllText(path))
                    ?? throw new InvalidOperationException($"{path} is empty");
                foreach (var (file, hash) in content.Files ?? new Dictionary<string, string>())
                {
                    files[file] = hash;
                }
                foreach (var (file, hash) in content.Skeletons ?? new Dictionary<string, string>())
                {
                    skeletons[file] = hash;
                }
            }
            return new ScaffoldOutput(path, Path.GetFullPath(buildingDirectory), files, skeletons);
        }

        public bool Contains(string filePath)
        {
            return files.ContainsKey(Key(filePath));
        }

        // false when the file on disk is no longer the one burgr wrote
        public bool IsUnchanged(string filePath)
        {
            return files.TryGetValue(Key(filePath), out var hash) && hash == Hash(filePath);
        }

        // false when the file on disk was edited outside of its custom regions, or at all when
        // burgr.output has no skeleton for it
        public bool IsUnchangedOutsideCustomRegions(string filePath, string content)
        {
            return skeletons.TryGetValue(Key(filePath), out var skeleton)
                ? skeleton == HashContent(CustomRegions.Skeleton(content))
                : IsUnchanged(filePath);
        }

        // content: the file as the templates write it, custom regions with their default body
        public void Record(string filePath, string content, bool hasCustomRegions)
        {
            var key = Key(filePath);
            files[key] = HashContent(content);
            if (hasCustomRegions)
            {
                skeletons[key] = HashContent(CustomRegions.Skeleton(content));
            }
            else
            {
                skeletons.Remove(key);
            }
        }

        // an entry stays while its file exists: it may come from a template folder this run
        // did not select
        public void Save()
        {
            foreach (var file in files.Keys.Where(f => !File.Exists(Path.Combine(buildingDirectory, f))).ToList())
            {
                Remove(file);
            }

            var content = JsonSerializer.Serialize(new ScaffoldOutputContent { Files = files, Skeletons = skeletons.Count > 0 ? skeletons : null }, JsonOptions) + "\r\n";
            if (File.Exists(path) && File.ReadAllText(path) == content)
            {
                return;
            }
            File.WriteAllText(path, content);
        }

        // Deletes the files of burgr.output, those edited by hand only when forced, then the
        // folders left empty under BuildingDirectory. burgr.output keeps the files kept, and
        // goes when none is left.
        public void Reset(ScaffoldReset reset)
        {
            var deleted = 0;
            var edited = 0;
            foreach (var file in files.Keys.ToList())
            {
                var filePath = Path.GetFullPath(Path.Combine(buildingDirectory, file));
                if (!File.Exists(filePath))
                {
                    Remove(file);
                    continue;
                }
                if (reset != ScaffoldReset.Force && !IsUnchanged(filePath))
                {
                    edited++;
                    Console.WriteLine($"Keep file edited by hand {filePath}");
                    continue;
                }
                File.Delete(filePath);
                Remove(file);
                deleted++;
                Console.WriteLine($"Delete file {filePath}");
                DeleteEmptiedFolders(Path.GetDirectoryName(filePath));
            }

            Console.WriteLine($"{deleted} scaffolded file(s) deleted.");
            if (edited > 0)
            {
                Console.WriteLine($"{edited} file(s) edited by hand kept: --reset=force deletes them too.");
            }

            if (files.Count == 0)
            {
                File.Delete(path);
            }
            else
            {
                Save();
            }
        }

        // up to BuildingDirectory, never itself nor a folder outside it
        private void DeleteEmptiedFolders(string folder)
        {
            var root = Path.TrimEndingDirectorySeparator(buildingDirectory);
            while (folder != null
                && folder.Length > root.Length
                && folder.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
                && Directory.Exists(folder)
                && !Directory.EnumerateFileSystemEntries(folder).Any())
            {
                Directory.Delete(folder);
                folder = Path.GetDirectoryName(folder);
            }
        }

        private void Remove(string key)
        {
            files.Remove(key);
            skeletons.Remove(key);
        }

        private string Key(string filePath)
        {
            return Path.GetRelativePath(buildingDirectory, Path.GetFullPath(filePath)).Replace('\\', '/');
        }

        private static string Hash(string filePath)
        {
            return Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(filePath)));
        }

        // the bytes File.WriteAllText writes: UTF-8 without BOM
        private static string HashContent(string content)
        {
            return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(content)));
        }

        private class ScaffoldOutputContent
        {
            public IDictionary<string, string> Files { get; set; }

            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public IDictionary<string, string> Skeletons { get; set; }
        }
    }
}
