using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace MaterialScreen
{
    /// <summary>Loads and atomically saves the small progress document in local app data.</summary>
    public sealed class StateStore
    {
        private readonly string _stateFilePath;
        private readonly JavaScriptSerializer _serializer;

        public StateStore()
        {
            this._stateFilePath = Path.Combine(ResolveDataDirectory(), "state.json");
            this._serializer = new JavaScriptSerializer();
        }

        public StateStore(string dataDirectory)
        {
            if (string.IsNullOrWhiteSpace(dataDirectory))
            {
                throw new ArgumentException("A data directory is required.", "dataDirectory");
            }

            this._stateFilePath = Path.Combine(dataDirectory, "state.json");
            this._serializer = new JavaScriptSerializer();
        }

        public string StateFilePath
        {
            get { return _stateFilePath; }
        }

        public static string PathKey(string path)
        {
            return Path.GetFullPath(path).ToLowerInvariant();
        }

        public AppState Load()
        {
            try
            {
                if (!File.Exists(_stateFilePath))
                {
                    return new AppState();
                }

                string json = File.ReadAllText(_stateFilePath, Encoding.UTF8);
                AppState state = _serializer.Deserialize<AppState>(json);
                if (state == null)
                {
                    return new AppState();
                }

                if (state.Files == null)
                {
                    state.Files = new Dictionary<string, FileProgress>(StringComparer.OrdinalIgnoreCase);
                }
                else
                {
                    Dictionary<string, FileProgress> normalized =
                        new Dictionary<string, FileProgress>(StringComparer.OrdinalIgnoreCase);
                    foreach (KeyValuePair<string, FileProgress> pair in state.Files)
                    {
                        if (pair.Value == null)
                        {
                            continue;
                        }

                        if (pair.Value.Queue == null)
                        {
                            pair.Value.Queue = new List<string>();
                        }

                        if (pair.Value.Checked == null)
                        {
                            pair.Value.Checked = new List<string>();
                        }

                        if (pair.Value.Ignored == null)
                        {
                            pair.Value.Ignored = new List<string>();
                        }

                        normalized[pair.Key] = pair.Value;
                    }

                    state.Files = normalized;
                }

                // Version 1 documents simply have no Ignored list; the normalization above
                // upgrades them in memory without losing their queue or checked marks.
                state.Version = 2;
                state.NormalizeListShortcuts();

                return state;
            }
            catch
            {
                // A damaged or inaccessible progress file must not stop the list from opening.
                return new AppState();
            }
        }

        public void Save(AppState state)
        {
            if (state == null)
            {
                throw new ArgumentNullException("state");
            }

            string directory = Path.GetDirectoryName(_stateFilePath);
            Directory.CreateDirectory(directory);
            string json = _serializer.Serialize(state);
            string temporaryPath = _stateFilePath + ".tmp";
            File.WriteAllText(temporaryPath, json, new UTF8Encoding(false));

            if (File.Exists(_stateFilePath))
            {
                File.Replace(temporaryPath, _stateFilePath, null);
            }
            else
            {
                File.Move(temporaryPath, _stateFilePath);
            }
        }

        public static string ResolveDataDirectory()
        {
            string overridden = Environment.GetEnvironmentVariable("MATERIAL_SCREEN_DATA_DIR");
            if (!string.IsNullOrWhiteSpace(overridden))
            {
                return overridden;
            }

#if TEST_BUILD
            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "test-state");
#else
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(localAppData, "MaterialScreen");
#endif
        }
    }
}
