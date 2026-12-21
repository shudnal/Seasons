using HarmonyLib;
using System;
using System.Collections.Generic;
using UnityEngine;
using Stopwatch = System.Diagnostics.Stopwatch;
using static Seasons.Seasons;
using static Seasons.ZoneSystemVariantController;

namespace Seasons
{
    /// <summary>Budgeted local placement and one-pass server-only seasonal removal.</summary>
    internal static class SeasonalIceFloes
    {
        // Placement is budgeted; explicit seasonal cleanup is deliberately not sliced.
        private const int RequestBudget = 8;
        private const int ObjectBudget = 64;
        private const int CandidateBudget = 4;
        private const int InstanceBudget = 1;
        private const double ServiceMilliseconds = 1.5;
        private const float PendingRetrySeconds = 0.5f;
        internal const string ShoreIceName = "IceShore_1";
        private static readonly int shoreIcePrefab = ShoreIceName.GetStableHashCode();
        private static ZoneSystem.ZoneVegetation shoreVegetation;
        private static float shoreMaxCornerDepth;
        private static float calmWaterDepth;
        private const Heightmap.Biome InlandExcludedBiomes = Heightmap.Biome.DeepNorth | Heightmap.Biome.AshLands;

        // Read native sector lists in place. No full-sector snapshot is hidden in a work item.
        private sealed class SectorCursor
        {
            private List<ZDO> source;
            private int stage;
            private int index;
            private bool started;

            internal void Reset()
            {
                source = null;
                stage = index = 0;
                started = false;
            }

            internal bool Next(Vector2s zone, out ZDO zdo)
            {
                ZoneSystem.SectorIndex sector = ZoneSystem.SectorToIndex(zone);
                while (stage < 2)
                {
                    List<ZDO> current;
                    if (stage == 0)
                        current = ZDOMan.instance.m_objectsBySector[sector.Sector];
                    else
                        ZDOMan.instance.m_portalObjects.TryGetValue(sector, out current);
                    if (!started || !ReferenceEquals(current, source))
                    {
                        source = current;
                        index = current == null ? -1 : current.Count - 1;
                        started = true;
                    }
                    if (source != null)
                        index = Math.Min(index, source.Count - 1);
                    if (index >= 0)
                    {
                        // Native mutations append or List.Remove. Backward traversal tolerates
                        // removals; AddToSector invalidates pending inspections on append.
                        // This is not a cross-peer placement transaction.
                        zdo = source[index--];
                        return true;
                    }
                    stage++;
                    started = false;
                    source = null;
                }
                zdo = null;
                return false;
            }
        }

        private sealed class ZoneWork
        {
            internal Vector2s Zone;
            internal ZDOID Control;
            internal Heightmap Terrain;
            internal readonly SectorCursor Cursor = new SectorCursor();
            internal readonly HashSet<ZDOID> Created = new HashSet<ZDOID>();
            internal bool Inspected, StaticMissing, Ghost, RandomReady, Classified, Shore;
            internal int Remaining;
            internal float ShoreDepth;
            internal int CompletionKey => Shore ? SeasonsVars.s_shoreIceSpawned : SeasonsVars.s_iceFloesSpawned;
            internal float NextAttempt;
            internal UnityEngine.Random.State RandomState;
        }

        private enum CandidateResult { Skipped, Placed, Deferred }

        // Shared by every placement job for this winter session. Completing or unloading
        // one zone must not erase the occupied circles seen by its neighbours.
        private static readonly Dictionary<Vector2s, List<ZoneSystem.ClearArea>> placementExclusions =
            new Dictionary<Vector2s, List<ZoneSystem.ClearArea>>();
        private static int placementExclusionCount;
        private static readonly Dictionary<Vector2s, List<ZoneSystem.ClearArea>> shorePlacementExclusions =
            new Dictionary<Vector2s, List<ZoneSystem.ClearArea>>();
        private static int shorePlacementExclusionCount;
        private static readonly Queue<Vector2s> requests = new Queue<Vector2s>();
        private static readonly HashSet<Vector2s> requestSet = new HashSet<Vector2s>();
        private static readonly Dictionary<Vector2s, ZoneWork> work = new Dictionary<Vector2s, ZoneWork>();
        private static readonly Dictionary<Vector2s, ZDOID> controllers = new Dictionary<Vector2s, ZDOID>();
        private static readonly Dictionary<Vector2s, List<ZoneSystem.ClearArea>> initialExclusions = new Dictionary<Vector2s, List<ZoneSystem.ClearArea>>();
        private static readonly HashSet<Vector2s> settled = new HashSet<Vector2s>();
        private static readonly Dictionary<Vector2s, float> shoreDepthDeferred = new Dictionary<Vector2s, float>();
        // Temporary selection buffers, emptied in the same call. Never a multi-frame queue.
        private static readonly List<ZDOID> cleanupFloes = new List<ZDOID>();
        private static readonly List<ZDOID> cleanupMarkers = new List<ZDOID>();
        private static bool cleanupRequested, cleanupRunning, policyKnown;
        private static int cleanupPasses, lastRemovedFloes, lastResetMarkers;
        private static IEnumerator<Vector2s> loadedZones;
        private static ZoneSystem world;
        private static SeasonalIceFloePlacementDriver driver;
        private static int zonePrefab;
        private static bool wanted, oceanWanted, shoreWanted, prefabChecked;
        private static SeasonalIceFloeCleanupOnce cleanupOnce;
        // AddToSector runs before a new ZDO's prefab is initialized. Delay only this
        // candidate's matching-zone notifications until its exact ZDO is known.
        private static ZoneWork creatingFloe;
        private static ZDO creationSectorZdo;
        private static bool creationHasOtherAdds;

        internal static void InitializePrefab(ZoneSystem instance)
        {
            if (!instance || instance.m_vegetation.Count == 0)
                return;
            prefabChecked = true;
            shoreVegetation = instance.m_vegetation.Find(veg => veg.m_enable && veg.m_prefab &&
                veg.m_prefab.name == ShoreIceName && Mathf.Approximately(veg.m_groundOffset, -0.9f));
            if (shoreVegetation == null || !shoreVegetation.m_prefab.GetComponent<ZNetView>())
            {
                shoreVegetation = null;
                LogWarning("Unable to initialize inland shore ice: enabled networked IceShore_1 vegetation with a -0.9 meter offset was not found.");
            }

            s_iceFloe = instance.m_vegetation.Find(veg => veg.m_prefab?.name == _iceFloeName)?.Clone();
            if (s_iceFloe?.m_prefab == null)
            {
                LogWarning("Unable to initialize seasonal ice floes: the ice1 vegetation prefab was not found.");
                return;
            }
            if (!s_iceFloe.m_prefab.GetComponent<ZNetView>() || !s_iceFloe.m_prefab.GetComponent<Rigidbody>())
            {
                s_iceFloe = null;
                LogWarning("Unable to initialize seasonal ice floes: ice1 has no network view or rigidbody.");
                return;
            }
            s_iceFloe.m_biome = Heightmap.Biome.Ocean;
        }

