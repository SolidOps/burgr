using System.Security.Cryptography;
using System.Text.Json;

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

    // burgr.output, next to burgr.json: the files scaffolding wrote and the hash of what it
    // wrote, so that --rewrite touches only them, and leaves those edited by hand alone.
    public class ScaffoldOutput
    {
        public const string FileName = "burgr.output";

        private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true, NewLine = "\r\n" };

        private readonly string path;
        private readonly string buildingDirectory;
        private readonly SortedDictionary<string, string> files;

        private ScaffoldOutput(string path, string buildingDirectory, SortedDictionary<string, string> files)
        {
            this.path = path;
            this.buildingDirectory = buildingDirectory;
            this.files = files;
        }

        public static ScaffoldOutput Read(string path, string buildingDirectory)
        {
            var files = new SortedDictionary<string, string>(StringComparer.Ordinal);
            if (File.Exists(path))
            {
                var content = JsonSerializer.Deserialize<ScaffoldOutputContent>(File.ReadAllText(path))
                    ?? throw new InvalidOperationException($"{path} is empty");
                foreach (var (file, hash) in content.Files ?? new Dictionary<string, string>())
                {
                    files[file] = hash;
                }
            }
            return new ScaffoldOutput(path, Path.GetFullPath(buildingDirectory), files);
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

        public void Record(string filePath)
        {
            files[Key(filePath)] = Hash(filePath);
        }

        // an entry stays while its file exists: it may come from a template folder this run
        // did not select
        public void Save()
        {
            foreach (var file in files.Keys.Where(f => !File.Exists(Path.Combine(buildingDirectory, f))).ToList())
            {
                files.Remove(file);
            }

            var content = JsonSerializer.Serialize(new ScaffoldOutputContent { Files = files }, JsonOptions) + "\r\n";
            if (File.Exists(path) && File.ReadAllText(path) == content)
            {
                return;
            }
            File.WriteAllText(path, content);
        }

        private string Key(string filePath)
        {
            return Path.GetRelativePath(buildingDirectory, Path.GetFullPath(filePath)).Replace('\\', '/');
        }

        private static string Hash(string filePath)
        {
            return Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(filePath)));
        }

        private class ScaffoldOutputContent
        {
            public IDictionary<string, string> Files { get; set; }
        }
    }
}
