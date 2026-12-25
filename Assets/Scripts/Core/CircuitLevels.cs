using System;
using System.Collections.Generic;
using UnityEngine;

namespace DrawArrow
{
    public static class CircuitLevels
    {
        public const int MainSetCount = 6540;
        public const int FirstFreezeLevel = 7;
        public const int FirstKeyLockLevel = 11;
        public const int ArrowSwitchLevelCount = 1000;
        public const int ArrowWorkshopLevelCount = 1000;
        const int HardLevelMaxFrameSteps = 20;
        const int SetZeroShardSize = 200;
        const int ArrowSwitchShardSize = 100;
        const int ArrowWorkshopShardSize = 100;
        static readonly int[] classicArrowCounts = new int[MainSetCount];
        static string classicHardFlags;
        static ClassicBlockingLayout[] classicBlockingLayouts;
        static ImportedLevelPack importedPack;
        static string loadedResource;
        static int[] dailyLevelOrder;
        static ArrowSwitchPack arrowSwitchPack;
        static int arrowSwitchPackStart = -1;
        static ArrowWorkshopPack arrowWorkshopPack;
        static int arrowWorkshopPackStart = -1;

        [Serializable]
        sealed class ImportedLevelPack
        {
            public LevelData[] levels;
        }

        [Serializable]
        sealed class ClassicBlockingPack
        {
            public ClassicBlockingLayout[] levels;
        }

        [Serializable]
        sealed class ClassicBlockingLayout
        {
            public int index;
            public int[] reversed, removed, solution;
            public ClassicPathPatch[] patches;
        }

        [Serializable]
        sealed class ClassicPathPatch
        {
            public int arrow;
            public int[] points;
        }

        [Serializable]
        sealed class ArrowSwitchPack
        {
            public ArrowSwitchLevelData[] levels;
        }

        [Serializable]
        sealed class ArrowWorkshopPack
        {
            public ArrowWorkshopLevelData[] levels;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetImportedLevels()
        {
            importedPack = null;
            loadedResource = null;
            dailyLevelOrder = null;
            arrowSwitchPack = null;
            arrowSwitchPackStart = -1;
            arrowWorkshopPack = null;
            arrowWorkshopPackStart = -1;
            Array.Clear(classicArrowCounts, 0, classicArrowCounts.Length);
            classicHardFlags = null;
            classicBlockingLayouts = null;
        }

        static LevelData LoadSetZero(int index)
        {
            int first = index / SetZeroShardSize * SetZeroShardSize;
            int count = Mathf.Min(SetZeroShardSize, MainSetCount - first);
            string resource = $"Circuit/LevelSet0/{first + 1:D4}-{first + count:D4}";
            if (loadedResource != resource)
            {
                var asset = Resources.Load<TextAsset>(resource);
                var pack = asset != null ? JsonUtility.FromJson<ImportedLevelPack>(asset.text) : null;
                if (asset != null) Resources.UnloadAsset(asset);
                if (pack?.levels == null || pack.levels.Length != count)
                    throw new InvalidOperationException("Missing or invalid campaign pack: " + resource);
                importedPack = pack;
                loadedResource = resource;
                for (int i = 0; i < count; i++)
                    classicArrowCounts[first + i] = pack.levels[i].arrows.Length;
            }
            return importedPack.levels[index - first];
        }

        public static bool IsHardMainLevel(int index)
        {
            if ((uint)index >= MainSetCount) return false;
            var level = LoadSetZero(index);
            var frame = level.packedFitBounds;
            float frameWidth = frame != null && frame.Length > 0 ? frame[0] : level.width - 1;
            float frameHeight = frame != null && frame.Length > 1 ? frame[1] : level.height - 1;
            if (Mathf.Max(frameWidth, frameHeight) <= HardLevelMaxFrameSteps) return false;
            if (classicHardFlags == null)
            {
                // Flags follow campaign order and reflect blocking chains and initial exits.
                var asset = Resources.Load<TextAsset>("Circuit/ClassicHardFlags");
                var flags = asset != null ? asset.text.Trim() : null;
                if (asset != null) Resources.UnloadAsset(asset);
                if (flags?.Length != MainSetCount)
                    throw new InvalidOperationException("Missing or invalid Classic difficulty data.");
                classicHardFlags = flags;
            }

            return classicHardFlags[index] == '1';
        }

