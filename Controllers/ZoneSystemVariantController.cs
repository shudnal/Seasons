using HarmonyLib;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using UnityEngine;
using static Heightmap;
using static Seasons.Seasons;
using static Seasons.ZoneSystemVariantController;

namespace Seasons
{
    public class ZoneSystemVariantController : MonoBehaviour
    {
        public class WaterState 
        {
            public GameObject m_iceSurface;
            private sealed class PropertyState
            {
                public bool IsColor;
                public bool HadOverride;
                public bool Active;
                public float OriginalFloat;
                public float AppliedFloat;
                public Color OriginalColor;
                public Color AppliedColor;
            }

            private readonly MaterialPropertyBlock m_properties = new MaterialPropertyBlock();
            private readonly Dictionary<int, PropertyState> m_ownedProperties = new Dictionary<int, PropertyState>();
            private readonly List<int> m_releasedProperties = new List<int>();
            private bool m_propertiesChanged;
            public bool m_useGlobalWind;
            public bool m_appliedGlobalWind;
            public float m_appliedSurfaceOffset;
            public bool m_waterControlled;

            public float m_surfaceOffset;
            public float m_foamDepth;

            public Color m_colorTop;
            public Color m_colorBottom;
            public Color m_colorBottomShallow;

            public Color m_colorTopFrozen;
            public Color m_colorBottomFrozen;
            public Color m_colorBottomShallowFrozen;

            public WaterState(WaterVolume waterVolume)
            {
                waterVolume.m_waterSurface.GetPropertyBlock(m_properties);
                m_surfaceOffset = waterVolume.m_surfaceOffset;
                m_useGlobalWind = waterVolume.m_useGlobalWind;
                m_foamDepth = waterVolume.m_waterSurface.sharedMaterial.GetFloat("_FoamDepth");

                m_colorTop = waterVolume.m_waterSurface.sharedMaterial.GetColor("_ColorTop");
                m_colorBottom = waterVolume.m_waterSurface.sharedMaterial.GetColor("_ColorBottom");
                m_colorBottomShallow = waterVolume.m_waterSurface.sharedMaterial.GetColor("_ColorBottomShallow");
                
                InitFrozenColors();
            }

            public WaterState(MeshRenderer waterSurface)
            {
                waterSurface.GetPropertyBlock(m_properties);
                m_foamDepth = waterSurface.sharedMaterial.GetFloat("_FoamDepth");

                m_colorTop = waterSurface.sharedMaterial.GetColor("_ColorTop");
                m_colorBottom = waterSurface.sharedMaterial.GetColor("_ColorBottom");
                m_colorBottomShallow = waterSurface.sharedMaterial.GetColor("_ColorBottomShallow");

                InitFrozenColors();
            }

            private void InitFrozenColors()
            {
                m_colorTopFrozen = new Color(0.98f, 0.98f, 1f);
                m_colorBottomFrozen = Color.Lerp(m_colorBottom, Color.white, 0.5f);
                m_colorBottomShallowFrozen = Color.Lerp(m_colorBottomShallow, Color.white, 0.5f);
            }

            public void RestoreProperties(MeshRenderer renderer, bool inactiveOnly = false)
            {
                // Restore only on water lifecycle, season/day or configuration events.
                // Inactive overrides follow the material at these events, not every frame.
                if (renderer == null)
                    return;
                Material material = renderer.sharedMaterial;
                if (material == null)
                    return;

                // Explicit season/config restoration also starts the next edit from a fresh
                // block. Recheck ownership before writing, preserving other mods' properties.
                renderer.GetPropertyBlock(m_properties);
                m_propertiesChanged = false;
                m_releasedProperties.Clear();
                foreach (KeyValuePair<int, PropertyState> entry in m_ownedProperties)
                {
                    PropertyState property = entry.Value;
                    if (inactiveOnly && property.Active)
                        continue;
                    bool stillOwned = m_properties.HasProperty(entry.Key) && (property.IsColor
                        ? m_properties.GetColor(entry.Key) == property.AppliedColor
                        : m_properties.GetFloat(entry.Key).Equals(property.AppliedFloat));
                    if (!stillOwned)
                    {
                        m_releasedProperties.Add(entry.Key);
                        continue;
                    }

                    if (property.IsColor)
                    {
                        property.AppliedColor = property.HadOverride ? property.OriginalColor : material.GetColor(entry.Key);
                        if (!m_properties.GetColor(entry.Key).Equals(property.AppliedColor))
                        {
                            m_properties.SetColor(entry.Key, property.AppliedColor);
                            m_propertiesChanged = true;
                        }
                    }
                    else
                    {
                        property.AppliedFloat = property.HadOverride ? property.OriginalFloat : material.GetFloat(entry.Key);
                        if (!m_properties.GetFloat(entry.Key).Equals(property.AppliedFloat))
                        {
                            m_properties.SetFloat(entry.Key, property.AppliedFloat);
                            m_propertiesChanged = true;
                        }
                    }
                    property.Active = false;
                    if (property.HadOverride)
                    {
                        m_releasedProperties.Add(entry.Key);
                    }
                }
                foreach (int property in m_releasedProperties)
                    m_ownedProperties.Remove(property);
                ApplyProperties(renderer);
            }

            public void SetFloat(int property, float value)
            {
                if (!m_ownedProperties.TryGetValue(property, out PropertyState state))
                {
                    state = new PropertyState { Active = true, HadOverride = m_properties.HasProperty(property), OriginalFloat = m_properties.GetFloat(property) };
                    m_ownedProperties.Add(property, state);
                }
                else
                    state.Active = true;
                state.AppliedFloat = value;
                if (!m_properties.HasProperty(property) || !m_properties.GetFloat(property).Equals(value))
                {
                    m_properties.SetFloat(property, value);
                    m_propertiesChanged = true;
                }
            }

            public void SetFloat(string property, float value) => SetFloat(Shader.PropertyToID(property), value);

            public void SetColor(string propertyName, Color value)
            {
                int property = Shader.PropertyToID(propertyName);
                if (!m_ownedProperties.TryGetValue(property, out PropertyState state))
                {
                    state = new PropertyState { Active = true, IsColor = true, HadOverride = m_properties.HasProperty(property), OriginalColor = m_properties.GetColor(property) };
                    m_ownedProperties.Add(property, state);
                }
                else
                    state.Active = true;
                state.AppliedColor = value;
                if (!m_properties.HasProperty(property) || !m_properties.GetColor(property).Equals(value))
                {
                    m_properties.SetColor(property, value);
                    m_propertiesChanged = true;
                }
            }

            public void ApplyProperties(MeshRenderer renderer)
            {
                if (!m_propertiesChanged || renderer == null)
                    return;
                renderer.SetPropertyBlock(m_properties);
                m_propertiesChanged = false;
            }
        }

        private class FrozenOceanFishPositionGuard : MonoBehaviour
        {
            public float m_nextCheckTime;
        }

        private class FrozenShipState : MonoBehaviour
        {
            public Rigidbody Body;
            public ZSyncTransform SyncTransform;
            public bool IsKinematic;
            public bool SyncIsKinematic;
            public bool SyncBodyVelocity;
            public bool AppliedIsKinematic;
            public bool WasOwner;
            public bool WasFrozen;
            public readonly Dictionary<GameObject, bool> WaterMasks = new Dictionary<GameObject, bool>();

            public void Restore()
            {
                if (Body != null && Body.isKinematic == AppliedIsKinematic)
                    Body.isKinematic = IsKinematic;
                if (SyncTransform != null && SyncTransform.m_isKinematicBody == AppliedIsKinematic)
                    SyncTransform.m_isKinematicBody = SyncIsKinematic;
                if (SyncTransform != null && AppliedIsKinematic && !SyncTransform.m_syncBodyVelocity)
                    SyncTransform.m_syncBodyVelocity = SyncBodyVelocity;
                foreach (KeyValuePair<GameObject, bool> mask in WaterMasks)
                    if (mask.Key != null && !mask.Key.activeSelf)
                        mask.Key.SetActive(mask.Value);
                WaterMasks.Clear();
                Body = null;
                SyncTransform = null;
            }
        }

        private static MeshRenderer s_waterPlane;
        private static WaterState s_waterPlaneState;
        public static float s_waterEdge;
        public static bool s_waterEdgeLocalPlayerState;

        public static readonly Dictionary<WaterVolume, WaterState> waterStates = new Dictionary<WaterVolume, WaterState>();
        
        private static readonly List<Vector3> m_tempHits = new List<Vector3>();

        private static float s_freezeStatus = 0f;

        public static float s_colliderHeight = 0f;

        public const float _winterWaterSurfaceOffset = 2f;
        public const float _colliderOffset = 0.01f;
        private const float IceColliderOverlap = 1.5f;
        private const float IceColliderBevelWidth = 1f;
        private const float IceColliderBevelDepth = 0.25f;
        private const float IceColliderThickness = _winterWaterSurfaceOffset * 0.5f;
        public const string _iceSurfaceName = "IceSurface";
        public static readonly int s_playerDroppedFish = "Seasons_PlayerDroppedFish".GetStableHashCode();

        private const float FishIceCheckInterval = 5f;
        private const float FishIceRayStartAboveWater = 0.5f;
        private const float FishIceRayEndBelowTarget = 0.25f;
        private const float FishIceCheckRandomJitter = 1f;
        private static readonly RaycastHit[] s_fishIceHits = new RaycastHit[8];

        public const string _iceFloeName = "ice1";
        public static int s_iceFloePrefab = _iceFloeName.GetStableHashCode();
        public static Vector2 s_floeSize = new Vector2(8.36f, 8.0f) / 2;

        public static GameObject s_iceSurface;
        private static PhysicsMaterial iceSurfaceMaterial;
        internal static PhysicsMaterial IceSurfaceMaterial => iceSurfaceMaterial ??= new PhysicsMaterial("Seasons Ice Surface")
        {
            staticFriction = 0.1f,
            dynamicFriction = 0.1f,
            frictionCombine = PhysicsMaterialCombine.Minimum
        };
        public static ZoneSystem.ZoneVegetation s_iceFloe;
        public static int s_zoneCtrlPrefab;
        
        public static int s_terrainCompilerPrefab;
        public const int s_terrainCompVersion = 2;