        internal static void Reset()
        {
            SetCalmWaterDepth(0f);
            SeasonalIceFloeWaves.Reset();
            SeasonalIceFloeWater.ResetWorld();
            if (driver)
                driver.enabled = false;
            driver = null;
            loadedZones?.Dispose();
            loadedZones = null;
            requests.Clear();
            requestSet.Clear();
            work.Clear();
            controllers.Clear();
            initialExclusions.Clear();
            placementExclusions.Clear();
            placementExclusionCount = 0;
            shorePlacementExclusions.Clear();
            shorePlacementExclusionCount = 0;
            settled.Clear();
            shoreDepthDeferred.Clear();
            shoreMaxCornerDepth = 0f;
            cleanupFloes.Clear();
            cleanupMarkers.Clear();
            cleanupRequested = cleanupRunning = policyKnown = false;
            cleanupPasses = lastRemovedFloes = lastResetMarkers = 0;
            world = null;
            zonePrefab = 0;
            wanted = oceanWanted = shoreWanted = prefabChecked = false;
            shoreVegetation = null;
            if (cleanupOnce)
                cleanupOnce.enabled = false;
            cleanupOnce = null;
            creatingFloe = null;
            creationSectorZdo = null;
            creationHasOtherAdds = false;
            s_iceFloe = null;
        }

        private static bool PeerReady()
        {
            if (!ZoneSystem.instance || !ZNet.instance || !ZNetScene.instance || ZDOMan.instance == null ||
                ZNet.GetConnectionStatus() != ZNet.ConnectionStatus.Connected)
                return false;
            if (world != ZoneSystem.instance)
            {
                Reset();
                world = ZoneSystem.instance;
                zonePrefab = Utils.GetPrefabName(world.m_zoneCtrlPrefab).GetStableHashCode();
                UpdateShoreWaves();
            }
            return true;
        }

        private static bool OceanPlacementSeason() => SeasonState.IsActive && IsTimeForIceFloes();

        private static bool ShorePlacementSeason()
        {
            if (!SeasonState.IsActive || !enableInlandShoreIce.Value || seasonState.GetSeasonalWaterSurfaceFreezeStatus() == 1f ||
                seasonState.GetCurrentSeason() != Season.Winter)
                return false;
            int day = seasonState.GetCurrentDay();
            Vector2 range = inlandShoreIceInWinterDays.Value;
            return (int)range.x <= day && day <= (int)range.y;
        }

        // The whole winter uses the deepest shore ice setting, even outside the placement days.
        internal static void UpdateShoreWaves(bool refreshMaterials = true) =>
            SetCalmWaterDepth(SeasonState.WorldInitialized && SeasonState.IsActive &&
                enableInlandShoreIce.Value && seasonState.GetCurrentSeason() == Season.Winter
                ? SeasonalShoreIceSettings.WinterWaveDepth : 0f, refreshMaterials);

        private static void SetCalmWaterDepth(float depth, bool refreshMaterials = true)
        {
            if (calmWaterDepth == depth)
                return;

            calmWaterDepth = depth;
            bool render = refreshMaterials && UseTextureControllers();
            foreach (WaterVolume water in WaterVolume.Instances)
                RefreshWaterDepth(water, render);
        }

        private static void RefreshWaterDepth(WaterVolume water, bool refreshMaterial)
        {
            if (!water.didStart || !water.m_heightmap || water.m_forceDepth >= 0f)
                return;

            // DetectWaterDepth only sets the shortcut when all four corners match.
            water.m_oneDepth = -1f;
            water.DetectWaterDepth();
            if (refreshMaterial && water.m_waterSurface)
                water.SetupMaterial();
        }

        internal static void OnWaterActivationChanged(WaterVolume water)
        {
            // Start handles the initial load. A disabled volume misses seasonal updates.
            if (calmWaterDepth > 0f)
                RefreshWaterDepth(water, refreshMaterial: false);
        }

        [HarmonyPatch(typeof(WaterVolume), nameof(WaterVolume.DetectWaterDepth))]
        private static class WaterVolume_DetectWaterDepth_ShoreIce
        {
            private static void Postfix(WaterVolume __instance)
            {
                if (calmWaterDepth <= 0f || !__instance.isActiveAndEnabled || __instance.m_forceDepth >= 0f)
                    return;

                Heightmap terrain = __instance.m_heightmap;
                if (!terrain || terrain.HaveBiome(InlandExcludedBiomes))
                    return;

                // The normalized value saturates at 10 m. Compare the original meters so
                // even a 10 m setting leaves deeper water alone. Never change the heightmap.
                float[] meters = terrain.GetOceanDepth();
                float[] depth = __instance.m_normalizedDepth;
                bool changed = false;
                for (int i = 0; i < 4; i++)
                {
                    if (meters[i] <= 0f || meters[i] > calmWaterDepth)
                        continue;
                    if (!changed && IsPolarWater(terrain.m_bounds))
                        return;
                    depth[i] = 0f;
                    changed = true;
                }
                if (changed)
                    __instance.m_oneDepth = depth[0] == 0f && depth[1] == 0f && depth[2] == 0f && depth[3] == 0f ? 0f : -1f;
            }
        }

        // A polar sea tile can have Ocean at every corner. Leave boundary tiles intact.
        private static bool IsPolarWater(Bounds bounds)
        {
            Vector3 min = bounds.min, max = bounds.max;
            return IsPolarRegion(min.x, min.z) || IsPolarRegion(min.x, max.z) ||
                   IsPolarRegion(max.x, min.z) || IsPolarRegion(max.x, max.z);
        }

        private static bool IsPolarRegion(float x, float z) =>
            WorldGenerator.IsAshlands(x, z) || WorldGenerator.IsDeepnorth(x, z);

        private static bool PlacementSeason() => OceanPlacementSeason() || ShorePlacementSeason();
        internal static bool RuntimeWanted => world == ZoneSystem.instance && policyKnown && oceanWanted;

        private static bool HasCompleted(ZDO control) =>
            (oceanWanted && control.GetBool(SeasonsVars.s_iceFloesSpawned)) ||
            (shoreWanted && control.GetBool(SeasonsVars.s_shoreIceSpawned));

        private static bool WorkWanted(ZoneWork current) => current.Shore ? shoreWanted : oceanWanted;

        private static void WakeDriver()
        {
            if (!world || !wanted || (requests.Count == 0 && loadedZones == null))
                return;
            if (!driver)
                driver = world.gameObject.AddComponent<SeasonalIceFloePlacementDriver>();
            driver.enabled = true;
        }

        private static void SleepDriver()
        {
            if (driver && requests.Count == 0 && loadedZones == null)
                driver.enabled = false;
        }

