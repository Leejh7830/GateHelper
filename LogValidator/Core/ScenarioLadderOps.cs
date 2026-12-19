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
    }
}