        static int ClassicArrowCount(int index)
        {
            if (classicArrowCounts[index] == 0) LoadSetZero(index);
            return classicArrowCounts[index];
        }

        static LevelData LoadClassic(int index)
        {
            var level = LoadSetZero(index);
            if (classicBlockingLayouts == null)
            {
                var asset = Resources.Load<TextAsset>("Circuit/ClassicBlockingLayouts");
                var pack = asset != null ? JsonUtility.FromJson<ClassicBlockingPack>(asset.text) : null;
                if (asset != null) Resources.UnloadAsset(asset);
                if (pack?.levels == null)
                    throw new InvalidOperationException("Missing or invalid Classic blocking layouts.");

                var layouts = new ClassicBlockingLayout[MainSetCount];
                foreach (var entry in pack.levels)
                    layouts[entry.index] = entry;
                classicBlockingLayouts = layouts;
            }

            var layout = classicBlockingLayouts[index];
            if (layout == null) return level;

            // Daily shares the source pack, so build a separate Classic board.
            var arrows = (ArrowData[])level.arrows.Clone();
            foreach (int arrow in layout.reversed)
            {
                var points = (int[])arrows[arrow].points.Clone();
                Array.Reverse(points);
                arrows[arrow] = arrows[arrow].WithPath(points, level.width);
            }
            foreach (var patch in layout.patches)
                arrows[patch.arrow] = arrows[patch.arrow].WithPath(patch.points, level.width);

            if (layout.removed is { Length: > 0 })
            {
                var remaining = new ArrowData[arrows.Length - layout.removed.Length];
                int skipped = 0;
                for (int i = 0; i < arrows.Length; i++)
                {
                    if (skipped < layout.removed.Length && layout.removed[skipped] == i)
                        skipped++;
                    else
                        remaining[i - skipped] = arrows[i];
                }
                arrows = remaining;
            }

            return level.WithArrows(arrows, layout.solution);
        }

        public static int DailyLevelIndex(DateTime date)
        {
            if (dailyLevelOrder == null)
            {
                var eligible = new List<int>();
                for (int i = 0; i < MainSetCount; i++)
                    if (ClassicArrowCount(i) > 170) eligible.Add(i);
                if (eligible.Count == 0)
                    throw new InvalidOperationException("Daily Challenge requires a Classic level with more than 170 arrows.");

                // A fixed shuffle gives every device the same board for the same local date.
                uint state = 0x27934AB1;
                for (int i = eligible.Count - 1; i > 0; i--)
                {
                    state = unchecked(state * 1664525 + 1013904223);
                    int other = (int)(state % (uint)(i + 1));
                    (eligible[i], eligible[other]) = (eligible[other], eligible[i]);
                }
                dailyLevelOrder = eligible.ToArray();
            }
            long day = date.Date.Ticks / TimeSpan.TicksPerDay;
            return dailyLevelOrder[(int)(day % dailyLevelOrder.Length)];
        }

        public static bool SupportsMode(GameMode mode) =>
            mode is GameMode.Classic or GameMode.Daily or GameMode.ArrowSwitch or GameMode.ArrowWorkshop or GameMode.ArrowChameleon;

        public static int LevelCount(GameMode mode) => mode switch
        {
            GameMode.ArrowSwitch => ArrowSwitchLevelCount,
            GameMode.ArrowWorkshop => ArrowWorkshopLevelCount,
            GameMode.ArrowChameleon => 100,
            _ => MainSetCount
        };

        public static LevelData Load(GameMode mode, int index)
        {
            if (!SupportsMode(mode))
                throw new ArgumentOutOfRangeException(nameof(mode));

            if ((uint)index >= LevelCount(mode))
                throw new ArgumentOutOfRangeException(nameof(index));

            return mode switch
            {
                GameMode.Classic => LoadClassic(index),
                GameMode.ArrowSwitch => LoadArrowSwitch(index),
                GameMode.ArrowWorkshop => LoadArrowWorkshop(index),
                GameMode.ArrowChameleon => LoadArrowChameleon(index),
                _ => LoadSetZero(index)
            };
        }

