using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GateHelper.LogValidator.Models;

namespace GateHelper.LogValidator.Core
{
    /// <summary>
    /// [4차 구조 분리] 시나리오 사다리 스텝의 그룹 연속성 검사, 이동 인덱스 계산, 고아 그룹 정리,
    /// 이름/경로 검증을 담당하는 순수 비-UI 연산 헬퍼.
    /// </summary>
    public static class ScenarioLadderOps
    {
        public static bool WouldSplitExistingGroup(List<ScenarioStepModel> steps, int fromIndex, int toIndex)
        {
            if (steps == null || fromIndex < 0 || toIndex < 0 || fromIndex >= steps.Count || toIndex >= steps.Count)
                return false;

            var simulated = new List<ScenarioStepModel>(steps);
            var moving = simulated[fromIndex];
            simulated.RemoveAt(fromIndex);
            simulated.Insert(toIndex, moving);

            var seenFinishedGroups = new HashSet<int>();
            int prevGroupId = 0;
            foreach (var st in simulated)
            {
                if (st.GroupId > 0)
                {
                    if (st.GroupId != prevGroupId && seenFinishedGroups.Contains(st.GroupId))
                        return true;
                }
                if (prevGroupId > 0 && st.GroupId != prevGroupId)
                    seenFinishedGroups.Add(prevGroupId);
                prevGroupId = st.GroupId;
            }
            return false;
        }

        public static void CleanupOrphanGroups(List<ScenarioStepModel> steps)
        {
            if (steps == null) return;

            var groupCounts = steps
                .Where(st => st.GroupId > 0)
                .GroupBy(st => st.GroupId)
                .ToDictionary(g => g.Key, g => g.Count());

            foreach (var st in steps)
            {
                if (st.GroupId > 0 && groupCounts.TryGetValue(st.GroupId, out int cnt) && cnt < 2)
                {
                    st.GroupId = 0;
                    st.GroupType = ValidatorConstants.GROUP_AND;
                }
            }
        }

        public static void ReIndexSteps(List<ScenarioStepModel> steps)
        {
            if (steps == null) return;
            for (int i = 0; i < steps.Count; i++)
            {
                steps[i].StepNo = i + 1;
            }
        }

        public static void NormalizeSteps(List<ScenarioStepModel> steps)
        {
            if (steps == null) return;
            foreach (var st in steps)
            {
                if (st.GroupId > 0 && st.IsOptional)
                    st.IsOptional = false;
            }
        }

        public static int ComputeMoveUpTargetIndex(List<ScenarioStepModel> steps, int currentIndex)
        {
            if (steps == null || currentIndex <= 0 || currentIndex >= steps.Count)
                return currentIndex;

            int targetIndex = currentIndex - 1;
            int neighborGroupId = steps[targetIndex].GroupId;
            if (neighborGroupId > 0)
            {
                while (targetIndex > 0 && steps[targetIndex - 1].GroupId == neighborGroupId)
                    targetIndex--;
            }
            return targetIndex;
        }

        public static int ComputeMoveDownTargetIndex(List<ScenarioStepModel> steps, int currentIndex)
        {
            if (steps == null || currentIndex < 0 || currentIndex >= steps.Count - 1)
                return currentIndex;

            int targetIndex = currentIndex + 1;
            int neighborGroupId = steps[targetIndex].GroupId;
            if (neighborGroupId > 0)
            {
                while (targetIndex < steps.Count - 1 && steps[targetIndex + 1].GroupId == neighborGroupId)
                    targetIndex++;
            }
            return targetIndex;
        }

