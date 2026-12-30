using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace MaterialScreen
{
    /// <summary>
    /// Resolves Chinese item names with the local Minecraft language file, then reads the matching
    /// item/block texture from the local client jar. No Minecraft assets are stored in this project.
    /// </summary>
    public sealed class MinecraftTextureProvider
    {
        private readonly string _jarPath;
        private readonly string _assetsDirectory;
        private readonly string _cacheDirectory;
        private readonly Dictionary<string, string> _nameToItemId =
            new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _iconByMaterialName =
            new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _iconByItemId =
            new Dictionary<string, string>(StringComparer.Ordinal);
        private bool _languageLoaded;
        private string _placeholderUri;
        private bool _placeholderAttempted;

        private sealed class ModelCandidate
        {
            public string Model;
            public string ChestTexture;
        }

        private MinecraftTextureProvider(string jarPath, string assetsDirectory, string cacheDirectory)
        {
            _jarPath = !string.IsNullOrWhiteSpace(jarPath) && File.Exists(jarPath)
                ? Path.GetFullPath(jarPath)
                : null;
            _assetsDirectory = !string.IsNullOrWhiteSpace(assetsDirectory) &&
                               Directory.Exists(assetsDirectory)
                ? Path.GetFullPath(assetsDirectory)
                : null;
            _cacheDirectory = cacheDirectory;
        }

        public static MinecraftTextureProvider CreateForFolder(string selectedFolder, string appDataDirectory)
        {
            string jarPath = ResolveJarPath(selectedFolder);
            string assetsDirectory = ResolveAssetsDirectory(selectedFolder, jarPath);
            string dataRoot = string.IsNullOrWhiteSpace(appDataDirectory)
                ? StateStore.ResolveDataDirectory()
                : appDataDirectory;
            return CreateForPaths(jarPath, assetsDirectory, Path.Combine(dataRoot, "textures"));
        }

        public static MinecraftTextureProvider CreateForPaths(
            string jarPath,
            string assetsDirectory,
            string cacheRootDirectory)
        {
            string cache = Path.Combine(cacheRootDirectory ?? Path.GetTempPath(), BuildCacheVersionKey(jarPath));
            return new MinecraftTextureProvider(jarPath, assetsDirectory, cache);
        }

        public string GetIconUri(string materialName)
        {
            string key = materialName ?? string.Empty;
            string cached;
            if (_iconByMaterialName.TryGetValue(key, out cached))
            {
                return cached;
            }

            string uri = null;
            try
            {
                EnsureLanguageLoaded();
                string itemId;
                if (_nameToItemId.TryGetValue(key.Trim(), out itemId))
                {
                    uri = ResolveIconForItemId(itemId);
                }
            }
            catch
            {
                uri = null;
            }

            if (string.IsNullOrEmpty(uri))
            {
                uri = GetPlaceholderUri();
            }

            uri = uri ?? string.Empty;
            _iconByMaterialName[key] = uri;
            return uri;
        }

        /// <summary>Resolves an icon and reports whether the real texture or only the placeholder was available.</summary>
        public bool TryGetIconUri(string materialName, out string iconUri, out string error)
        {
            string key = materialName ?? string.Empty;
            iconUri = GetIconUri(key);
            error = null;
            string placeholder = GetPlaceholderUri();
            if (!string.IsNullOrEmpty(iconUri) &&
                !string.Equals(iconUri, placeholder, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            EnsureLanguageLoaded();
            string itemId;
            if (_nameToItemId.Count == 0)
            {
                error = "没有在本机 Minecraft 中找到可用的中文物品名称表，可能是游戏版本过低或客户端资源不完整。";
            }
            else if (!_nameToItemId.TryGetValue(key.Trim(), out itemId))
            {
                error = "没有在本机 Minecraft 里找到物品“" + key + "”，可能是版本过低、翻译名称不同，或者来自未安装的模组。";
            }
            else
            {
                error = "读取物品“" + key + "”的贴图失败，可能是游戏版本过低或资源格式不兼容。";
            }

            return false;
        }

        private string ResolveIconForItemId(string itemId)
        {
            string cached;
            if (_iconByItemId.TryGetValue(itemId, out cached))
            {
                return cached;
            }

            string uri = null;
            if (_jarPath != null)
            {
                try
                {
                    using (ZipArchive archive = ZipFile.OpenRead(_jarPath))
                    {
                        uri = TryResolveIcon(archive, itemId);
                    }
                }
                catch
                {
                    uri = null;
                }
            }

            _iconByItemId[itemId] = uri;
            return uri;
        }

        private string TryResolveIcon(ZipArchive archive, string itemId)
        {
            List<ModelCandidate> candidates = new List<ModelCandidate>();
            ZipArchiveEntry itemDefinition = archive.GetEntry("assets/minecraft/items/" + itemId + ".json");
            if (itemDefinition != null)
            {
                try
                {
                    Dictionary<string, object> root = ParseJson(ReadEntryText(itemDefinition));
                    if (root != null)
                    {
                        object modelObject;
                        if (root.TryGetValue("model", out modelObject))
                        {
                            CollectCandidates(modelObject, candidates, 0);
                        }
                    }
                }
                catch
                {
                    // Fall through to the model-path fallback below.
                }
            }

            // Older clients have no assets/minecraft/items wrapper. It also serves as a safe fallback.
            candidates.Add(new ModelCandidate { Model = "item/" + itemId });

            foreach (ModelCandidate candidate in candidates)
            {
                if (!string.IsNullOrEmpty(candidate.ChestTexture))
                {
                    string chestTexture = "entity/chest/" + candidate.ChestTexture;
                    string chestUri = ExtractTextureFromZip(
                        archive,
                        chestTexture,
                        new Rectangle(16, 32, 16, 16));
                    if (!string.IsNullOrEmpty(chestUri))
                    {
                        return chestUri;
                    }
                }

                if (!string.IsNullOrEmpty(candidate.Model))
                {
                    string texturePath = ResolveModelTexture(archive, itemId, candidate.Model);
                    if (!string.IsNullOrEmpty(texturePath))
                    {
                        string itemUri = ExtractTextureFromZip(archive, texturePath, (Rectangle?)null);
                        if (!string.IsNullOrEmpty(itemUri))
                        {
                            return itemUri;
                        }
                    }
                }
            }

            return null;
        }

        private static void CollectCandidates(object node, List<ModelCandidate> candidates, int depth)
        {
            if (node == null || depth > 10 || candidates.Count > 24)
            {
                return;
            }

            Dictionary<string, object> dict = node as Dictionary<string, object>;
            if (dict == null)
            {
                return;
            }

            string type = GetString(dict, "type") ?? string.Empty;
            if (type == "minecraft:model")
            {
                string model = GetString(dict, "model");
                if (!string.IsNullOrEmpty(model))
                {
                    candidates.Add(new ModelCandidate { Model = StripNamespace(model) });
                }

                return;
            }

            if (type == "minecraft:special")
            {
                object modelObject;
                Dictionary<string, object> specialModel = dict.TryGetValue("model", out modelObject)
                    ? modelObject as Dictionary<string, object>
                    : null;
                if (GetString(specialModel, "type") == "minecraft:chest")
                {
                    string texture = StripNamespace(GetString(specialModel, "texture"));
                    if (texture == "normal" || texture == "trapped" || texture == "christmas" || texture == "ender")
                    {
                        candidates.Add(new ModelCandidate { ChestTexture = texture });
                    }
                }

                string baseModel = GetString(dict, "base");
                if (!string.IsNullOrEmpty(baseModel))
                {
                    candidates.Add(new ModelCandidate { Model = StripNamespace(baseModel) });
                }

                return;
            }

            if (type == "minecraft:select")
            {
                object fallback;
                if (dict.TryGetValue("fallback", out fallback))
                {
                    CollectCandidates(fallback, candidates, depth + 1);
                }

                object casesObject;
                object[] cases = dict.TryGetValue("cases", out casesObject) ? casesObject as object[] : null;
                if (cases != null)
                {
                    foreach (object item in cases)
                    {
                        Dictionary<string, object> entry = item as Dictionary<string, object>;
                        object caseModel;
                        if (entry != null && entry.TryGetValue("model", out caseModel))
                        {
                            CollectCandidates(caseModel, candidates, depth + 1);
                        }
                    }
                }

                return;
            }

            if (type == "minecraft:range_dispatch" || type == "minecraft:condition")
            {
                foreach (string key in new string[] { "fallback", "on_true", "on_false", "entries" })
                {
                    object child;
                    if (!dict.TryGetValue(key, out child))
                    {
                        continue;
                    }

                    object[] array = child as object[];
                    if (array != null)
                    {
                        foreach (object item in array)
                        {
                            Dictionary<string, object> entry = item as Dictionary<string, object>;
                            object entryModel;
                            if (entry != null && entry.TryGetValue("model", out entryModel))
                            {
                                CollectCandidates(entryModel, candidates, depth + 1);
                            }
                        }
                    }
                    else
                    {
                        CollectCandidates(child, candidates, depth + 1);
                    }
                }

                return;
            }

            if (type == "minecraft:composite")
            {
                object modelsObject;
                object[] models = dict.TryGetValue("models", out modelsObject) ? modelsObject as object[] : null;
                if (models != null)
                {
                    foreach (object modelItem in models)
                    {
                        CollectCandidates(modelItem, candidates, depth + 1);
                    }
                }

                return;
            }

            object fallbackModel;
            if (dict.TryGetValue("model", out fallbackModel))
            {
                CollectCandidates(fallbackModel, candidates, depth + 1);
            }
        }

        private static string ResolveModelTexture(ZipArchive archive, string itemId, string modelReference)
        {
            Dictionary<string, object> textures = new Dictionary<string, object>(StringComparer.Ordinal);
            List<string> chain = new List<string>();
            string current = StripNamespace(modelReference);
            HashSet<string> visited = new HashSet<string>(StringComparer.Ordinal);
            for (int depth = 0; depth < 16 && !string.IsNullOrEmpty(current) && visited.Add(current); depth++)
            {
                chain.Add(current);
                ZipArchiveEntry entry = archive.GetEntry("assets/minecraft/models/" + current + ".json");
                if (entry == null)
                {
                    break;
                }

                Dictionary<string, object> model;
                try
                {
                    model = ParseJson(ReadEntryText(entry));
                }
                catch
                {
                    break;
                }

                if (model == null)
                {
                    break;
                }

                object texturesObject;
                Dictionary<string, object> modelTextures = model.TryGetValue("textures", out texturesObject)
                    ? texturesObject as Dictionary<string, object>
                    : null;
                if (modelTextures != null)
                {
                    foreach (KeyValuePair<string, object> pair in modelTextures)
                    {
                        if (!textures.ContainsKey(pair.Key))
                        {
                            textures[pair.Key] = pair.Value;
                        }
                    }
                }

                string parent = GetString(model, "parent");
                current = string.IsNullOrEmpty(parent) ? null : StripNamespace(parent);
            }

            if (textures.Count == 0)
            {
                return null;
            }

            List<string> preferences = new List<string>();
            bool orientable = chain.Any(name => name.IndexOf("orientable", StringComparison.OrdinalIgnoreCase) >= 0);
            bool sidePreferred = itemId.EndsWith("_slab", StringComparison.Ordinal) ||
                                 itemId.EndsWith("_stairs", StringComparison.Ordinal) ||
                                 itemId.IndexOf("scaffolding", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 itemId.IndexOf("piston", StringComparison.OrdinalIgnoreCase) >= 0;

            if (textures.ContainsKey("layer0"))
            {
                preferences.Add("layer0");
            }
            else if (orientable || itemId == "observer")
            {
                preferences.AddRange(new string[] { "front", "all", "texture", "wall", "top", "side", "bottom", "particle" });
            }
            else if (sidePreferred)
            {
                preferences.AddRange(new string[] { "side", "front", "top", "bottom", "all", "texture", "wall", "particle" });
            }
            else
            {
                preferences.AddRange(new string[] { "all", "texture", "wall", "top", "side", "front", "bottom", "particle" });
            }

            foreach (KeyValuePair<string, object> pair in textures)
            {
                if (!preferences.Contains(pair.Key))
                {
                    preferences.Add(pair.Key);
                }
            }

            foreach (string key in preferences)
            {
                string textureName = ResolveTextureReference(textures, key, new HashSet<string>(StringComparer.Ordinal));
                if (string.IsNullOrEmpty(textureName))
                {
                    continue;
                }

                if (archive.GetEntry("assets/minecraft/textures/" + textureName + ".png") != null)
                {
                    return textureName;
                }
            }

            return null;
        }

        private static string ResolveTextureReference(
            Dictionary<string, object> textures,
            string key,
            HashSet<string> seen)
        {
            if (string.IsNullOrEmpty(key) || !seen.Add(key))
            {
                return null;
            }

            object valueObject;
            string value = textures.TryGetValue(key, out valueObject) ? valueObject as string : null;
            if (string.IsNullOrEmpty(value))
            {
                return null;
            }

            if (value[0] == '#')
            {
                return ResolveTextureReference(textures, value.Substring(1), seen);
            }

            return StripNamespace(value);
        }

        private string ExtractTextureFromZip(ZipArchive archive, string texturePath, Rectangle? crop)
        {
            ZipArchiveEntry entry = archive.GetEntry("assets/minecraft/textures/" + texturePath + ".png");
            if (entry == null)
            {
                return null;
            }

            try
            {
                Directory.CreateDirectory(_cacheDirectory);
                string cacheKey = texturePath + (crop.HasValue
                    ? "|" + crop.Value.X + "," + crop.Value.Y + "," + crop.Value.Width + "," + crop.Value.Height
                    : string.Empty);
                string cachePath = Path.Combine(_cacheDirectory, "icon_" + ComputeHash(cacheKey).Substring(0, 16) + ".png");
                if (!File.Exists(cachePath))
                {
                    string temporaryPath = cachePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
                    try
                    {
                        using (Stream input = entry.Open())
                        {
                            if (crop.HasValue)
                            {
                                using (Bitmap source = new Bitmap(input))
                                using (Bitmap cropped = source.Clone(crop.Value, PixelFormat.Format32bppArgb))
                                {
                                    cropped.Save(temporaryPath, ImageFormat.Png);
                                }
                            }
                            else
                            {
                                using (FileStream output = File.Create(temporaryPath))
                                {
                                    input.CopyTo(output);
                                }
                            }
                        }

                        if (File.Exists(cachePath))
                        {
                            File.Delete(cachePath);
                        }

                        File.Move(temporaryPath, cachePath);
                    }
                    catch
                    {
                        try
                        {
                            if (File.Exists(temporaryPath))
                            {
                                File.Delete(temporaryPath);
                            }
                        }
                        catch
                        {
                        }

                        return null;
                    }
                }

                return ToFileUri(cachePath);
            }
            catch
            {
                return null;
            }
        }

        private string GetPlaceholderUri()
        {
            if (_placeholderAttempted)
            {
                return _placeholderUri;
            }

            _placeholderAttempted = true;
            try
            {
                Directory.CreateDirectory(_cacheDirectory);
                string placeholderPath = Path.Combine(_cacheDirectory, "placeholder.png");
                if (!File.Exists(placeholderPath))
                {
                    using (Bitmap bitmap = CreatePlaceholderBitmap())
                    {
                        bitmap.Save(placeholderPath, ImageFormat.Png);
                    }
                }

                _placeholderUri = ToFileUri(placeholderPath);
            }
            catch
            {
                _placeholderUri = null;
            }

            return _placeholderUri;
        }

        private static Bitmap CreatePlaceholderBitmap()
        {
            Bitmap bitmap = new Bitmap(32, 32, PixelFormat.Format32bppArgb);
            using (Graphics graphics = Graphics.FromImage(bitmap))
            {
                graphics.Clear(Color.Transparent);
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath shape = new GraphicsPath())
                {
                    float radius = 8f;
                    RectangleF rect = new RectangleF(2f, 2f, 28f, 28f);
                    shape.AddArc(rect.X, rect.Y, radius, radius, 180, 90);
                    shape.AddArc(rect.Right - radius, rect.Y, radius, radius, 270, 90);
                    shape.AddArc(rect.Right - radius, rect.Bottom - radius, radius, radius, 0, 90);
                    shape.AddArc(rect.X, rect.Bottom - radius, radius, radius, 90, 90);
                    shape.CloseFigure();
                    using (SolidBrush fill = new SolidBrush(Color.FromArgb(236, 227, 211)))
                    using (Pen edge = new Pen(Color.FromArgb(186, 174, 153), 1.4f))
                    {
                        graphics.FillPath(fill, shape);
                        graphics.DrawPath(edge, shape);
                    }
                }

                using (Font font = new Font("Segoe UI", 16f, FontStyle.Bold, GraphicsUnit.Pixel))
                using (SolidBrush ink = new SolidBrush(Color.FromArgb(122, 107, 91)))
                using (StringFormat format = new StringFormat())
                {
                    format.Alignment = StringAlignment.Center;
                    format.LineAlignment = StringAlignment.Center;
                    graphics.DrawString("?", font, ink, new RectangleF(0f, 1f, 32f, 32f), format);
                }
            }

            return bitmap;
        }

        private void EnsureLanguageLoaded()
        {
            if (_languageLoaded)
            {
                return;
            }

            _languageLoaded = true;
            Dictionary<string, object> language = TryLoadLanguageFromAssets();
            if (language == null)
            {
                language = TryLoadLanguageFromJar();
            }

            if (language == null)
            {
                return;
            }

            foreach (KeyValuePair<string, object> pair in language)
            {
                if (!pair.Key.StartsWith("item.minecraft.", StringComparison.Ordinal))
                {
                    continue;
                }

                string name = (pair.Value as string ?? string.Empty).Trim();
                if (name.Length > 0 && !_nameToItemId.ContainsKey(name))
                {
                    _nameToItemId[name] = pair.Key.Substring("item.minecraft.".Length);
                }
            }

            foreach (KeyValuePair<string, object> pair in language)
            {
                if (!pair.Key.StartsWith("block.minecraft.", StringComparison.Ordinal))
                {
                    continue;
                }

                string name = (pair.Value as string ?? string.Empty).Trim();
                if (name.Length > 0 && !_nameToItemId.ContainsKey(name))
                {
                    _nameToItemId[name] = pair.Key.Substring("block.minecraft.".Length);
                }
            }
        }

        private Dictionary<string, object> TryLoadLanguageFromAssets()
        {
            if (_assetsDirectory == null)
            {
                return null;
            }

            try
            {
                if (_jarPath != null)
                {
                    string versionJsonPath = Path.ChangeExtension(_jarPath, ".json");
                    if (File.Exists(versionJsonPath))
                    {
                        Dictionary<string, object> versionJson = ReadJsonFile(versionJsonPath);
                        Dictionary<string, object> assetIndex = GetDictionary(versionJson, "assetIndex");
                        string indexId = GetString(assetIndex, "id");
                        if (!string.IsNullOrEmpty(indexId))
                        {
                            Dictionary<string, object> indexedLanguage = TryLoadLanguageFromIndexFile(
                                Path.Combine(_assetsDirectory, "indexes", indexId + ".json"));
                            if (indexedLanguage != null)
                            {
                                return indexedLanguage;
                            }
                        }
                    }
                }

                string indexesDirectory = Path.Combine(_assetsDirectory, "indexes");
                if (Directory.Exists(indexesDirectory))
                {
                    foreach (string indexPath in Directory.GetFiles(indexesDirectory, "*.json")
                                 .OrderByDescending(path => File.GetLastWriteTimeUtc(path)))
                    {
                        Dictionary<string, object> language = TryLoadLanguageFromIndexFile(indexPath);
                        if (language != null)
                        {
                            return language;
                        }
                    }
                }
            }
            catch
            {
            }

            return null;
        }

        private Dictionary<string, object> TryLoadLanguageFromIndexFile(string indexPath)
        {
            try
            {
                if (!File.Exists(indexPath))
                {
                    return null;
                }

                Dictionary<string, object> index = ReadJsonFile(indexPath);
                Dictionary<string, object> objects = GetDictionary(index, "objects");
                Dictionary<string, object> languageObject = GetDictionary(objects, "minecraft/lang/zh_cn.json");
                string hash = GetString(languageObject, "hash");
                if (string.IsNullOrEmpty(hash) || hash.Length < 3)
                {
                    return null;
                }

                string hashDirectory = Path.Combine(_assetsDirectory, "objects", hash.Substring(0, 2));
                string fullNamePath = Path.Combine(hashDirectory, hash);
                string shortNamePath = Path.Combine(hashDirectory, hash.Substring(2));
                if (File.Exists(fullNamePath))
                {
                    return ReadJsonFile(fullNamePath);
                }

                return File.Exists(shortNamePath) ? ReadJsonFile(shortNamePath) : null;
            }
            catch
            {
                return null;
            }
        }

        private Dictionary<string, object> TryLoadLanguageFromJar()
        {
            if (_jarPath == null)
            {
                return null;
            }

            try
            {
                using (ZipArchive archive = ZipFile.OpenRead(_jarPath))
                {
                    ZipArchiveEntry entry = archive.GetEntry("assets/minecraft/lang/zh_cn.json");
                    return entry == null ? null : ParseJson(ReadEntryText(entry));
                }
            }
            catch
            {
                return null;
            }
        }

        private static string ResolveJarPath(string selectedFolder)
        {
            string environmentJar = Environment.GetEnvironmentVariable("MATERIAL_SCREEN_MC_JAR");
            if (!string.IsNullOrWhiteSpace(environmentJar) && File.Exists(environmentJar))
            {
                return Path.GetFullPath(environmentJar);
            }

            try
            {
                DirectoryInfo directory = !string.IsNullOrWhiteSpace(selectedFolder) && Directory.Exists(selectedFolder)
                    ? new DirectoryInfo(selectedFolder)
                    : null;
                while (directory != null)
                {
                    string candidate = Path.Combine(directory.FullName, directory.Name + ".jar");
                    if (File.Exists(candidate))
                    {
                        return candidate;
                    }

                    directory = directory.Parent;
                }
            }
            catch
            {
            }

            string minecraftRoot = FindFallbackMinecraftRoot();
            if (minecraftRoot == null)
            {
                return null;
            }

            string versionsDirectory = Path.Combine(minecraftRoot, "versions");
            if (!Directory.Exists(versionsDirectory))
            {
                return null;
            }

            try
            {
                FileInfo newest = Directory.GetDirectories(versionsDirectory)
                    .Select(directory => new FileInfo(Path.Combine(directory, Path.GetFileName(directory) + ".jar")))
                    .Where(file => file.Exists)
                    .OrderByDescending(file => file.LastWriteTimeUtc)
                    .FirstOrDefault();
                return newest == null ? null : newest.FullName;
            }
            catch
            {
                return null;
            }
        }

        private static string ResolveAssetsDirectory(string selectedFolder, string jarPath)
        {
            string environmentAssets = Environment.GetEnvironmentVariable("MATERIAL_SCREEN_MC_ASSETS");
            if (!string.IsNullOrWhiteSpace(environmentAssets) && Directory.Exists(environmentAssets))
            {
                return Path.GetFullPath(environmentAssets);
            }

            string root = FindMinecraftRootFromPath(jarPath);
            if (root == null)
            {
                root = FindMinecraftRootFromAncestors(selectedFolder);
            }

            if (root == null)
            {
                root = FindFallbackMinecraftRoot();
            }

            return root == null ? null : Path.Combine(root, "assets");
        }

        private static string FindMinecraftRootFromPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return null;
            }

            try
            {
                DirectoryInfo directory = new FileInfo(path).Directory;
                while (directory != null)
                {
                    if (string.Equals(directory.Name, ".minecraft", StringComparison.OrdinalIgnoreCase))
                    {
                        return directory.FullName;
                    }

                    directory = directory.Parent;
                }
            }
            catch
            {
            }

            return null;
        }

        private static string FindMinecraftRootFromAncestors(string folder)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
                {
                    return null;
                }

                DirectoryInfo directory = new DirectoryInfo(folder);
                while (directory != null)
                {
                    if (string.Equals(directory.Name, ".minecraft", StringComparison.OrdinalIgnoreCase))
                    {
                        return directory.FullName;
                    }

                    directory = directory.Parent;
                }
            }
            catch
            {
            }

            return null;
        }

        private static string FindFallbackMinecraftRoot()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            if (string.IsNullOrWhiteSpace(appData))
            {
                return null;
            }

            string root = Path.Combine(appData, ".minecraft");
            return Directory.Exists(root) ? root : null;
        }

        private static string BuildCacheVersionKey(string jarPath)
        {
            if (string.IsNullOrWhiteSpace(jarPath) || !File.Exists(jarPath))
            {
                return "no-jar";
            }

            FileInfo info = new FileInfo(jarPath);
            string key = Path.GetFileNameWithoutExtension(jarPath) + "-" + info.Length + "-" + info.LastWriteTimeUtc.Ticks;
            foreach (char invalid in Path.GetInvalidFileNameChars())
            {
                key = key.Replace(invalid, '_');
            }

            return key;
        }

        private static Dictionary<string, object> ReadJsonFile(string path)
        {
            try
            {
                return ParseJson(File.ReadAllText(path, Encoding.UTF8));
            }
            catch
            {
                return null;
            }
        }

        private static Dictionary<string, object> ParseJson(string json)
        {
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            return serializer.DeserializeObject(json) as Dictionary<string, object>;
        }

        private static string ReadEntryText(ZipArchiveEntry entry)
        {
            using (Stream stream = entry.Open())
            using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
            {
                return reader.ReadToEnd();
            }
        }

        private static Dictionary<string, object> GetDictionary(Dictionary<string, object> parent, string key)
        {
            if (parent == null)
            {
                return null;
            }

            object value;
            return parent.TryGetValue(key, out value) ? value as Dictionary<string, object> : null;
        }

        private static string GetString(Dictionary<string, object> parent, string key)
        {
            if (parent == null)
            {
                return null;
            }

            object value;
            return parent.TryGetValue(key, out value) ? value as string : null;
        }

        private static string StripNamespace(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return value;
            }

            int colon = value.IndexOf(':');
            return colon >= 0 ? value.Substring(colon + 1) : value;
        }

        private static string ComputeHash(string text)
        {
            using (SHA1 sha = SHA1.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
                return BitConverter.ToString(hash).Replace("-", string.Empty).ToLowerInvariant();
            }
        }

        private static string ToFileUri(string path)
        {
            return new Uri(Path.GetFullPath(path)).AbsoluteUri;
        }
    }
}