        // Called only by season/config/world/zone notifications. No dormant Update poll.
        internal static void ReconcilePolicy()
        {
            if (!SeasonState.WorldInitialized || !PeerReady() || !CleanupPolicyReady)
                return;
            bool nextOcean = OceanPlacementSeason(), nextShore = ShorePlacementSeason();
            float nextDepth = SeasonState.IsActive ? SeasonalShoreIceSettings.GetMaxCornerDepth(seasonState.GetCurrentDay()) : 0f;
            bool depthIncreased = nextDepth > shoreMaxCornerDepth;
            shoreMaxCornerDepth = nextDepth;
            if (policyKnown && oceanWanted == nextOcean && shoreWanted == nextShore)
            {
                if (nextShore && depthIncreased)
                {
                    // Only reconsider zones rejected or paused by the depth limit.
                    // Completed ZDO markers and existing ice remain untouched.
                    List<Vector2s> ready = null;
                    foreach (KeyValuePair<Vector2s, float> entry in shoreDepthDeferred)
                        if (entry.Value <= nextDepth)
                            (ready ??= new List<Vector2s>()).Add(entry.Key);
                    if (ready != null)
                        foreach (Vector2s zone in ready)
                        {
                            shoreDepthDeferred.Remove(zone);
                            settled.Remove(zone);
                            Queue(zone);
                        }
                }
                if (wanted)
                    WakeDriver();
                return;
            }

            bool wasOcean = policyKnown && oceanWanted;
            if (!policyKnown || !nextOcean)
            {
                placementExclusions.Clear();
                placementExclusionCount = 0;
            }
            if (!policyKnown || !nextShore)
            {
                shorePlacementExclusions.Clear();
                shorePlacementExclusionCount = 0;
            }
            if (!nextOcean)
                SeasonalIceFloeWaves.Reset();

            policyKnown = true;
            oceanWanted = nextOcean;
            shoreWanted = nextShore;
            wanted = oceanWanted || shoreWanted;
            loadedZones?.Dispose();
            loadedZones = null;
            settled.Clear();
            shoreDepthDeferred.Clear();

            if (!wanted)
            {
                work.Clear();
                controllers.Clear();
                requests.Clear();
                requestSet.Clear();
                initialExclusions.Clear();
                if (driver)
                    driver.enabled = false;
            }
            else
            {
                // A change of the other ice period must not discard an active partial pass.
                List<Vector2s> inactive = new List<Vector2s>();
                foreach (KeyValuePair<Vector2s, ZoneWork> entry in work)
                {
                    if (entry.Value.Classified && !WorkWanted(entry.Value))
                        inactive.Add(entry.Key);
                }
                foreach (Vector2s zone in inactive)
                {
                    work.Remove(zone);
                    initialExclusions.Remove(zone);
                }
            }

            cleanupRequested = ZNet.instance.IsServer() && CleanupRequired;
            if (cleanupRequested)
                CleanupAll();
            if (!wanted)
                return;

            if (!ZNet.instance.IsDedicated())
            {
                loadedZones = world.m_zones.Keys.GetEnumerator();
                if (oceanWanted && !wasOcean)
                {
                    SeasonalIceFloeWaves.RefreshDistance();
                    SeasonalIceFloeWater.BeginBulkAdmission();
                    try
                    {
                        foreach (IceFloe floe in UnityEngine.Object.FindObjectsByType<IceFloe>(FindObjectsSortMode.InstanceID))
                            SeasonalIceFloeWaves.Track(floe);
                    }
                    finally { SeasonalIceFloeWater.EndBulkAdmission(); }
                }
            }
            WakeDriver();
        }

        private static bool PlacementReady()
        {
            if (!prefabChecked && world.m_vegetation.Count != 0)
                InitializePrefab(world);
            return !ZNet.instance.IsDedicated() && WorldGenerator.instance != null &&
                waterStateInitialized && s_waterEdge > 100f &&
                ((oceanWanted && s_iceFloe?.m_prefab != null) || (shoreWanted && shoreVegetation != null));
        }

        internal static bool CheckWaterVolume(WaterVolume water)
        {
            if (!water || !water.m_heightmap || !ZNet.instance || ZNet.instance.IsDedicated() ||
                !SeasonState.WorldInitialized || !PlacementSeason())
                return true;
            if (!PeerReady())
                return false;
            RequestZone(ZoneSystem.GetZone(water.transform.position));
            return true;
        }

        private static bool ValidInZone(ZDO zdo, Vector2s zone) => zdo != null && zdo.IsValid() &&
            ZDOMan.instance.GetZDO(zdo.m_uid) == zdo && ZoneSystem.GetZone(zdo.GetPosition()) == zone;

        private static ZDO CachedControl(Vector2s zone)
        {
            if (!controllers.TryGetValue(zone, out ZDOID id))
                return null;
            ZDO zdo = ZDOMan.instance.GetZDO(id);
            if (ValidInZone(zdo, zone) && zdo.GetPrefab() == zonePrefab)
                return zdo;
            controllers.Remove(zone);
            work.Remove(zone); // Reacquisition must rebuild the missing controller's static inputs.
            return null;
        }

        private static bool AllowedControl(ZDO zdo) => zdo != null && (!zdo.HasOwner() || zdo.IsOwner());

        private static void RequestZone(Vector2s zone)
        {
            ReconcilePolicy();
            if (!SeasonState.WorldInitialized)
                return;
            // Summer has no client placement; only the server deletes seasonal objects.
            if (!wanted || !PlacementSeason() || ZNet.instance.IsDedicated() || settled.Contains(zone) ||
                !world.m_zones.ContainsKey(zone))
                return;
            ZDO control = CachedControl(zone);
            if (control != null && HasCompleted(control))
            {
                StopZone(zone, settledLocally: false);
                return; // Check the persistent completion marker before creating or inspecting work.
            }
            if (control != null && !AllowedControl(control))
                return;
            if (work.TryGetValue(zone, out ZoneWork current))
            {
                current.NextAttempt = 0f;
                if (!requestSet.Contains(zone))
                    RestartInspection(current);
            }
            Queue(zone);
        }

        private static void Queue(Vector2s zone)
        {
            if (!wanted)
                return;
            if (requestSet.Add(zone))
                requests.Enqueue(zone);
            WakeDriver();
        }

        private static void ObserveControl(ZDO zdo)
        {
            if (!wanted || !SeasonState.WorldInitialized || !PeerReady() || ZNet.instance.IsDedicated() ||
                zdo == null || zdo.GetPrefab() != zonePrefab || !zdo.IsValid())
                return;
            Vector2s zone = ZoneSystem.GetZone(zdo.GetPosition());
            if (!world.m_zones.ContainsKey(zone))
                return;
            controllers[zone] = zdo.m_uid;
            RequestZone(zone);
        }

        private static bool CleanupPolicyReady => enableIceFloes != null && enableInlandShoreIce != null &&
            ((!enableIceFloes.Value && !enableInlandShoreIce.Value) || (SeasonState.IsActive && seasonState.GetCurrentDay() > 0));
        private static bool CleanupRequired => CleanupPolicyReady && (!OceanPlacementSeason() || !ShorePlacementSeason());

        private static bool IsOceanFloe(ZDO zdo) => zdo.GetPrefab() == s_iceFloePrefab && zdo.GetBool(SeasonsVars.s_iceFloeWatermark);
        private static bool IsShoreIce(ZDO zdo) => zdo.GetPrefab() == shoreIcePrefab && zdo.GetBool(SeasonsVars.s_shoreIceWatermark);
        private static bool ShouldRemoveIce(ZDO zdo, bool cleanOcean, bool cleanShore) =>
            (cleanOcean && IsOceanFloe(zdo)) || (cleanShore && IsShoreIce(zdo));

        // Reconcile on seasonal/config events. Repeat inactive cleanup on existing
        // notifications to catch objects received after an earlier server scan.
        internal static void RequestCleanup()
        {
            bool transition = !policyKnown || oceanWanted != OceanPlacementSeason() || shoreWanted != ShorePlacementSeason();
            ReconcilePolicy();
            if (!transition && SeasonState.WorldInitialized && PeerReady() && ZNet.instance.IsServer() &&
                CleanupRequired && !cleanupRunning)
            {
                cleanupRequested = true;
                CleanupAll();
            }
        }

        public static string GetCleanupStatus() =>
            $"server={(ZNet.instance && ZNet.instance.IsServer())} cleanupRequired={CleanupRequired} " +
            $"pending={cleanupRequested} running={cleanupRunning} passes={cleanupPasses} " +
            $"lastRemovedFloes={lastRemovedFloes} lastResetMarkers={lastResetMarkers}";

