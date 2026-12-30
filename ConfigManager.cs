using System;
using System.Configuration;
using System.IO;
using System.Windows.Forms;
using System.Xml;
using Level = GateHelper.LogManager.Level;

namespace GateHelper
{
    internal class ConfigManager
    {
        private readonly string _configFilePath;
        public Config LoadedConfig { get; private set; }

        public ConfigManager()
        {
            try
            {
                // _meta 폴더 생성 및 경로 지정
                _configFilePath = Util.GetMetaPath("settings.config");

                // 루트에 설정 파일이 있고 meta에 없으면 이동(또는 복사) 시도
                string rootConfigPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.config");
                if (File.Exists(rootConfigPath) && !File.Exists(_configFilePath))
                {
                    try
                    {
                        File.Move(rootConfigPath, _configFilePath);
                        LogManager.LogMessage($"Moved root settings.config to {_configFilePath}", Level.Info);
                    }
                    catch (Exception exMove)
                    {
                        LogManager.LogException(exMove, Level.Error, "Move root settings.config to _meta failed. Trying copy.");
                        try
                        {
                            File.Copy(rootConfigPath, _configFilePath);
                            try { File.Delete(rootConfigPath); } catch { /* 무시 */ }
                            LogManager.LogMessage($"Copied root settings.config to {_configFilePath}", Level.Info);
                        }
                        catch (Exception exCopy)
                        {
                            LogManager.LogException(exCopy, Level.Error, "Copy root settings.config to _meta failed.");
                        }
                    }
                }

                CreateConfigFiles(); // Create 또는 Exist 확인
            }
            catch (Exception ex)
            {
                LogManager.LogException(ex, Level.Error);
            }
        }

