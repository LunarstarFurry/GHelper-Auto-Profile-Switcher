using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace GHelperAutoProfileSwitcher
{
    public static class LiveStateWriter
    {
        private static readonly string StateDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "GHelperAutoProfileSwitcher");

        private static readonly string StatePath = Path.Combine(StateDir, "state.json");
        private static readonly string TempPath = Path.Combine(StateDir, "state.json.tmp");

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true
        };

        private static bool _hasWritten;
        private static bool _lastMatched;
        private static string _lastProfileName = string.Empty;
        private static string _lastProcessName = string.Empty;
        private static TargetMode _lastMode = TargetMode.Balanced;
        private static bool _lastPaused;
        private static bool _clearedOnExit;

        private sealed class LiveStatePayload
        {
            [JsonPropertyName("matched")]
            public bool Matched { get; init; }

            [JsonPropertyName("profile_name")]
            public string ProfileName { get; init; } = string.Empty;

            [JsonPropertyName("process_name")]
            public string ProcessName { get; init; } = string.Empty;

            [JsonPropertyName("mode")]
            public string Mode { get; init; } = string.Empty;

            [JsonPropertyName("paused")]
            public bool Paused { get; init; }

            [JsonPropertyName("updated_at")]
            public string UpdatedAt { get; init; } = string.Empty;
        }

        public static void WriteIfChanged(bool matched, string? matchedProfileName, TargetMode mode, bool paused)
        {
            string profileName = string.Empty;
            string processName = string.Empty;

            if (matched && !string.IsNullOrWhiteSpace(matchedProfileName))
            {
                string trimmed = matchedProfileName.Trim();
                if (trimmed.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                {
                    profileName = trimmed[..^4];
                    processName = trimmed;
                }
                else
                {
                    profileName = trimmed;
                    processName = trimmed + ".exe";
                }
            }
            else
            {
                matched = false;
            }

            if (_hasWritten &&
                _lastMatched == matched &&
                string.Equals(_lastProfileName, profileName, StringComparison.Ordinal) &&
                string.Equals(_lastProcessName, processName, StringComparison.Ordinal) &&
                _lastMode == mode &&
                _lastPaused == paused)
            {
                return;
            }

            WriteAtomic(matched, profileName, processName, mode, paused);
            _hasWritten = true;
            _clearedOnExit = false;
            _lastMatched = matched;
            _lastProfileName = profileName;
            _lastProcessName = processName;
            _lastMode = mode;
            _lastPaused = paused;
        }

        public static void WriteCleared(TargetMode? fallbackMode = null)
        {
            if (_clearedOnExit) return;

            TargetMode mode = fallbackMode ?? _lastMode;
            WriteAtomic(
                matched: false,
                profileName: string.Empty,
                processName: string.Empty,
                mode: mode,
                paused: false);

            _clearedOnExit = true;
            _hasWritten = true;
            _lastMatched = false;
            _lastProfileName = string.Empty;
            _lastProcessName = string.Empty;
            _lastMode = mode;
            _lastPaused = false;
        }

        private static void WriteAtomic(bool matched, string profileName, string processName, TargetMode mode, bool paused)
        {
            try
            {
                Directory.CreateDirectory(StateDir);

                var payload = new LiveStatePayload
                {
                    Matched = matched,
                    ProfileName = profileName,
                    ProcessName = processName,
                    Mode = mode.ToString(),
                    Paused = paused,
                    UpdatedAt = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ")
                };

                string json = JsonSerializer.Serialize(payload, JsonOptions);
                File.WriteAllText(TempPath, json);
                File.Move(TempPath, StatePath, overwrite: true);
            }
            catch
            {
                // Ignore transient I/O errors so background switching is never disrupted
            }
        }
    }
}