        static ArrowChameleonLevelData LoadArrowChameleon(int index)
        {
            string resource = index == 0 ? "Circuit/ArrowChameleon" : $"Circuit/ChameleonLevels/{index + 1:D2}";
            var asset = Resources.Load<TextAsset>(resource);
            if (!asset) throw new InvalidOperationException("Missing Arrow Chameleon level.");
            var level = JsonUtility.FromJson<ArrowChameleonLevelData>(asset.text);
            Resources.UnloadAsset(asset);
            if (level?.arrows == null || level.gateCells?.Length != level.arrows.Length ||
                level.gateColors?.Length != level.arrows.Length)
                throw new InvalidOperationException("Invalid Arrow Chameleon level.");
            return level;
        }

        static ArrowWorkshopLevelData LoadArrowWorkshop(int index)
        {
            ArrowWorkshopLevelData level;
            if (index == 0)
            {
                var asset = Resources.Load<TextAsset>("Circuit/ArrowWorkshop");
                if (asset == null) throw new InvalidOperationException("Missing Arrow Workshop tutorial level.");
                level = JsonUtility.FromJson<ArrowWorkshopLevelData>(asset.text);
                Resources.UnloadAsset(asset);
                if (level?.arrows == null || (uint)level.tutorialArrow >= level.arrows.Length)
                    throw new InvalidOperationException("Invalid Arrow Workshop tutorial arrow.");
            }
            else
            {
                int first = 1 + (index - 1) / ArrowWorkshopShardSize * ArrowWorkshopShardSize;
                if (arrowWorkshopPackStart != first)
                {
                    int count = Mathf.Min(ArrowWorkshopShardSize, ArrowWorkshopLevelCount - first);
                    string resource = $"Circuit/ArrowWorkshopLevels/{first + 1:D4}-{first + count:D4}";
                    var asset = Resources.Load<TextAsset>(resource);
                    var pack = asset != null ? JsonUtility.FromJson<ArrowWorkshopPack>(asset.text) : null;
                    if (asset != null) Resources.UnloadAsset(asset);
                    if (pack?.levels == null || pack.levels.Length != count)
                        throw new InvalidOperationException("Missing or invalid Arrow Workshop pack: " + resource);
                    arrowWorkshopPack = pack;
                    arrowWorkshopPackStart = first;
                }
                level = arrowWorkshopPack.levels[index - first];
            }
            if (level?.arrows == null || level.arrows.Length == 0 || level.rotateBudget <= 0)
                throw new InvalidOperationException("Invalid Arrow Workshop data at level " + (index + 1));
            return level;
        }

        static ArrowSwitchLevelData LoadArrowSwitch(int index)
        {
            ArrowSwitchLevelData level;
            if (index == 0)
            {
                var asset = Resources.Load<TextAsset>("Circuit/ArrowSwitch");
                if (asset == null) throw new InvalidOperationException("Missing Arrow Switch tutorial level.");
                level = JsonUtility.FromJson<ArrowSwitchLevelData>(asset.text);
                Resources.UnloadAsset(asset);
                if (level?.arrows == null || (uint)level.tutorialClearArrow >= level.arrows.Length ||
                    (uint)level.tutorialSwitchArrow >= level.arrows.Length || level.tutorialClearArrow == level.tutorialSwitchArrow)
                    throw new InvalidOperationException("Invalid Arrow Switch tutorial arrows.");
            }
            else
            {
                int first = 1 + (index - 1) / ArrowSwitchShardSize * ArrowSwitchShardSize;
                if (arrowSwitchPackStart != first)
                {
                    int count = Mathf.Min(ArrowSwitchShardSize, ArrowSwitchLevelCount - first);
                    string resource = $"Circuit/ArrowSwitchLevels/{first + 1:D4}-{first + count:D4}";
                    var asset = Resources.Load<TextAsset>(resource);
                    var pack = asset != null ? JsonUtility.FromJson<ArrowSwitchPack>(asset.text) : null;
                    if (asset != null) Resources.UnloadAsset(asset);
                    if (pack?.levels == null || pack.levels.Length != count)
                        throw new InvalidOperationException("Missing or invalid Arrow Switch pack: " + resource);
                    arrowSwitchPack = pack;
                    arrowSwitchPackStart = first;
                }
                level = arrowSwitchPack.levels[index - first];
            }
            if (level?.switchGates == null || level.arrows == null || level.arrows.Length == 0)
                throw new InvalidOperationException("Missing Arrow Switch board data at level " + (index + 1));
            return level;
        }
    }
}