        // On-demand observation only; this does not schedule, reset or run placement.
        public static string GetPlacementStatus() =>
            $"connected={ZNet.GetConnectionStatus()} server={(ZNet.instance && ZNet.instance.IsServer())} " +
            $"dedicated={(ZNet.instance && ZNet.instance.IsDedicated())} enabled={enableIceFloes?.Value} " +
            $"season={seasonState?.GetCurrentSeason()} day={seasonState?.GetCurrentDay()} days={iceFloesInWinterDays?.Value} " +
            $"frozen={IsWaterSurfaceFrozen()} waterReady={waterStateInitialized} worldEdge={s_waterEdge} " +
            $"wanted={wanted} oceanWanted={oceanWanted} shoreWanted={shoreWanted} driver={(driver && driver.enabled)} " +
            $"prefabReady={(s_iceFloe?.m_prefab != null)} shorePrefabReady={shoreVegetation != null} " +
            $"shoreMaxCornerDepth={shoreMaxCornerDepth:F2} shoreDepthDeferred={shoreDepthDeferred.Count} " +
            $"amount={SeasonalIceFloeSettings.AmountPerZone} scale={SeasonalIceFloeSettings.Scale} " +
            $"queued={requests.Count} pending={work.Count} settled={settled.Count} " +
            $"discovering={(loadedZones != null)} exclusions={placementExclusionCount} exclusionCells={placementExclusions.Count} " +
            $"shoreExclusions={shorePlacementExclusionCount} shoreExclusionCells={shorePlacementExclusions.Count}";

        private static void CleanupAll()
        {
            if (cleanupRunning || !ZNet.instance.IsServer() || !CleanupRequired)
                return;
            cleanupRequested = false;
            cleanupRunning = true;
            bool cleanOcean = !OceanPlacementSeason(), cleanShore = !ShorePlacementSeason();
            cleanupFloes.Clear();
            cleanupMarkers.Clear();
            lastRemovedFloes = lastResetMarkers = 0;
            ZDOMan manager = ZDOMan.instance;
            try
            {
                // Enumerate once, select only our records. Native destruction removes dictionary
                // entries and can release pooled ZDOs, so do not destroy inside this enumeration.
                foreach (KeyValuePair<ZDOID, ZDO> entry in manager.m_objectsByID)
                {
                    ZDO zdo = entry.Value;
                    if (zdo == null || !zdo.IsValid())
                        continue;
                    int prefab = zdo.GetPrefab();
                    if (ShouldRemoveIce(zdo, cleanOcean, cleanShore))
                        cleanupFloes.Add(entry.Key);
                    else if (prefab == zonePrefab &&
                        ((cleanOcean && zdo.GetBool(SeasonsVars.s_iceFloesSpawned)) ||
                         (cleanShore && zdo.GetBool(SeasonsVars.s_shoreIceSpawned))))
                        cleanupMarkers.Add(entry.Key);
                }
                foreach (ZDOID id in cleanupMarkers)
                {
                    ZDO zdo = manager.GetZDO(id);
                    if (zdo == null || !zdo.IsValid() || zdo.GetPrefab() != zonePrefab)
                        continue;
                    if (cleanOcean && zdo.GetBool(SeasonsVars.s_iceFloesSpawned))
                    {
                        zdo.Set(SeasonsVars.s_iceFloesSpawned, 0, okForNotOwner: true);
                        lastResetMarkers++;
                    }
                    if (cleanShore && zdo.GetBool(SeasonsVars.s_shoreIceSpawned))
                    {
                        zdo.Set(SeasonsVars.s_shoreIceSpawned, 0, okForNotOwner: true);
                        lastResetMarkers++;
                    }
                }
                foreach (ZDOID id in cleanupFloes)
                {
                    ZDO zdo = manager.GetZDO(id);
                    if (zdo == null || !zdo.IsValid() || !ShouldRemoveIce(zdo, cleanOcean, cleanShore))
                        continue;
                    RemoveObject(zdo, force: true);
                    lastRemovedFloes++;
                }
                // Flush native destruction once for the whole batch. Do not manually remove
                // dictionary entries or bypass dead-ZDO tracking and network notifications.
                if (lastRemovedFloes != 0)
                    manager.SendDestroyed();
                cleanupPasses++;
            }
            finally
            {
                cleanupFloes.Clear();
                cleanupMarkers.Clear();
                cleanupRunning = false;
            }
        }

        private static bool BeforeDeadline(long deadline) => Stopwatch.GetTimestamp() < deadline;

        private static void DiscoverLoadedZones(long deadline)
        {
            if (loadedZones == null)
                return;
            for (int i = 0; i < RequestBudget && BeforeDeadline(deadline); i++)
            {
                try
                {
                    if (loadedZones.MoveNext())
                    {
                        RequestZone(loadedZones.Current);
                        continue;
                    }
                    loadedZones.Dispose();
                    loadedZones = null;
                    return;
                }
                catch (InvalidOperationException)
                {
                    // Normal zone loading can change the dictionary between frames. Restart
                    // this one-off winter-entry walk; coalesced/settled zones stay cheap.
                    loadedZones.Dispose();
                    loadedZones = world.m_zones.Keys.GetEnumerator();
                    return;
                }
            }
        }

        internal static void Update()
        {
            if (!PeerReady() || !CleanupPolicyReady)
                return;
            ReconcilePolicy();
            // Removing disabled floes does not depend on biome readiness, placement budgets,
            // a terrain-loading screen or simulation time advancing in the config menu.
            if (cleanupRequested)
                CleanupAll();
            if (!wanted || ZNet.instance.IsDedicated() || Game.IsPaused() || Time.timeScale <= 0f)
                return;
            long deadline = Stopwatch.GetTimestamp() + (long)(Stopwatch.Frequency * ServiceMilliseconds / 1000d);
            DiscoverLoadedZones(deadline);
            if (!PlacementReady())
            {
                if (driver)
                    driver.enabled = false;
                return;
            }

            int objects = ObjectBudget, candidates = CandidateBudget, instances = InstanceBudget;
            int attempts = Math.Min(RequestBudget, requests.Count);
            while (attempts-- > 0 && candidates > 0 && instances > 0 && BeforeDeadline(deadline))
            {
                Vector2s zone = requests.Dequeue();
                requestSet.Remove(zone);
                if (!world.m_zones.ContainsKey(zone))
                {
                    ForgetZone(zone);
                    continue;
                }
                if (settled.Contains(zone))
                    continue;
                ZDO control = CachedControl(zone);
                if (control != null && HasCompleted(control))
                {
                    StopZone(zone, settledLocally: false);
                    continue;
                }
                if (control != null && !AllowedControl(control))
                    continue; // No ownership request. SetOwnerInternal/load events can retry later.
                if (!work.TryGetValue(zone, out ZoneWork current) ||
                    (control != null && current.Control != ZDOID.None && current.Control != control.m_uid))
                {
                    current = new ZoneWork { Zone = zone };
                    work[zone] = current;
                }
                if (Time.time < current.NextAttempt)
                {
                    Queue(zone);
                    continue;
                }
                if (!ReadyGeometry(current))
                {
                    Defer(current);
                    continue;
                }
                // Calm water is identified by the native wave depth, not the Ocean biome.
                // Keep the two placement passes disjoint.
                if (!current.Classified)
                {
                    bool shoreCandidate = TryGetShoreDepth(current.Terrain, out current.ShoreDepth);
                    current.Shore = shoreCandidate && current.ShoreDepth <= shoreMaxCornerDepth;
                    current.Classified = true;
                    if (current.Shore)
                    {
                        if (!shoreWanted || shoreVegetation == null)
                        {
                            StopZone(zone);
                            continue;
                        }
                    }
                    else if (!oceanWanted || s_iceFloe?.m_prefab == null || !current.Terrain.HaveBiome(Heightmap.Biome.Ocean))
                    {
                        if (shoreWanted && shoreVegetation != null && shoreCandidate && current.ShoreDepth <= 10f)
                            shoreDepthDeferred[zone] = current.ShoreDepth;
                        StopZone(zone);
                        continue;
                    }
                }
                if (!WorkWanted(current) || (!current.Shore && s_iceFloe?.m_prefab == null))
                {
                    StopZone(zone);
                    continue;
                }
                if (current.Shore && current.ShoreDepth > shoreMaxCornerDepth)
                {
                    // A lower limit stops new placement without removing existing ice.
                    // Keep the partial pass so it can resume if the limit rises again.
                    shoreDepthDeferred[zone] = current.ShoreDepth;
                    settled.Add(zone);
                    continue;
                }
                if (control == null && !FindControl(current, ref objects, deadline, out control))
                    continue;
                if (control.GetBool(current.CompletionKey))
                {
                    StopZone(zone, settledLocally: false);
                    continue;
                }
                if (!AllowedControl(control))
                    continue;
                if (current.Control != control.m_uid)
                {
                    current.Control = control.m_uid;
                    RestartInspection(current);
                }
                try
                {
                    if (!current.Inspected && !InspectPlacement(current, ref objects, deadline))
                        continue;
                    // Marker, season, static loading and foreign ownership can change between slices.
                    if (!(current.Shore ? ShorePlacementSeason() : OceanPlacementSeason()) ||
                        !AllowedControl(control) || !ValidInZone(control, zone) ||
                        world.m_loadingObjectsInZones.ContainsKey(zone))
                    {
                        Defer(current, inspectAgain: true);
                        continue;
                    }
                    if (!current.RandomReady)
                        InitializeRandom(current);
                    if (current.Remaining <= 0)
                    {
                        // The integer overload updates DataRevision, ClientChanged and dirty-sector
                        // state for owner zero too. Normal replication sends it without SetOwner.
                        if (!control.GetBool(current.CompletionKey))
                            control.Set(current.CompletionKey, 1, okForNotOwner: true);
                        StopZone(zone, settledLocally: false);
                        continue;
                    }
                    candidates--;
                    CandidateResult result = PlaceCandidate(current);
                    if (result == CandidateResult.Deferred)
                    {
                        Defer(current, inspectAgain: true);
                        continue;
                    }
                    current.Remaining--;
                    if (result == CandidateResult.Placed)
                        instances--;
                    Queue(zone);
                }
                catch (Exception exception)
                {
                    // Any already created floe remains watermarked. Do not retry a failed partial
                    // spawn locally or publish a completed marker for it.
                    StopZone(zone);
                    LogWarning($"Seasonal ice floe placement stopped in {zone}: {exception}");
                }
            }
            SleepDriver();
        }

