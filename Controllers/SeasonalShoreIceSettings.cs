using Newtonsoft.Json;
using System;
using System.IO;
using UnityEngine;
using static Seasons.Seasons;

namespace Seasons
{
    internal static class SeasonalShoreIceSettings
    {
        private sealed class DepthKey
        {
            public int day;
            public float depth;
        }

        private sealed class Configuration
        {
            public DepthKey[] maxCornerDepthByDay =
            {
                new DepthKey { day = 1, depth = 0.25f },
                new DepthKey { day = 2, depth = 1f },
                new DepthKey { day = 3, depth = 2.5f },
                new DepthKey { day = 4, depth = 5f },
                new DepthKey { day = 5, depth = 5f },
                new DepthKey { day = 10, depth = 5f }
            };

            public float groundOffset = -0.9f;
            public float innerSwampGroundOffset = -1.5f;

            internal float ValidateAndGetMaxDepth()
            {
                if (maxCornerDepthByDay == null || maxCornerDepthByDay.Length == 0)
                    throw new ArgumentException("At least one shore ice depth key is required.");

                float maximum = 0f;
                foreach (DepthKey key in maxCornerDepthByDay)
                {
                    if (key == null || key.day < 1 || key.day > 10000 ||
                        float.IsNaN(key.depth) || key.depth < 0f || key.depth > 10f)
                        throw new ArgumentException("Shore ice depth keys require a day from 1 to 10000 and a depth from 0 to 10 meters.");
                    maximum = Mathf.Max(maximum, key.depth);
                }

                Array.Sort(maxCornerDepthByDay, (a, b) => a.day.CompareTo(b.day));
                for (int i = 1; i < maxCornerDepthByDay.Length; ++i)
                    if (maxCornerDepthByDay[i - 1].day == maxCornerDepthByDay[i].day)
                        throw new ArgumentException("Shore ice depth keys must use distinct days.");

                if (float.IsNaN(groundOffset) || float.IsInfinity(groundOffset) ||
                    float.IsNaN(innerSwampGroundOffset) || float.IsInfinity(innerSwampGroundOffset))
                    throw new ArgumentException("Shore ice height offsets must be finite.");

                return maximum;
            }
        }

        private static Configuration current = new Configuration();
        internal static float WinterWaveDepth { get; private set; } = current.ValidateAndGetMaxDepth();
        private static int cachedDay = int.MinValue;
        private static float cachedDepth;

        internal static float GroundOffset(bool innerSwamp) =>
            innerSwamp ? current.innerSwampGroundOffset : current.groundOffset;

        internal static float GetMaxCornerDepth(int day)
        {
            if (cachedDay == day)
                return cachedDepth;

            DepthKey[] keys = current.maxCornerDepthByDay;
            float depth = keys[0].depth;
            for (int i = 1; day > keys[0].day && i < keys.Length; ++i)
            {
                DepthKey previous = keys[i - 1], next = keys[i];
                depth = Mathf.Lerp(previous.depth, next.depth, (float)(day - previous.day) / (next.day - previous.day));
                if (day <= next.day)
                    break;
            }
            cachedDay = day;
            return cachedDepth = depth;
        }

        internal static void SaveDefaultSettings(string folder)
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, SeasonSettings.seasonalShoreIceFileName),
                JsonConvert.SerializeObject(new Configuration(), Formatting.Indented));
        }

        internal static void ApplySynchronizedSettings()
        {
            Configuration settings = new Configuration();
            try
            {
                if (!string.IsNullOrWhiteSpace(seasonalShoreIceJSON.Value))
                    JsonConvert.PopulateObject(seasonalShoreIceJSON.Value, settings, new JsonSerializerSettings
                    {
                        MissingMemberHandling = MissingMemberHandling.Error,
                        NullValueHandling = NullValueHandling.Ignore,
                        ObjectCreationHandling = ObjectCreationHandling.Replace,
                        TypeNameHandling = TypeNameHandling.None,
                        MaxDepth = 16
                    });
                WinterWaveDepth = settings.ValidateAndGetMaxDepth();
            }
            catch (Exception exception)
            {
                LogWarning($"Error parsing synchronized seasonal shore ice settings; previous values retained: {exception.Message}");
                return;
            }

            current = settings;
            cachedDay = int.MinValue;
            SeasonalIceFloes.ReconcilePolicy();
            SeasonalIceFloes.UpdateShoreWaves();
            LogInfo(string.IsNullOrWhiteSpace(seasonalShoreIceJSON.Value)
                ? "Seasonal shore ice settings loaded defaults" : "Seasonal shore ice settings updated");
        }
    }
}
