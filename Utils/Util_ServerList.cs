using BrightIdeasSoftware;
using OpenQA.Selenium;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using static GateHelper.LogManager;

namespace GateHelper
{
    internal class Util_ServerList
    {
        // _meta 내부의 serverData.json 경로를 선언부에서 초기화
        private static readonly string _serverFilePath = Util.GetMetaPath("serverData.json");

        [Serializable]
        public class ServerInfo
        {
            public int No { get; set; }
            public string ServerName { get; set; }
            public DateTime LastConnected { get; set; }
            public string Memo { get; set; }
            public bool IsFavorite { get; set; }


            // --- 추가: UDP 접속용 ---
            public bool IsInUse { get; set; }         // 사용 기록
            // public string InUseBy { get; set; }       // 사용 중인 사용자
            // public string InUseTime { get; set; }     // 접속 시간
            public string LastBroadcastMessage { get; set; } // 마지막 브로드캐스트 메시지
        }

        public static void AddServerToListView(
            ObjectListView listView,
            string serverName,
            DateTime lastConnected,
            bool isDuplicateCheck,
            int maxCount = 100)
        {
            if (listView == null || listView.IsDisposed) return;

            // 백그라운드 스레드(Task.Run 등)에서 호출될 경우 UI 스레드로 안전 마샬링
            if (listView.InvokeRequired)
            {
                listView.Invoke(new Action(() => AddServerToListView(listView, serverName, lastConnected, isDuplicateCheck, maxCount)));
                return;
            }

            // 이름을 먼저 정규화
            serverName = NormalizeServerName(serverName);

            // 현재 목록 스냅샷
            var items = listView.Objects?.OfType<ServerInfo>().ToList() ?? new List<ServerInfo>();

            // 중복제거, 기존 값도 정규화해서 비교(대/소문자 무시)
            var dupes = items
                .Where(s => string.Equals(NormalizeServerName(s.ServerName),
                                          serverName,
                                          StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (isDuplicateCheck && dupes.Count > 0)
            {
                // UPsert: 첫 항목은 살리고 최신 정보로 갱신, 나머지 중복은 삭제
                var keep = dupes[0];

                // 원본 표시명을 정규화된 값으로 덮어 표시 일관성 유지
                keep.ServerName = serverName;
                keep.LastConnected = lastConnected;
                // keep.Memo / keep.IsFavorite 는 그대로 유지

                // 중복 2개 이상이면 나머지 제거
                if (dupes.Count > 1)
                    listView.RemoveObjects(dupes.Skip(1).ToList());

                listView.RefreshObject(keep); // 화면 갱신
            }
            else
            {
                var serverInfo = new ServerInfo // 메모 빈칸, 즐겨찾기 기본 false 으로 추가
                {
                    ServerName = serverName,
                    LastConnected = lastConnected,
                    Memo = string.Empty,
                    IsFavorite = false
                };
                listView.AddObject(serverInfo);
            }

            if (maxCount > 0) // 초과분 제거(즐겨찾기 보호, 오래된 것부터 제거)
            {
                items = listView.Objects?.OfType<ServerInfo>().ToList() ?? new List<ServerInfo>();
                if (items.Count > maxCount)
                {
                    int over = items.Count - maxCount;

                    // 1) 즐겨찾기 아님(false) 우선(앞), 2) LastConnected 오래된 것부터
                    var victims = items
                        .OrderBy(s => s.IsFavorite)
                        .ThenBy(s => s.LastConnected)
                        .Take(over)
                        .ToList();

                    listView.RemoveObjects(victims);
                }
            }
            SortByLastConnected(listView); // 정렬
            // 필요하면 번호 재매김/정렬 갱신
            // listView.BuildList(true);
        }

        private static string NormalizeServerName(string s) // 정규화 작업
        {
            if (string.IsNullOrWhiteSpace(s)) return string.Empty;

            var n = s.Normalize(NormalizationForm.FormKC);
            n = n.Replace('\u00A0', ' '); // NBSP
            n = Regex.Replace(n, @"[\u200B-\u200D\uFEFF]", "");
            n = Regex.Replace(n, @"\s+", " ").Trim();

            return n;
        }

        private sealed class FavoritePinnedComparer : System.Collections.IComparer
        {
            private readonly OLVColumn _column;
            private readonly SortOrder _order;

            public FavoritePinnedComparer(OLVColumn column, SortOrder order)
            {
                _column = column;
                _order = order;
            }

            public int Compare(object x, object y)
            {
                var itemX = x as OLVListItem;
                var itemY = y as OLVListItem;
                var sx = itemX?.RowObject as ServerInfo;
                var sy = itemY?.RowObject as ServerInfo;

                if (sx == null && sy == null) return 0;
                if (sx == null) return 1;
                if (sy == null) return -1;

                // 1순위: 즐겨찾기(IsFavorite == true)는 항상 최상단 고정
                if (sx.IsFavorite != sy.IsFavorite)
                    return sx.IsFavorite ? -1 : 1;

                // 2순위: 선택된 컬럼 기준 정렬
                int cmp;
                if (_column == null || string.Equals(_column.AspectName, "LastConnected", StringComparison.OrdinalIgnoreCase))
                {
                    cmp = DateTime.Compare(sx.LastConnected, sy.LastConnected);
                }
                else
                {
                    string vx = _column.GetStringValue(sx) ?? string.Empty;
                    string vy = _column.GetStringValue(sy) ?? string.Empty;
                    cmp = string.Compare(vx, vy, StringComparison.OrdinalIgnoreCase);
                }

                return _order == SortOrder.Descending ? -cmp : cmp;
            }
        }

        public static void SortByLastConnected(ObjectListView lv, bool newestAtBottom = true) // 리스트 정렬 (즐겨찾기 상단 고정)
        {
            if (lv == null) return;

            var col = lv.AllColumns.FirstOrDefault(c =>
                string.Equals(c.AspectName, "LastConnected", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(c.Text, "LastConnected", StringComparison.OrdinalIgnoreCase));

            if (col == null) return;

            lv.CustomSorter = (sortCol, sortOrder) =>
            {
                lv.ListViewItemSorter = new FavoritePinnedComparer(sortCol, sortOrder);
            };

            lv.PrimarySortColumn = col;
            lv.PrimarySortOrder = newestAtBottom ? SortOrder.Ascending : SortOrder.Descending;
            // Ascending = 오래된 ↑ → 최신 ↓ (단, 즐겨찾기는 항상 최상단 고정)

            lv.Sort();
        }


        public static void SaveServerDataToFile(ObjectListView listView)
        {
            if (listView == null || listView.IsDisposed) return;

            if (listView.InvokeRequired)
            {
                listView.Invoke(new Action(() => SaveServerDataToFile(listView)));
                return;
            }

            try
            {
                List<ServerInfo> serverList = (listView.Objects?.OfType<ServerInfo>() ?? Enumerable.Empty<ServerInfo>()).ToList();

                // Ensure folder exists
                var dir = Path.GetDirectoryName(_serverFilePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                string jsonString = JsonSerializer.Serialize(serverList, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(_serverFilePath, jsonString);
            }
            catch (Exception ex)
            {
                LogMessage($"Failed to save Server Data: {ex.Message}", Level.Error);
            }
        }

        public static void LoadServerDataFromFile(ObjectListView listView)
        {
            try
            {
                // Ensure folder exists
                var dir = Path.GetDirectoryName(_serverFilePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                if (!File.Exists(_serverFilePath))
                {
                    File.WriteAllText(_serverFilePath, "[]");
                    return;
                }

                string jsonString = File.ReadAllText(_serverFilePath);
                List<ServerInfo> serverList = JsonSerializer.Deserialize<List<ServerInfo>>(jsonString);

                listView.Items.Clear();

                listView.SetObjects(serverList);
                SortByLastConnected(listView); // 정렬

                LogMessage("Server Data loaded successfully.", Level.Info);
            }
            catch (Exception ex)
            {
                LogMessage($"Failed to load Server Data: {ex.Message}", Level.Error);
            }
        }

        // 현재 로딩된 웹페이지에서 Server Name/IP 목록을 가져오고 메모리 저장
        public static List<(string ServerName, string ServerIP)> GetServerListFromWebPage(IWebDriver driver)
        {
            var serverList = new List<(string ServerName, string ServerIP)>();

            // 모든 tbody 순회
            var tbodys = driver.FindElements(By.XPath("//*[@id='seltable']/tbody"));
            foreach (var tbody in tbodys)
            {
                var rows = tbody.FindElements(By.TagName("tr"));
                foreach (var row in rows)
                {
                    var cells = row.FindElements(By.TagName("td"));
                    if (cells.Count >= 6)
                    {
                        string serverName = cells[3].Text.Trim(); // 4번째 td (index 3) = ServerName
                        string serverIP = cells[5].Text.Trim();   // 6번째 td (index 5) = ServerIP
                        serverList.Add((serverName, serverIP));
                    }
                }
            }
            return serverList;
        }

        /// <summary>
        /// serverData.json에서 각 서버별 가장 최근 접속 일시(LastConnected) 매핑을 조회합니다.
        /// 별도의 변수나 플래그 신설 없이 기존에 영구 보존된 원본 데이터로부터 효율적으로 조회합니다.
        /// </summary>
        public static Dictionary<string, DateTime> GetServerLastConnectedMap()
        {
            var map = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (File.Exists(_serverFilePath))
                {
                    List<ServerInfo> list = null;
                    using (var fs = new FileStream(_serverFilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    using (var sr = new StreamReader(fs, Encoding.UTF8))
                    {
                        string jsonString = sr.ReadToEnd();
                        list = JsonSerializer.Deserialize<List<ServerInfo>>(jsonString);
                    }
                    if (list != null)
                    {
                        foreach (var s in list)
                        {
                            if (!string.IsNullOrWhiteSpace(s.ServerName))
                            {
                                string name = s.ServerName.Trim();
                                if (!map.ContainsKey(name) || s.LastConnected > map[name])
                                {
                                    map[name] = s.LastConnected;
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                LogMessage($"[대시보드 연동] 최근 서버 접속 일시 조회 실패: {ex.Message}", Level.Warning);
            }
            return map;
        }
    }
}