        private static bool FindControl(ZoneWork current, ref int budget, long deadline, out ZDO control)
        {
            control = null;
            while (budget > 0 && BeforeDeadline(deadline))
            {
                if (!current.Cursor.Next(current.Zone, out ZDO zdo))
                {
                    Defer(current, inspectAgain: true);
                    return false;
                }
                budget--;
                if (!ValidInZone(zdo, current.Zone) || zdo.GetPrefab() != zonePrefab)
                    continue;
                controllers[current.Zone] = zdo.m_uid;
                current.Cursor.Reset();
                control = zdo;
                return true;
            }
            Queue(current.Zone);
            return false;
        }

        private static bool ReadyGeometry(ZoneWork current)
        {
            if (!world.m_zones.TryGetValue(current.Zone, out ZoneSystem.ZoneData zone) || !zone.m_root)
                return false;
            if (!current.Terrain)
                current.Terrain = zone.m_root.GetComponentInChildren<Heightmap>();
            Heightmap terrain = current.Terrain;
            // m_loadingObjectsInZones is populated by deferred LocationProxy/DungeonGenerator
            // work. Only this zone matters; unrelated dynamic/adjacent objects are not a gate.
            return terrain && terrain.isActiveAndEnabled && !terrain.m_isDistantLod && terrain.m_buildData != null &&
                terrain.m_collider && terrain.m_collider.enabled && terrain.m_collider.sharedMesh &&
                ZoneSystem.GetZone(terrain.transform.position) == current.Zone && !world.m_loadingObjectsInZones.ContainsKey(current.Zone);
        }

        private static bool TryGetShoreDepth(Heightmap terrain, out float depth)
        {
            depth = 0f;
            if (terrain.m_bounds.min.y >= world.m_waterLevel || terrain.HaveBiome(InlandExcludedBiomes))
                return false;

            // WaterVolume normalizes these corner depths over ten meters before interpolation.
            // Limit the maximum wave factor throughout the zone, not its average.
            float[] depths = terrain.GetOceanDepth();
            depth = Mathf.Max(Mathf.Max(depths[0], depths[1]), Mathf.Max(depths[2], depths[3]));
            return true;
        }

        private static void RestartInspection(ZoneWork current)
        {
            current.Cursor.Reset();
            current.Inspected = current.StaticMissing = current.Ghost = false;
        }

        private static void InvalidatePendingSector(ZoneSystem.SectorIndex sector, ZDO zdo)
        {
            if (!world || work.Count == 0)
                return;
            // AddToSector runs before RPC deserialization and before a moved ZDO receives
            // its new m_position. The destination sector, not prefab/type/old position,
            // identifies pending work. Sector zero is the native out-of-range bucket.
            Vector2s zone = sector.Sector == 0 ? ZoneSystem.GetZone(zdo.GetPosition()) : ZoneSystem.IndexToSector(sector.Sector);
            if (!work.TryGetValue(zone, out ZoneWork current))
                return;
            if (ReferenceEquals(current, creatingFloe))
            {
                if (creationSectorZdo == null)
                    creationSectorZdo = zdo;
                else if (!ReferenceEquals(creationSectorZdo, zdo))
                    creationHasOtherAdds = true;
                return;
            }
            RestartInspection(current);
            current.NextAttempt = 0f;
            Queue(zone);
        }

        private static void FinishFloeCreation(ZoneWork current, ZDO created)
        {
            // Ignore only the exact floe just created. Unexpected reentrant additions
            // still invalidate the pass, including additions before its ZNetView.Awake.
            bool inspectAgain = creationHasOtherAdds ||
                (creationSectorZdo != null && !ReferenceEquals(creationSectorZdo, created));
            creatingFloe = null;
            creationSectorZdo = null;
            creationHasOtherAdds = false;
            if (inspectAgain && work.TryGetValue(current.Zone, out ZoneWork pending) && ReferenceEquals(pending, current))
            {
                RestartInspection(current);
                current.NextAttempt = 0f;
                Queue(current.Zone);
            }
        }

        private static void ForgetZone(Vector2s zone)
        {
            work.Remove(zone);
            controllers.Remove(zone);
            initialExclusions.Remove(zone);
            settled.Remove(zone);
            shoreDepthDeferred.Remove(zone);
            // Keep an existing queued key until its bounded dequeue. If normal loading
            // resumes first, that same key services fresh work without a duplicate entry.
        }

        private static void ForgetGeometry(Heightmap heightmap)
        {
            if (!world || heightmap.m_isDistantLod)
                return;
            Vector2s zone = ZoneSystem.GetZone(heightmap.transform.position);
            if (world.m_zones.TryGetValue(zone, out ZoneSystem.ZoneData loaded) && loaded.m_root &&
                !heightmap.transform.IsChildOf(loaded.m_root.transform))
                return; // A retired/ghost heightmap must not evict a newer normal root.
            ForgetZone(zone);
        }

        private static void Defer(ZoneWork current, bool inspectAgain = false)
        {
            if (inspectAgain)
                RestartInspection(current);
            current.NextAttempt = Time.time + PendingRetrySeconds;
            Queue(current.Zone);
        }