        public static bool IsValidScenarioName(string scenarioName)
        {
            if (string.IsNullOrWhiteSpace(scenarioName)) return false;
            if (scenarioName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return false;
            if (scenarioName.Contains("..") || scenarioName.Contains("/") || scenarioName.Contains("\\")) return false;
            return true;
        }

        public static bool IsInsideScenariosDirectory(string filePath, string scenariosRoot)
        {
            if (string.IsNullOrEmpty(filePath) || string.IsNullOrEmpty(scenariosRoot))
                return false;

            string loadedDir = Path.GetDirectoryName(filePath);
            if (string.IsNullOrEmpty(loadedDir)) return false;

            string normalizedRoot = Path.GetFullPath(scenariosRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string normalizedDir = Path.GetFullPath(loadedDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            return normalizedDir.Equals(normalizedRoot, StringComparison.OrdinalIgnoreCase)
                || normalizedDir.StartsWith(normalizedRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        }

        public static string ResolveSaveDirectory(string currentScenarioDir, string defaultScenariosDir)
        {
            return (!string.IsNullOrEmpty(currentScenarioDir) && Directory.Exists(currentScenarioDir))
                ? currentScenarioDir
                : defaultScenariosDir;
        }

        public static List<ScenarioValidationIssue> ValidateSteps(List<ScenarioStepModel> steps)
        {
            var issues = new List<ScenarioValidationIssue>();
            if (steps == null || steps.Count == 0)
                return issues;

            var groupIndices = new Dictionary<int, List<int>>();

            for (int i = 0; i < steps.Count; i++)
            {
                var step = steps[i];
                if (step == null) continue;
                int displayNo = step.StepNo > 0 ? step.StepNo : (i + 1);
                string name = string.IsNullOrWhiteSpace(step.EventName) ? "(이름 없음)" : step.EventName;

                if (string.IsNullOrWhiteSpace(step.MaskingPattern))
                {
                    issues.Add(new ScenarioValidationIssue
                    {
                        Severity = ScenarioIssueSeverity.Error,
                        StepNo = displayNo,
                        Message = $"Step {displayNo} ({name}): MaskingPattern이 비어 있습니다."
                    });
                }

                if (step.GroupId > 0)
                {
                    if (!groupIndices.TryGetValue(step.GroupId, out var list))
                    {
                        list = new List<int>();
                        groupIndices[step.GroupId] = list;
                    }
                    list.Add(i);
                }
            }

            foreach (var kv in groupIndices.OrderBy(k => k.Key))
            {
                int gid = kv.Key;
                var idxList = kv.Value;
                if (idxList.Count == 1)
                {
                    int displayNo = steps[idxList[0]].StepNo > 0 ? steps[idxList[0]].StepNo : (idxList[0] + 1);
                    issues.Add(new ScenarioValidationIssue
                    {
                        Severity = ScenarioIssueSeverity.Warning,
                        StepNo = displayNo,
                        Message = $"Group #{gid} (Step {displayNo}): 그룹 멤버가 1개뿐입니다. (단독 그룹)"
                    });
                }
                else
                {
                    bool split = false;
                    for (int k = 1; k < idxList.Count; k++)
                    {
                        if (idxList[k] != idxList[k - 1] + 1)
                        {
                            split = true;
                            break;
                        }
                    }
                    if (split)
                    {
                        string stepList = string.Join(", ", idxList.Select(idx => steps[idx].StepNo > 0 ? steps[idx].StepNo : (idx + 1)));
                        int firstNo = steps[idxList[0]].StepNo > 0 ? steps[idxList[0]].StepNo : (idxList[0] + 1);
                        issues.Add(new ScenarioValidationIssue
                        {
                            Severity = ScenarioIssueSeverity.Warning,
                            StepNo = firstNo,
                            Message = $"Group #{gid}: 그룹 멤버가 연속되지 않고 분리되어 있습니다. (Step {stepList})"
                        });
                    }
                }
            }

            var firstStep = steps[0];
            if (firstStep != null && firstStep.IsOptional)
            {
                int firstNo = firstStep.StepNo > 0 ? firstStep.StepNo : 1;
                string firstName = string.IsNullOrWhiteSpace(firstStep.EventName) ? "(이름 없음)" : firstStep.EventName;
                issues.Add(new ScenarioValidationIssue
                {
                    Severity = ScenarioIssueSeverity.Warning,
                    StepNo = firstNo,
                    Message = $"Step {firstNo} ({firstName}): 첫 번째 스텝이 Optional로 설정되어 있습니다."
                });
            }

            var lastStep = steps[steps.Count - 1];
            if (lastStep != null && lastStep.TimeoutSeconds > 0)
            {
                int lastNo = lastStep.StepNo > 0 ? lastStep.StepNo : steps.Count;
                string lastName = string.IsNullOrWhiteSpace(lastStep.EventName) ? "(이름 없음)" : lastStep.EventName;
                issues.Add(new ScenarioValidationIssue
                {
                    Severity = ScenarioIssueSeverity.Warning,
                    StepNo = lastNo,
                    Message = $"Step {lastNo} ({lastName}): 마지막 스텝의 Timeout({lastStep.TimeoutSeconds}s)은 다음 스텝이 없어 적용되지 않습니다."
                });
            }

            return issues;
        }
    }

    public enum ScenarioIssueSeverity
    {
        Warning,
        Error
    }

    public sealed class ScenarioValidationIssue
    {
        public ScenarioIssueSeverity Severity { get; set; }
        public int StepNo { get; set; }
        public string Message { get; set; }
    }
}
