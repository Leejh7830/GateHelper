using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using static GateHelper.LogManager;

namespace GateHelper
{
    public class PresetCredentialEntry
    {
        public string Name { get; set; } = string.Empty;
        public string UserId { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty; // DPAPI: 암호화 문자열 저장
    }

    public class ServerCredentialEntry
    {
        public string ServerName { get; set; }
        public string UserId { get; set; }
        public string Password { get; set; } // DPAPI: 암호화 문자열 저장
        public DateTime UpdatedAt { get; set; } = DateTime.Now;
    }

    internal class AccountStoreData
    {
        public bool LegacyPresetsMigrated { get; set; } = false;
        public PresetCredentialEntry PresetA { get; set; } = new PresetCredentialEntry();
        public PresetCredentialEntry PresetB { get; set; } = new PresetCredentialEntry();
        public List<ServerCredentialEntry> Servers { get; set; } = new List<ServerCredentialEntry>();
    }

    /// <summary>
    /// 기본 프리셋 A/B 및 서버별 전용 ID/PW 매핑을 _meta/server_credentials.json에 DPAPI 암호화하여 통합 관리합니다.
    /// 런타임 조회는 메모리 캐시(O(1))만 사용하여 디스크 I/O 0 Byte를 보장합니다.
    /// </summary>
    public static class ServerCredentialManager
    {
        private static readonly object _syncLock = new object();
        private static readonly string _filePath = Util.GetMetaPath("server_credentials.json");

        private static bool _isLoaded = false;
        private static bool _legacyPresetsMigrated = false;
        private static PresetCredentialEntry _presetA = new PresetCredentialEntry();
        private static PresetCredentialEntry _presetB = new PresetCredentialEntry();
        private static Dictionary<string, ServerCredentialEntry> _cache = new Dictionary<string, ServerCredentialEntry>(StringComparer.OrdinalIgnoreCase);

        private static string NormalizeKey(string serverName)
        {
            if (string.IsNullOrWhiteSpace(serverName)) return string.Empty;
            var n = serverName.Normalize(NormalizationForm.FormKC);
            n = n.Replace('\u00A0', ' ');
            n = Regex.Replace(n, @"[\u200B-\u200D\uFEFF]", "");
            n = Regex.Replace(n, @"\s+", " ").Trim();
            return n;
        }

        private static string ProtectIfNeeded(string value, ref bool changed)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            if (value.StartsWith("DPAPI:")) return value;
            changed = true;
            return CredentialHelper.Protect(value);
        }

        private static string UnprotectSafe(string stored)
        {
            if (string.IsNullOrEmpty(stored)) return string.Empty;
            return stored.StartsWith("DPAPI:") ? CredentialHelper.Unprotect(stored) : stored;
        }

        private static void EnsureLoadedLocked()
        {
            if (_isLoaded) return;
            _isLoaded = true;

            _presetA = new PresetCredentialEntry();
            _presetB = new PresetCredentialEntry();
            _cache = new Dictionary<string, ServerCredentialEntry>(StringComparer.OrdinalIgnoreCase);

            try
            {
                if (!File.Exists(_filePath)) return;

                string json = File.ReadAllText(_filePath, Encoding.UTF8)?.Trim();
                if (string.IsNullOrEmpty(json)) return;

                bool needsResave = false;
                List<ServerCredentialEntry> serverList = null;

                var token = JToken.Parse(json);
                if (token.Type == JTokenType.Array)
                {
                    // 구버전 배열 포맷 자동 마이그레이션
                    serverList = token.ToObject<List<ServerCredentialEntry>>();
                    needsResave = true;
                }
                else if (token.Type == JTokenType.Object)
                {
                    var store = token.ToObject<AccountStoreData>();
                    if (store != null)
                    {
                        _legacyPresetsMigrated = store.LegacyPresetsMigrated;
                        _presetA = store.PresetA ?? new PresetCredentialEntry();
                        _presetB = store.PresetB ?? new PresetCredentialEntry();
                        _presetA.Name = _presetA.Name?.Trim() ?? string.Empty;
                        _presetA.UserId = _presetA.UserId?.Trim() ?? string.Empty;
                        _presetA.Password = ProtectIfNeeded(_presetA.Password, ref needsResave);

                        _presetB.Name = _presetB.Name?.Trim() ?? string.Empty;
                        _presetB.UserId = _presetB.UserId?.Trim() ?? string.Empty;
                        _presetB.Password = ProtectIfNeeded(_presetB.Password, ref needsResave);

                        serverList = store.Servers;
                    }
                }

                if (serverList != null)
                {
                    foreach (var entry in serverList)
                    {
                        if (entry == null || string.IsNullOrWhiteSpace(entry.ServerName)) continue;
                        string key = NormalizeKey(entry.ServerName);
                        if (string.IsNullOrEmpty(key)) continue;

                        entry.ServerName = key;
                        entry.UserId = entry.UserId?.Trim() ?? string.Empty;
                        entry.Password = ProtectIfNeeded(entry.Password, ref needsResave);

                        _cache[key] = entry;
                    }
                }

                if (needsResave)
                {
                    SaveLocked();
                }
            }
            catch (Exception ex)
            {
                LogException(ex, Level.Error, "ServerCredentialManager.EnsureLoadedLocked");
            }
        }