        private static void AddExclusion(ZoneSystem.ClearArea area, bool shore = false)
        {
            // Every area is indexed in its center cell, so duplicate location hints
            // can be checked locally without walking all previously visited zones.
            Dictionary<Vector2s, List<ZoneSystem.ClearArea>> index = shore ? shorePlacementExclusions : placementExclusions;
            Vector2s center = ZoneSystem.GetZone(area.m_center);
            if (index.TryGetValue(center, out List<ZoneSystem.ClearArea> existingAreas))
                foreach (ZoneSystem.ClearArea existing in existingAreas)
                    if (existing.m_center == area.m_center && existing.m_radius == area.m_radius)
                        return;

            Vector3 extent = new Vector3(area.m_radius, 0f, area.m_radius);
            Vector2s first = ZoneSystem.GetZone(area.m_center - extent);
            Vector2s last = ZoneSystem.GetZone(area.m_center + extent);
            // Index the full footprint, including large locations and boundary-crossing
            // floes. Entries survive zone unload, but remote cells are never queried.
            for (int x = first.x; x <= last.x; ++x)
                for (int y = first.y; y <= last.y; ++y)
                {
                    Vector2s cell = new Vector2s(x, y);
                    if (!index.TryGetValue(cell, out List<ZoneSystem.ClearArea> areas))
                        index.Add(cell, areas = new List<ZoneSystem.ClearArea>());
                    areas.Add(area);
                }
            if (shore)
                shorePlacementExclusionCount++;
            else
                placementExclusionCount++;
        }

        private static bool InsidePlacementClearArea(Vector3 point, bool shore = false) =>
            (shore ? shorePlacementExclusions : placementExclusions).TryGetValue(ZoneSystem.GetZone(point), out List<ZoneSystem.ClearArea> areas) &&
            world.InsideClearArea(areas, point);

        private static bool OverlapsPlacementExclusion(Vector3 point, float radius)
        {
            Vector3 extent = new Vector3(radius, 0f, radius);
            Vector2s first = ZoneSystem.GetZone(point - extent);
            Vector2s last = ZoneSystem.GetZone(point + extent);
            for (int x = first.x; x <= last.x; ++x)
                for (int y = first.y; y <= last.y; ++y)
                    if (placementExclusions.TryGetValue(new Vector2s(x, y), out List<ZoneSystem.ClearArea> areas))
                        foreach (ZoneSystem.ClearArea area in areas)
                            if (IsInside(area, point, radius))
                                return true;
            return false;
        }

        private static bool InspectPlacement(ZoneWork current, ref int budget, long deadline)
        {
            if (initialExclusions.TryGetValue(current.Zone, out List<ZoneSystem.ClearArea> exclusions))
            {
                foreach (ZoneSystem.ClearArea area in exclusions)
                    AddExclusion(area, current.Shore);
                initialExclusions.Remove(current.Zone);
            }
            if (world.m_locationInstances.TryGetValue(current.Zone, out ZoneSystem.LocationInstance location) &&
                location.m_placed && location.m_location != null && location.m_location.m_clearArea)
                AddExclusion(new ZoneSystem.ClearArea(location.m_position, location.m_location.m_exteriorRadius), current.Shore);
            while (budget > 0 && BeforeDeadline(deadline))
            {
                if (!current.Cursor.Next(current.Zone, out ZDO zdo))
                {
                    if (current.StaticMissing)
                        Defer(current, inspectAgain: true);
                    else
                        current.Inspected = true;
                    return current.Inspected;
                }
                budget--;
                if (!ValidInZone(zdo, current.Zone))
                    continue;
                if (current.Shore ? IsShoreIce(zdo) : IsOceanFloe(zdo))
                {
                    if (!current.Shore && zdo.IsOwner())
                        zdo.SetDistant(true);
                    if (!current.Created.Contains(zdo.m_uid))
                    {
                        // Existing and unknown partial passes suppress duplicates but are not
                        // falsely promoted to a completed persistent placement marker.
                        StopZone(current.Zone);
                        return false;
                    }
                    continue;
                }
                if (!ZNetScene.instance.IsPrefabZDOValid(zdo))
                    continue;
                ZNetView view = ZNetScene.instance.FindInstance(zdo);
                int locationHash = zdo.GetInt(ZDOVars.s_location);
                if (locationHash != 0)
                {
                    ZoneSystem.ZoneLocation settings = world.GetLocation(locationHash);
                    if (settings != null && settings.m_clearArea)
                        AddExclusion(new ZoneSystem.ClearArea(zdo.GetPosition(), settings.m_exteriorRadius), current.Shore);
                    LocationProxy proxy = view ? view.GetComponent<LocationProxy>() : null;
                    if (!proxy || proxy.m_locationNeedsSpawn || !proxy.m_instance)
                        current.StaticMissing = true;
                }
                if (!view)
                {
                    current.Ghost = true;
                    if (zdo.m_uid != current.Control && (zdo.Type == ZDO.ObjectType.Solid || zdo.Type == ZDO.ObjectType.Terrain))
                        current.StaticMissing = true;
                }
            }
            Queue(current.Zone);
            return false;
        }

        private static void StopZone(Vector2s zone, bool settledLocally = true)
        {
            work.Remove(zone);
            initialExclusions.Remove(zone);
            if (!settledLocally)
                shoreDepthDeferred.Remove(zone);
            // Completed placement is already cached in the ZDO marker. Do not cache
            // that result a second time: a server cleanup can later clear the marker.
            if (settledLocally)
                settled.Add(zone);
            else
                settled.Remove(zone);
        }

        private static void InitializeRandom(ZoneWork current)
        {
            UnityEngine.Random.State previous = UnityEngine.Random.state;
            try
            {
                UnityEngine.Random.InitState(WorldGenerator.instance.GetSeed() + current.Zone.x * 4271 +
                    current.Zone.y * 9187 + (current.Shore ? shoreIcePrefab : s_iceFloePrefab) +
                    (SeasonState.IsActive ? seasonState.GetCurrentCalendarDay() : 0));
                current.Remaining = current.Shore
                    ? UnityEngine.Random.Range((int)shoreVegetation.m_min, (int)shoreVegetation.m_max + 1)
                    : UnityEngine.Random.Range((int)SeasonalIceFloeSettings.AmountPerZone.x,
                        (int)SeasonalIceFloeSettings.AmountPerZone.y + 1);
                current.RandomState = UnityEngine.Random.state;
                current.RandomReady = true;
            }
            finally
            {
                UnityEngine.Random.state = previous;
            }
        }

        private static CandidateResult PlaceCandidate(ZoneWork current)
        {
            UnityEngine.Random.State previous = UnityEngine.Random.state;
            UnityEngine.Random.state = current.RandomState;
            CandidateResult result = CandidateResult.Deferred;
            try
            {
                result = PlaceCandidateWithRandom(current);
                return result;
            }
            finally
            {
                // Missing placement data retries this same candidate; every yield restores vanilla RNG.
                if (result != CandidateResult.Deferred)
                    current.RandomState = UnityEngine.Random.state;
                UnityEngine.Random.state = previous;
            }
        }

        // The geographic Deep North boundary includes water classified as Ocean.
        private static bool IsOutsideSeasonalIceArea(Vector3 point) =>
            IsBeyondWorldEdge(point, FrozenWaterEdgeOffset) ||
            IsPolarRegion(point.x, point.z);