        private const float _FoamDepthFrozen = 10f;
        private const float _WaveVel = 0f;
        private const float _Glossiness = 0.95f;
        private const float _Metallic = 0.1f;
        private const float _DepthFade = 20f;
        private const float _ShoreFade = 0f;

        public float m_createDestroyTimer;
        public RaycastHit[] rayHits = new RaycastHit[200];
        
        internal static bool waterStateInitialized = false;
        private static ZoneSystemVariantController m_instance;

        public static ZoneSystemVariantController Instance => m_instance;

        public readonly List<WaterVolume> waterVolumesCheckFloes = new List<WaterVolume>();
        
        private static readonly List<WaterVolume> tempWaterVolumesList = new List<WaterVolume>();
        private static readonly List<Color32> s_tempColors = new List<Color32>();
        private static readonly List<Color32> s_smoothColors = new List<Color32>();
        private static readonly List<Heightmap> s_protectedHeightmaps = new List<Heightmap>();
        private static readonly List<Heightmap> s_tempHeightmaps = new List<Heightmap>();

        public const float FrozenWaterEdgeOffset = 50f;

        public static bool IsWaterSurfaceFrozen() => s_freezeStatus == 1f;
        
        public static bool IsTimeForIceFloes() => enableIceFloes.Value && seasonState.GetSeasonalWaterSurfaceFreezeStatus() != 1f && seasonState.GetCurrentSeason() == Season.Winter && (int)iceFloesInWinterDays.Value.x <= seasonState.GetCurrentDay() && seasonState.GetCurrentDay() <= (int)iceFloesInWinterDays.Value.y;

        public static bool IsTimeToDecultivateGround() => cultivatedGroundTurnsIntoDirtInWinter.Value && seasonState.GetCurrentSeason() == Season.Winter;

        public static float WaterLevel => s_colliderHeight == 0f || !IsWaterSurfaceFrozen() ? ZoneSystem.instance.m_waterLevel : s_colliderHeight;

        public static bool IsBeyondWorldEdge(Vector3 position, float offset = 0f) => Utils.DistanceXZ(Vector3.zero, position) > s_waterEdge - offset;

        private void Awake()
        {
            m_instance = this;
        }

        public void Update()
        {
            float deltaTime = Time.deltaTime;
            m_createDestroyTimer += deltaTime;
            if (m_createDestroyTimer >= (1f / 15f) && waterVolumesCheckFloes.Count > 0)
            {
                m_createDestroyTimer = 0f;
                CreateDestroyFloes();
            }
        }

        private void CreateDestroyFloes()
        {
            if (!waterStateInitialized)
                return;

            tempWaterVolumesList.Clear();
            foreach (WaterVolume waterVolume in waterVolumesCheckFloes)
            {
                if (!CheckWaterVolumeForIceFloes(waterVolume))
                    tempWaterVolumesList.Add(waterVolume);
            }
            waterVolumesCheckFloes.Clear();
            waterVolumesCheckFloes.AddRange(tempWaterVolumesList);
            
            tempWaterVolumesList.Clear();
        }

        private void OnEnable()
        {
            if (!waterStateInitialized)
                return;

            foreach (KeyValuePair<WaterVolume, WaterState> waterState in waterStates)
                if (waterState.Key != null)
                    UpdateWater(waterState.Key, waterState.Value);
            UpdateWaterSurface(s_waterPlane, s_waterPlaneState);
        }

        private void OnDisable()
        {
            // Keep both the template and spawned colliders; only release their active state.
            if (s_iceSurface != null && s_iceSurface.activeSelf)
                s_iceSurface.SetActive(false);

            foreach (KeyValuePair<WaterVolume, WaterState> waterState in waterStates)
                if (waterState.Key != null)
                    UpdateWater(waterState.Key, waterState.Value, revertState: true);
            s_waterPlaneState?.RestoreProperties(s_waterPlane);
        }

        private void OnDestroy()
        {
            foreach (Ship ship in Ship.Instances.ToArray().Cast<Ship>())
                if (ship != null)
                    ship.GetComponent<FrozenShipState>()?.Restore();
            foreach (KeyValuePair<WaterVolume, WaterState> waterState in waterStates)
                if (waterState.Key != null)
                    UpdateWater(waterState.Key, waterState.Value, revertState: true);
            s_waterPlaneState?.RestoreProperties(s_waterPlane);
            s_waterPlane = null;
            s_waterPlaneState = null;
            // The independent, persistent template is not part of any zone or world.
            // Only spawned collider copies are released with their owning zones.
            if (s_iceSurface != null && s_iceSurface.activeSelf)
                s_iceSurface.SetActive(false);
            s_freezeStatus = 0f;
            s_colliderHeight = 0f;
            waterStates.Clear();
            waterVolumesCheckFloes.Clear();
            tempWaterVolumesList.Clear();
            m_tempHits.Clear();
            s_tempColors.Clear();
            s_smoothColors.Clear();
            s_protectedHeightmaps.Clear();
            s_tempHeightmaps.Clear();
            CharacterExtentions_FrozenOceanSliding.ResetWorldState();
            MusicMan_GetEnvironmentMusic_FrozenOceanNightMusic.ResetWorldState();
            EnvMan_SetEnv_FrozenOceanWindLoop.ResetWorldState();
            ZoneSystem_GetGroundHeight_CheckForIceSurface.checkForIceSurface = false;
            m_instance = null;
            waterStateInitialized = false;
        }

        public void Initialize(ZoneSystem instance)
        {
            Transform waterPlane = EnvMan.instance.transform.Find("WaterPlane");
            if (waterPlane != null)
                s_waterPlane = waterPlane.GetComponentInChildren<MeshRenderer>();

            if (s_waterPlane != null)
                s_waterPlaneState = new WaterState(s_waterPlane);

            Transform water = instance.m_zonePrefab.transform.Find("Water");
            if (water != null)
                PrepareIceColliderTemplate(water);

            // Awake may have run before this controller was initialized. Use the existing
            // active-water list once; later spawns register through WaterVolume.Awake.
            foreach (WaterVolume waterVolume in WaterVolume.Instances)
            {
                if (waterVolume == null)
                    continue;
                RegisterWaterVolume(waterVolume);
                if (waterStates.TryGetValue(waterVolume, out WaterState state))
                    UpdateWater(waterVolume, state);
            }
        }

        public static void UpdateTerrainColor(Heightmap heightmap)
        {
            if (heightmap?.m_renderMesh == null)
                return;

            bool previousOverride = Heightmap_GetBiomeColor_TerrainColor.overrideColor;
            Heightmap_GetBiomeColor_TerrainColor.overrideColor = true;
            s_tempColors.Clear();

            try
            {
                int num = heightmap.m_width + 1;
                Vector3 vector = heightmap.transform.position + new Vector3((float)((double)heightmap.m_width * (double)heightmap.m_scale * -0.5), 0f, (float)((double)heightmap.m_width * (double)heightmap.m_scale * -0.5));

                bool hasShieldedPosition = false;
                for (int i = 0; i < num; i++)
                    for (int j = 0; j < num; j++)
                        if (heightmap.m_isDistantLod)
                        {
                            float wx = vector.x + j * heightmap.m_scale;
                            float wy = vector.z + i * heightmap.m_scale;
                            BiomeSector biome = WorldGenerator.instance.GetBiomeSector(wx, wy);
                            s_tempColors.Add(GetBiomeColor(biome));
                        }
                        else
                        {
                            float ix = DUtils.SmoothStep(0f, 1f, (float)j / heightmap.m_width);
                            float iy = DUtils.SmoothStep(0f, 1f, (float)i / heightmap.m_width);
                            Vector3 position = heightmap.transform.position + heightmap.CalcVertex(j, i);
                            if (IsProtectedHeightmap(heightmap) && IsShieldedPosition(position))
                            {
                                hasShieldedPosition = true;
                                s_tempColors.Add(Heightmap_GetBiomeColor_TerrainColor.GetOriginalColor(heightmap, ix, iy));
                            }
                            else
                            {
                                s_tempColors.Add(heightmap.GetBiomeColor(ix, iy));
                            }
                        }

                if (hasShieldedPosition)
                    SmoothenProtectedBorders(s_tempColors, heightmap.m_width + 1);

                heightmap.m_renderMesh.SetColors(s_tempColors);
            }
            finally
            {
                Heightmap_GetBiomeColor_TerrainColor.overrideColor = previousOverride;
                s_tempColors.Clear();
            }
        }

        public static void SmoothenProtectedBorders(List<Color32> colors, int size)
        {
            s_smoothColors.Clear();
            s_smoothColors.AddRange(colors);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int r = 0, g = 0, b = 0, a = 0;
                    int count = 0;

                    for (int dx = -1; dx <= 1; dx++)
                        for (int dy = -1; dy <= 1; dy++)
                        {
                            int nx = x + dx;
                            int ny = y + dy;

                            if (nx >= 0 && nx < size && ny >= 0 && ny < size)
                            {
                                Color32 neighbor = colors[ny * size + nx];

                                r += neighbor.r;
                                g += neighbor.g;
                                b += neighbor.b;
                                a += neighbor.a;
                                count++;
                            }
                        }

                    s_smoothColors[y * size + x] = new Color32((byte)(r / count), (byte)(g / count), (byte)(b / count), (byte)(a / count));
                }
            }