        private static void SaveLocked()
        {
            try
            {
                string dir = Path.GetDirectoryName(_filePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                var store = new AccountStoreData
                {
                    LegacyPresetsMigrated = _legacyPresetsMigrated,
                    PresetA = _presetA ?? new PresetCredentialEntry(),
                    PresetB = _presetB ?? new PresetCredentialEntry(),
                    Servers = _cache.Values
                        .OrderBy(e => e.ServerName, StringComparer.OrdinalIgnoreCase)
                        .ToList()
                };

                string json = JsonConvert.SerializeObject(store, Formatting.Indented);

                // 1세대 암호화 백업(.bak) 유지: 백업 실패가 계정 저장 자체를 막지 않도록 경고만 남기고 저장 진행
                if (File.Exists(_filePath))
                {
                    try
                    {
                        string bakPath = _filePath + ".bak";
                        File.Copy(_filePath, bakPath, overwrite: true);
                    }
                    catch (Exception exBak)
                    {
                        LogException(exBak, Level.Warning, "ServerCredentialManager.SaveLocked (.bak 백업 생성 실패 - 저장은 계속 진행)");
                    }
                }

                string tempPath = _filePath + ".tmp";
                File.WriteAllText(tempPath, json, Encoding.UTF8);
                if (File.Exists(_filePath))
                {
                    File.Copy(tempPath, _filePath, overwrite: true);
                    try { File.Delete(tempPath); } catch { }
                }
                else
                {
                    File.Move(tempPath, _filePath);
                }
            }
            catch (Exception ex)
            {
                LogException(ex, Level.Error, "ServerCredentialManager.SaveLocked");
            }
        }

        /// <summary>
        /// 기존 settings.config에 저장되어 있던 Preset A/B 값이 있고 통합 저장소가 비어있다면 1회 자동 이관합니다.
        /// </summary>
        public static void MigrateFromLegacyConfigIfNeeded(Config legacyConfig)
        {
            if (legacyConfig == null) return;

            lock (_syncLock)
            {
                EnsureLoadedLocked();
                if (_legacyPresetsMigrated) return;

                bool migrated = false;

                bool hasStoreA = !string.IsNullOrWhiteSpace(_presetA.UserId) || !string.IsNullOrEmpty(_presetA.Password);
                bool hasLegacyA = !string.IsNullOrWhiteSpace(legacyConfig.GateID_A) || !string.IsNullOrEmpty(legacyConfig.GatePW_A);
                if (!hasStoreA && hasLegacyA)
                {
                    _presetA = new PresetCredentialEntry
                    {
                        Name = legacyConfig.GateName_A?.Trim() ?? string.Empty,
                        UserId = legacyConfig.GateID_A?.Trim() ?? string.Empty,
                        Password = string.IsNullOrEmpty(legacyConfig.GatePW_A) ? string.Empty : CredentialHelper.Protect(legacyConfig.GatePW_A)
                    };
                    migrated = true;
                }

                bool hasStoreB = !string.IsNullOrWhiteSpace(_presetB.UserId) || !string.IsNullOrEmpty(_presetB.Password);
                bool hasLegacyB = !string.IsNullOrWhiteSpace(legacyConfig.GateID_B) || !string.IsNullOrEmpty(legacyConfig.GatePW_B);
                if (!hasStoreB && hasLegacyB)
                {
                    _presetB = new PresetCredentialEntry
                    {
                        Name = legacyConfig.GateName_B?.Trim() ?? string.Empty,
                        UserId = legacyConfig.GateID_B?.Trim() ?? string.Empty,
                        Password = string.IsNullOrEmpty(legacyConfig.GatePW_B) ? string.Empty : CredentialHelper.Protect(legacyConfig.GatePW_B)
                    };
                    migrated = true;
                }

                _legacyPresetsMigrated = true;
                if (migrated)
                {
                    SaveLocked();
                    LogMessage("[통합 계정 관리] 기존 settings.config의 프리셋 A/B를 통합 저장소로 자동 이관했습니다.", Level.Info);
                }
            }
        }

        public static PresetCredentialEntry GetPreset(PresetManager.Preset preset, bool decryptPassword = true)
        {
            lock (_syncLock)
            {
                EnsureLoadedLocked();
                var src = preset == PresetManager.Preset.A ? _presetA : _presetB;
                if (src == null) return new PresetCredentialEntry();

                return new PresetCredentialEntry
                {
                    Name = src.Name ?? string.Empty,
                    UserId = src.UserId ?? string.Empty,
                    Password = decryptPassword ? UnprotectSafe(src.Password) : (src.Password ?? string.Empty)
                };
            }
        }

        public static void SavePresets(
            string nameA, string idA, string plainPwA,
            string nameB, string idB, string plainPwB)
        {
            lock (_syncLock)
            {
                EnsureLoadedLocked();
                _legacyPresetsMigrated = true;
                _presetA = new PresetCredentialEntry
                {
                    Name = nameA?.Trim() ?? string.Empty,
                    UserId = idA?.Trim() ?? string.Empty,
                    Password = string.IsNullOrEmpty(plainPwA) ? string.Empty : CredentialHelper.Protect(plainPwA)
                };
                _presetB = new PresetCredentialEntry
                {
                    Name = nameB?.Trim() ?? string.Empty,
                    UserId = idB?.Trim() ?? string.Empty,
                    Password = string.IsNullOrEmpty(plainPwB) ? string.Empty : CredentialHelper.Protect(plainPwB)
                };
                SaveLocked();
                LogMessage("[통합 계정 관리] 기본 프리셋 A/B 저장 완료.", Level.Info);
            }
        }

        public static bool HasCredential(string serverName)
        {
            string key = NormalizeKey(serverName);
            if (string.IsNullOrEmpty(key)) return false;

            lock (_syncLock)
            {
                EnsureLoadedLocked();
                return _cache.TryGetValue(key, out var entry)
                    && !string.IsNullOrWhiteSpace(entry.UserId)
                    && !string.IsNullOrEmpty(entry.Password);
            }
        }

        public static bool TryGetCredential(string serverName, out string userId, out string password)
        {
            userId = null;
            password = null;

            string key = NormalizeKey(serverName);
            if (string.IsNullOrEmpty(key)) return false;

            lock (_syncLock)
            {
                EnsureLoadedLocked();
                if (!_cache.TryGetValue(key, out var entry)) return false;
                if (string.IsNullOrWhiteSpace(entry.UserId) || string.IsNullOrEmpty(entry.Password)) return false;

                string decrypted = UnprotectSafe(entry.Password);
                if (string.IsNullOrEmpty(decrypted)) return false;

                userId = entry.UserId;
                password = decrypted;
                return true;
            }
        }

        public static void SaveCredential(string serverName, string userId, string plainPassword)
        {
            string key = NormalizeKey(serverName);
            if (string.IsNullOrEmpty(key)) return;

            lock (_syncLock)
            {
                EnsureLoadedLocked();
                _cache[key] = new ServerCredentialEntry
                {
                    ServerName = key,
                    UserId = userId?.Trim() ?? string.Empty,
                    Password = CredentialHelper.Protect(plainPassword ?? string.Empty),
                    UpdatedAt = DateTime.Now
                };
                SaveLocked();
            }
        }

        public static bool RemoveCredential(string serverName)
        {
            string key = NormalizeKey(serverName);
            if (string.IsNullOrEmpty(key)) return false;

            lock (_syncLock)
            {
                EnsureLoadedLocked();
                if (_cache.Remove(key))
                {
                    SaveLocked();
                    return true;
                }
                return false;
            }
        }

        public static List<ServerCredentialEntry> GetAllEntries()
        {
            lock (_syncLock)
            {
                EnsureLoadedLocked();
                return _cache.Values
                    .OrderBy(e => e.ServerName, StringComparer.OrdinalIgnoreCase)
                    .Select(e => new ServerCredentialEntry
                    {
                        ServerName = e.ServerName,
                        UserId = e.UserId,
                        Password = e.Password,
                        UpdatedAt = e.UpdatedAt
                    })
                    .ToList();
            }
        }
    }
}