        private static CandidateResult PlaceCandidateWithRandom(ZoneWork current)
        {
            if (ZNetView.m_ghostInit || creatingFloe != null)
                return CandidateResult.Deferred;
            if (current.Shore)
                return PlaceShoreCandidateWithRandom(current);
            Vector3 center = ZoneSystem.GetZonePos(current.Zone);
            float halfZone = world.m_zoneSize / 2f;
            Vector3 p = new Vector3(UnityEngine.Random.Range(center.x - halfZone, center.x + halfZone), 0f,
                UnityEngine.Random.Range(center.z - halfZone, center.z + halfZone));
            if (IsOutsideSeasonalIceArea(p) || InsidePlacementClearArea(p) ||
                (s_iceFloe.m_blockCheck && world.IsBlocked(p)))
                return CandidateResult.Skipped;
            world.GetGroundData(ref p, out _, out Heightmap.Biome biome, out Heightmap.BiomeArea biomeArea, out Heightmap hmap);
            if (!hmap || hmap.m_isDistantLod || hmap.m_buildData == null)
                return CandidateResult.Deferred;
            // Coastal zones can have a land center and eligible Ocean candidates.
            // Only the actual placement point determines biome eligibility.
            float altitude = p.y - world.m_waterLevel;
            if (altitude < s_iceFloe.m_minAltitude || altitude > s_iceFloe.m_maxAltitude ||
                (s_iceFloe.m_biome & biome) == 0 || (s_iceFloe.m_biomeArea & biomeArea) == 0)
                return CandidateResult.Skipped;
            float oceanDepth = hmap.GetOceanDepth(p);
            if (s_iceFloe.m_minOceanDepth != s_iceFloe.m_maxOceanDepth &&
                (oceanDepth < s_iceFloe.m_minOceanDepth || oceanDepth > s_iceFloe.m_maxOceanDepth))
                return CandidateResult.Skipped;
            // Ocean biome, terrain depth and altitude were checked above. Placement
            // uses the world's sea level, not the presence of a rendered WaterVolume.
            // The latter may be absent for loaded distant zones (including freefly).

            float depthFactor = GetOceanDepthFactor(oceanDepth);
            Vector2 scaleRange = SeasonalIceFloeSettings.Scale;
            float scaleX = UnityEngine.Random.Range(scaleRange.x, scaleRange.y) * depthFactor;
            float scaleY = PowSquash(UnityEngine.Random.Range(scaleRange.x, scaleRange.y), 0.6f);
            float scaleZ = UnityEngine.Random.Range(scaleRange.x, scaleRange.y) * depthFactor;
            float halfX = s_floeSize.x * scaleX / 2;
            float halfZ = s_floeSize.y * scaleZ / 2;
            float radius = Mathf.Sqrt(halfX * halfX + halfZ * halfZ) + 0.2f;
            if (OverlapsPlacementExclusion(p, radius))
                return CandidateResult.Skipped;
            if (s_iceFloe.m_snapToWater)
                p.y = world.m_waterLevel - _winterWaterSurfaceOffset;

            // Full/Ghost describes this floe's network initialization, never terrain generation.
            // Missing unrelated dynamic instances selects Ghost instead of blocking local geometry.
            GameObject instance = null;
            ZDO created = null;
            bool ghost = current.Ghost;
            bool ghostStarted = false;
            creatingFloe = current;
            creationSectorZdo = null;
            creationHasOtherAdds = false;
            try
            {
                if (ghost)
                {
                    ZNetView.StartGhostInit();
                    ghostStarted = true;
                }
                instance = UnityEngine.Object.Instantiate(s_iceFloe.m_prefab, p,
                    Quaternion.Euler(0, UnityEngine.Random.Range(0, 360), 0));
                ZNetView view = instance.GetComponent<ZNetView>();
                ZDO zdo = view.GetZDO();
                created = zdo;
                zdo.Set(SeasonsVars.s_iceFloeWatermark, true);
                current.Created.Add(zdo.m_uid);
                view.m_distant = true;
                view.m_syncInitialScale = true;
                zdo.SetDistant(true);
                view.SetLocalScale(new Vector3(scaleX, scaleY, scaleZ));
                float health = iceFloesHealth.Value * scaleX * scaleY * scaleZ;
                zdo.Set(SeasonsVars.s_iceFloeMass, view.m_body.mass * PowSquash(Mathf.Sqrt(Mathf.Abs(scaleX * scaleY * scaleZ)), 0.6f));
                zdo.Set(ZDOVars.s_health, health + Game.m_worldLevel * health * Game.instance.m_worldLevelMineHPMultiplier);
                if (!instance.TryGetComponent<IceFloe>(out _))
                    instance.AddComponent<IceFloe>();
                AddExclusion(new ZoneSystem.ClearArea(p, GetFloeSize(instance) + 0.5f));
                return CandidateResult.Placed;
            }
            finally
            {
                try
                {
                    if (ghostStarted)
                    {
                        ZNetView.FinishGhostInit();
                        if (instance)
                        {
                            instance.SetActive(false);
                            UnityEngine.Object.Destroy(instance);
                        }
                    }
                }
                finally
                {
                    FinishFloeCreation(current, created);
                }
            }
        }

        private static CandidateResult PlaceShoreCandidateWithRandom(ZoneWork current)
        {
            ZoneSystem.ZoneVegetation veg = shoreVegetation;
            Vector3 center = ZoneSystem.GetZonePos(current.Zone);
            float halfZone = world.m_zoneSize / 2f - veg.m_groupRadius;
            Vector3 p = new Vector3(UnityEngine.Random.Range(center.x - halfZone, center.x + halfZone), 0f,
                UnityEngine.Random.Range(center.z - halfZone, center.z + halfZone));
            if (IsOutsideSeasonalIceArea(p) || InsidePlacementClearArea(p, shore: true) ||
                (veg.m_blockCheck && world.IsBlocked(p)))
                return CandidateResult.Skipped;

            world.GetGroundData(ref p, out _, out Heightmap.Biome biome, out Heightmap.BiomeArea biomeArea, out Heightmap terrain);
            if (!terrain || terrain.m_isDistantLod || terrain.m_buildData == null)
                return CandidateResult.Deferred;
            float altitude = p.y - world.m_waterLevel;
            if (terrain != current.Terrain || (biome & InlandExcludedBiomes) != 0 ||
                (veg.m_biomeArea & biomeArea) == 0 || altitude < veg.m_minAltitude || altitude > veg.m_maxAltitude)
                return CandidateResult.Skipped;

            if (veg.m_snapToWater)
                p.y = world.m_waterLevel;
            bool innerSwamp = biome == Heightmap.Biome.Swamp && biomeArea == Heightmap.BiomeArea.Median;
            p.y += SeasonalShoreIceSettings.GroundOffset(innerSwamp);
            Quaternion rotation = Quaternion.Euler(0, UnityEngine.Random.Range(0, 360), 0);
            float scale = UnityEngine.Random.Range(veg.m_scaleMin, veg.m_scaleMax);

            // Use the native static prefab. Do not attach the floating ice controller,
            // modify health/mass or reserve a circle that would prevent adjacent ice pieces.
            GameObject instance = null;
            ZDO created = null;
            bool ghostStarted = false;
            creatingFloe = current;
            creationSectorZdo = null;
            creationHasOtherAdds = false;
            try
            {
                if (current.Ghost)
                {
                    ZNetView.StartGhostInit();
                    ghostStarted = true;
                }
                instance = UnityEngine.Object.Instantiate(veg.m_prefab, p, rotation);
                ZNetView view = instance.GetComponent<ZNetView>();
                created = view.GetZDO();
                created.Persistent = true;
                created.Set(SeasonsVars.s_shoreIceWatermark, true);
                current.Created.Add(created.m_uid);
                if (scale != instance.transform.localScale.x)
                    view.SetLocalScale(new Vector3(scale, scale, scale));
                if (!current.Ghost)
                    instance.AddComponent<SeasonalShoreIceSurface>();
                return CandidateResult.Placed;
            }
            finally
            {
                try
                {
                    if (ghostStarted)
                    {
                        ZNetView.FinishGhostInit();
                        if (instance)
                        {
                            instance.SetActive(false);
                            UnityEngine.Object.Destroy(instance);
                        }
                    }
                }
                finally { FinishFloeCreation(current, created); }
            }
        }