        private void CreateConfigFiles(bool showPopup = true)
        {
            try
            {
                if (!File.Exists(_configFilePath))
                {
                    string defaultAppSettings = $@"<?xml version=""1.0"" encoding=""utf-8"" ?>
<configuration>
  <appSettings>
    <!-- Value 부분에 값을 입력하세요 -->
    <!-- GateOne 접속 URL -->
    <add key=""GateOneURL"" value="""" />
    
    <!-- 이메일 인증을 위한 Enportal URL -->
    <add key=""EnportalURL"" value="""" />

    <!-- 자동로그인 및 팝업제어용 GATEONE ID/PW -->
    <add key=""GateUserID"" value="""" />
    <add key=""GateUserPW"" value="""" />
        
    <!-- Favorite 해당 값으로 검색 -->
    <add key=""Favorite1"" value=""Fav1"" />
    <add key=""Favorite2"" value=""Fav2"" />
    <add key=""Favorite3"" value=""Fav3"" />

    <!-- Manufacturing Managerment 접속 URL -->
    <add key=""ManagementUrl"" value="""" />
    
    <!-- Manufacturing Managerment ID/PW -->
    <add key=""ManagementUserID"" value="""" />
    <add key=""ManagementUserPW"" value="""" />

    <!-- Chrome 설치경로 -->
    <add key=""ChromePath"" value=""C:\Program Files\Google\Chrome\Application\chrome.exe"" />
  </appSettings>
</configuration>";

                    XmlDocument xmlDoc = new XmlDocument();
                    xmlDoc.LoadXml(defaultAppSettings);

                    XmlWriterSettings settings = new XmlWriterSettings
                    {
                        Indent = true,
                        IndentChars = "  ",
                        NewLineChars = "\r\n",
                        NewLineHandling = NewLineHandling.Replace
                    };

                    using (XmlWriter writer = XmlWriter.Create(_configFilePath, settings))
                    {
                        xmlDoc.Save(writer);
                    }

                    if (showPopup)
                    {
                        MessageBox.Show($"Configuration file created. Please enter the information and restart the program.\nFile path: {_configFilePath}",
                            "Configuration file creation", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }

                    LogManager.LogMessage($"Configuration file created successfully: {_configFilePath}", Level.Info);
                    LoadedConfig = null;
                }
            }
            catch (XmlException ex)
            {
                LogManager.LogException(ex, Level.Error, "Invalid XML format in default app settings.");
                if (showPopup)
                    MessageBox.Show($"Invalid XML format in default app settings.\n{ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                LoadedConfig = null;
            }
            catch (Exception ex)
            {
                LogManager.LogException(ex, Level.Error, $"Failed to create or load configuration files: {_configFilePath}");
                if (showPopup)
                    MessageBox.Show($"Failed to create or load configuration files.\n{ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                LoadedConfig = null;
            }
        }

        public void ReloadConfig()
        {
            LoadConfig(); // 설정 파일 로드
        }

        private string UnprotectIfNeeded(string stored, string keyName = "")
        {
            if (string.IsNullOrEmpty(stored)) return string.Empty;
            try
            {
                if (stored.StartsWith("DPAPI:"))
                {
                    // CredentialHelper.Unprotect가 실패하면 빈 문자열을 반환하므로 그 케이스를 감지
                    string un = CredentialHelper.Unprotect(stored);
                    if (!string.IsNullOrEmpty(un))
                        return un;

                    LogManager.LogMessage($"Config key '{keyName}' has DPAPI prefix but Unprotect failed - returning empty to avoid using encrypted blob.", Level.Warning);
                    return string.Empty;
                }
                return stored;
            }
            catch (Exception ex)
            {
                LogManager.LogException(ex, Level.Warning, $"UnprotectIfNeeded error for key '{keyName}'");
                return string.Empty;
            }
        }

        private void LoadConfig()
        {
            try
            {
                ExeConfigurationFileMap configFileMap = new ExeConfigurationFileMap();
                configFileMap.ExeConfigFilename = _configFilePath;
                Configuration config = ConfigurationManager.OpenMappedExeConfiguration(configFileMap, ConfigurationUserLevel.None);

                var missingFields = new System.Text.StringBuilder();

                if (string.IsNullOrEmpty(config.AppSettings.Settings["GateOneURL"]?.Value)) missingFields.AppendLine("GateOneURL");
                if (string.IsNullOrEmpty(config.AppSettings.Settings["GateUserID"]?.Value)) missingFields.AppendLine("GateUserID");
                if (string.IsNullOrEmpty(config.AppSettings.Settings["GateUserPW"]?.Value)) missingFields.AppendLine("GateUserPW");
                if (string.IsNullOrEmpty(config.AppSettings.Settings["ChromePath"]?.Value)) missingFields.AppendLine("ChromePath");

                if (missingFields.Length > 0)
                {
                    string missingList = missingFields.ToString().Trim();
                    string errorMessage = $"설정 파일에 다음 필수 항목이 비어있습니다:\n{missingList}\n\n설정 파일을 열어 수정하시겠습니까?";
                    LogManager.LogMessage(errorMessage, Level.Error);

                    if (MessageBox.Show(errorMessage, "설정 파일 오류", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
                    {
                        OpenConfigFile(); // 설정 파일 열기
                    }

                    LoadedConfig = null;
                    return;
                }

                // 복호화(또는 평문 그대로) 처리를 적용하여 LoadedConfig를 채움
                LoadedConfig = new Config
                {
                    GateOneURL = config.AppSettings.Settings["GateOneURL"]?.Value ?? "",
                    EnportalURL = config.AppSettings.Settings["EnportalURL"]?.Value ?? "",
                    GateUserID = config.AppSettings.Settings["GateUserID"]?.Value ?? "",
                    GateUserPW = UnprotectIfNeeded(config.AppSettings.Settings["GateUserPW"]?.Value ?? "", "GateUserPW"),
                    GateName_A = config.AppSettings.Settings["GateName_A"]?.Value ?? "",
                    GateID_A = config.AppSettings.Settings["GateID_A"]?.Value ?? "",
                    GatePW_A = UnprotectIfNeeded(config.AppSettings.Settings["GatePW_A"]?.Value ?? "", "GatePW_A"),
                    GateName_B = config.AppSettings.Settings["GateName_B"]?.Value ?? "",
                    GateID_B = config.AppSettings.Settings["GateID_B"]?.Value ?? "",
                    GatePW_B = UnprotectIfNeeded(config.AppSettings.Settings["GatePW_B"]?.Value ?? "", "GatePW_B"),
                    Fav1 = config.AppSettings.Settings["Favorite1"]?.Value ?? "",
                    Fav2 = config.AppSettings.Settings["Favorite2"]?.Value ?? "",
                    Fav3 = config.AppSettings.Settings["Favorite3"]?.Value ?? "",
                    ManagementUrl = config.AppSettings.Settings["ManagementUrl"]?.Value ?? "",
                    ManagementUserID = config.AppSettings.Settings["ManagementUserID"]?.Value ?? "",
                    ManagementUserPW = UnprotectIfNeeded(config.AppSettings.Settings["ManagementUserPW"]?.Value ?? "", "ManagementUserPW"),
                    ChromePath = config.AppSettings.Settings["ChromePath"]?.Value ?? @"C:\Program Files\Google\Chrome\Application\chrome.exe"
                };

                LogManager.LogMessage($"Configuration file loaded successfully: {_configFilePath}", Level.Info);

                // [SEC2] 이미 모든 비밀번호가 암호화(DPAPI)되어 있는데 과거 평문 백업(.bak)이 남아있으면 자동 정리
                CleanupPlaintextBackupIfProtected(config);
                // [SEC6] _meta 폴더에 공용 쓰기 권한(ACL)이 열려 있는지 시작 시 1회 점검(경고 로그만, 강제 변경 없음)
                CheckMetaFolderAclOnce();
            }
            catch (ConfigurationErrorsException ex)
            {
                LogManager.LogException(ex, Level.Error, $"Configuration file load error: {_configFilePath}");
                MessageBox.Show($"설정 파일 로드 중 오류가 발생했습니다. 설정 파일을 확인하세요.\n{ex.Message}", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Environment.Exit(1);
            }
            catch (Exception ex)
            {
                LogManager.LogException(ex, Level.Error, $"An unexpected error occurred while loading the configuration file: {_configFilePath}");
                MessageBox.Show($"설정 파일을 불러오는 중 예상치 못한 오류가 발생했습니다.\n{ex.Message}", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Environment.Exit(1);
            }
        }

        private static bool _aclCheckedOnce = false;

        private void CheckMetaFolderAclOnce()
        {
            if (_aclCheckedOnce) return;
            _aclCheckedOnce = true;

            try
            {
                string dir = Path.GetDirectoryName(_configFilePath);
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;

                var acl = Directory.GetAccessControl(dir);
                var rules = acl.GetAccessRules(true, true, typeof(System.Security.Principal.SecurityIdentifier));
                var worldSid = new System.Security.Principal.SecurityIdentifier(System.Security.Principal.WellKnownSidType.WorldSid, null);
                var usersSid = new System.Security.Principal.SecurityIdentifier(System.Security.Principal.WellKnownSidType.BuiltinUsersSid, null);

                foreach (System.Security.AccessControl.FileSystemAccessRule rule in rules)
                {
                    if (rule.AccessControlType != System.Security.AccessControl.AccessControlType.Allow) continue;
                    bool isBroad = rule.IdentityReference.Equals(worldSid) || rule.IdentityReference.Equals(usersSid);
                    bool canWrite = (rule.FileSystemRights & (
                        System.Security.AccessControl.FileSystemRights.Write |
                        System.Security.AccessControl.FileSystemRights.Modify |
                        System.Security.AccessControl.FileSystemRights.FullControl)) != 0;

                    if (isBroad && canWrite)
                    {
                        LogManager.LogMessage("[SEC6] _meta 폴더에 공용 쓰기 권한(Everyone/Users)이 허용되어 있습니다. 공용 PC·공유 폴더 대신 개인 사용자 폴더 설치를 권장합니다.", Level.Warning);
                        break;
                    }
                }
            }
            catch { }
        }

        private void CleanupPlaintextBackupIfProtected(Configuration config)
        {
            string bakPath = _configFilePath + ".bak";
            if (!File.Exists(bakPath)) return;

            string[] keys = new[] { "GateUserPW", "GatePW_A", "GatePW_B", "ManagementUserPW" };
            bool hasProtectedKey = false;
            foreach (var key in keys)
            {
                string val = config?.AppSettings?.Settings[key]?.Value ?? string.Empty;
                if (string.IsNullOrEmpty(val)) continue;
                if (val.StartsWith("DPAPI:")) hasProtectedKey = true;
                else return;
            }

            if (!hasProtectedKey) return;
            DeletePlaintextBackupWithNotice(bakPath);
        }

        private static void DeletePlaintextBackupWithNotice(string bakPath)
        {
            if (string.IsNullOrEmpty(bakPath) || !File.Exists(bakPath)) return;
            try
            {
                File.Delete(bakPath);
                LogManager.LogMessage($"[SEC2] 암호화 완료 후 평문 백업 파일({Path.GetFileName(bakPath)})을 삭제했습니다.", Level.Info);
            }
            catch (Exception ex)
            {
                LogManager.LogException(ex, Level.Warning, $"[SEC2] 평문 백업 파일({Path.GetFileName(bakPath)}) 삭제 실패");
                try
                {
                    ToastNotification.Show(
                        $"평문 백업 파일({Path.GetFileName(bakPath)}) 삭제에 실패했습니다.\n_meta 폴더에서 직접 삭제해 주세요.",
                        "보안 알림",
                        ToastIcon.Warning,
                        4500);
                }
                catch { }
            }
        }

        public void OpenConfigFile()
        {
            try
            {
                if (!File.Exists(_configFilePath))
                {
                    LogManager.LogMessage("Configuration file not found. Attempting to create...", Level.Info);
                    CreateConfigFiles();
                }

                if (File.Exists(_configFilePath))
                {
                    System.Diagnostics.Process.Start(_configFilePath);
                }
                else
                {
                    MessageBox.Show("설정 파일을 생성할 수 없거나 경로가 잘못되었습니다.", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            catch (Exception ex)
            {
                LogManager.LogException(ex, Level.Error, $"Failed to open configuration file: {_configFilePath}");
                MessageBox.Show($"Failed to open configuration file.\n{ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /// <summary>
        /// 최초 사용자 가이드용 Config 열기 (메인폼 OPEN CONFIG와 동일 동작, 실패 시 팝업 없이 false 반환).
        /// </summary>
        public bool TryOpenConfigFileSilent()
        {
            try
            {
                if (!File.Exists(_configFilePath))
                {
                    LogManager.LogMessage("Configuration file not found. Attempting to create...", Level.Info);
                    CreateConfigFiles(showPopup: false);
                }

                if (!File.Exists(_configFilePath))
                    return false;

                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(_configFilePath)
                {
                    UseShellExecute = true
                });
                return true;
            }
            catch (Exception ex)
            {
                LogManager.LogException(ex, Level.Warning, $"Guide silent config open failed: {_configFilePath}");
                return false;
            }
        }

        internal enum ConfigGuideState
        {
            Unknown,
            MissingFile,
            MissingRequired,
            Ready
        }

        internal sealed class ConfigGuideStatus
        {
            public bool FileExists { get; set; }
            public ConfigGuideState State { get; set; }
            public string[] MissingRequiredKeys { get; set; }
        }

        /// <summary>
        /// 최초 사용자 가이드용 settings.config 로컬 상태 진단 (네트워크 0, 실제 값 비노출).
        /// 파일 존재 여부와 필수 4개 항목(GateOneURL, GateUserID, GateUserPW, ChromePath) 비어 있음 여부만 판정합니다.
        /// </summary>
        public static ConfigGuideStatus GetLocalConfigGuideStatus()
        {
            try
            {
                string path = Util.GetMetaPath("settings.config");
                if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                {
                    return new ConfigGuideStatus
                    {
                        FileExists = false,
                        State = ConfigGuideState.MissingFile,
                        MissingRequiredKeys = new string[0]
                    };
                }

                var doc = new XmlDocument { XmlResolver = null };
                var settings = new XmlReaderSettings
                {
                    DtdProcessing = DtdProcessing.Prohibit,
                    XmlResolver = null
                };
                using (var reader = XmlReader.Create(path, settings))
                {
                    doc.Load(reader);
                }

                var values = new System.Collections.Generic.Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                XmlNodeList nodes = doc.SelectNodes("/configuration/appSettings/add");
                if (nodes != null)
                {
                    foreach (XmlNode node in nodes)
                    {
                        string k = node.Attributes?["key"]?.Value;
                        if (!string.IsNullOrWhiteSpace(k))
                        {
                            values[k.Trim()] = node.Attributes?["value"]?.Value ?? string.Empty;
                        }
                    }
                }

                string[] requiredKeys = { "GateOneURL", "GateUserID", "GateUserPW", "ChromePath" };
                var missing = new System.Collections.Generic.List<string>();
                foreach (string key in requiredKeys)
                {
                    if (!values.TryGetValue(key, out string val) || string.IsNullOrWhiteSpace(val))
                    {
                        missing.Add(key);
                    }
                }

                return new ConfigGuideStatus
                {
                    FileExists = true,
                    State = missing.Count == 0 ? ConfigGuideState.Ready : ConfigGuideState.MissingRequired,
                    MissingRequiredKeys = missing.ToArray()
                };
            }
            catch
            {
                return new ConfigGuideStatus
                {
                    FileExists = false,
                    State = ConfigGuideState.Unknown,
                    MissingRequiredKeys = new string[0]
                };
            }
        }

        // --------------------------------------------------------------
        // 새로 추가된 메서드: 평문 암호 검출 후 자동 암호화(마이그레이션)
        // 대상 키: GateUserPW, ManagementUserPW
        // autoProtect == true 이면 즉시 백업 후 암호화하여 덮어씀
        // autoProtect == false 이면 아무 작업 안함 (원하실 경우 사용자 묻기 로직 추가 가능)
        public void MigratePlainPasswords(bool autoProtect)
        {
            try
            {
                LogManager.LogMessage($"Credential migration: start (autoProtect={autoProtect})", Level.Info);

                var map = new ExeConfigurationFileMap { ExeConfigFilename = _configFilePath };
                var configuration = ConfigurationManager.OpenMappedExeConfiguration(map, ConfigurationUserLevel.None);

                string[] keys = new[] { "GateUserPW", "GatePW_A", "GatePW_B", "ManagementUserPW" };
                bool changed = false;
                int protectedCount = 0;

                foreach (var key in keys)
                {
                    try
                    {
                        var setting = configuration.AppSettings.Settings[key];
                        if (setting == null)
                        {
                            LogManager.LogMessage($"Config key '{key}' not found - skipped.", Level.Info);
                            continue;
                        }

                        string stored = setting.Value ?? string.Empty;
                        if (string.IsNullOrEmpty(stored))
                        {
                            LogManager.LogMessage($"Config key '{key}' is empty - skipped.", Level.Info);
                            continue;
                        }

                        LogManager.LogMessage($"Checking config key '{key}'...", Level.Info);

                        // 접두사 기반 판별
                        bool looksProtected = stored.StartsWith("DPAPI:");
                        if (looksProtected)
                        {
                            // 복호화 확인 (정상인지 체크)
                            try
                            {
                                var un = CredentialHelper.Unprotect(stored);
                                if (!string.IsNullOrEmpty(un))
                                {
                                    LogManager.LogMessage($"Config key '{key}' already protected (DPAPI prefix + unprotect OK).", Level.Info);
                                    continue;
                                }
                                else
                                {
                                    LogManager.LogMessage($"Config key '{key}' has DPAPI prefix but unprotect returned empty - leaving as-is.", Level.Warning);
                                    continue;
                                }
                            }
                            catch
                            {
                                LogManager.LogMessage($"Config key '{key}' has DPAPI prefix but unprotect failed - leaving as-is.", Level.Warning);
                                continue;
                            }
                        }

                        // 접두사 없음 -> 평문일 가능성
                        LogManager.LogMessage($"Config key '{key}' appears to be plaintext.", Level.Info);

                        if (!autoProtect)
                        {
                            LogManager.LogMessage($"Auto-protect disabled - skipping encryption for '{key}'.", Level.Info);
                            continue;
                        }

                        // autoProtect == true 이면 암호화 시도 (평문 .bak 백업 파일은 남기지 않음 — SEC2)
                        try
                        {
                            // 암호화하여 덮어쓰기
                            string protectedValue = CredentialHelper.Protect(stored);
                            setting.Value = protectedValue;
                            changed = true;
                            protectedCount++;
                            LogManager.LogMessage($"Config key '{key}' auto-protected (DPAPI saved).", Level.Info);
                        }
                        catch (Exception ex)
                        {
                            LogManager.LogException(ex, Level.Warning, $"Failed to protect key {key}");
                            // 실패하면 설정 파일 변경하지 않음
                        }
                    }
                    catch (Exception exKey)
                    {
                        LogManager.LogException(exKey, Level.Warning, $"Error while processing config key '{key}'");
                    }
                }

                if (changed)
                {
                    try
                    {
                        configuration.Save(ConfigurationSaveMode.Modified);
                        LogManager.LogMessage($"Credential migration: configuration saved. Protected keys: {protectedCount}", Level.Info);

                        // [SEC2] 암호화 저장 성공 후 기존에 남아있던 평문 .bak 백업 파일 즉시 삭제
                        DeletePlaintextBackupWithNotice(_configFilePath + ".bak");

                        // 중요한 변경 사항 발생 시 메모리상의 LoadedConfig도 최신화
                        try
                        {
                            LoadConfig();
                            LogManager.LogMessage("Credential migration: reloaded in-memory configuration.", Level.Info);
                        }
                        catch (Exception exReload)
                        {
                            LogManager.LogException(exReload, Level.Warning, "Failed to reload configuration after migration.");
                        }
                    }
                    catch (Exception ex)
                    {
                        LogManager.LogException(ex, Level.Error, "Failed to save protected config.");
                    }
                }
                else
                {
                    LogManager.LogMessage("Credential migration: no changes applied.", Level.Info);
                    // [SEC2] 이미 암호화된 상태인데 과거 평문 .bak가 남아있다면 정리
                    CleanupPlaintextBackupIfProtected(configuration);
                }
            }
            catch (Exception ex)
            {
                LogManager.LogException(ex, Level.Error, "MigratePlainPasswords overall failure");
            }
            finally
            {
                LogManager.LogMessage("Credential migration: finished.", Level.Info);
            }
        }
    }
}