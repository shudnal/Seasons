using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using static Seasons.Seasons;

namespace Seasons
{
    internal static class SeasonCalendar
    {
        private const string SaveKey = "shudnal.seasons.calendar.v1 ";

        // Each interval repeats the preceding calendar day. The last interval
        // already includes the total offset for all subsequent world days.
        private static readonly List<(int first, int last, int day)> delays = new();
        private static string history = "";
        private static bool loading;

        internal static int CalendarDay(int worldDay)
        {
            for (int i = delays.Count - 1; i >= 0; --i)
            {
                var delay = delays[i];
                if (worldDay >= delay.first)
                    return delay.day + Math.Max(0, worldDay - delay.last);
            }
            return worldDay;
        }

        // Return the first occurrence of a calendar day, including when that
        // day is the only day of a season and has been repeated.
        internal static int FirstWorldDay(int calendarDay)
        {
            for (int i = delays.Count - 1; i >= 0; --i)
            {
                var delay = delays[i];
                if (calendarDay > delay.day)
                    return calendarDay + (delay.last - delay.day);
            }
            return calendarDay;
        }

        internal static void Extend(int worldDay)
        {
            // Replaying a recorded morning after skiptime must not count it twice.
            int index = delays.Count - 1;
            if (index >= 0 && worldDay <= delays[index].last)
                return;

            if (index >= 0 && delays[index].last == worldDay - 1)
                delays[index] = (delays[index].first, worldDay, delays[index].day);
            else
                delays.Add((worldDay, worldDay, CalendarDay(worldDay - 1)));

            history = string.Join(",", delays.Select(d => $"{d.first}+{d.last - d.first + 1}"));
            calendarDelays.AssignLocalValueIfChanged(history);
            OnCalendarChanged();
        }

        private static void Read(string data)
        {
            delays.Clear();
            history = "";
            if (string.IsNullOrEmpty(data))
                return;

            int previousEnd = 0;
            int offset = 0;
            foreach (string entry in data.Split(','))
            {
                string[] parts = entry.Split('+');
                if (parts.Length != 2 ||
                    !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int first) ||
                    !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int count) ||
                    first <= previousEnd + 1 || count <= 0 || count > int.MaxValue - first)
                {
                    LogWarning("Ignoring invalid season calendar data.");
                    delays.Clear();
                    return;
                }

                previousEnd = first + count - 1;
                delays.Add((first, previousEnd, first - offset - 1));
                offset += count;
            }
            history = data;
        }

        internal static void OnSync()
        {
            if (configSync.IsSourceOfTruth)
                return;

            Read(calendarDelays.Value);
            OnCalendarChanged();
        }

        private static void OnCalendarChanged()
        {
            SeasonFuzzyTimer.Invalidate();
            if (SeasonState.WorldInitialized && SeasonalSnow.WinterReady)
                SeasonalSnow.RefreshWeatherTimeline();
        }

        internal static void Reset()
        {
            delays.Clear();
            history = "";
            calendarDelays.AssignLocalValueIfChanged("");
        }

        [HarmonyPatch(typeof(ZoneSystem), nameof(ZoneSystem.PrepareSave))]
        private static class ZoneSystem_PrepareSave_Calendar
        {
            private static void Postfix(ZoneSystem __instance)
            {
                // Only the save snapshot gets the key. It is never broadcast or
                // registered in the player's known world keys by Seasons.
                if (history.Length != 0 && ZNet.instance.IsServer())
                    __instance.m_tempGlobalKeysSaveClone.Add(SaveKey + history);
            }
        }

        [HarmonyPatch(typeof(ZoneSystem), nameof(ZoneSystem.Load))]
        private static class ZoneSystem_Load_Calendar
        {
            private static void Prefix()
            {
                loading = true;
                delays.Clear();
                history = "";
            }

            private static void Postfix() => calendarDelays.AssignLocalValueIfChanged(history);

            private static void Finalizer() => loading = false;
        }

        [HarmonyPatch(typeof(ZoneSystem), nameof(ZoneSystem.GlobalKeyAdd))]
        private static class ZoneSystem_GlobalKeyAdd_Calendar
        {
            private static bool Prefix(string keyStr)
            {
                if (!keyStr.StartsWith(SaveKey, StringComparison.OrdinalIgnoreCase))
                    return true;

                // A global key RPC must never be able to set the calendar.
                if (loading)
                    Read(keyStr.Substring(SaveKey.Length));
                return false;
            }
        }
    }
}