        [HarmonyPatch(typeof(ZoneSystem), nameof(ZoneSystem.PlaceZoneCtrl))]
        private static class ZoneSystem_PlaceZoneCtrl_Floes
        {
            private static void Postfix(Vector2s zoneID, ZoneSystem.SpawnMode mode)
            {
                ReconcilePolicy();
                if (mode != ZoneSystem.SpawnMode.Full || !wanted || !PeerReady() ||
                    ZNet.instance.IsDedicated() || !PlacementSeason())
                    return;
                initialExclusions[zoneID] = new List<ZoneSystem.ClearArea>(world.m_tempClearAreas);
                RequestZone(zoneID);
            }
        }

        [HarmonyPatch(typeof(ZoneSystem), nameof(ZoneSystem.Start))]
        private static class ZoneSystem_Start_Floes
        {
            private static void Postfix(ZoneSystem __instance)
            {
                PeerReady();
                InitializePrefab(__instance);
            }
        }

        [HarmonyPatch(typeof(ZNet), nameof(ZNet.RPC_PeerInfo))]
        private static class ZNet_PeerInfo_FloeLifecycle
        {
            private static void Postfix() => ReconcilePolicy();
        }

        [HarmonyPatch(typeof(ZoneSystem), nameof(ZoneSystem.PokeLocalZone))]
        private static class ZoneSystem_PokeLocalZone_Floes
        {
            private static void Postfix(Vector2s zoneID, bool __result)
            {
                if (__result && PeerReady())
                    RequestZone(zoneID);
            }
        }

        [HarmonyPatch(typeof(ZoneSystem), nameof(ZoneSystem.UnsetLoadingInZone))]
        private static class ZoneSystem_UnsetLoadingInZone_Floes
        {
            private static void Postfix(ZDO zdo)
            {
                if (PeerReady() && zdo != null)
                    RequestZone(zdo.GetSector());
            }
        }

        [HarmonyPatch(typeof(ZDO), nameof(ZDO.SetOwnerInternal))]
        private static class ZDO_SetOwnerInternal_FloePermission
        {
            private static void Postfix(ZDO __instance)
            {
                if (wanted && SeasonState.WorldInitialized && ZoneSystem.instance &&
                    __instance.GetPrefab() == zonePrefab && PlacementSeason())
                    ObserveControl(__instance);
            }
        }

        [HarmonyPatch(typeof(ZDOMan), nameof(ZDOMan.AddToSector))]
        private static class ZDOMan_AddToSector_PendingFloeInputs
        {
            private static void Postfix(ZDOMan __instance, ZDO zdo, ZoneSystem.SectorIndex sectorIndex)
            {
                if (wanted && work.Count != 0 && __instance == ZDOMan.instance &&
                    world == ZoneSystem.instance && zdo != null)
                    InvalidatePendingSector(sectorIndex, zdo);
            }
        }

        [HarmonyPatch(typeof(Heightmap), nameof(Heightmap.OnDestroy))]
        private static class Heightmap_OnDestroy_FloePlacement
        {
            private static void Prefix(Heightmap __instance) => ForgetGeometry(__instance);
        }

        [HarmonyPatch(typeof(ZoneSystem), nameof(ZoneSystem.OnDestroy))]
        private static class ZoneSystem_OnDestroy_Floes
        {
            private static void Postfix() => Reset();
        }

        [HarmonyPatch(typeof(ZNetScene), nameof(ZNetScene.AddInstance))]
        private static class ZNetScene_AddInstance_FloeCleanup
        {
            private static void Postfix(ZDO zdo)
            {
                if (zdo != null && (IsOceanFloe(zdo) || IsShoreIce(zdo)))
                {
                    if (!SeasonState.WorldInitialized || !CleanupPolicyReady || !ZNet.instance ||
                        !ZNet.instance.IsServer() || !ZNetScene.instance ||
                        !ShouldRemoveIce(zdo, !OceanPlacementSeason(), !ShorePlacementSeason()))
                        return;
                    // The native CreateObjectsSorted list can still contain other
                    // soon-to-be-deleted ZDOs. Leave its current traversal intact.
                    cleanupRequested = true;
                    if (!cleanupOnce)
                        cleanupOnce = ZNetScene.instance.gameObject.AddComponent<SeasonalIceFloeCleanupOnce>();
                    cleanupOnce.enabled = true;
                }
            }
        }

        internal static void CompleteScheduledCleanup()
        {
            if (cleanupOnce)
                cleanupOnce.enabled = false;
            if (cleanupRequested)
                RequestCleanup();
        }

        [HarmonyPatch(typeof(ZNetView), nameof(ZNetView.Awake))]
        private static class ZNetView_Awake_DistantFloes
        {
            [HarmonyPrefix, HarmonyPriority(Priority.First)]
            private static void Prefix(ZNetView __instance)
            {
                ZDO zdo = ZNetView.m_initZDO;
                if (zdo != null && zdo.GetPrefab() == s_iceFloePrefab && zdo.GetBool(SeasonsVars.s_iceFloeWatermark))
                {
                    __instance.m_distant = true;
                    __instance.m_syncInitialScale = true;
                }
            }

            private static void Postfix(ZNetView __instance)
            {
                ZDO zdo = __instance.GetZDO();
                if (zdo == null)
                    return;
                if (zdo.GetPrefab() == zonePrefab)
                    ObserveControl(zdo);
                if (IsShoreIce(zdo))
                {
                    __instance.gameObject.AddComponent<SeasonalShoreIceSurface>();
                    return;
                }
                if (zdo.GetPrefab() != s_iceFloePrefab || !zdo.GetBool(SeasonsVars.s_iceFloeWatermark))
                    return;
                __instance.m_distant = true;
                if (__instance.IsOwner())
                    zdo.SetDistant(true);
                if (!__instance.TryGetComponent<IceFloe>(out _))
                    __instance.gameObject.AddComponent<IceFloe>();
            }
        }
    }

    internal sealed class SeasonalShoreIceSurface : MonoBehaviour
    {
        private static readonly HashSet<Collider> surfaces = new HashSet<Collider>();
        private Collider[] colliders;

        internal static bool HasSurfaces => surfaces.Count != 0;
        internal static bool Contains(Collider collider) => surfaces.Contains(collider);

        private void Awake()
        {
            colliders = GetComponentsInChildren<Collider>(true);
            foreach (Collider collider in colliders)
                if (!collider.isTrigger)
                    collider.sharedMaterial = IceSurfaceMaterial;
        }

        private void OnEnable()
        {
            foreach (Collider collider in colliders)
                if (!collider.isTrigger)
                    surfaces.Add(collider);
        }

        private void OnDisable()
        {
            foreach (Collider collider in colliders)
                surfaces.Remove(collider);
        }
    }

    [DefaultExecutionOrder(1000)]
    internal sealed class SeasonalIceFloePlacementDriver : MonoBehaviour
    {
        private void Update() => SeasonalIceFloes.Update();
    }

    [DefaultExecutionOrder(10000)]
    internal sealed class SeasonalIceFloeCleanupOnce : MonoBehaviour
    {
        private void Update() => SeasonalIceFloes.CompleteScheduledCleanup();
    }
}