            colors.Clear();
            colors.AddRange(s_smoothColors);
            s_smoothColors.Clear();
        }

        public static void UpdateTerrainColors()
        {
            UpdateTerrainColorsFromList(Instances.Cast<Heightmap>());
        }

        public static void UpdateTerrainColorsFromList(IEnumerable<Heightmap> list)
        {
            UpdateProtectedHeightmaps();
            foreach (Heightmap instance in list)
                UpdateTerrainColor(instance);
        }

        private static void UpdateProtectedHeightmaps()
        {
            s_protectedHeightmaps.Clear();
            if (IsShieldProtectionActive())
                foreach (ShieldGenerator instance in ShieldGenerator.m_instances)
                    FindHeightmap(instance.m_shieldDome?.transform.position ?? instance.transform.position, instance.m_maxShieldRadius + 1, s_protectedHeightmaps);
        }

        public static bool IsProtectedHeightmap(Heightmap heightmap)
        {
            return heightmap != null && s_protectedHeightmaps.Contains(heightmap);
        }

        public static void UpdateTerrainColorsAroundPosition(Vector3 position, float radius, float delay = 0f)
        {
            if (Instance == null)
                return;

            if (delay == 0f)
                UpdateTerrainAroundPosition(position, radius);
            else
                Instance.StartCoroutine(UpdateTerrainColorsAroundPositionDelayed(position, radius, delay));
        }

        public static IEnumerator UpdateTerrainColorsAroundPositionDelayed(Vector3 position, float radius, float delay = 0f)
        {
            ZoneSystemVariantController controller = Instance;
            yield return new WaitForSeconds(delay);

            if (controller == null || Instance != controller || ZoneSystem.instance == null)
                yield break;

            UpdateTerrainAroundPosition(position, radius);
        }

        private static void UpdateTerrainAroundPosition(Vector3 position, float radius)
        {
            ClutterVariantController.UpdateShieldActiveState();

            s_tempHeightmaps.Clear();
            FindHeightmap(position, radius, s_tempHeightmaps);

            UpdateTerrainColorsFromList(s_tempHeightmaps);

            ClutterSystem.instance?.ResetGrass(position, radius + 1);
        }

        private static void PrepareIceColliderTemplate(Transform water)
        {
            if (water == null)
                return;

            Transform waterSurface = water.Find("WaterSurface");
            if (waterSurface == null || !waterSurface.TryGetComponent(out MeshFilter waterMesh) || waterMesh.sharedMesh == null)
            {
                LogWarning("Unable to initialize the seasonal ice collider: the zone water surface mesh was not found.");
                return;
            }

            // Read the source prefab without modifying its hierarchy or components.
            // The template survives world changes, but the surface height must be refreshed.
            s_colliderHeight = waterSurface.position.y + _colliderOffset;

            if (s_iceSurface == null)
            {
                s_iceSurface = new GameObject("Seasons_IceSurfaceTemplate");
                s_iceSurface.SetActive(false);
                DontDestroyOnLoad(s_iceSurface);
                s_iceSurface.layer = 0;

                MeshCollider iceCollider = s_iceSurface.AddComponent<MeshCollider>();
                iceCollider.convex = true;
                iceCollider.sharedMesh = CreateIceColliderMesh();
                iceCollider.sharedMaterial = IceSurfaceMaterial;
            }
            else if (s_iceSurface.activeSelf)
                s_iceSurface.SetActive(false);

            ConfigureIceCollider(s_iceSurface.transform, waterSurface, waterMesh.sharedMesh);
        }

        private static Mesh CreateIceColliderMesh()
        {
            float edge = ZoneSystem.c_ZoneSize * 0.5f + IceColliderOverlap;
            float top = edge - IceColliderBevelWidth;
            float bevel = -IceColliderBevelDepth;
            float bottom = -IceColliderThickness;

            // Overlap the flat tops and keep the outer edges below the neighboring surface.
            // Keep the top, bevel and bottom rings in one closed convex mesh.
            Mesh mesh = new Mesh
            {
                name = "Seasons Ice Surface",
                vertices = new[]
                {
                    new Vector3(-top, 0f, -top), new Vector3(-top, 0f, top),
                    new Vector3(top, 0f, top), new Vector3(top, 0f, -top),
                    new Vector3(-edge, bevel, -edge), new Vector3(-edge, bevel, edge),
                    new Vector3(edge, bevel, edge), new Vector3(edge, bevel, -edge),
                    new Vector3(-edge, bottom, -edge), new Vector3(-edge, bottom, edge),
                    new Vector3(edge, bottom, edge), new Vector3(edge, bottom, -edge)
                },
                triangles = new[]
                {
                    0, 1, 2, 0, 2, 3,                 // Top
                    0, 4, 5, 0, 5, 1,                 // Beveled edges
                    1, 5, 6, 1, 6, 2,
                    2, 6, 7, 2, 7, 3,
                    3, 7, 4, 3, 4, 0,
                    4, 8, 9, 4, 9, 5,                 // Vertical sides below the bevel
                    5, 9, 10, 5, 10, 6,
                    6, 10, 11, 6, 11, 7,
                    7, 11, 8, 7, 8, 4,
                    8, 10, 9, 8, 11, 10               // Bottom
                }
            };
            return mesh;
        }

        private static void ConfigureIceCollider(Transform iceSurface, Transform waterSurface, Mesh mesh)
        {
            Bounds bounds = mesh.bounds;
            Vector3 waterScale = waterSurface.localScale;
            Vector3 parentScale = waterSurface.parent.lossyScale;

            // Preserve the previous walking plane and unextended water center.
            // The shared mesh uses world-meter dimensions, not water mesh units.
            iceSurface.localPosition = new Vector3(bounds.center.x * waterScale.x,
                _colliderOffset + bounds.max.y * Math.Abs(_colliderOffset), bounds.center.z * waterScale.z);
            iceSurface.localScale = new Vector3(1f / parentScale.x, 1f / parentScale.y, 1f / parentScale.z);
        }

        public static void RegisterWaterVolume(WaterVolume waterVolume)
        {
            if (!UseTextureControllers() || !SeasonState.IsActive || Instance == null || waterVolume == null
                || !waterVolume.gameObject.scene.IsValid() || CustomPrefabs.prefabInit || waterVolume.m_waterSurface == null)
                return;

            if (waterStates.TryGetValue(waterVolume, out WaterState existing))
            {
                CreateIceColliderInstance(waterVolume, existing);
                return;
            }

            if (!waterVolume.m_useGlobalWind)
                return;

            WaterState state = new WaterState(waterVolume);
            CreateIceColliderInstance(waterVolume, state);
            waterStates.Add(waterVolume, state);
            Instance.waterVolumesCheckFloes.Add(waterVolume);
        }

        private static void CreateIceColliderInstance(WaterVolume waterVolume, WaterState state)
        {
            if (state.m_iceSurface != null || s_iceSurface == null)
                return;

            // Match the zone-water hierarchy. Do not add an ocean-sized floor to unrelated
            // water volumes (for example, a location's pool) or to a loaded prefab asset.
            Transform water = waterVolume.transform.parent;
            Transform waterSurface = water == null ? null : water.Find("WaterSurface");
            if (waterSurface == null || waterSurface != waterVolume.m_waterSurface.transform
                || !waterSurface.TryGetComponent(out MeshFilter waterMesh) || waterMesh.sharedMesh == null)
                return;

            Transform existing = water.Find(_iceSurfaceName);
            if (existing != null)
            {
                // Reuse a copy already present in this spawned hierarchy, without duplicates.
                if (existing.TryGetComponent(out MeshCollider _))
                    state.m_iceSurface = existing.gameObject;
                return;
            }

            // An inactive template stays inactive during Instantiate. Only SetupIceCollider
            // may enable the copy after it has been attached to this live water instance.
            GameObject iceSurface = Instantiate(s_iceSurface, water, false);
            iceSurface.name = _iceSurfaceName;
            ConfigureIceCollider(iceSurface.transform, waterSurface, waterMesh.sharedMesh);
            state.m_iceSurface = iceSurface;
        }

        public static void UnregisterWaterVolume(WaterVolume waterVolume)
        {
            if (waterStates.TryGetValue(waterVolume, out WaterState state))
            {
                SetupIceCollider(waterVolume, state, revertState: true);
                waterStates.Remove(waterVolume);
            }
            if (Instance != null)
                Instance.waterVolumesCheckFloes.Remove(waterVolume);
        }

        public static void UpdateWaterState()
        {
            if (!SeasonState.IsActive)
                return;

            s_freezeStatus = seasonState.GetWaterSurfaceFreezeStatus();

            waterStateInitialized = true;

            CheckZDODatabase();
            // UpdateWater uploads the new corner depths in the same pass as the ice settings.
            SeasonalIceFloes.UpdateShoreWaves(refreshMaterials: false);

            foreach (KeyValuePair<WaterVolume, WaterState> waterState in waterStates)
                UpdateWater(waterState.Key, waterState.Value);

            UpdateWaterSurface(s_waterPlane, s_waterPlaneState);

            Instance?.StartCoroutine(UpdateWaterObjects());
        }

        public static void UpdateWater(WaterVolume waterVolume, WaterState waterState, bool revertState = false)
        {
            SetupIceCollider(waterVolume, waterState, revertState);

            if (!waterState.m_waterControlled || waterVolume.m_useGlobalWind != waterState.m_appliedGlobalWind)
                waterState.m_useGlobalWind = waterVolume.m_useGlobalWind;
            if (!waterState.m_waterControlled || !waterVolume.m_surfaceOffset.Equals(waterState.m_appliedSurfaceOffset))
                waterState.m_surfaceOffset = waterVolume.m_surfaceOffset;

            if (s_freezeStatus == 0f || revertState)
            {
                waterState.RestoreProperties(waterVolume.m_waterSurface);

                waterVolume.m_surfaceOffset = waterState.m_surfaceOffset;
                waterVolume.m_useGlobalWind = waterState.m_useGlobalWind;
                waterState.m_waterControlled = false;
                if (waterVolume.m_waterSurface != null)
                {
                    waterVolume.SetupMaterial();
                    waterState.RestoreProperties(waterVolume.m_waterSurface, inactiveOnly: true);
                }

                return;
            }

            UpdateWaterSurface(waterVolume.m_waterSurface, waterState);

            waterVolume.m_surfaceOffset = waterState.m_appliedSurfaceOffset = waterState.m_surfaceOffset - (IsWaterSurfaceFrozen() ? _winterWaterSurfaceOffset : 0);
            waterVolume.m_useGlobalWind = waterState.m_appliedGlobalWind = waterState.m_useGlobalWind && !IsWaterSurfaceFrozen();
            waterState.m_waterControlled = true;
            if (waterVolume.m_waterSurface != null)
            {
                waterVolume.SetupMaterial();
                waterState.RestoreProperties(waterVolume.m_waterSurface, inactiveOnly: true);
            }
        }

        private static void UpdateWaterSurface(MeshRenderer waterSurface, WaterState waterState)
        {
            if (waterSurface == null || waterState == null)
                return;

            waterState.RestoreProperties(waterSurface);
            if (s_freezeStatus == 0f)
                return;

            waterState.SetColor("_FoamColor", new Color(0.95f, 0.96f, 0.98f));
            waterState.SetFloat("_FoamDepth", Mathf.Lerp(waterState.m_foamDepth, _FoamDepthFrozen, s_freezeStatus));
            waterState.SetColor("_ColorTop", Color.Lerp(waterState.m_colorTop, waterState.m_colorTopFrozen, s_freezeStatus));
            waterState.SetColor("_ColorBottom", Color.Lerp(waterState.m_colorBottom, waterState.m_colorBottomFrozen, s_freezeStatus));
            waterState.SetColor("_ColorBottomShallow", Color.Lerp(waterState.m_colorBottomShallow, waterState.m_colorBottomShallowFrozen, s_freezeStatus));

            if (IsWaterSurfaceFrozen())
            {
                waterSurface.material.SetFloat(WaterVolume.s_shaderWaterTime, 0f);
                waterSurface.material.SetFloat(WaterVolume.s_shaderUseGlobalWind, 0f);

                waterState.SetFloat("_DepthFade", _DepthFade);
                waterState.SetFloat("_Glossiness", _Glossiness);
                waterState.SetFloat("_Metallic", _Metallic);
                waterState.SetFloat("_ShoreFade", _ShoreFade);
                waterState.SetFloat("_WaveVel", _WaveVel);
            }

            waterState.ApplyProperties(waterSurface);
        }

        private static void SetupIceCollider(WaterVolume waterVolume, WaterState waterState, bool revertState)
        {
            GameObject iceSurface = waterState.m_iceSurface;
            if (iceSurface == null)
                return;

            // Never activate the prefab template, only live, controlled water instances.
            bool active = !revertState && iceSurface != s_iceSurface && Instance != null
                && Instance.isActiveAndEnabled && waterVolume.isActiveAndEnabled
                && SeasonState.IsActive && enableFrozenWater.Value && IsWaterSurfaceFrozen();
            if (iceSurface.activeSelf != active)
                iceSurface.SetActive(active);
        }

        public static bool LocalPlayerIsOnFrozenOcean() => IsWaterSurfaceFrozen()
                                        && Player.m_localPlayer != null
                                        && Player.m_localPlayer.GetCurrentBiome() == Biome.Ocean;

        public static IEnumerator UpdateWaterObjects()
        {
            ZoneSystemVariantController controller = Instance;
            yield return waitForFixedUpdate;

            if (controller == null || Instance != controller || ZoneSystem.instance == null)
                yield break;

            foreach (WaterVolume waterVolume in waterStates.Keys.ToArray())
            {
                if (waterVolume == null)
                    continue;

                if (IsWaterSurfaceFrozen())
                {
                    foreach (IWaterInteractable waterInteractable in waterVolume.m_inWater.ToArray())
                        if (waterInteractable is Fish fish)
                            CheckIfFishAboveSurface(fish);
                        else if (waterInteractable is Character character)
                            CheckIfCharacterBelowSurface(character);
                        else if (waterInteractable is Floating floating)
                            CheckIfFloatingContainerBelowSurface(floating);
                }

                if (!controller.waterVolumesCheckFloes.Contains(waterVolume))
                    controller.waterVolumesCheckFloes.Add(waterVolume);
            }

            yield return waitForFixedUpdate;

            if (controller == null || Instance != controller || ZoneSystem.instance == null)
                yield break;

            foreach (Ship ship in Ship.Instances.ToArray().Cast<Ship>())
            {
                if (controller == null || Instance != controller || ZoneSystem.instance == null)
                    yield break;
                yield return CheckIfShipBelowSurface(ship);
            }
        }

        public static IEnumerator CheckSingleFishPosition(Fish fish)
        {
            ZoneSystemVariantController controller = Instance;
            yield return waitForFixedUpdate;
            if (controller == null || Instance != controller || !IsWaterSurfaceFrozen())
                yield break;
            CheckIfFishAboveSurface(fish);
        }

        public static bool IsUnderwaterAI(Character character, out BaseAI ai)
        {
            return character.TryGetComponent(out ai) && (ai.m_pathAgentType == Pathfinding.AgentType.Fish || ai.m_pathAgentType == Pathfinding.AgentType.BigFish);
        }

        public static void UpdateShipsPositions()
        {
            foreach (Ship ship in Ship.Instances.ToArray().Cast<Ship>())
                PlaceShip(ship);
        }

        public static void UpdateFloatingPositions()
        {
            foreach (Floating floating in Floating.Instances.ToArray().Cast<Floating>())
                CheckIfFloatingContainerBelowSurface(floating);
        }

        public static IEnumerator CheckIfShipBelowSurface(Ship ship)
        {
            ZNetScene scene = ZNetScene.instance;
            while (ship != null && ship.m_nview != null && ship.m_nview.IsValid() && !ship.m_nview.HasOwner()
                && scene != null && ZNetScene.instance == scene && ZoneSystem.instance != null)
                yield return waitForFixedUpdate;

            if (ship == null || ship.m_nview == null || !ship.m_nview.IsValid() || scene == null || ZNetScene.instance != scene || ZoneSystem.instance == null)
                yield break;

            PlaceShip(ship);
        }

        public static void PlaceShip(Ship ship)
        {
            if (ship == null)
                return;

            FrozenShipState state = ship.GetComponent<FrozenShipState>();
            state?.Restore();
            bool isOwner = ship.m_nview != null && ship.m_nview.IsValid() && ship.m_nview.IsOwner();
            bool isFrozen = IsShipFreezeActive();
            if (state != null)
            {
                state.WasOwner = isOwner;
                state.WasFrozen = isFrozen;
            }
            if (!isOwner || ship.m_body == null || !isFrozen)
                return;

            float positionDelta = ship.m_body.position.y - (WaterLevel + ship.m_waterLevelOffset);
            if (positionDelta > 0)
                return;

            state ??= ship.gameObject.AddComponent<FrozenShipState>();
            state.Body = ship.m_body;
            state.IsKinematic = ship.m_body.isKinematic;
            state.SyncTransform = ship.GetComponent<ZSyncTransform>();
            state.SyncIsKinematic = state.SyncTransform != null && state.SyncTransform.m_isKinematicBody;
            state.SyncBodyVelocity = state.SyncTransform != null && state.SyncTransform.m_syncBodyVelocity;
            state.AppliedIsKinematic = !placeShipAboveFrozenOcean.Value;
            state.WasOwner = isOwner;
            state.WasFrozen = isFrozen;

            // A frozen Karve can also need repositioning. Clear motion before freezing,
            // never through Unity's unsupported velocity setters on a kinematic body.
            if (!ship.m_body.isKinematic)
            {
                ship.m_body.linearVelocity = Vector3.zero;
                ship.m_body.angularVelocity = Vector3.zero;
            }
            ship.m_body.isKinematic = state.AppliedIsKinematic;
            if (!ship.m_body.isKinematic)
                ship.m_body.WakeUp();

            if (state.SyncTransform != null)
            {
                state.SyncTransform.m_isKinematicBody = ship.m_body.isKinematic;
                // OwnerSync restores saved velocities on ownership acquisition.
                // The body must stay frozen until Seasons restores its dynamic policy.
                if (state.AppliedIsKinematic)
                    state.SyncTransform.m_syncBodyVelocity = false;
            }

            if (placeShipAboveFrozenOcean.Value)
            {
                ship.m_body.rotation = Quaternion.identity;
                ship.m_body.position = new Vector3(ship.m_body.position.x, WaterLevel + ship.m_waterLevelOffset + 0.1f, ship.m_body.position.z);
            }
            else if (frozenKarvePositionFix.Value && Utils.GetPrefabName(ship.name) == "Karve" && positionDelta <= -1.43f)
            {
                ship.m_body.rotation = Quaternion.identity;
                ship.m_body.position = new Vector3(ship.m_body.position.x, WaterLevel + ship.m_waterLevelOffset - 1.42f, ship.m_body.position.z);
            }
            else if (positionDelta < -ship.m_waterLevelOffset * 1.5f && ship.m_body.isKinematic)
            {
                foreach (MeshRenderer renderer in ship.GetComponentsInChildren<MeshRenderer>(includeInactive: true))
                {
                    if (renderer.sharedMaterial == null || renderer.sharedMaterial.shader == null || renderer.sharedMaterial.shader.name != "Custom/WaterMask")
                        continue;
                    state.WaterMasks[renderer.gameObject] = renderer.gameObject.activeSelf;
                    renderer.gameObject.SetActive(false);
                }
            }
        }

        public static void CheckShipOwnership(Ship ship)
        {
            if (ship == null)
                return;
            FrozenShipState state = ship.GetComponent<FrozenShipState>() ?? ship.gameObject.AddComponent<FrozenShipState>();
            bool isOwner = ship.m_nview != null && ship.m_nview.IsValid() && ship.m_nview.IsOwner();
            bool isFrozen = IsShipFreezeActive();
            if (state.WasOwner == isOwner && state.WasFrozen == isFrozen)
                return;
            // A water update schedules placement through a coroutine. Restore on the
            // first thawed fixed tick instead of waiting for that coroutine to resume.
            PlaceShip(ship);
        }

        private static bool IsShipFreezeActive() => ZoneSystem.instance != null && UseTextureControllers() && SeasonState.IsActive && IsWaterSurfaceFrozen();

        public static bool ShouldSkipFrozenShipPhysics(Ship ship) => ship.m_body != null && ship.m_body.isKinematic
            && ship.TryGetComponent(out FrozenShipState state) && state.Body == ship.m_body && state.AppliedIsKinematic;

        public static void CheckIfFishAboveSurface(Fish fish)
        {
            if (!IsWaterSurfaceFrozen() || ZoneSystem.instance == null || fish == null || fish.m_nview == null || !fish.m_nview.IsValid())
                return;

            if (IsPlayerDroppedFish(fish))
                return;

            if (!fish.m_nview.IsOwner())
                return;

            float maximumLevel = WaterLevel - _winterWaterSurfaceOffset - fish.m_height - 1.5f;
            if (fish.transform.position.y <= maximumLevel)
                return;

            if (!IsFishAboveFrozenSurface(fish, maximumLevel))
                return;

            fish.transform.position = new Vector3(fish.transform.position.x, maximumLevel, fish.transform.position.z);
            fish.m_nview.GetZDO().SetPosition(fish.transform.position);

            if (fish.m_body != null)
                fish.m_body.linearVelocity = Vector3.zero;

            fish.m_haveWaypoint = false;
            fish.m_isJumping = false;
        }

        private static bool IsFishAboveFrozenSurface(Fish fish, float maximumLevel)
        {
            ZoneSystem zoneSystem = ZoneSystem.instance;
            if (zoneSystem == null)
                return false;

            Vector3 origin = fish.transform.position;
            origin.y = Mathf.Max(fish.transform.position.y + 0.25f, WaterLevel + FishIceRayStartAboveWater);

            float distance = origin.y - (maximumLevel - FishIceRayEndBelowTarget);
            if (distance <= 0f)
                return false;

            int hitCount = Physics.RaycastNonAlloc(origin, Vector3.down, s_fishIceHits, distance, zoneSystem.m_solidRayMask, QueryTriggerInteraction.Ignore);
            if (hitCount <= 0)
                return false;

            RaycastHit nearestHit = default;
            float nearestDistance = float.MaxValue;
            bool hasNearest = false;

            for (int i = 0; i < hitCount; ++i)
            {
                RaycastHit hit = s_fishIceHits[i];
                if (hit.collider == null)
                    continue;

                if (hit.collider.transform.IsChildOf(fish.transform))
                    continue;

                if (hit.distance >= nearestDistance)
                    continue;

                nearestHit = hit;
                nearestDistance = hit.distance;
                hasNearest = true;
            }

            return hasNearest && IsIceSurfaceCollider(nearestHit.collider);
        }

        private static bool IsIceSurfaceCollider(Collider collider)
        {
            if (collider == null)
                return false;

            for (Transform current = collider.transform; current != null; current = current.parent)
                if (Utils.GetPrefabName(current.name) == _iceSurfaceName)
                    return true;

            return false;
        }

        public static bool IsPlayerDroppedFish(Fish fish)
        {
            return fish != null && fish.m_nview != null && fish.m_nview.IsValid() && fish.m_nview.GetZDO().GetBool(s_playerDroppedFish);
        }

        public static void MarkPlayerDroppedFish(ItemDrop itemDrop)
        {
            if (itemDrop == null || !itemDrop.TryGetComponent(out Fish fish) || fish.m_nview == null || !fish.m_nview.IsValid())
                return;

            fish.m_nview.GetZDO().Set(s_playerDroppedFish, true);
        }

        internal static bool ShouldThrottleFishIceCheck(Fish fish)
        {
            if (fish == null)
                return true;

            FrozenOceanFishPositionGuard guard = fish.GetComponent<FrozenOceanFishPositionGuard>() ?? fish.gameObject.AddComponent<FrozenOceanFishPositionGuard>();
            if (Time.time < guard.m_nextCheckTime)
                return true;

            guard.m_nextCheckTime = Time.time + FishIceCheckInterval + UnityEngine.Random.Range(0f, FishIceCheckRandomJitter);
            return false;
        }

        public static void CheckIfCharacterBelowSurface(Character character)
        {
            if (!IsWaterSurfaceFrozen() || ZoneSystem.instance == null || character == null || character.m_nview == null || !character.m_nview.IsValid())
                return;

            if (!character.m_nview.IsOwner())
                return;

            if (IsUnderwaterAI(character, out BaseAI ai))
            {
                if (character.transform.position.y >= WaterLevel)
                {
                    m_tempHits.Clear();
                    Pathfinding.instance.FindGround(character.transform.position, testWater: true, m_tempHits, Pathfinding.instance.GetSettings(ai.m_pathAgentType));

                    Vector3 hit = m_tempHits.Find(h => h.y < WaterLevel);
                    if (hit.y != 0)
                    {
                        character.m_body.linearVelocity = Vector3.zero;
                        character.transform.position = new Vector3(character.transform.position.x, Mathf.Max(WaterLevel - _winterWaterSurfaceOffset, hit.y + 0.1f), character.transform.position.z);
                    }
                }
            }
            else if (character.transform.position.y <= WaterLevel && !character.IsAttachedToShip())
            {
                character.m_body.linearVelocity = Vector3.zero;
                character.transform.position = new Vector3(character.transform.position.x, WaterLevel + 0.5f, character.transform.position.z);
                character.InvalidateCachedLiquidDepth();
                character.m_maxAirAltitude = character.transform.position.y;
                character.m_swimTimer = 0.6f;
            }
        }

        public static void CheckIfFloatingContainerBelowSurface(Floating floating)
        {
            if (!placeFloatingContainersAboveFrozenOcean.Value)
                return;

            if (floating == null || floating.m_nview == null || !floating.m_nview.IsValid())
                return;

            if (!floating.m_nview.IsOwner())
                return;

            if (floating.GetComponent<Container>() == null)
                return;

            floating.m_body.WakeUp();

            float positionDelta = floating.m_body.position.y - (WaterLevel + floating.m_waterLevelOffset);
            if (positionDelta > 0 || !IsWaterSurfaceFrozen())
                return;

            floating.m_body.rotation = Quaternion.identity;
            floating.m_body.position = new Vector3(floating.m_body.position.x, WaterLevel + floating.m_waterLevelOffset + 0.1f, floating.m_body.position.z);
            floating.m_body.linearVelocity = Vector3.zero;
        }

        public static void CheckZDODatabase()
        {
            SeasonalWorldMaintenance.RequestWorldScan();
        }

        public bool CheckWaterVolumeForIceFloes(WaterVolume waterVolume) =>
            SeasonalIceFloes.CheckWaterVolume(waterVolume);

        public static float PowSquash(float x, float gamma = 0.5f) => Mathf.Pow(Mathf.Max(0f, x), gamma);

        public static float GetOceanDepthFactor(float value)
        {
            const float minDepth = 22f;
            const float maxDepth = 30f;
            const float minFactor = 0.8f;
            const float maxFactor = 1.3f;

            if (value <= minDepth)
                return minFactor;

            if (value >= maxDepth)
                return maxFactor;

            float t = (value - minDepth) / (maxDepth - minDepth);
            return minFactor + t * (maxFactor - minFactor);
        }

        public static bool IsInside(ZoneSystem.ClearArea area, Vector3 point, float radius) => Utils.DistanceXZ(area.m_center, point) < area.m_radius + radius;

        public static float GetFloeSize(GameObject gameObject)
        {
            Collider collider = gameObject.GetComponentInChildren<Collider>();
            if (collider)
            {
                bool enabled = collider.enabled;
                try
                {
                    collider.enabled = false;
                    collider.enabled = true;
                    return Mathf.Sqrt(collider.bounds.size.x * collider.bounds.size.x / 4 + collider.bounds.size.z * collider.bounds.size.z / 4);
                }
                finally
                {
                    collider.enabled = enabled;
                }
            }

            Renderer renderer = gameObject.GetComponentInChildren<Renderer>();
            if (renderer)
            {
                bool enabled = renderer.enabled;
                try
                {
                    renderer.enabled = false;
                    renderer.enabled = true;
                    return Mathf.Sqrt(renderer.bounds.size.x * renderer.bounds.size.x / 4 + renderer.bounds.size.z * renderer.bounds.size.z / 4);
                }
                finally
                {
                    renderer.enabled = enabled;
                }
            }

            return 5.8f;
        }

        internal static void RemoveObject(ZDO zdo, bool force = false)
        {
            if (zdo == null || !zdo.IsValid())
                return;

            if (!zdo.IsOwner())
            {
                if (!force && !ZNet.instance.IsServer())
                    return;

                zdo.SetOwner(ZDOMan.GetSessionID());
            }

            if (ZNetScene.instance.m_instances.TryGetValue(zdo, out ZNetView netView))
                ZNetScene.instance.Destroy(netView.gameObject);
            else
                ZDOMan.instance.DestroyZDO(zdo);
        }

        private static void LogFloeState(object log)
        {
            if (!logFloes.Value)
                return;

            LogInfo(log);
        }
    }

    [HarmonyPatch(typeof(Heightmap), nameof(Heightmap.GetBiomeColor), new[] { typeof(Biome) })]
    public static class Heightmap_GetBiomeColor_TerrainColor
    {
        public static bool overrideColor = false;

        public static bool overrideSeason = false;
        public static Season seasonOverride;

        private static Color GetColorWithoutOverride(Heightmap heightmap, float ix, float iy)
        {
            bool wasOverridden = overrideColor;
            overrideColor = false;
            try
            {
                return heightmap.GetBiomeColor(ix, iy);
            }
            finally
            {
                overrideColor = wasOverridden;
            }
        }

        private static Color GetColorWithoutOverride(Biome biome)
        {
            bool wasOverridden = overrideColor;
            overrideColor = false;
            try
            {
                return Heightmap.GetBiomeColor(biome);
            }
            finally
            {
                overrideColor = wasOverridden;
            }
        }

        private static Color GetColorWithSeasonOverride(Season season, Heightmap heightmap, float ix, float iy)
        {
            bool wasOverriddenColor = overrideColor;
            bool wasOverriddenSeason = overrideSeason;
            Season previousSeason = seasonOverride;

            overrideColor = true;
            overrideSeason = true;
            seasonOverride = season;
            try
            {
                return heightmap.GetBiomeColor(ix, iy);
            }
            finally
            {
                overrideSeason = wasOverriddenSeason;
                seasonOverride = previousSeason;
                overrideColor = wasOverriddenColor;
            }
        }

        private static Color GetColorWithSeasonOverride(Season season, Biome biome)
        {
            bool wasOverriddenColor = overrideColor;
            bool wasOverriddenSeason = overrideSeason;
            Season previousSeason = seasonOverride;

            overrideColor = true;
            overrideSeason = true;
            seasonOverride = season;
            try
            {
                return Heightmap.GetBiomeColor(biome);
            }
            finally
            {
                overrideSeason = wasOverriddenSeason;
                seasonOverride = previousSeason;
                overrideColor = wasOverriddenColor;
            }
        }

        public static Color GetOriginalColor(Heightmap heightmap, float ix, float iy) => GetColorWithoutOverride(heightmap, ix, iy);

        public static Color GetOriginalColor(Biome biome) => GetColorWithoutOverride(biome);

        public static Color GetSeasonalColor(Season season, Biome biome) => GetColorWithSeasonOverride(season, biome);

        public static Color GetSeasonalColor(Season season, Heightmap heightmap, float ix, float iy) => GetColorWithSeasonOverride(season, heightmap, ix, iy);

        public static bool HasBiomeOverride(Biome biome, Season season, out Biome overridedBiome)
        {
            overridedBiome = Biome.None;
            return SeasonState.seasonBiomeSettings.SeasonalBiomeColorOverride.TryGetValue(biome, out Dictionary<Season, Biome> overrideBiome)
                    && overrideBiome.TryGetValue(season, out overridedBiome);
        }

        [HarmonyPriority(Priority.First)]
        private static void Prefix(ref Biome biome, ref Biome __state)
        {
            __state = Biome.None;

            if (!overrideColor || !SeasonState.IsActive || !UseTextureControllers())
                return;

            if (HasBiomeOverride(biome, overrideSeason ? seasonOverride : seasonState.GetCurrentSeason(), out Biome overridedBiome))
            {
                __state = biome;
                biome = overridedBiome;
            }
        }

        [HarmonyPriority(Priority.First)]
        private static void Postfix(ref Biome biome, Biome __state)
        {
            if (__state == Biome.None || !overrideColor || !SeasonState.IsActive || !UseTextureControllers())
                return;

            biome = __state;
        }
    }

    [HarmonyPatch(typeof(Heightmap), nameof(Heightmap.GetBiomeColor), new[] { typeof(float), typeof(float) })]
    public static class Heightmap_GetBiomeColor_BiomesEdgeFix
    {
        [HarmonyPriority(Priority.First)]
        private static void Postfix(Heightmap __instance, float ix, float iy, ref Color __result)
        {
            if (!Heightmap_GetBiomeColor_TerrainColor.overrideColor || !SeasonState.IsActive || !UseTextureControllers())
                return;

            // Swamp-Plains and Swamp-Mistlands borders -> Blackforest
            if (plainsSwampBorderFix.Value && __instance.IsBiomeEdge() && 0f < __result.r && __result.r < 1f && 0f < __result.a && __result.a < 1f)
                __result = new Color(0, __result.g, __result.r, __result.a);

            // Fixed-season samples must not recursively apply the transition blend.
            if (Heightmap_GetBiomeColor_TerrainColor.overrideSeason)
                return;

            if (seasonState.GetCurrentDay() == seasonState.GetDaysInSeason() && lastDayTerrainFactor.Value != 0f)
                __result = Color.Lerp(__result, Heightmap_GetBiomeColor_TerrainColor.GetSeasonalColor(seasonState.GetNextSeason(), __instance, ix, iy), lastDayTerrainFactor.Value);
            else if (seasonState.GetCurrentDay() == 1 && firstDayTerrainFactor.Value != 0f)
                __result = Color.Lerp(__result, Heightmap_GetBiomeColor_TerrainColor.GetSeasonalColor(seasonState.GetPreviousSeason(), __instance, ix, iy), firstDayTerrainFactor.Value);
        }
    }

    [HarmonyPatch(typeof(Heightmap), nameof(Heightmap.RebuildRenderMesh))]
    public static class Heightmap_RebuildRenderMesh_TerrainColor
    {
        [HarmonyPriority(Priority.First)]
        private static void Prefix(ref bool __state)
        {
            __state = Heightmap_GetBiomeColor_TerrainColor.overrideColor;
            Heightmap_GetBiomeColor_TerrainColor.overrideColor = SeasonState.IsActive && UseTextureControllers();
        }

        private static void Finalizer(bool __state) => Heightmap_GetBiomeColor_TerrainColor.overrideColor = __state;
    }

    [HarmonyPatch(typeof(WaterVolume), nameof(WaterVolume.Awake))]
    public static class WaterVolume_Awake_WaterState
    {
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(WaterVolume __instance) => RegisterWaterVolume(__instance);
    }

    [HarmonyPatch(typeof(WaterVolume), nameof(WaterVolume.OnEnable))]
    public static class WaterVolume_OnEnable_WaterState
    {
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(WaterVolume __instance)
        {
            SeasonalIceFloes.OnWaterActivationChanged(__instance);
            if (!UseTextureControllers() || !SeasonState.IsActive)
                return;

            // Also covers objects whose Awake ran before the seasonal controller existed.
            RegisterWaterVolume(__instance);
            if (waterStates.TryGetValue(__instance, out WaterState state))
                UpdateWater(__instance, state);
        }
    }

    [HarmonyPatch(typeof(WaterVolume), nameof(WaterVolume.OnDisable))]
    public static class WaterVolume_OnDisable_WaterState
    {
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(WaterVolume __instance)
        {
            SeasonalIceFloes.OnWaterActivationChanged(__instance);
            // Restore tracked instances even if the current seasonal policy is disabled.
            if (waterStates.TryGetValue(__instance, out WaterState state))
                UpdateWater(__instance, state, revertState: true);
        }
    }

    [HarmonyPatch(typeof(WaterVolume), nameof(WaterVolume.OnDestroy))]
    public static class WaterVolume_OnDestroy_WaterState
    {
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(WaterVolume __instance) => UnregisterWaterVolume(__instance);
    }

    [HarmonyPatch(typeof(WaterVolume), nameof(WaterVolume.UpdateWaterTime))]
    public static class WaterVolume_UpdateWaterTime_WaterVariantControllerInit
    {
        [HarmonyPriority(Priority.Last)]
        private static void Postfix()
        {
            if (!UseTextureControllers())
                return;

            if (!SeasonState.IsActive)
                return;

            if (!IsWaterSurfaceFrozen())
                return;

            WaterVolume.s_waterTime = 0f;
        }
    }

    [HarmonyPatch(typeof(AudioMan), nameof(AudioMan.FindAverageOceanPoint))]
    public static class AudioMan_FindAverageOceanPoint_DisableOceanSounds
    {
        private static bool Prefix()
        {
            return !IsWaterSurfaceFrozen();
        }
    }

    [HarmonyPatch(typeof(FootStep), nameof(FootStep.GetGroundMaterial))]
    public static class FootStep_GetGroundMaterial_FrozenOceanFootstep
    {
        private static bool Prefix(Character character, ref FootStep.GroundMaterial __result)
        {
            if (character == null || character != Player.m_localPlayer)
                return true;

            if (!character.IsOnIce())
                return true;

            __result = Player.m_localPlayer.GetCurrentBiome() == Biome.Ocean ? FootStep.GroundMaterial.Snow : FootStep.GroundMaterial.Ice;
            return false;
        }
    }

    [HarmonyPatch(typeof(MusicMan), nameof(MusicMan.GetEnvironmentMusic))]
    public static class MusicMan_GetEnvironmentMusic_FrozenOceanNightMusic
    {
        const string frozenOceanMusic = "frozen ocean";
        private static MusicMan musicOwner;
        private static MusicMan.NamedMusic registeredMusic;
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<MusicMan.NamedMusic, object> releasedMusic = new System.Runtime.CompilerServices.ConditionalWeakTable<MusicMan.NamedMusic, object>();

        internal static bool WasReleased(MusicMan.NamedMusic music) => music != null && releasedMusic.TryGetValue(music, out _);

        internal static void ResetWorldState()
        {
            if (musicOwner != null && registeredMusic != null)
            {
                releasedMusic.GetValue(registeredMusic, _ => new object());
                musicOwner.m_music?.Remove(registeredMusic);
                int musicHash = frozenOceanMusic.GetStableHashCode();
                if (musicOwner.m_musicHashes != null
                    && musicOwner.m_musicHashes.TryGetValue(musicHash, out MusicMan.NamedMusic indexedMusic)
                    && ReferenceEquals(indexedMusic, registeredMusic))
                    musicOwner.m_musicHashes.Remove(musicHash);
            }

            registeredMusic = null;
            musicOwner = null;
        }

        private static void Postfix(MusicMan __instance, ref MusicMan.NamedMusic __result)
        {
            if (musicOwner != __instance)
            {
                musicOwner = __instance;
                registeredMusic = null;
            }

            int musicHash = frozenOceanMusic.GetStableHashCode();
            if (!enableNightMusicOnFrozenOcean.Value || !LocalPlayerIsOnFrozenOcean() || !EnvMan.IsNight())
            {
                if (registeredMusic != null)
                {
                    releasedMusic.GetValue(registeredMusic, _ => new object());
                    __instance.m_music.Remove(registeredMusic);
                    if (__instance.m_musicHashes.TryGetValue(musicHash, out MusicMan.NamedMusic indexedMusic) && ReferenceEquals(indexedMusic, registeredMusic))
                        __instance.m_musicHashes.Remove(musicHash);
                    registeredMusic = null;
                }
                return;
            }

            if (__result != null && __result.m_name == "home")
                return;

            MusicMan.NamedMusic frozenOcean = __instance.FindMusic(frozenOceanMusic);
            if (frozenOcean == null)
            {
                frozenOcean = __instance.m_music.Find(music => music.m_name == frozenOceanMusic && music.m_enabled && music.m_clips != null && music.m_clips.Length > 0 && music.m_clips[0] != null);
                if (frozenOcean != null)
                    __instance.m_musicHashes[musicHash] = frozenOcean;
            }
            if (frozenOcean == null)
            {
                MusicMan.NamedMusic intro = __instance.FindMusic("intro");
                if (intro != null)
                {
                    frozenOcean = JsonUtility.FromJson<MusicMan.NamedMusic>(JsonUtility.ToJson(intro));
                    frozenOcean.m_name = frozenOceanMusic;
                    frozenOcean.m_ambientMusic = true;
                    frozenOcean.m_loop = Settings.ContinousMusic;
                    frozenOcean.m_volume = 0.2f;
                    frozenOcean.m_fadeInTime = 10f;

                    __instance.m_music.Add(frozenOcean);
                    __instance.m_musicHashes[musicHash] = frozenOcean;
                    registeredMusic = frozenOcean;
                }
            }

            if (frozenOcean != null)
                __result = frozenOcean;
        }
    }

    [HarmonyPatch(typeof(EnvMan), nameof(EnvMan.SetEnv))]
    public static class EnvMan_SetEnv_FrozenOceanWindLoop
    {
        private struct AmbientLoopState
        {
            public bool Changed;
            public AudioClip Clip;
        }

        public static Dictionary<string, AudioClip> UsedAudioClips
        {
            get
            {
                _usedAudioClips.Clear();
                if (EnvMan.instance == null)
                    return _usedAudioClips;

                foreach (EnvSetup env in EnvMan.instance.m_environments)
                    if (env.m_ambientLoop != null && !_usedAudioClips.ContainsKey(env.m_ambientLoop.name))
                        _usedAudioClips.Add(env.m_ambientLoop.name, env.m_ambientLoop);

                return _usedAudioClips;
            }
        }

        private static readonly Dictionary<string, AudioClip> _usedAudioClips = new Dictionary<string, AudioClip>();

        internal static void ResetWorldState() => _usedAudioClips.Clear();

        private static void Prefix(EnvSetup env, ref AmbientLoopState __state)
        {
            __state = default;
            if (!LocalPlayerIsOnFrozenOcean() || env == null)
                return;

            Dictionary<string, AudioClip> audioClips = UsedAudioClips;
            if (!audioClips.TryGetValue("Amb_DeepNorth_Loop_01", out AudioClip coldLoop))
                return;
            if (audioClips.TryGetValue("Wind_BlowingLoop3", out AudioClip blowingLoop) && env.m_ambientLoop == blowingLoop)
                return;

            __state.Changed = true;
            __state.Clip = env.m_ambientLoop;
            env.m_ambientLoop = coldLoop;
        }

        private static void Finalizer(EnvSetup env, AmbientLoopState __state)
        {
            if (__state.Changed)
                env.m_ambientLoop = __state.Clip;
        }
    }

    [HarmonyPatch(typeof(BaseAI), nameof(BaseAI.CanSenseTarget), new[] { typeof(Character), typeof(bool) })]
    public static class BaseAI_CanSenseTarget_FrozenOceanSerpent
    {
        private static bool Prefix(BaseAI __instance, Character target, ref bool __result)
        {
            if (__instance is MonsterAI serpent && MonsterAI_UpdateTarget_FrozenOceanSerpent.IsBlockedTarget(serpent, target))
            {
                __result = false;
                return false;
            }
            return true;
        }
    }

    // FindEnemy's HuntPlayer fallback bypasses CanSenseTarget.
    [HarmonyPatch(typeof(BaseAI), nameof(BaseAI.FindEnemy))]
    public static class BaseAI_FindEnemy_FrozenOceanSerpent
    {
        private static void Postfix(BaseAI __instance, ref Character __result)
        {
            if (__result && __instance is MonsterAI serpent &&
                MonsterAI_UpdateTarget_FrozenOceanSerpent.IsBlockedTarget(serpent, __result))
                __result = null;
        }
    }

    [HarmonyPatch(typeof(MonsterAI), nameof(MonsterAI.UpdateTarget))]
    public static class MonsterAI_UpdateTarget_FrozenOceanSerpent
    {
        private static readonly int s_serpentPrefab = "Serpent".GetStableHashCode();

        private static bool IsFrozenSerpent(MonsterAI ai) =>
            IsWaterSurfaceFrozen() && ai.m_nview.IsValid() &&
            ai.m_nview.GetZDO().GetPrefab() == s_serpentPrefab;

        internal static bool IsBlockedTarget(MonsterAI ai, Character target) =>
            target && IsFrozenSerpent(ai) && target.transform.position.y > WaterLevel;

        private static bool ClearTargetsAboveIce(MonsterAI ai)
        {
            float iceLevel = WaterLevel;
            bool cleared = false;
            if (ai.m_targetCreature && ai.m_targetCreature.transform.position.y > iceLevel)
            {
                ai.m_targetCreature = null;
                cleared = true;
            }
            if (ai.m_targetStatic && ai.m_targetStatic.transform.position.y > iceLevel)
            {
                ai.m_targetStatic = null;
                cleared = true;
            }
            if (cleared)
            {
                if (!ai.m_targetCreature)
                    ai.SetTargetInfo(ZDOID.None);
                if (!ai.m_targetCreature && !ai.m_targetStatic)
                    ai.SetAlerted(false);
            }
            return cleared;
        }

        private static void Prefix(MonsterAI __instance)
        {
            if (IsFrozenSerpent(__instance))
                ClearTargetsAboveIce(__instance);
        }

        private static void Postfix(MonsterAI __instance, ref bool canHearTarget, ref bool canSeeTarget)
        {
            if (IsFrozenSerpent(__instance) && ClearTargetsAboveIce(__instance))
            {
                canHearTarget = false;
                canSeeTarget = false;
            }
        }
    }

    [HarmonyPatch(typeof(Leviathan), nameof(Leviathan.Awake))]
    public static class Leviathan_Awake_FrozenOceanLeviathan
    {
        private static void Postfix(Leviathan __instance)
        {
            if (IsWaterSurfaceFrozen() && !IsIgnoredPosition(__instance.transform.position))
                Leviathan_FixedUpdate_FrozenOceanLeviathan.Submerge(__instance);
        }
    }

    [HarmonyPatch(typeof(Leviathan), nameof(Leviathan.FixedUpdate))]
    public static class Leviathan_FixedUpdate_FrozenOceanLeviathan
    {
        internal static void Submerge(Leviathan leviathan)
        {
            if (!leviathan || !leviathan.m_body || !leviathan.m_nview ||
                !leviathan.m_nview.IsValid() || !ZoneSystem.instance)
                return;

            ZDO zdo = leviathan.m_nview.GetZDO();
            bool isOwner = leviathan.m_nview.IsOwner();
            if (!isOwner && zdo.GetOwner() != 0L)
                return;

            // Use the stable frozen-water level even before distant water volumes load.
            Vector3 position = leviathan.m_body.position;
            position.y = WaterLevel - _winterWaterSurfaceOffset - 5f;
            if (leviathan.m_body.position.y != position.y)
                leviathan.m_body.position = position;

            if (!isOwner)
            {
                // ZSyncTransform.ClientSync would otherwise restore the unowned ZDO's
                // original surface height. This is local only: no ownership or revision.
                Vector3 zdoPosition = zdo.GetPosition();
                if (zdoPosition.y != position.y)
                {
                    zdoPosition.y = position.y;
                    zdo.SetPosition(zdoPosition);
                }
            }
        }

        private static bool Prefix(Leviathan __instance)
        {
            if (IsIgnoredPosition(__instance.transform.position) || !IsWaterSurfaceFrozen())
                return true;

            Submerge(__instance);
            return false;
        }
    }

    [HarmonyPatch(typeof(Leviathan), nameof(Leviathan.OnHit))]
    public static class Leviathan_OnHit_FrozenOceanLeviathan
    {
        private static bool Prefix(Leviathan __instance)
        {
            return IsIgnoredPosition(__instance.transform.position) || !IsWaterSurfaceFrozen();
        }
    }

    [HarmonyPatch(typeof(Player), nameof(Player.TeleportTo))]
    public static class Player_TeleportTo_FrozenOceanMinimapTeleportation
    {
        private static void Postfix(bool __result, ref Vector3 ___m_teleportTargetPos)
        {
            if (!__result)
                return;

            if (!IsWaterSurfaceFrozen())
                return;

            if (___m_teleportTargetPos.y == 0)
                ___m_teleportTargetPos = new Vector3(___m_teleportTargetPos.x, ___m_teleportTargetPos.y + WaterLevel, ___m_teleportTargetPos.z);
        }
    }

    [HarmonyPatch]
    public static class WaterVolume_CalcWave_FrozenOceanNoWaves
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(WaterVolume), nameof(WaterVolume.CalcWave),
                new[] { typeof(Vector3), typeof(float), typeof(float), typeof(float), typeof(float) });
            yield return AccessTools.Method(typeof(WaterVolume), nameof(WaterVolume.CalcWave),
                new[] { typeof(Vector3), typeof(float), typeof(Vector4), typeof(float), typeof(float), typeof(float) });
        }

        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
        {
            // Read the existing policy directly. Thawed water never calls a Seasons helper.
            // Keep this gate outside the original labels and exception regions.
            Label native = generator.DefineLabel();
            yield return new CodeInstruction(OpCodes.Ldsfld,
                AccessTools.Field(typeof(ZoneSystemVariantController), "s_freezeStatus"));
            yield return new CodeInstruction(OpCodes.Ldc_R4, 1f);
            yield return new CodeInstruction(OpCodes.Bne_Un, native);
            yield return new CodeInstruction(OpCodes.Ldc_R4, 0f);
            yield return new CodeInstruction(OpCodes.Ret);
            CodeInstruction entry = new CodeInstruction(OpCodes.Nop);
            entry.labels.Add(native);
            yield return entry;
            foreach (CodeInstruction instruction in instructions)
                yield return instruction;
        }
    }

    [HarmonyPatch(typeof(Ship), nameof(Ship.Start))]
    public static class Ship_Start_FrozenOceanShip
    {
        private static void Postfix(Ship __instance)
        {
            __instance.StartCoroutine(CheckIfShipBelowSurface(__instance));
        }
    }

    [HarmonyPatch(typeof(Character), nameof(Character.Awake))]
    public static class Character_Awake_FrozenOceanCharacter
    {
        private static void Postfix(Character __instance)
        {
            if (!IsWaterSurfaceFrozen())
                return;

            CheckIfCharacterBelowSurface(__instance);
        }
    }

    [HarmonyPatch(typeof(ItemDrop), nameof(ItemDrop.OnPlayerDrop))]
    public static class ItemDrop_OnPlayerDrop_FrozenOceanFish
    {
        private static void Postfix(ItemDrop __instance)
        {
            MarkPlayerDroppedFish(__instance);
        }
    }

    [HarmonyPatch(typeof(Fish), nameof(Fish.Start))]
    public static class Fish_Start_FrozenOcean
    {
        private static void Postfix(Fish __instance)
        {
            if (!IsWaterSurfaceFrozen())
                return;

            Instance?.StartCoroutine(CheckSingleFishPosition(__instance));
        }
    }

    [HarmonyPatch(typeof(Fish), nameof(Fish.SetVisible))]
    public static class Fish_SetVisible_CheckPositionIfBecameVisible
    {
        private static void Prefix(Fish __instance, ref bool __state) => __state = __instance.m_lodVisible;

        private static void Postfix(Fish __instance, bool __state)
        {
            if (!IsWaterSurfaceFrozen() || __instance.m_lodGroup == null || __state == __instance.m_lodVisible || !__instance.m_lodVisible)
                return;

            Instance?.StartCoroutine(CheckSingleFishPosition(__instance));
        }
    }

    [HarmonyPatch(typeof(Fish), nameof(Fish.ConsiderJump))]
    public static class Fish_ConsiderJump_FrozenOceanFishNoJumps
    {
        private static void Prefix(ref float ___m_JumpHeightStrength, ref float? __state)
        {
            __state = null;
            if (!IsWaterSurfaceFrozen())
                return;

            __state = ___m_JumpHeightStrength;
            ___m_JumpHeightStrength = 0f;
        }

        private static void Finalizer(ref float ___m_JumpHeightStrength, float? __state)
        {
            if (__state.HasValue)
                ___m_JumpHeightStrength = __state.Value;
        }
    }

    [HarmonyPatch(typeof(Fish), nameof(Fish.CustomFixedUpdate))]
    public static class Fish_CustomFixedUpdate_CheckPosition
    {
        private static void Postfix(Fish __instance)
        {
            if (!IsWaterSurfaceFrozen())
                return;

            if (__instance.m_lodVisible)
                return;

            if (ShouldThrottleFishIceCheck(__instance))
                return;

            CheckIfFishAboveSurface(__instance);
        }
    }

    [HarmonyPatch(typeof(ZoneSystem), nameof(ZoneSystem.IsBlocked))]
    public static class ZoneSystem_IsBlocked_VegetationPlacing
    {
        private static bool Prefix(Vector3 p, int ___m_blockRayMask, ref bool __result)
        {
            if (!UseTextureControllers())
                return true;

            if (!SeasonState.IsActive)
                return true;

            if (!IsWaterSurfaceFrozen())
                return true;

            Vector3 origin = p;
            origin.y += 2000f;
            int num = Physics.RaycastNonAlloc(origin, Vector3.down, Instance.rayHits, 10000f, ___m_blockRayMask);
            __result = false;
            for (int i = 0; i < num; i++)
            {
                if (Instance.rayHits[i].collider != null && Instance.rayHits[i].collider.name == _iceSurfaceName)
                    continue;
                
                __result = true;
                break;
            }

            return false;
        }
    }

    [HarmonyPatch(typeof(Ship), nameof(Ship.CustomFixedUpdate))]
    public static class Ship_CustomFixedUpdate_FrozenShip
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
        {
            List<CodeInstruction> codes = new List<CodeInstruction>(instructions);
            var bodyField = AccessTools.Field(typeof(Ship), nameof(Ship.m_body));
            var centerGetter = AccessTools.PropertyGetter(typeof(Rigidbody), nameof(Rigidbody.worldCenterOfMass));
            var skipPhysics = AccessTools.Method(typeof(ZoneSystemVariantController), nameof(ShouldSkipFrozenShipPhysics));
            for (int i = 2; i < codes.Count; ++i)
            {
                if (!codes[i].Calls(centerGetter) || codes[i - 1].opcode != OpCodes.Ldfld
                    || !Equals(codes[i - 1].operand, bodyField) || codes[i - 2].opcode != OpCodes.Ldarg_0)
                    continue;

                // In 1.0.15 this is the beginning of the buoyancy/force/damping tail.
                // Controls, sail/rudder visuals, damage and speed bookkeeping stay native.
                int physicsStart = i - 2;
                Label continuePhysics = generator.DefineLabel();
                CodeInstruction checkShip = new CodeInstruction(OpCodes.Ldarg_0);
                checkShip.labels.AddRange(codes[physicsStart].labels);
                codes[physicsStart].labels.Clear();
                codes[physicsStart].labels.Add(continuePhysics);
                codes.InsertRange(physicsStart, new[]
                {
                    checkShip,
                    new CodeInstruction(OpCodes.Call, skipPhysics),
                    new CodeInstruction(OpCodes.Brfalse, continuePhysics),
                    new CodeInstruction(OpCodes.Ret)
                });
                return codes;
            }

            throw new InvalidOperationException("Could not locate Ship.CustomFixedUpdate physics boundary for frozen ships.");
        }

        private static void Prefix(Ship __instance, ref float ___m_disableLevel, ref float? __state)
        {
            __state = null;
            CheckShipOwnership(__instance);
            if (!UseTextureControllers())
                return;

            if (!SeasonState.IsActive)
                return;

            if (!IsWaterSurfaceFrozen())
                return;

            __state = ___m_disableLevel;

            ___m_disableLevel -= _winterWaterSurfaceOffset;
        }

        private static void Finalizer(ref float ___m_disableLevel, float? __state)
        {
            if (__state.HasValue)
                ___m_disableLevel = __state.Value;
        }
    }

    [HarmonyPatch(typeof(ZoneSystem), nameof(ZoneSystem.GetGroundHeight), new Type[] { typeof(Vector3) })]
    public static class ZoneSystem_GetGroundHeight_CheckForIceSurface
    {
        public static bool checkForIceSurface = false;
        public static int s_terrainRayMask = 0;

        private static bool Prefix(Vector3 p, ref float __result)
        {
            if (!checkForIceSurface)
                return true;

            checkForIceSurface = false;

            if (s_terrainRayMask == 0)
                s_terrainRayMask = LayerMask.GetMask("terrain", "Default");

            __result = p.y;

            Vector3 origin = p;
            origin.y = 6000f;
            int num = Physics.RaycastNonAlloc(origin, Vector3.down, Instance.rayHits, 10000f, s_terrainRayMask);

            float height = 0;
            for (int i = 0; i < num; i++)
            {
                RaycastHit raycastHit = Instance.rayHits[i];
                if (raycastHit.collider.gameObject.layer == 0 && raycastHit.collider.name == _iceSurfaceName)
                    height = Mathf.Max(raycastHit.point.y, height);
                else if (raycastHit.collider.gameObject.layer == 11)
                    height = Mathf.Max(raycastHit.point.y, height);
            }

            if (height > 0)
                __result = height;

            return false;
        }
    }

    [HarmonyPatch(typeof(TombStone), nameof(TombStone.PositionCheck))]
    public static class TombStone_PositionCheck_FrozenSurfaceCheck
    {
        private static void Prefix(ref bool __state)
        {
            __state = ZoneSystem_GetGroundHeight_CheckForIceSurface.checkForIceSurface;
            if (UseTextureControllers() && SeasonState.IsActive && IsWaterSurfaceFrozen())
                ZoneSystem_GetGroundHeight_CheckForIceSurface.checkForIceSurface = true;
        }

        private static void Finalizer(bool __state) => ZoneSystem_GetGroundHeight_CheckForIceSurface.checkForIceSurface = __state;
    }

    [HarmonyPatch(typeof(Player), nameof(Player.UpdateBiome))]
    public static class Player_UpdateBiome_OnBiomeChange
    {
        private static void Prefix(Player __instance, ref Biome __state)
        {
            __state = Biome.None;

            if (!UseTextureControllers())
                return;

            if (__instance != Player.m_localPlayer)
                return;

            if (!SeasonState.IsActive)
                return;

            __state = __instance.GetCurrentBiome();
        }

        private static void Postfix(Player __instance, Biome __state)
        {
            if (__instance == Player.m_localPlayer && SeasonState.IsActive && UseTextureControllers())
                seasonState.OnBiomeChange(__state, __instance.GetCurrentBiome());
        }
    }

    [HarmonyPatch(typeof(Heightmap), nameof(Heightmap.RebuildRenderMesh))]
    public static class Heightmap_RebuildRenderMesh_UpdateProtectedHmap
    {
        private static void Postfix(Heightmap __instance)
        {
            if (!UseTextureControllers())
                return;

            if (!SeasonState.IsActive)
                return;

            if (IsProtectedHeightmap(__instance))
                UpdateTerrainColor(__instance);
        }
    }

    [HarmonyPatch(typeof(EnvMan), nameof(EnvMan.Awake))]
    public static class EnvMan_Awake_GetWorldEdge
    {
        [HarmonyPriority(Priority.Last)]
        [HarmonyAfter("expand_world_size")]
        private static void Postfix(EnvMan __instance)
        {
            var water = __instance.transform.Find("WaterPlane").Find("watersurface");
            Material waterMaterial = water.GetComponent<MeshRenderer>().sharedMaterial;
            s_waterEdge = waterMaterial.GetFloat("_WaterEdge");
            s_waterEdgeLocalPlayerState = false;
        }
    }

    [HarmonyPatch(typeof(Player), nameof(Player.OnSpawned))]
    public static class Player_OnSpawned_CheckForEdgePosition
    {
        private static void Postfix(Player __instance)
        {
            if (Player.m_localPlayer != __instance)
                return;

            bool outside = IsBeyondWorldEdge(__instance.transform.position, FrozenWaterEdgeOffset);
            if (s_waterEdgeLocalPlayerState != outside)
            {
                s_waterEdgeLocalPlayerState = outside;
                UpdateWaterState();
            }
        }
    }

    [HarmonyPatch(typeof(Player), nameof(Player.EdgeOfWorldKill))]
    public static class Player_EdgeOfWorldKill_CheckForEdgePosition
    {
        private static void Postfix(Player __instance)
        {
            if (Player.m_localPlayer != __instance)
                return;

            if (__instance.IsDead())
                return;

            if (s_waterEdgeLocalPlayerState != (s_waterEdgeLocalPlayerState = IsBeyondWorldEdge(__instance.transform.position, FrozenWaterEdgeOffset)))
                UpdateWaterState(); 
        }
    }

    [HarmonyPatch(typeof(DropOnDestroyed), nameof(DropOnDestroyed.OnDestroyed))]
    public static class DropOnDestroyed_OnDestroyed_PreventDropFromFloes
    {
        private static bool Prefix(DropOnDestroyed __instance)
        {
            string prefab = Utils.GetPrefabName(__instance.gameObject);
            if (prefab != _iceFloeName && prefab != SeasonalIceFloes.ShoreIceName)
                return true;

            ZNetView nview = __instance.GetComponent<ZNetView>();
            if (nview == null || !nview.IsValid())
                return true;

            int watermark = prefab == _iceFloeName ? SeasonsVars.s_iceFloeWatermark : SeasonsVars.s_shoreIceWatermark;
            return !nview.GetZDO().GetBool(watermark, false);
        }
    }
}
