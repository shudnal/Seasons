using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEngine;
using static Seasons.Seasons;

namespace Seasons
{
    internal static class EnvManPatches
    {
        private static int totalSecondsCached;
        internal static bool skiptimeUsed;
        internal static bool settingsUpdated;
        internal static bool sleepingUpdated;

        [HarmonyPatch]
        public static class EnvMan_DayLength
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(EnvMan), nameof(EnvMan.Awake));
                yield return AccessTools.Method(typeof(EnvMan), nameof(EnvMan.FixedUpdate));
                yield return AccessTools.Method(typeof(EnvMan), nameof(EnvMan.GetCurrentDay));
                yield return AccessTools.Method(typeof(EnvMan), nameof(EnvMan.GetDay), Type.EmptyTypes);
                yield return AccessTools.Method(typeof(EnvMan), nameof(EnvMan.GetDay), new[] { typeof(double) });
                yield return AccessTools.Method(typeof(EnvMan), nameof(EnvMan.GetMorningStartSec));
                yield return AccessTools.Method(typeof(EnvMan), nameof(EnvMan.SkipToMorning));
            }

            private sealed class DayLengthState
            {
                public long original;
                public long applied;
            }

            private static readonly ConditionalWeakTable<EnvMan, DayLengthState> dayLengths = new ConditionalWeakTable<EnvMan, DayLengthState>();

            [HarmonyPriority(Priority.First)]
            private static void Prefix(EnvMan __instance, ref long ___m_dayLengthSec)
            {
                long requested = dayLengthSec.Value;
                if (requested == 0L)
                {
                    if (dayLengths.TryGetValue(__instance, out DayLengthState previous))
                    {
                        if (___m_dayLengthSec == previous.applied)
                            ___m_dayLengthSec = previous.original;
                        dayLengths.Remove(__instance);
                        SeasonState.CheckSeasonChange();
                    }
                    return;
                }

                requested = Math.Max(5L, requested);
                DayLengthState state = dayLengths.GetValue(__instance, _ => new DayLengthState());
                if (state.applied == 0L || ___m_dayLengthSec != state.applied)
                    state.original = ___m_dayLengthSec;
                state.applied = requested;
                if (___m_dayLengthSec != requested)
                {
                    ___m_dayLengthSec = requested;
                    SeasonState.CheckSeasonChange();
                }
            }
        }

        [HarmonyPatch]
        public static class EnvMan_TotalSecondsUpdate
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(EnvMan), nameof(EnvMan.Awake));
                yield return AccessTools.Method(typeof(EnvMan), nameof(EnvMan.OnDestroy));
            }

            private static void Postfix()
            {
                totalSecondsCached = 0;
                SeasonFuzzyTimer.Invalidate();
            }
        }

        [HarmonyPatch(typeof(EnvMan), nameof(EnvMan.AppendEnvironment))]
        public static class EnvMan_AppendEnvironment_TextureRetirement
        {
            private static void Prefix(EnvMan __instance, EnvSetup env, out bool __state)
            {
                SeasonState.BeginEnvironmentTextureUpdate();
                __state = true;
                SeasonState.RetireEnvironmentTexture(__instance.GetEnv(env.m_name)?.m_auroraGradientTexture);
            }

            private static void Finalizer(bool __state)
            {
                if (__state)
                    SeasonState.EndEnvironmentTextureUpdate();
            }
        }

        [HarmonyPatch(typeof(EnvMan), nameof(EnvMan.InitializeEnvironment))]
        public static class EnvMan_InitializeEnvironment_TextureRetirement
        {
            private static void Prefix(EnvSetup env, out bool __state)
            {
                SeasonState.BeginEnvironmentTextureUpdate();
                __state = true;
                SeasonState.RetireEnvironmentTexture(env?.m_auroraGradientTexture);
            }

            private static void Finalizer(bool __state)
            {
                if (__state)
                    SeasonState.EndEnvironmentTextureUpdate();
            }
        }

        [HarmonyPatch]
        public static class EnvMan_EnvironmentTransition_TextureRetirement
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(EnvMan), nameof(EnvMan.QueueEnvironment), new[] { typeof(EnvSetup) });
                yield return AccessTools.Method(typeof(EnvMan), nameof(EnvMan.InterpolateEnvironment), new[] { typeof(float) });
            }

            [HarmonyPriority(Priority.Last)]
            private static void Postfix(EnvMan __instance)
            {
                SeasonState.CheckEnvironmentTextureTransition(__instance);
            }
        }

        [HarmonyPatch(typeof(EnvMan), nameof(EnvMan.OnDestroy))]
        public static class EnvMan_OnDestroy_TextureRetirement
        {
            private static void Postfix()
            {
                SeasonState.ReleaseEnvironmentTexturesOnWorldShutdown();
            }
        }

        [HarmonyPatch(typeof(EnvMan), nameof(EnvMan.UpdateTriggers))]
        public static class EnvMan_UpdateTriggers_SeasonStateUpdate
        {
            private static int secondUpdated;

            private static void Postfix(float oldDayFraction, float newDayFraction)
            {
                float fraction = SeasonState.GetDayFractionForSeasonChange();

                bool timeForSeasonToChange = oldDayFraction > 0.16f && oldDayFraction <= fraction && newDayFraction >= fraction && newDayFraction < 0.3f;
                if (logTime.Value && timeForSeasonToChange)
                    LogInfo($"It's time to check for seasons change {oldDayFraction} -> {newDayFraction}");

                bool totalSecondsJumped = totalSecondsCached != 0
                    && Math.Abs(totalSecondsCached - (int)seasonState.GetTotalSeconds()) > 10;
                bool forceSeasonChange = totalSecondsJumped;
                if (logTime.Value && forceSeasonChange)
                    LogInfo($"Force update season after total seconds was changed significantly");

                if (!forceSeasonChange && skiptimeUsed)
                {
                    forceSeasonChange = true;
                    LogInfo("Force update season state after skiptime command");
                }

                if (!forceSeasonChange && settingsUpdated)
                {
                    forceSeasonChange = true;
                    LogInfo("Force update season state after settings update");
                }

                if (!forceSeasonChange && sleepingUpdated)
                {
                    forceSeasonChange = true;
                    LogInfo("Force update season state after sleeping update");
                }

                bool updateLoadedSeasonalSnow = totalSecondsJumped || skiptimeUsed || sleepingUpdated;

                skiptimeUsed = false;
                settingsUpdated = false;
                sleepingUpdated = false;

                if (secondUpdated != (secondUpdated = DateTime.Now.Second) || timeForSeasonToChange || forceSeasonChange)
                {
                    totalSecondsCached = (int)seasonState.GetTotalSeconds();
                    // Delimit the observed live weather interval before UpdateState
                    // can rebuild the timeline, including small explicit time skips.
                    if (updateLoadedSeasonalSnow)
                    {
                        SeasonFuzzyTimer.Invalidate();
                        SeasonalSnow.ReconcileLoadedSnowAfterTimeSkip();
                    }
                    seasonState.UpdateState(timeForSeasonToChange, forceSeasonChange);
                }
            }
        }

        [HarmonyPatch(typeof(EnvMan), nameof(EnvMan.RescaleDayFraction))]
        public static class EnvMan_RescaleDayFraction_DayNightLength
        {
            [HarmonyPriority(Priority.First)]
            public static bool Prefix(float fraction, ref float __result)
            {
                if (!controlNightLength.Value)
                    return true;

                float dayStart = seasonState.DayStartFraction();

                if (dayStart == EnvMan.c_MorningL)
                    return true;

                float nightStart = 1f - dayStart;

                if (fraction >= dayStart && fraction <= nightStart)
                {
                    __result = 0.25f + (fraction - dayStart) / (nightStart - dayStart) * 0.5f;
                    return false;
                }

                if (fraction < 0.5f)
                {
                    __result = fraction / dayStart * 0.25f;
                    return false;
                }

                __result = 0.75f + (fraction - nightStart) / dayStart * 0.25f;
                return false;
            }
        }

        [HarmonyPatch(typeof(EnvMan), nameof(EnvMan.GetMorningStartSec))]
        public static class EnvMan_GetMorningStartSec_DayNightLength
        {
            [HarmonyPriority(Priority.First)]
            public static bool Prefix(EnvMan __instance, int day, ref double __result)
            {
                if (!controlNightLength.Value)
                    return true;

                __result = (day * __instance.m_dayLengthSec) + (double)(__instance.m_dayLengthSec * seasonState.DayStartFraction(seasonState.GetSeason(day), seasonState.GetDayInSeason(day)));
                return false;
            }
        }

        [HarmonyPatch(typeof(EnvMan), nameof(EnvMan.SkipToMorning))]
        public static class EnvMan_SkipToMorning_DayNightLength
        {
            [HarmonyPriority(Priority.First)]
            public static bool Prefix(EnvMan __instance, ref bool ___m_skipTime, ref double ___m_skipToTime, ref double ___m_timeSkipSpeed)
            {
                if (!controlNightLength.Value)
                    return true;

                float dayStart = seasonState.DayStartFraction();
                if (dayStart == EnvMan.c_MorningL)
                    return true;

                double timeSeconds = ZNet.instance.GetTimeSeconds();
                double startOfMorning = timeSeconds - __instance.m_dayLengthSec * dayStart;

                int day = __instance.GetDay(startOfMorning);
                double morningStartSec = __instance.GetMorningStartSec(day + 1);

                ___m_skipTime = true;
                ___m_skipToTime = morningStartSec;

                ___m_timeSkipSpeed = (morningStartSec - timeSeconds) / 12.0;

                LogInfo($"Time: {timeSeconds,-10:F2} Day: {day} Next morning: {morningStartSec,-10:F2} Skipspeed: {___m_timeSkipSpeed,-5:F2}");

                return false;
            }
        }

        [HarmonyPatch(typeof(EnvMan), nameof(EnvMan.FixedUpdate))]
        public static class EnvMan_FixedUpdate_UpdateWarmStatus
        {
            private static void Prefix(ref bool __state)
            {
                __state = SeasonState.IsCold();
            }
            private static void Postfix(bool __state)
            {
                if (__state != SeasonState.IsCold())
                    seasonState.CheckOverheatStatus(Player.m_localPlayer);
            }
        }

        [HarmonyPatch(typeof(EnvMan), nameof(EnvMan.SetEnv))]
        public static class EnvMan_SetEnv_LuminancePatch
        {
            public class LightState
            {
                public Color m_ambColorNight;
                public Color m_fogColorNight;
                public Color m_fogColorSunNight;
                public Color m_sunColorNight;

                public Color m_ambColorDay;
                public Color m_fogColorMorning;
                public Color m_fogColorDay;
                public Color m_fogColorEvening;
                public Color m_fogColorSunMorning;
                public Color m_fogColorSunDay;
                public Color m_fogColorSunEvening;
                public Color m_sunColorMorning;
                public Color m_sunColorDay;
                public Color m_sunColorEvening;
                public Color m_ambientOcclusionColor;

                public float m_lightIntensityDay;
                public float m_lightIntensityNight;

                public float m_fogDensityNight;
                public float m_fogDensityMorning;
                public float m_fogDensityDay;
                public float m_fogDensityEvening;
            }

            private static Color ChangeColorLuminance(Color color, float luminanceMultiplier)
            {
                HSLColor newColor = new HSLColor(color);
                newColor.l *= luminanceMultiplier;
                return newColor.ToRGBA();
            }

            private static void SaveLightState(EnvSetup env, LightState state)
            {
                state.m_ambColorNight = env.m_ambColorNight;
                state.m_sunColorNight = env.m_sunColorNight;
                state.m_fogColorNight = env.m_fogColorNight;
                state.m_fogColorSunNight = env.m_fogColorSunNight;

                state.m_ambColorDay = env.m_ambColorDay;
                state.m_sunColorDay = env.m_sunColorDay;
                state.m_fogColorDay = env.m_fogColorDay;
                state.m_fogColorSunDay = env.m_fogColorSunDay;

                state.m_sunColorMorning = env.m_sunColorMorning;
                state.m_fogColorMorning = env.m_fogColorMorning;
                state.m_fogColorSunMorning = env.m_fogColorSunMorning;

                state.m_sunColorEvening = env.m_sunColorEvening;
                state.m_fogColorEvening = env.m_fogColorEvening;
                state.m_fogColorSunEvening = env.m_fogColorSunEvening;

                state.m_ambientOcclusionColor = env.m_ambientOcclusionColor;

                state.m_lightIntensityDay = env.m_lightIntensityDay;
                state.m_lightIntensityNight = env.m_lightIntensityNight;

                state.m_fogDensityNight = env.m_fogDensityNight;
                state.m_fogDensityMorning = env.m_fogDensityMorning;
                state.m_fogDensityDay = env.m_fogDensityDay;
                state.m_fogDensityEvening = env.m_fogDensityEvening;
            }

            private static void ChangeEnvColor(EnvSetup env, SeasonLightings.SeasonLightingSettings lightingSettings, bool indoors = false)
            {
                env.m_ambColorNight = ChangeColorLuminance(env.m_ambColorNight, indoors ? lightingSettings.indoors.luminanceMultiplier : lightingSettings.night.luminanceMultiplier);
                env.m_fogColorNight = ChangeColorLuminance(env.m_fogColorNight, indoors ? lightingSettings.indoors.luminanceMultiplier : lightingSettings.night.luminanceMultiplier);
                env.m_fogColorSunNight = ChangeColorLuminance(env.m_fogColorSunNight, indoors ? lightingSettings.indoors.luminanceMultiplier : lightingSettings.night.luminanceMultiplier);
                env.m_sunColorNight = ChangeColorLuminance(env.m_sunColorNight, indoors ? lightingSettings.indoors.luminanceMultiplier : lightingSettings.night.luminanceMultiplier);

                env.m_fogColorMorning = ChangeColorLuminance(env.m_fogColorMorning, indoors ? lightingSettings.indoors.luminanceMultiplier : lightingSettings.morning.luminanceMultiplier);
                env.m_fogColorSunMorning = ChangeColorLuminance(env.m_fogColorSunMorning, indoors ? lightingSettings.indoors.luminanceMultiplier : lightingSettings.morning.luminanceMultiplier);
                env.m_sunColorMorning = ChangeColorLuminance(env.m_sunColorMorning, indoors ? lightingSettings.indoors.luminanceMultiplier : lightingSettings.morning.luminanceMultiplier);

                env.m_ambColorDay = ChangeColorLuminance(env.m_ambColorDay, indoors ? lightingSettings.indoors.luminanceMultiplier : lightingSettings.day.luminanceMultiplier);
                env.m_fogColorDay = ChangeColorLuminance(env.m_fogColorDay, indoors ? lightingSettings.indoors.luminanceMultiplier : lightingSettings.day.luminanceMultiplier);
                env.m_fogColorSunDay = ChangeColorLuminance(env.m_fogColorSunDay, indoors ? lightingSettings.indoors.luminanceMultiplier : lightingSettings.day.luminanceMultiplier);
                env.m_sunColorDay = ChangeColorLuminance(env.m_sunColorDay, indoors ? lightingSettings.indoors.luminanceMultiplier : lightingSettings.day.luminanceMultiplier);

                env.m_fogColorEvening = ChangeColorLuminance(env.m_fogColorEvening, indoors ? lightingSettings.indoors.luminanceMultiplier : lightingSettings.evening.luminanceMultiplier);
                env.m_fogColorSunEvening = ChangeColorLuminance(env.m_fogColorSunEvening, indoors ? lightingSettings.indoors.luminanceMultiplier : lightingSettings.evening.luminanceMultiplier);
                env.m_sunColorEvening = ChangeColorLuminance(env.m_sunColorEvening, indoors ? lightingSettings.indoors.luminanceMultiplier : lightingSettings.evening.luminanceMultiplier);

                env.m_fogDensityNight *= indoors ? lightingSettings.indoors.fogDensityMultiplier : lightingSettings.night.fogDensityMultiplier;
                env.m_fogDensityMorning *= indoors ? lightingSettings.indoors.fogDensityMultiplier : lightingSettings.morning.fogDensityMultiplier;
                env.m_fogDensityDay *= indoors ? lightingSettings.indoors.fogDensityMultiplier : lightingSettings.day.fogDensityMultiplier;
                env.m_fogDensityEvening *= indoors ? lightingSettings.indoors.fogDensityMultiplier : lightingSettings.evening.fogDensityMultiplier;

                env.m_lightIntensityDay *= lightingSettings.lightIntensityDayMultiplier;
                env.m_lightIntensityNight *= lightingSettings.lightIntensityNightMultiplier;
            }

            private static void ChangeLightState(EnvSetup env)
            {

                Season season = seasonState.GetCurrentSeason();
                bool indoors = Player.m_localPlayer != null && Player.m_localPlayer.InInterior();
                SeasonLightings.SeasonLightingSettings lightingSettings = SeasonState.seasonLightings.GetSeasonLighting(season);

                ChangeEnvColor(env, lightingSettings, indoors);
                if (season == Season.Winter && !indoors)
                    env.m_ambientOcclusionColor = winterAmbientOcclusionColor.Value;
            }

            private static void ResetLightState(EnvSetup env, LightState state)
            {
                env.m_ambColorNight = state.m_ambColorNight;
                env.m_sunColorNight = state.m_sunColorNight;
                env.m_fogColorNight = state.m_fogColorNight;
                env.m_fogColorSunNight = state.m_fogColorSunNight;

                env.m_ambColorDay = state.m_ambColorDay;
                env.m_sunColorDay = state.m_sunColorDay;
                env.m_fogColorDay = state.m_fogColorDay;
                env.m_fogColorSunDay = state.m_fogColorSunDay;

                env.m_sunColorMorning = state.m_sunColorMorning;
                env.m_fogColorMorning = state.m_fogColorMorning;
                env.m_fogColorSunMorning = state.m_fogColorSunMorning;

                env.m_sunColorEvening = state.m_sunColorEvening;
                env.m_fogColorEvening = state.m_fogColorEvening;
                env.m_fogColorSunEvening = state.m_fogColorSunEvening;

                env.m_fogDensityNight = state.m_fogDensityNight;
                env.m_fogDensityMorning = state.m_fogDensityMorning;
                env.m_fogDensityDay = state.m_fogDensityDay;
                env.m_fogDensityEvening = state.m_fogDensityEvening;

                env.m_ambientOcclusionColor = state.m_ambientOcclusionColor;

                env.m_lightIntensityDay = state.m_lightIntensityDay;
                env.m_lightIntensityNight = state.m_lightIntensityNight;
            }

            [HarmonyPriority(Priority.Last)]
            [HarmonyBefore(new string[1] { "shudnal.GammaOfNightLights" })]
            public static void Prefix(EnvSetup env, out LightState __state)
            {
                __state = null;
                if (env == null || !controlLightings.Value || !UseTextureControllers())
                    return;

                __state = new LightState();
                SaveLightState(env, __state);
                ChangeLightState(env);
            }

            [HarmonyPriority(Priority.First)]
            [HarmonyAfter(new string[1] { "shudnal.GammaOfNightLights" })]
            public static void Postfix(EnvSetup env, ref LightState __state)
            {
                if (__state == null)
                    return;

                ResetLightState(env, __state);
                __state = null;
            }

            public static void Finalizer(EnvSetup env, LightState __state)
            {
                if (__state != null)
                    ResetLightState(env, __state);
            }
        }

        [HarmonyPatch(typeof(EnvMan), nameof(EnvMan.CalculateFreezing))]
        public static class EnvMan_CalculateFreezing_SwimmingInWinterIsFreezing
        {
            private static void Postfix(ref bool __result)
            {
                if (!freezingSwimmingInWinter.Value)
                    return;

                Player player = Player.m_localPlayer;
                if (player == null)
                    return;

                __result = __result || player.IsSwimming() && seasonState.GetCurrentSeason() == Season.Winter && SeasonState.IsCold();
            }
        }

        [HarmonyPatch(typeof(EnvMan), nameof(EnvMan.OnMorning))]
        public static class EnvMan_OnMorning_SeasonChangeAnnouncement
        {
            private static void ShowMessage(string message, bool seasonalAnnouncement)
            {
                if (seasonalAnnouncement)
                    MessageHud.instance.m_msgQeue.Clear();
                MessageHud.instance.ShowMessage(MessageHud.MessageType.Center, message, log: seasonalAnnouncement);
            }

            [HarmonyPriority(Priority.First)]
            private static void Prefix(ref int __state)
            {
                MessageHud hud = MessageHud.instance;
                __state = hud ? hud._crossFadeTextBuffer.Count : 0;
            }

            [HarmonyPriority(Priority.Last)]
            private static void Postfix(int __state)
            {
                if (!overrideNewDayMessagesOnSeasonStartEnd.Value && !showFuzzySeasonPeriodOnMorning.Value)
                    return;

                MessageHud hud = MessageHud.instance;
                if (Player.m_localPlayer == null || !hud)
                    return;

                // Seasonal first/last-day announcements have absolute priority.
                // Never append a Fuzzy line to either of them.
                if (overrideNewDayMessagesOnSeasonStartEnd.Value)
                {
                    if (seasonState.GetCurrentDay() == 1)
                    {
                        ShowMessage(GetSeasonTooltip(seasonState.GetCurrentSeason()), seasonalAnnouncement: true);
                        return;
                    }
                    if (seasonState.GetCurrentDay() == seasonState.GetDaysInSeason())
                    {
                        ShowMessage(GetSeasonIsComing(seasonState.GetNextSeason()), seasonalAnnouncement: true);
                        return;
                    }
                }

                if (!showFuzzySeasonPeriodOnMorning.Value || !SeasonState.IsActive)
                    return;

                string fuzzy = SeasonFuzzyTimer.GetMorningText(showFuzzyOnlyWhenPeriodChanges.Value);
                if (string.IsNullOrEmpty(fuzzy))
                    return;

                // A center message creates two fade entries. Compare against the count
                // before OnMorning, not the possibly stale text from a previous message.
                bool morningMessageShown = hud._crossFadeTextBuffer.Count > __state &&
                    hud.m_messageCenterText && !string.IsNullOrWhiteSpace(hud.m_messageCenterText.text);
                if (morningMessageShown && !showFuzzyAsSecondMorningLine.Value)
                    return;

                string fuzzyLine = $"{GetSeasonName(seasonState.GetCurrentSeason())}: {fuzzy}";
                if (morningMessageShown && hud.m_messageCenterText != null)
                    fuzzyLine = $"{hud.m_messageCenterText.text}\n{fuzzyLine}";
                ShowMessage(fuzzyLine, seasonalAnnouncement: false);
            }
        }

        [HarmonyPatch(typeof(EnvMan), nameof(EnvMan.GetWindForce))]
        public static class EnvMan_GetWindForce_WindIntensityMultiplier
        {
            private static void Postfix(ref Vector3 __result)
            {
                if (controlWindIntensity.Value)
                    __result *= seasonState.GetWindIntensityMultiplier();
            }
        }

        [HarmonyPatch(typeof(EnvMan), nameof(EnvMan.GetWindIntensity))]
        public static class EnvMan_GetWindIntensity_WindIntensityMultiplier
        {
            private static void Postfix(ref float __result)
            {
                if (controlWindIntensity.Value)
                    __result *= seasonState.GetWindIntensityMultiplier();
            }
        }
    }
}
