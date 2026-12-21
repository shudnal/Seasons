using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HarmonyLib;
using ConditionalConfigSync;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using static Terminal;

namespace Seasons
{
    [BepInPlugin(pluginID, pluginName, pluginVersion)]
    [BepInDependency("_shudnal.ConditionalConfigSync", BepInDependency.DependencyFlags.HardDependency)]
    [BepInIncompatibility("RustyMods.Seasonality")]
    [BepInIncompatibility("TastyChickenLegs.LongerDays")]
    [BepInDependency(Compatibility.EpicLootCompat.GUID, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(Compatibility.MarketplaceCompat.GUID, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(Compatibility.EWDCompat.GUID, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(Compatibility.MyLittleUICompat.GUID, BepInDependency.DependencyFlags.SoftDependency)]
    public class Seasons : BaseUnityPlugin
    {
        public const string pluginID = "shudnal.Seasons";
        public const string pluginName = "Seasons";
        public const string pluginVersion = "1.12.0";

        private readonly Harmony harmony = new Harmony(pluginID);

        internal static readonly ConfigSync configSync = new ConfigSync(pluginID) { DisplayName = pluginName, CurrentVersion = pluginVersion, MinimumRequiredVersion = pluginVersion, ModRequired = true };

        private static ConfigEntry<bool> configLocked;
        private static ConfigEntry<bool> loggingEnabled;
        public static ConfigEntry<long> dayLengthSec;
        public static ConfigEntry<bool> enableLoadingTips;
        public static ConfigEntry<bool> preventLookVectorConsoleSpam;

        public static ConfigEntry<CacheFormat> cacheStorageFormat;
        public static ConfigEntry<bool> logTime;
        public static ConfigEntry<bool> logFloes;
        public static ConfigEntry<bool> logControllersTime;
        public static ConfigEntry<bool> plainsSwampBorderFix;
        public static ConfigEntry<bool> hideStoneFenceMossUnderRoof;
        public static ConfigEntry<bool> frozenKarvePositionFix;
        public static ConfigEntry<float> lastDayTerrainFactor;
        public static ConfigEntry<float> firstDayTerrainFactor;
        public static ConfigEntry<bool> runTextureCachingSync;

        public static ConfigEntry<bool> overrideSeason;
        public static ConfigEntry<Season> seasonOverrided;
        public static ConfigEntry<bool> overrideSeasonDay;
        public static ConfigEntry<int> seasonDayOverrided;

        public static ConfigEntry<bool> controlEnvironments;
        public static ConfigEntry<bool> controlRandomEvents;
        public static ConfigEntry<bool> controlLightings;
        public static ConfigEntry<bool> controlStats;
        public static ConfigEntry<bool> controlMinimap;
        public static ConfigEntry<bool> controlYggdrasil;
        public static ConfigEntry<bool> controlTraders;
        public static ConfigEntry<bool> controlGrass;
        public static ConfigEntry<bool> enableTreeRegrowth;
        public static ConfigEntry<bool> controlWoodDrops;
        public static ConfigEntry<bool> controlMeatDrops;
        public static ConfigEntry<bool> controlFoodConsumption;
        public static ConfigEntry<bool> controlStaminaConsumption;
        public static ConfigEntry<bool> controlRestedDuration;
        public static ConfigEntry<bool> controlFuelConsumption;
        public static ConfigEntry<bool> controlBeehiveProduction;
        public static ConfigEntry<bool> controlSapCollection;
        public static ConfigEntry<bool> controlLivestockProcreation;

        public static ConfigEntry<bool> controlNightLength;
        public static ConfigEntry<bool> controlWindIntensity;
        public static ConfigEntry<bool> enableTorchWarmth;

        public static ConfigEntry<bool> customTextures;

        public static ConfigEntry<bool> showCurrentSeasonBuff;
        public static ConfigEntry<TimerFormat> seasonsTimerFormat;
        public static ConfigEntry<string> fuzzySeasonTimerStages;
        public static ConfigEntry<bool> hideSecondsInTimer;
        public static ConfigEntry<bool> showCurrentSeasonInRaven;
        public static ConfigEntry<TimerFormat> seasonsTimerFormatInRaven;
        public static ConfigEntry<bool> overrideNewDayMessagesOnSeasonStartEnd;
        public static ConfigEntry<bool> showFuzzySeasonPeriodOnMorning;
        public static ConfigEntry<bool> showFuzzyAsSecondMorningLine;
        public static ConfigEntry<bool> showFuzzyOnlyWhenPeriodChanges;

        public static ConfigEntry<bool> disableBloomInWinter;
        public static ConfigEntry<bool> enableSeasonalItems;
        public static ConfigEntry<bool> preventDeathFromFreezing;
        public static ConfigEntry<bool> freezingSwimmingInWinter;
        public static ConfigEntry<bool> seasonalStatsOutdoorsOnly;
        public static ConfigEntry<bool> changeSeasonOnlyAfterSleep;
        public static ConfigEntry<bool> pickablesPerishInWinter;
        public static ConfigEntry<int> cropsDiesAfterSetDayInWinter;
        public static ConfigEntry<string> cropsToSurviveInWinter;
        public static ConfigEntry<string> cropsToControlGrowth;
        public static ConfigEntry<string> woodListToControlDrop;
        public static ConfigEntry<string> meatListToControlDrop;
        public static ConfigEntry<bool> shieldGeneratorProtection;
        public static ConfigEntry<bool> shieldGeneratorOnlyWinter;
        public static ConfigEntry<bool> fireHeatProtectsFromPerish;
        public static ConfigEntry<bool> gettingWetInWinterCausesCold;
        public static ConfigEntry<bool> changeNightLengthGradually;
        public static ConfigEntry<bool> disableTorchWarmthInInterior;
        public static ConfigEntry<bool> summerHeatAddsExtraWarmCloth;
        public static ConfigEntry<bool> gettingWetInMountainsCausesCold;
        public static ConfigEntry<bool> wearing2WarmPiecesPreventsWetCold;
        public static ConfigEntry<bool> mountainInWinterRequires2WarmPieces;
        public static ConfigEntry<float> chanceToProduceACropInWinter;
        public static ConfigEntry<float> secondsToFreezeForCropInWinter;
        public static ConfigEntry<bool> cultivatedGroundTurnsIntoDirtInWinter;

        public static ConfigEntry<bool> enableSeasonalSnow;
        public static ConfigEntry<bool> showSnowDiagnosticsOnHover;
        public static ConfigEntry<Vector2> seasonalSnowBuildup;
        public static ConfigEntry<Vector2> reducedSeasonalSnowBuildup;
        public static ConfigEntry<float> seasonalSnowAccumulationSpeed;
        public static ConfigEntry<float> seasonalSnowHeatSourceMeltMultiplier;
        public static ConfigEntry<Vector2> seasonalSnowHeatDistanceMultipliers;
        public static ConfigEntry<float> seasonalSnowHeatSourceCheckDistance;
        public static ConfigEntry<float> seasonalSnowSelfHeatMultiplier;
        public static ConfigEntry<float> seasonalSnowInteractiveObjectMeltMultiplier;
        public static ConfigEntry<float> seasonalSnowLeakyPieceMeltMultiplier;
        public static ConfigEntry<float> seasonalSnowRoofPieceMeltMultiplier;
        public static ConfigEntry<float> seasonalSnowCoveredPieceMeltMultiplier;
        public static ConfigEntry<float> seasonalSnowFootstepReduction;
        public static ConfigEntry<bool> seasonalSnowFootstepsCanClear;

        public static ConfigEntry<bool> enableFrozenWater;
        public static ConfigEntry<Vector2> waterFreezesInWinterDays;
        public static ConfigEntry<bool> enableIceFloes;
        public static ConfigEntry<Vector2> iceFloesInWinterDays;
        public static ConfigEntry<bool> enableInlandShoreIce;
        public static ConfigEntry<Vector2> inlandShoreIceInWinterDays;
        public static ConfigEntry<bool> enableNightMusicOnFrozenOcean;
        public static ConfigEntry<float> frozenOceanSlipperiness;
        public static ConfigEntry<bool> frozenOceanSlidingEnabled;
        public static ConfigEntry<bool> frozenOceanUseVanillaSlippingPlayers;
        public static ConfigEntry<bool> frozenOceanUseVanillaSlippingCreatures;
        public static ConfigEntry<float> frozenOceanSlidingSpeedMultiplier;
        public static ConfigEntry<float> frozenOceanSlidingAcceleration;
        public static ConfigEntry<float> frozenOceanSlidingSteering;
        public static ConfigEntry<float> frozenOceanSlidingBraking;
        public static ConfigEntry<float> frozenOceanSlidingCoasting;
        public static ConfigEntry<float> frozenOceanSlidingMinimumSpeed;
        public static ConfigEntry<float> frozenOceanSlidingFriction;
        public static ConfigEntry<bool> showSlidingDiagnosticsOnHover;
        public static ConfigEntry<bool> frozenOceanGlidingEnabled;
        public static ConfigEntry<float> frozenOceanGlidingRunUpTime;
        public static ConfigEntry<float> frozenOceanGlidingRunUpSpeed;
        public static ConfigEntry<float> frozenOceanGlidingRunUpAngle;
        public static ConfigEntry<float> frozenOceanGlidingSpeedBonus;
        public static ConfigEntry<float> frozenOceanGlidingChargeTime;
        public static ConfigEntry<float> frozenOceanGlidingReleaseGrace;
        public static ConfigEntry<float> frozenOceanGlidingAccelerationDuration;
        public static ConfigEntry<float> frozenOceanGlidingBonusDuration;
        public static ConfigEntry<float> frozenOceanGlidingCoastDuration;
        public static ConfigEntry<float> frozenOceanGlidingEndSpeed;
        public static ConfigEntry<float> frozenOceanGlidingAnimationBonus;
        public static ConfigEntry<bool> frozenOceanGlidingFovEnabled;
        public static ConfigEntry<float> frozenOceanGlidingMaxFov;
        public static ConfigEntry<float> frozenOceanGlidingTurnSpeed;
        public static ConfigEntry<float> frozenOceanGlidingTurnLoss;
        public static ConfigEntry<float> frozenOceanGlidingWindSpeed;
        public static ConfigEntry<float> frozenOceanGlidingWindDeceleration;
        public static ConfigEntry<float> frozenOceanGlidingWindLateral;
        public static ConfigEntry<float> frozenOceanGlidingFriction;
        public static ConfigEntry<float> frozenOceanSlidingInputDeadZone;
        public static ConfigEntry<bool> placeShipAboveFrozenOcean;
        public static ConfigEntry<bool> placeFloatingContainersAboveFrozenOcean;
        public static ConfigEntry<float> iceFloesHealth;

        public static ConfigEntry<string> summerHeatCoolingFoods;
        public static ConfigEntry<bool> summerHeatEnabled;
        public static ConfigEntry<Vector2> summerHeatDays;
        public static ConfigEntry<float> summerHeatTimeToMax;
        public static ConfigEntry<float> summerHeatGreenThreshold;
        public static ConfigEntry<float> summerHeatNeutralThreshold;
        public static ConfigEntry<float> summerHeatMaxThreshold;
        public static ConfigEntry<float> summerHeatNightFactor;
        public static ConfigEntry<float> summerHeatZoneHysteresis;
        public static ConfigEntry<float> summerHeatGreenFadeWidth;
        public static ConfigEntry<float> summerHeatRedRampWidth;
        public static ConfigEntry<float> summerHeatMaxOverflow;
        public static ConfigEntry<bool> summerHeatWorldHazeEnabled;
        public static ConfigEntry<bool> summerHeatPersonalDistortionEnabled;
        public static ConfigEntry<bool> summerHeatDamageEnabled;
        public static ConfigEntry<float> summerHeatDamageTickInterval;
        public static ConfigEntry<float> summerHeatDamageHealthPerTickMinHealthPercentage;
        public static ConfigEntry<float> summerHeatDamageHealthPerTick;
        public static ConfigEntry<HitData.HitType> summerHeatDamageHitType;
        public static ConfigEntry<bool> summerHeatDamageMaxOnly;
        public static ConfigEntry<float> summerHeatStaminaUseMultiplier;
        public static ConfigEntry<float> summerHeatAdrenalineMultiplier;
        public static ConfigEntry<float> summerHeatHealthRegenMultiplier;
        public static ConfigEntry<float> summerHeatStaminaRegenMultiplier;
        public static ConfigEntry<float> summerHeatEitrRegenMultiplier;
        public static ConfigEntry<string> summerHeatNonSunnyEnvironments;
        public static ConfigEntry<SummerHeatStatusEffectDisplay> summerHeatStatusEffectDisplay;
        public static ConfigEntry<bool> summerHeatRavenTechnicalInfo;
        public static ConfigEntry<SummerHeatDisplayMode> summerHeatDisplayMode;
        public static ConfigEntry<SummerHeatBarTagMode> summerHeatBarTagMode;
        public static ConfigEntry<int> summerHeatBarSegments;
        public static ConfigEntry<string> summerHeatBarSymbol;
        public static ConfigEntry<float> summerHeatBarMinBrightness;
        public static ConfigEntry<float> summerHeatBarMaxBrightness;
        public static ConfigEntry<Color> summerHeatBarBonusColor;
        public static ConfigEntry<Color> summerHeatBarNeutralColor;
        public static ConfigEntry<Color> summerHeatBarPenaltyColor;
        public static ConfigEntry<Color> summerHeatBarMaxColor;
        public static ConfigEntry<bool> summerHeatInstantHeatSources;
        public static ConfigEntry<bool> summerHeatCampFireAddsHeat;
        public static ConfigEntry<bool> summerHeatEncumberedAddsHeat;
        public static ConfigEntry<float> summerHeatWindEffectPercent;
        public static ConfigEntry<float> summerHeatNoonEffectPercent;
        public static ConfigEntry<bool> summerHeatArmorHeatEnabled;
        public static ConfigEntry<string> summerHeatOpenHelmetItems;
        public static ConfigEntry<string> summerHeatBareHeadHairItems;
        public static ConfigEntry<string> summerHeatLightCloakItems;
        public static ConfigEntry<string> summerHeatOpenChestItems;
        public static ConfigEntry<string> summerHeatOpenLegItems;
        public static ConfigEntry<float> summerHeatUncoveredHeadSunHeating;
        public static ConfigEntry<float> summerHeatUncoveredHeadShadeCooling;
        public static ConfigEntry<float> summerHeatOpenHelmetHeating;
        public static ConfigEntry<float> summerHeatClosedHelmetHeating;
        public static ConfigEntry<float> summerHeatClosedHelmetCoolingPenalty;
        public static ConfigEntry<float> summerHeatNoCloakHeatingReduction;
        public static ConfigEntry<float> summerHeatNoCloakCoolingBonus;
        public static ConfigEntry<float> summerHeatLightCloakHeatingReduction;
        public static ConfigEntry<float> summerHeatLightCloakCoolingBonus;
        public static ConfigEntry<float> summerHeatCloakHeating;
        public static ConfigEntry<float> summerHeatColdCloakHeating;
        public static ConfigEntry<float> summerHeatColdCloakCoolingPenalty;
        public static ConfigEntry<float> summerHeatEmptyArmorSlotHeatingReduction;
        public static ConfigEntry<float> summerHeatEmptyArmorSlotCoolingBonus;
        public static ConfigEntry<float> summerHeatOpenArmorHeatingReduction;
        public static ConfigEntry<float> summerHeatOpenArmorCoolingBonus;
        public static ConfigEntry<float> summerHeatClosedArmorHeating;
        public static ConfigEntry<float> summerHeatColdArmorHeating;
        public static ConfigEntry<float> summerHeatColdArmorCoolingPenalty;

        public static ConfigEntry<float> grassDefaultPatchSize;
        public static ConfigEntry<float> grassDefaultAmountScale;
        public static ConfigEntry<string> grassToControlSize;
        public static ConfigEntry<float> grassSizeDefaultScaleMin;
        public static ConfigEntry<float> grassSizeDefaultScaleMax;

        public static ConfigEntry<bool> showFadeOnSeasonChange;
        public static ConfigEntry<float> fadeOnSeasonChangeDuration;

        public static ConfigEntry<StationHover> hoverBeeHive;
        public static ConfigEntry<bool> hoverBeeHiveTotal;
        public static ConfigEntry<StationHover> hoverPlant;
        public static ConfigEntry<StationHover> hoverPickable;
        public static ConfigEntry<bool> seasonalMinimapBorderColor;

        public static ConfigEntry<bool> enableSeasonalGlobalKeys;
        public static ConfigEntry<string> seasonalGlobalKeyFall;
        public static ConfigEntry<string> seasonalGlobalKeySpring;
        public static ConfigEntry<string> seasonalGlobalKeySummer;
        public static ConfigEntry<string> seasonalGlobalKeyWinter;
        public static ConfigEntry<string> seasonalGlobalKeyDay;

        public static Seasons instance;
        public static SeasonState seasonState;
        internal const int seasonsCount = 4;
        public const int seasonColorVariants = 4;

        public static Sprite iconSpring;
        public static Sprite iconSummer;
        public static Sprite iconFall;
        public static Sprite iconWinter;
        public static Sprite iconWarm;

        public static Texture2D Minimap_Summer_ForestTex;
        public static Texture2D Minimap_Fall_ForestTex;
        public static Texture2D Minimap_Winter_ForestTex;

        public static string configDirectory;
        public static string cacheDirectory;

        public static SeasonalTextureVariants texturesVariants = new SeasonalTextureVariants();

        private const int syncPrioritySeasonDay = Priority.Last;

        // JSON settings follow the same order as SeasonSettings.ReadInitialConfigs.
        // Keep priorities unique so ConditionalConfigSync does not need the old mod-side queue for ordering.
        private const int syncPriorityCustomEnvironments = Priority.VeryHigh;
        private const int syncPriorityCustomBiomeEnvironments = Priority.VeryHigh - 1;
        private const int syncPriorityCustomEvents = Priority.VeryHigh - 2;
        private const int syncPriorityCustomLightings = Priority.VeryHigh - 3;
        private const int syncPriorityCustomStats = Priority.VeryHigh - 4;
        private const int syncPriorityCustomTraderItems = Priority.VeryHigh - 5;
        private const int syncPriorityCustomWorldSettings = Priority.VeryHigh - 6;
        private const int syncPriorityCustomGrassSettings = Priority.VeryHigh - 7;
        private const int syncPriorityCustomClutterSettings = Priority.VeryHigh - 8;
        private const int syncPriorityCustomBiomeSettings = Priority.VeryHigh - 9;
        private const int syncPrioritySeasonalSnow = Priority.VeryHigh - 10;
        private const int syncPrioritySeasonalIceFloes = Priority.VeryHigh - 11;
        private const int syncPrioritySeasonalShoreIce = Priority.VeryHigh - 12;
        private const int syncPrioritySeasonsSettings = Priority.VeryHigh - 13;

        private const int syncPriorityCustomMaterialSettings = Priority.Low + 3;
        private const int syncPriorityCustomColorSettings = Priority.Low + 2;
        private const int syncPriorityCustomColorReplacement = Priority.Low + 1;
        private const int syncPriorityCustomColorPositions = Priority.Low;

        internal static readonly CustomSyncedValue<string> calendarDelays = new(configSync, "Season calendar delays", "", syncPrioritySeasonDay + 1);
        public static readonly CustomSyncedValue<int> currentSeasonDay = new CustomSyncedValue<int>(configSync, "Current season and day", 1, syncPrioritySeasonDay);

        public static readonly CustomSyncedValue<string> customEnvironmentsJSON = new CustomSyncedValue<string>(configSync, "Custom environments JSON", "", syncPriorityCustomEnvironments);
        public static readonly CustomSyncedValue<string> customBiomeEnvironmentsJSON = new CustomSyncedValue<string>(configSync, "Custom biome environments JSON", "", syncPriorityCustomBiomeEnvironments);
        public static readonly CustomSyncedValue<string> customEventsJSON = new CustomSyncedValue<string>(configSync, "Custom events JSON", "", syncPriorityCustomEvents);
        public static readonly CustomSyncedValue<string> customLightingsJSON = new CustomSyncedValue<string>(configSync, "Custom lightings JSON", "", syncPriorityCustomLightings);
        public static readonly CustomSyncedValue<string> customStatsJSON = new CustomSyncedValue<string>(configSync, "Custom stats JSON", "", syncPriorityCustomStats);
        public static readonly CustomSyncedValue<string> customTraderItemsJSON = new CustomSyncedValue<string>(configSync, "Custom traders JSON", "", syncPriorityCustomTraderItems);
        public static readonly CustomSyncedValue<string> customWorldSettingsJSON = new CustomSyncedValue<string>(configSync, "Custom world settings JSON", "", syncPriorityCustomWorldSettings);
        public static readonly CustomSyncedValue<string> customGrassSettingsJSON = new CustomSyncedValue<string>(configSync, "Custom grass settings JSON", "", syncPriorityCustomGrassSettings);
        public static readonly CustomSyncedValue<string> customClutterSettingsJSON = new CustomSyncedValue<string>(configSync, "Custom clutter settings JSON", "", syncPriorityCustomClutterSettings);
        public static readonly CustomSyncedValue<string> customBiomeSettingsJSON = new CustomSyncedValue<string>(configSync, "Custom biome settings JSON", "", syncPriorityCustomBiomeSettings);

        public static readonly CustomSyncedValue<string> seasonalSnowJSON = new CustomSyncedValue<string>(configSync, "Seasonal snow JSON", "", syncPrioritySeasonalSnow);
        public static readonly CustomSyncedValue<string> seasonalIceFloesJSON = new CustomSyncedValue<string>(configSync, "Seasonal ice floes JSON", "", syncPrioritySeasonalIceFloes);
        public static readonly CustomSyncedValue<string> seasonalShoreIceJSON = new CustomSyncedValue<string>(configSync, "Seasonal shore ice JSON", "", syncPrioritySeasonalShoreIce);

        public static readonly CustomSyncedValue<Dictionary<int, string>> seasonsSettingsJSON = new CustomSyncedValue<Dictionary<int, string>>(configSync, "Seasons settings JSON", new Dictionary<int, string>(), syncPrioritySeasonsSettings, DictionaryContentComparer<int, string>.Instance);

        public static readonly CustomSyncedValue<string> customMaterialSettingsJSON = new CustomSyncedValue<string>(configSync, "Custom material settings JSON", "", syncPriorityCustomMaterialSettings);
        public static readonly CustomSyncedValue<string> customColorSettingsJSON = new CustomSyncedValue<string>(configSync, "Custom color settings JSON", "", syncPriorityCustomColorSettings);
        public static readonly CustomSyncedValue<string> customColorReplacementJSON = new CustomSyncedValue<string>(configSync, "Custom color replacements JSON", "", syncPriorityCustomColorReplacement);
        public static readonly CustomSyncedValue<string> customColorPositionsJSON = new CustomSyncedValue<string>(configSync, "Custom color positions JSON", "", syncPriorityCustomColorPositions);

        public static readonly CustomSyncedValue<uint> cacheRevision = new CustomSyncedValue<uint>(configSync, "Cache revision", 0, Priority.VeryLow);

        public static Color minimapBorderColor = Color.clear;

        public static WaitForFixedUpdate waitForFixedUpdate = new WaitForFixedUpdate();
        public static WaitForSeconds waitFor1Second = new WaitForSeconds(1f);
        public static WaitForSeconds waitFor5Seconds = new WaitForSeconds(5f);

        internal static HashSet<string> _PlantsToControlGrowth = new HashSet<string>();
        internal static HashSet<string> _PlantsToSurviveWinter = new HashSet<string>();
        internal static HashSet<string> _WoodToControlDrop = new HashSet<string>();
        internal static HashSet<string> _MeatToControlDrop = new HashSet<string>();
        internal static HashSet<string> _GrassToControlSize = new HashSet<string>();

        private static int _instanceChangeIDShieldGeneratorCache;
        private static readonly Dictionary<Vector2, bool> _cachedIgnoredPositions = new Dictionary<Vector2, bool>();
        private static readonly Dictionary<Vector3, bool> _cachedShieldedPositions = new Dictionary<Vector3, bool>();
        private static int _cachedShieldedPositionsChangeID;

        private static readonly Dictionary<string, GameObject> _treeRegrowthPrefabs = new Dictionary<string, GameObject>();

        public enum Season
        {
            Spring = 0,
            Summer = 1,
            Fall = 2,
            Winter = 3
        }

        public enum CacheFormat
        {
            Binary,
            Json,
            SaveBothLoadBinary
        }

        public enum TimerFormat
        {
            None,
            CurrentDay,
            TimeToEnd,
            CurrentDayAndTimeToEnd,
            Fuzzy,
        }

        public enum StationHover
        {
            Vanilla,
            Percentage,
            MinutesSeconds,
            Bar
        }

        public enum SummerHeatStatusEffectDisplay
        {
            StatusList,
            RavenMenuOnly,
            None
        }

        public enum SummerHeatDisplayMode
        {
            Bar,
            Percent,
            None
        }

        public enum SummerHeatBarTagMode
        {
            Sup,
            None,
            Sub
        }

        private void Awake()
        {
            LocalizationManager.Localizer.Initialize();

            instance = this;

            Compatibility.MyLittleUICompat.CheckForCompatibility();

            ConfigInit();
            _ = configSync.AddLockingConfigEntry(configLocked);
            LocalizationManager.Localizer.ApplyCurrentLocalization();

            Compatibility.EpicLootCompat.CheckForCompatibility();
            Compatibility.MarketplaceCompat.CheckForCompatibility();
            Compatibility.EWDCompat.CheckForCompatibility();
            Compatibility.HoneyPlusCompat.CheckForCompatibility();

            harmony.PatchAll();

            calendarDelays.ValueChanged += SeasonCalendar.OnSync;
            currentSeasonDay.ValueChanged += new Action(SeasonState.OnSeasonDayChange);
            seasonalSnowJSON.ValueChanged += new Action(SeasonalSnowSettings.ApplySynchronizedSettings);
            seasonalIceFloesJSON.ValueChanged += new Action(SeasonalIceFloeSettings.ApplySynchronizedSettings);
            seasonalShoreIceJSON.ValueChanged += new Action(SeasonalShoreIceSettings.ApplySynchronizedSettings);

            customBiomeSettingsJSON.ValueChanged += new Action(SeasonState.UpdateBiomeSettings);
            customClutterSettingsJSON.ValueChanged += new Action(SeasonState.UpdateClutterSettings);
            customGrassSettingsJSON.ValueChanged += new Action(SeasonState.UpdateGrassSettings);
            customTraderItemsJSON.ValueChanged += new Action(SeasonState.UpdateTraderItems);
            customStatsJSON.ValueChanged += new Action(SeasonState.UpdateStats);
            customLightingsJSON.ValueChanged += new Action(SeasonState.UpdateLightings);
            customEventsJSON.ValueChanged += new Action(SeasonState.UpdateRandomEvents);
            customBiomeEnvironmentsJSON.ValueChanged += new Action(SeasonState.UpdateBiomeEnvironments);
            customEnvironmentsJSON.ValueChanged += new Action(SeasonState.UpdateSeasonEnvironments);
            customWorldSettingsJSON.ValueChanged += new Action(SeasonState.UpdateWorldSettings);
            seasonsSettingsJSON.ValueChanged += new Action(SeasonState.UpdateSeasonSettings);

            cacheRevision.ValueChanged += new Action(SeasonalTexturePrefabCache.OnCacheRevisionChange);

            Game.isModded = true;

            if (UseTextureControllers())
                LoadIcons();

            seasonState = new SeasonState();
        }

        private void FixedUpdate()
        {
            if (Player.m_localPlayer is Player player && player.IsOwner() && !player.IsDead())
            {
                SummerHeatController.EnsureForPlayer(player);

                if (player.GetSEMan() is SEMan seman && !seman.HaveStatusEffect(SeasonsVars.s_statusEffectSeasonHash))
                    seman.AddStatusEffect(SeasonsVars.s_statusEffectSeasonHash);
            }
        }

        private void OnDestroy()
        {
            FloeForecastWorker.Shutdown();
            SeasonalWorldMaintenance.Reset();
            SeasonalIceFloes.Reset();
            SeasonalSnowController.Instance.StopSnowScene(ZNetScene.instance);
            SeasonalSnowController.Instance.ResetLifecycle();
            SeasonalScreenColorTemperature.Reset();
            Compatibility.MarketplaceCompat.ReleaseMap();
            SeasonalPlayerCapeSnow.Reset();
            SeasonalEnemySnow.Reset();
            SeasonalSnowMeshSettings.Reset();
            harmony?.UnpatchSelf();
        }

        // On-demand snapshot for the in-game inspector/console. No scene walk or wakeup.
        public static string GetSeasonalRuntimeStatus() =>
            $"Snow: {SeasonalSnowController.Instance.GetLifecycleStatus()}\n" +
            $"Floes: {SeasonalIceFloeWaves.GetLifecycleStatus()}\n" +
            $"Placement: {SeasonalIceFloes.GetPlacementStatus()}\n" +
            $"Cleanup: {SeasonalIceFloes.GetCleanupStatus()}";

        public static void LogInfo(object data)
        {
            if (loggingEnabled?.Value == true)
                instance.Logger.LogInfo(data);
        }

        public static void LogWarning(object data)
        {
            instance.Logger.LogWarning(data);
        }

        private ConfigDescription GetDescriptionSeparatedStrings(string description) =>
            Chainloader.PluginInfos.ContainsKey("_shudnal.ConfigurationManager")
                    ? new ConfigDescription(description)
                    : new ConfigDescription(description, null, new CustomConfigs.ConfigurationManagerAttributes { CustomDrawer = CustomConfigs.DrawSeparatedStrings(",") });

        public void ConfigInit()
        {
            configLocked = serverConfig("General", "Lock Configuration", defaultValue: true, "Configuration is locked and can be changed by server admins only.");
            loggingEnabled = config("General", "Logging enabled", defaultValue: false, "Enable logging.", synchronizedSetting: false);
            dayLengthSec = serverConfig("General", "Day length in seconds", defaultValue: 1800L, "Day length in seconds. Vanilla - 1800 seconds. Set to 0 to disable.");
            enableLoadingTips = config("General", "Loading tips enabled", defaultValue: true, "Show seasonal tips on loading screen.", synchronizedSetting: false);
            preventLookVectorConsoleSpam = config("General", "Prevent Look Rotation Viewing Vector Is Zero console message", defaultValue: true,
                "If a shield takes damage from an indirect hit with a missing direction, the Look Rotation Viewing Vector Is Zero message will no longer be shown in the log file or console.");

            enableLoadingTips.SettingChanged += (sender, args) => LoadingTips.UpdateLoadingTips();

            controlEnvironments = serverConfig("Season - Control", "Control environments", defaultValue: true, "Enables seasonal weathers");
            controlRandomEvents = serverConfig("Season - Control", "Control random events", defaultValue: true, "Enables seasonal random events");
            controlLightings = serverConfig("Season - Control", "Control lightings", defaultValue: true, "Enables seasonal lightings change (basically gamma or brightness)");
            controlStats = serverConfig("Season - Control", "Control stats", defaultValue: true, "Enables seasonal stats change through the season status effect. Does not control the separate food, stamina, fuel, production or drop multipliers; use their individual switches.");
            controlMinimap = serverConfig("Season - Control", "Control minimap", defaultValue: true, "Enables seasonal minimap colors");
            controlYggdrasil = serverConfig("Season - Control", "Control yggdrasil branch and roots", defaultValue: true, "Enables seasonal coloring of yggdrasil branch in the sky and roots on the ground");
            controlTraders = serverConfig("Season - Control", "Control trader seasonal items list", defaultValue: true, "Enables seasonal changes of trader additional item availability");
            controlGrass = serverConfig("Season - Control", "Control grass", defaultValue: true, "Enables seasonal changes of grass thickness, size and sparseness");
            customTextures = serverConfig("Season - Control", "Custom textures", defaultValue: true, "Enables custom textures");

            enableTreeRegrowth = serverConfig("Season - Control", "Enable tree regrowth", defaultValue: true,
                "Allow Seasons to replant trees after eligible stumps are destroyed, using the configured seasonal chances. Disabling also cancels pending replanting while disabled; existing trees and saplings are not removed.");
            controlWoodDrops = serverConfig("Season - Control", "Control wood drops", defaultValue: true,
                "Apply seasonal wood drop multipliers. Disable to leave wood drops unchanged by Seasons without clearing the configured resource list or seasonal multipliers.");
            controlMeatDrops = serverConfig("Season - Control", "Control meat drops", defaultValue: true,
                "Apply seasonal meat drop multipliers. Disable to leave meat drops unchanged by Seasons without clearing the configured resource list or seasonal multipliers.");
            controlFoodConsumption = serverConfig("Season - Control", "Control food consumption", defaultValue: true,
                "Apply the separate seasonal food-duration drain multiplier. Disable to leave food consumption unchanged by this mechanic; other status effects and mods still apply.");
            controlStaminaConsumption = serverConfig("Season - Control", "Control stamina consumption", defaultValue: true,
                "Apply the separate seasonal stamina-consumption multiplier. Disable to leave stamina costs unchanged by this mechanic; seasonal status-effect stats, Summer Heat and other mods still apply.");
            controlRestedDuration = serverConfig("Season - Control", "Control rested duration", defaultValue: true,
                "Apply seasonal multipliers when calculating Rested duration and its comfort bonus. Disable to leave that calculation unchanged by Seasons. Already granted Rested time is not rewritten.");
            controlFuelConsumption = serverConfig("Season - Control", "Control fuel consumption", defaultValue: true,
                "Apply seasonal fuel-consumption multipliers to fireplaces, fueled cooking stations and hot tubs. Disable to leave their normal updates unchanged. This does not control torch durability or general smelter production.");
            controlBeehiveProduction = serverConfig("Season - Control", "Control beehive production", defaultValue: true,
                "Apply seasonal honey-production multipliers, including winter dormancy. Disable to use normal honey production, bee activity and messages; stored honey and production progress are preserved.");
            controlSapCollection = serverConfig("Season - Control", "Control sap collection", defaultValue: true,
                "Apply seasonal sap-collection speed multipliers. Disable to use normal collection updates without changing stored sap or production progress.");
            controlLivestockProcreation = serverConfig("Season - Control", "Control livestock procreation", defaultValue: true,
                "Apply seasonal breeding changes to probability, pregnancy duration and population-check distances. Disable to leave those values unchanged by Seasons; animals and ongoing pregnancies are not reset.");

            controlNightLength = serverConfig("Season - Control", "Control night length", defaultValue: true,
                "Apply seasonal changes to the day/night ratio, morning times and sleep destination. Disable to leave those calculations to the game and other mods. Day length in seconds is a separate setting.");
            controlWindIntensity = serverConfig("Season - Control", "Control wind intensity", defaultValue: true,
                "Apply the additional seasonal wind-strength multiplier. Disable to keep weather-derived wind unchanged by this multiplier; seasonal weather selection remains independently controlled.");

            enableTorchWarmth = serverConfig("Season - Control", "Enable torch warmth", defaultValue: true,
                "Allow season-specific torch warmth and its durability-drain adjustment. Disable to remove only Seasons' torch overrides, preserving configured values and unrelated changes. Seasonal weather and other heat sources are unaffected.");
            enableTorchWarmth.SettingChanged += (sender, args) => { seasonState?.UpdateTorchesFireWarmth(); LoadingTips.UpdateLoadingTips(); };

            controlNightLength.SettingChanged += (sender, args) => LoadingTips.UpdateLoadingTips();
            controlFuelConsumption.SettingChanged += (sender, args) => LoadingTips.UpdateLoadingTips();

            controlEnvironments.SettingChanged += (sender, args) => SeasonState.UpdateEnvironmentControlState();
            controlRandomEvents.SettingChanged += (sender, args) => LoadingTips.UpdateLoadingTips();
            controlLightings.SettingChanged += (sender, args) => { SeasonalScreenColorTemperature.Apply(); LoadingTips.UpdateLoadingTips(); };
            controlStats.SettingChanged += (sender, args) => { SE_Season.UpdateSeasonStatusEffectStats(); LoadingTips.UpdateLoadingTips(); };
            controlGrass.SettingChanged += (sender, args) => { ClutterVariantController.UpdateGrassOnSettingChanged(); LoadingTips.UpdateLoadingTips(); };
            controlTraders.SettingChanged += (sender, args) => LoadingTips.UpdateLoadingTips();
            customTextures.SettingChanged += (sender, args) => CustomTextures.UpdateTexturesOnChange();

            disableBloomInWinter = config("Season", "Disable Bloom in Winter", defaultValue: true, "Force disables Bloom graphics setting while in Winter and restores it in other seasons (it will not change Graphics setting, only disables posteffect)." +
                                                                                                   "\nBloom in Winter is what makes you blind with that much of white.", synchronizedSetting: false);
            enableSeasonalItems = serverConfig("Season", "Enable seasonal items", defaultValue: true, "Enables seasonal (Halloween, Midsummer, Yule) items in the corresponding season");
            preventDeathFromFreezing = serverConfig("Season", "Prevent death from freezing", defaultValue: true, "Prevents death from freezing when not in mountains or deep north");
            seasonalStatsOutdoorsOnly = serverConfig("Season", "Seasonal stats works only outdoors", defaultValue: true, "Make seasonal stats works only outdoors");
            freezingSwimmingInWinter = serverConfig("Season", "Get freezing when swimming in cold water in winter", defaultValue: true, "Swimming in cold water during winter will get you freezing debuff");
            changeSeasonOnlyAfterSleep = serverConfig("Season", "Change season only after sleep", defaultValue: false, "Repeat the last day of the season until players sleep. World time continues normally. This setting does not affect real-time seasons.");
            pickablesPerishInWinter = serverConfig("Season", "Pickables can perish in winter", defaultValue: true,
                "Allow winter freezing and perishing of mature crops and other growth-controlled harvestable plants (Pickable). Disable to preserve their available harvests. Does not change seasonal growth or respawn rates, growing Plant health, or winter loss of cultivated ground. Does not restore harvests already lost.");
            cropsDiesAfterSetDayInWinter = serverConfig("Season", "Crops will die after set day in winter", defaultValue: 3,
                "First day within winter when vulnerable mature Pickables can begin freezing, if Pickables can perish in winter is enabled. This is not the crop's age. A value greater than the winter length prevents this perishing path; zero does not disable it. Does not affect growing Plants.");
            fireHeatProtectsFromPerish = serverConfig("Season", "Crops will survive if protected by fire", defaultValue: true, "Nearby active heat sources protect mature Pickables from winter perishing and growing Plants from Seasons' TooCold status. Does not resume winter growth or replace cultivation and other native growth requirements.");
            chanceToProduceACropInWinter = serverConfig("Season", "Crops will have a chance to survive winter", defaultValue: 0.33f, new ConfigDescription("Chance for a mature Pickable to retain its harvest when its winter freezing timer expires. Only used when Pickables can perish in winter is enabled. Does not protect growing Plants or change their TooCold status; use Crops will survive in winter for frost resistance.",
                                                                                                                               new AcceptableValueRange<float>(0f, 1f),
                                                                                                                               new CustomConfigs.ConfigurationManagerAttributes { ShowRangeAsPercent = true }));
            secondsToFreezeForCropInWinter = serverConfig("Season", "Crops will be freezing for seconds until perish", defaultValue: 120f, "Freezing duration in seconds for vulnerable mature Pickables before the winter survival roll, if Pickables can perish in winter is enabled. Zero or negative values remove the delay, not perishing. Does not affect growing Plants or their TooCold status.");
            cultivatedGroundTurnsIntoDirtInWinter = serverConfig("Season", "Cultivated ground turns into regular Dirt in Winter", defaultValue: true, "Winter removes cultivation from eligible terrain once per year. This is independent of Pickable perishing and frost resistance: growing Plants that require cultivated soil can become NotCultivated. Disabling prevents future removal but does not restore already changed soil.");

            cropsToSurviveInWinter = serverConfig("Season", "Crops will survive in winter", defaultValue: "Pickable_Carrot,Pickable_Barley,Pickable_Barley_Wild,Pickable_Flax,Pickable_Flax_Wild,Pickable_Thistle,Pickable_Mushroom_Magecap",
                                                                                                GetDescriptionSeparatedStrings("Frost-resistant prefab names. Listed Pickables do not perish in winter; growing Plant prefabs that produce a listed grown prefab are also protected from Seasons' TooCold status. This list does not resume winter growth or replace cultivation and other native growth requirements."));
            cropsToControlGrowth = serverConfig("Season", "Crops to control growth", defaultValue: "Pickable_Barley,Pickable_Barley_Wild,Pickable_Dandelion,Pickable_Flax,Pickable_Flax_Wild,Pickable_SeedCarrot,Pickable_SeedOnion,Pickable_SeedTurnip,Pickable_Thistle,Pickable_Turnip",
                                                                                            GetDescriptionSeparatedStrings("All consumable crops will be added automatically. Set only unconsumable crops here." +
                                                                                            "Crops and pickables from the list will be controlled by growth multiplier in addition to consumable crops"));


            woodListToControlDrop = serverConfig("Season", "Wood to control drop", defaultValue: "Wood,FineWood,RoundLog,ElderBark,YggdrasilWood",
                                                                                            GetDescriptionSeparatedStrings("Wood item names to control drop from trees"));
            meatListToControlDrop = serverConfig("Season", "Meat to control drop", defaultValue: "RawMeat,DeerMeat,NeckTail,WolfMeat,LoxMeat,ChickenMeat,HareMeat,SerpentMeat",
                                                                                            GetDescriptionSeparatedStrings("Meat item names to control drop from characters"));
            shieldGeneratorProtection = serverConfig("Season", "Shield generator protects from weather", defaultValue: true, "If enabled - objects inside shield generator dome will be protected from seasonal effects both positive and negative.");
            shieldGeneratorOnlyWinter = serverConfig("Season", "Shield generator protects from Winter only", defaultValue: true, "If enabled - objects inside shield generator dome will be protected from Winter only. If disabled - protection will work through all seasons.");
            gettingWetInWinterCausesCold = serverConfig("Season", "Getting Wet in winter causes Cold", defaultValue: true, "If you get Wet status during winter you will get Cold status," +
                                                                                                                     "\nunless you have frost resistance mead or you are near a fire or in shelter");
            changeNightLengthGradually = serverConfig("Season", "Change night length gradually", defaultValue: true, "If enabled - night length from seasonal settings will peak at mid season and gradually change to the next season." +
                                                                                                             "\nIf disabled - it will be fixed value for any day of a season.");
            disableTorchWarmthInInterior = serverConfig("Season", "Disable torch warmth in dungeons in winter", defaultValue: true, "If enabled - torch will not provide heat in dungeons.");
            gettingWetInMountainsCausesCold = serverConfig("Season", "Getting Wet in Mountains causes Cold", defaultValue: true, "If you get Wet status in Mountains in dungeon you will get Cold status in all seasons," +
                                                                                                                        "\nunless you have frost resistance mead or you are near a fire or in shelter");
            wearing2WarmPiecesPreventsWetCold = serverConfig("Season", "Wearing 2 warm armor pieces prevents Cold caused by Wet", defaultValue: true, "If you get Wet status in Mountains or in Winter you will not get Cold status caused by" +
                "\nGetting Wet in winter causes Cold or Getting Wet in Mountains causes Cold configs");
            mountainInWinterRequires2WarmPieces = serverConfig("Season", "Mountains in Winter require 2 warm armor pieces", defaultValue: true, "If enabled - you have to wear 2 armor pieces with frost resistance in Winter or get frost resistance mead.");


            pickablesPerishInWinter.SettingChanged += (sender, args) => LoadingTips.UpdateLoadingTips();
            cropsDiesAfterSetDayInWinter.SettingChanged += (sender, args) => LoadingTips.UpdateLoadingTips();
            seasonalStatsOutdoorsOnly.SettingChanged += (sender, args) => SE_Season.UpdateSeasonStatusEffectStats();
            freezingSwimmingInWinter.SettingChanged += (sender, args) => LoadingTips.UpdateLoadingTips();
            cropsToSurviveInWinter.SettingChanged += (sender, args) => FillListsToControl();
            cropsToControlGrowth.SettingChanged += (sender, args) => FillListsToControl();
            woodListToControlDrop.SettingChanged += (sender, args) => FillListsToControl();
            meatListToControlDrop.SettingChanged += (sender, args) => FillListsToControl();
            disableBloomInWinter.SettingChanged += (sender, args) => seasonState?.UpdateWinterBloomEffect();

            shieldGeneratorProtection.SettingChanged += (sender, args) => PrefabVariantController.UpdateShieldStateAfterConfigChange();
            shieldGeneratorOnlyWinter.SettingChanged += (sender, args) => PrefabVariantController.UpdateShieldStateAfterConfigChange();


            grassDefaultPatchSize = serverConfig("Season - Grass", "Default patch size", defaultValue: 10f, "Default size of grass patch (sparseness or how wide a single grass \"node\" is across the ground)" +
                                                                                                     "Increase to make grass more sparse and decrease to make grass more tight");
            grassDefaultAmountScale = serverConfig("Season - Grass", "Default amount scale", defaultValue: 1.5f, "Default amount scale (grass density or how many grass patches created around you at once)");
            grassToControlSize = serverConfig("Season - Grass", "List of grass prefabs to control size", defaultValue: "instanced_meadows_grass,instanced_forest_groundcover_brown,instanced_forest_groundcover,instanced_swamp_grass,instanced_heathgrass,grasscross_heath_green,instanced_meadows_grass_short,instanced_heathflowers,instanced_mistlands_grass_short",
                                                                                            GetDescriptionSeparatedStrings("Grass with set prefabs to be hidden in winter and to change size in other seasons"));

            grassSizeDefaultScaleMin = serverConfig("Season - Grass", "Default minimum size multiplier", defaultValue: 1f, "Default minimum size of grass will be multiplier by given number");
            grassSizeDefaultScaleMax = serverConfig("Season - Grass", "Default maximum size multiplier", defaultValue: 1f, "Default maximum size of grass will be multiplier by given number");

            grassDefaultPatchSize.SettingChanged += (sender, args) => ClutterVariantController.UpdateGrassOnSettingChanged();
            grassDefaultAmountScale.SettingChanged += (sender, args) => ClutterVariantController.UpdateGrassOnSettingChanged();
            FillGrassToControlSize();
            grassToControlSize.SettingChanged += (sender, args) =>
            {
                HashSet<string> removedPrefabs = _GrassToControlSize;
                FillGrassToControlSize();
                removedPrefabs.ExceptWith(_GrassToControlSize);
                ClutterVariantController.UpdateGrassOnSettingChanged(removedPrefabs);
            };
            grassSizeDefaultScaleMin.SettingChanged += (sender, args) => ClutterVariantController.UpdateGrassOnSettingChanged();
            grassSizeDefaultScaleMax.SettingChanged += (sender, args) => ClutterVariantController.UpdateGrassOnSettingChanged();

            showCurrentSeasonBuff = config("Season - Buff", "Show current season buff", defaultValue: true, "Show current season buff.");
            seasonsTimerFormat = config("Season - Buff", "Timer format", defaultValue: TimerFormat.CurrentDay, "What to show at season buff timer");
            fuzzySeasonTimerStages = clientConfig("Season - Buff", "Fuzzy timer stages", defaultValue: SeasonFuzzyTimer.DefaultStages,
                "Comma-separated labels for the Fuzzy timer format. Each non-empty entry covers an equal part of the season. " +
                "Use $localization_tokens, plain text, or both. Empty entries are ignored. An empty list uses the default labels.");
            SeasonFuzzyTimer.Configure(fuzzySeasonTimerStages.Value);
            fuzzySeasonTimerStages.SettingChanged += (sender, args) => SeasonFuzzyTimer.Configure(fuzzySeasonTimerStages.Value);
            hideSecondsInTimer = config("Season - Buff", "Hide seconds", defaultValue: true, "Hide seconds at season buff timer");
            showCurrentSeasonInRaven = config("Season - Buff", "Raven menu Show current season", defaultValue: true, "Show current season tooltip in Raven menu");
            seasonsTimerFormatInRaven = config("Season - Buff", "Raven menu Timer format", defaultValue: TimerFormat.CurrentDayAndTimeToEnd, "What to show at season buff timer in Raven menu");
            overrideNewDayMessagesOnSeasonStartEnd = config("Season - Buff", "Show seasonal messages on morning", defaultValue: true, "Show messages \"Season is coming\" on last day and \"Season has come\" on first day of season");
            showFuzzySeasonPeriodOnMorning = clientConfig("Season - Buff", "Show Fuzzy season period on morning", defaultValue: false,
                "Allow a morning message showing the current season and its Fuzzy period. Seasonal first/last-day announcements take priority. The other morning options decide when and whether to append it to another message.");
            showFuzzyAsSecondMorningLine = clientConfig("Season - Buff", "Show Fuzzy as second morning line", defaultValue: false,
                "Add the Fuzzy period below an existing morning message, including the day number. When disabled, show Fuzzy only if no other center-screen morning message was displayed. First/last-day seasonal announcements always take priority.");
            showFuzzyOnlyWhenPeriodChanges = clientConfig("Season - Buff", "Show Fuzzy only when period changes", defaultValue: true,
                "Show Fuzzy in the morning only when its stage differs from the previous morning. Uses the exact stage boundaries and works with any number of configured Fuzzy labels. Disable to allow showing it every morning.");

            EventHandler seasonStatusDisplayHandler = (sender, args) =>
            {
                StatusEffectHud.EnsureTimeTextRichText();
                SE_Season.UpdateSeasonStatusEffectStats();
            };
            showCurrentSeasonBuff.SettingChanged += seasonStatusDisplayHandler;
            seasonsTimerFormat.SettingChanged += seasonStatusDisplayHandler;
            fuzzySeasonTimerStages.SettingChanged += seasonStatusDisplayHandler;
            hideSecondsInTimer.SettingChanged += seasonStatusDisplayHandler;
            showCurrentSeasonInRaven.SettingChanged += seasonStatusDisplayHandler;
            seasonsTimerFormatInRaven.SettingChanged += seasonStatusDisplayHandler;

            EventHandler seasonTimerCalendarHandler = (sender, args) => SeasonFuzzyTimer.Invalidate();
            dayLengthSec.SettingChanged += seasonTimerCalendarHandler;
            controlNightLength.SettingChanged += seasonTimerCalendarHandler;
            changeNightLengthGradually.SettingChanged += seasonTimerCalendarHandler;
            changeSeasonOnlyAfterSleep.SettingChanged += seasonTimerCalendarHandler;

            showFadeOnSeasonChange = config("Season - Fade", "Show fade effect on season change", defaultValue: true, "Show black fade loading screen when season is changed.");
            fadeOnSeasonChangeDuration = config("Season - Fade", "Duration of fade effect", defaultValue: 0.5f, "Fade duration");

            hoverBeeHive = config("Season - UI", "Bee Hive Hover", defaultValue: StationHover.Vanilla, "Hover text for bee hive.");
            hoverBeeHiveTotal = config("Season - UI", "Bee Hive Show total", defaultValue: true, "Show total needed time/percent for bee hive.");
            hoverPlant = config("Season - UI", "Plants Hover", defaultValue: StationHover.Vanilla, "Hover text for plants.");
            hoverPickable = config("Season - UI", "Pickables Hover", defaultValue: StationHover.Vanilla, "Hover text for pickables.");
            seasonalMinimapBorderColor = config("Season - UI", "Seasonal colored minimap border", defaultValue: true, "Change minimap border color according to current season.");

            overrideSeason = serverConfig("Season - Override", "Override", defaultValue: false, "The season will be overridden by set season.");
            seasonOverrided = serverConfig("Season - Override", "Season", defaultValue: Season.Spring, "The season to set.");
            overrideSeasonDay = serverConfig("Season - Override", "Day override", defaultValue: false, "The season day will be overridden by set day.");
            seasonDayOverrided = serverConfig("Season - Override", "Day", defaultValue: 1, "The season day to set.");

            overrideSeason.SettingChanged += (sender, args) => SeasonState.CheckSeasonChange();
            seasonOverrided.SettingChanged += (sender, args) => SeasonState.CheckSeasonChange();
            overrideSeasonDay.SettingChanged += (sender, args) => SeasonState.CheckSeasonChange();
            seasonDayOverrided.SettingChanged += (sender, args) => SeasonState.CheckSeasonChange();

            enableSeasonalSnow = serverConfig("Season - Winter snow", "Enable seasonal snow", defaultValue: true,
                "Enable seasonal snow buildup on supported pieces outside Deep North. Per-piece rules and creature/cape material ranges are configured in Seasonal snow.json.");
            seasonalSnowBuildup = serverConfig("Season - Winter snow", "Snow buildup limits", defaultValue: new Vector2(0.51f, 1f),
                "Discovery seed and maximum seasonal snow buildup for supported pieces outside Deep North. Values are clamped to 0..1 and the smaller value is used as the one-time seed. Construction and subsequent growth start from their current level.");
            reducedSeasonalSnowBuildup = serverConfig("Season - Winter snow", "Reduced snow buildup limits", defaultValue: new Vector2(0.3f, 0.6f),
                "Alternative minimum and maximum seasonal snow buildup intended for flat pieces where a thick snow mesh looks unnatural.");
            seasonalSnowAccumulationSpeed = serverConfig("Season - Winter snow", "Snow accumulation speed", defaultValue: 1f,
                "Multiplier for seasonal snow accumulation from weather. 1 is the default rate, 0 disables weather accumulation. The minimum is applied only when discovering an existing exposed piece.");
            seasonalSnowHeatSourceMeltMultiplier = serverConfig("Season - Winter snow", "Snow melt speed multiplier - all heat sources", defaultValue: 1f,
                "Global multiplier for seasonal snow melting from active heat sources. 1 uses the balanced default rate, 0 disables heat-based melting.");
            seasonalSnowHeatDistanceMultipliers = serverConfig("Season - Winter snow", "Snow melt speed multiplier - heat distance scaling", defaultValue: new Vector2(2f, 0.5f),
                "Near and far heat-melting multipliers. The first value applies at 1 meter or closer, the second at the configured maximum heat-source distance, with linear scaling between them.");
            seasonalSnowHeatSourceCheckDistance = serverConfig("Season - Winter snow", "Snow melt heat source check distance", defaultValue: 3f,
                "Maximum center-to-center distance in meters for active heat sources to melt seasonal snow. Values below 1 are treated as 1. A piece still counts as heated when its position is inside an active heat area.");
            seasonalSnowSelfHeatMultiplier = serverConfig("Season - Winter snow", "Snow melt speed multiplier - self-heating pieces", defaultValue: 2f,
                "Additional heat-melting speed for pieces that produce their own heat while active, such as kilns and smelters.");
            seasonalSnowInteractiveObjectMeltMultiplier = serverConfig("Season - Winter snow", "Snow melt speed multiplier - interactive objects", defaultValue: 5f,
                "Controls how quickly snow melts while an object is actively used, including crafting stations, chairs, beds and similar objects.");
            seasonalSnowLeakyPieceMeltMultiplier = serverConfig("Season - Winter snow", "Snow melt speed multiplier - leaky pieces", defaultValue: 2f,
                "Additional heat-melting speed for pieces that let rain through, such as open floors and similar building parts.");
            seasonalSnowRoofPieceMeltMultiplier = serverConfig("Season - Winter snow", "Snow melt speed multiplier - roof pieces", defaultValue: 0f,
                "Controls heat-based melting on roof pieces. 0 keeps snow on roofs even when a fire is nearby.");
            seasonalSnowCoveredPieceMeltMultiplier = serverConfig("Season - Winter snow", "Snow melt speed multiplier - covered pieces", defaultValue: 2f,
                "Melts existing snow under a newly added roof at 0.0018 buildup per active second times this value. Independent of fireplace and roof-piece multipliers. Zero stops covered melting but still blocks snowfall.");

            seasonalSnowFootstepReduction = serverConfig("Season - Winter snow", "Snow reduction per footstep", defaultValue: 0.01f,
                new ConfigDescription("Seasonal snow buildup removed by each footstep on a building piece. Applies to players and creatures. This is an absolute amount, not a percentage of the remaining snow. Set to 0 to disable trampling.", new AcceptableValueRange<float>(0f, 1f)));
            seasonalSnowFootstepsCanClear = serverConfig("Season - Winter snow", "Footsteps can clear snow completely", defaultValue: false,
                "Allow footsteps to reduce seasonal snow buildup to zero. When disabled, footsteps stop at the piece's configured minimum buildup, including the reduced range, and do not change snow already below that minimum. Heat and hoe clearing are not affected.");

            showSnowDiagnosticsOnHover = clientConfig("Season - Winter snow", "Show snow diagnostics on hover", defaultValue: false,
                "Shows technical seasonal snow runtime information while hovering a building piece.");
            showSnowDiagnosticsOnHover.SettingChanged += (sender, args) => SeasonalSnowDiagnostics.ClearCache();

            enableSeasonalSnow.SettingChanged += (sender, args) => SeasonalSnow.OnEnabledConfigChanged();
            seasonalSnowBuildup.SettingChanged += (sender, args) => SeasonalSnow.OnSnowRangeConfigChanged();
            reducedSeasonalSnowBuildup.SettingChanged += (sender, args) => SeasonalSnow.OnSnowRangeConfigChanged();
            seasonalSnowAccumulationSpeed.SettingChanged += (sender, args) => SeasonalSnow.OnAccumulationSpeedConfigChanged();
            seasonalSnowHeatSourceMeltMultiplier.SettingChanged += (sender, args) => SeasonalSnow.OnHeatConfigChanged();
            seasonalSnowHeatDistanceMultipliers.SettingChanged += (sender, args) => SeasonalSnow.OnHeatConfigChanged(rebuildLinks: true);
            seasonalSnowHeatSourceCheckDistance.SettingChanged += (sender, args) => SeasonalSnow.OnHeatConfigChanged(rebuildLinks: true, reindexSources: true);
            seasonalSnowSelfHeatMultiplier.SettingChanged += (sender, args) => SeasonalSnow.OnHeatConfigChanged(rebuildLinks: true);
            seasonalSnowInteractiveObjectMeltMultiplier.SettingChanged += (sender, args) => SeasonalSnow.OnHeatConfigChanged();
            seasonalSnowLeakyPieceMeltMultiplier.SettingChanged += (sender, args) => SeasonalSnow.OnHeatConfigChanged();
            seasonalSnowRoofPieceMeltMultiplier.SettingChanged += (sender, args) => SeasonalSnow.OnHeatConfigChanged();
            seasonalSnowCoveredPieceMeltMultiplier.SettingChanged += (sender, args) => SeasonalSnow.OnHeatConfigChanged();

            enableFrozenWater = serverConfig("Season - Winter ocean", "Enable frozen water", defaultValue: true, "Enable frozen water in winter");
            waterFreezesInWinterDays = serverConfig("Season - Winter ocean", "Freeze the water at given days from to", defaultValue: new Vector2(6f, 9f), "Water will freeze in the first set day of winter and will be unfrozen after second set day");
            enableIceFloes = serverConfig("Season - Winter ocean", "Enable ice floes in winter", defaultValue: true,
                "Enable seasonal ocean floes. Disabling removes marked floes and resets their placement markers on the server. Advanced settings are in Seasonal ice floes.json.");
            iceFloesInWinterDays = serverConfig("Season - Winter ocean", "Fill the water with ice floes at given days from to", defaultValue: new Vector2(4f, 10f),
                new ConfigDescription("Inclusive winter-day range for seasonal floes. Outside this interval the server removes them.", new SeasonalIceFloeSettings.WinterDayRange()));
            enableInlandShoreIce = serverConfig("Season - Winter ocean", "Enable inland shore ice in winter", defaultValue: true,
                "Place shore ice on inland and shallow water. Reduce waves in shallow water all winter, even outside the ice placement period. Set depths and height offsets in Seasonal shore ice.json. The Deep North and the Ashlands are unaffected.");
            inlandShoreIceInWinterDays = serverConfig("Season - Winter ocean", "Fill inland water with shore ice at given days from to", defaultValue: new Vector2(1f, 10f),
                new ConfigDescription("Inclusive winter-day range for inland shore ice. Shore ice is removed when water freezes completely or the interval ends.", new SeasonalIceFloeSettings.WinterDayRange(new Vector2(1f, 10f))));
            iceFloesHealth = serverConfig("Season - Winter ocean", "Health of ice floes", defaultValue: 20f,
                new ConfigDescription("Base health scaled by floe volume and world level during spawning. Existing floes require respawning to change health.", new SeasonalIceFloeSettings.HealthRange()));
            SeasonalIceFloeSettings.Initialize(Config);
            enableNightMusicOnFrozenOcean = config("Season - Winter ocean", "Enable music while travelling frozen ocean at night", defaultValue: true, "Enables special frozen ocean music");
            placeShipAboveFrozenOcean = serverConfig("Season - Winter ocean", "Place ship above frozen ocean surface", defaultValue: false, "Place ship above frozen ocean surface to move them without destroying");
            placeFloatingContainersAboveFrozenOcean = serverConfig("Season - Winter ocean", "Place floating containers above frozen ocean surface", defaultValue: false, "Place floating containers above frozen ocean surface");

            enableFrozenWater.SettingChanged += (sender, args) => { ZoneSystemVariantController.UpdateWaterState(); LoadingTips.UpdateLoadingTips(); };
            enableIceFloes.SettingChanged += (sender, args) => ZoneSystemVariantController.UpdateWaterState();
            waterFreezesInWinterDays.SettingChanged += (sender, args) => ZoneSystemVariantController.UpdateWaterState();
            iceFloesInWinterDays.SettingChanged += (sender, args) => ZoneSystemVariantController.UpdateWaterState();
            enableInlandShoreIce.SettingChanged += (sender, args) => ZoneSystemVariantController.UpdateWaterState();
            inlandShoreIceInWinterDays.SettingChanged += (sender, args) => ZoneSystemVariantController.UpdateWaterState();
            placeShipAboveFrozenOcean.SettingChanged += (sender, args) => ZoneSystemVariantController.UpdateShipsPositions();
            placeFloatingContainersAboveFrozenOcean.SettingChanged += (sender, args) => ZoneSystemVariantController.UpdateFloatingPositions();

            const string slipperinessSection = "Season - Winter ocean - Slipperiness";
            frozenOceanSlidingEnabled = serverConfig(slipperinessSection, "Enabled", defaultValue: true,
                "Enable slipping on seasonal frozen water for players and creatures, including ice skates. Does not change native slippery surfaces.");
            frozenOceanUseVanillaSlippingPlayers = serverConfig(slipperinessSection, "Use vanilla slipping for players", defaultValue: false,
                "Use Valheim's native slipping for ordinary players on seasonal frozen water instead of Seasons controlled inertia and long glide. Disables Seasons run-up, cadence and FOV cues. Skates remain native, and ice shoes remain unaffected. Requires Enabled and a nonzero Basic slipperiness factor.");
            frozenOceanUseVanillaSlippingCreatures = serverConfig(slipperinessSection, "Use vanilla slipping for creatures", defaultValue: false,
                "Use Valheim's native slipping for non-player creatures on seasonal frozen water instead of Seasons short controlled inertia. Vanilla slipping can carry creatures far and interfere with AI movement. Requires Enabled and a nonzero Basic slipperiness factor.");
            frozenOceanSlipperiness = serverConfig(slipperinessSection, "Basic slipperiness factor", defaultValue: 1.25f,
                new ConfigDescription("Scales the basic coast duration and reduces lateral grip and braking. Zero disables seasonal ice slipping entirely.", new AcceptableValueRange<float>(0f, 5f)));
            frozenOceanSlidingSpeedMultiplier = serverConfig(slipperinessSection, "Movement speed multiplier", defaultValue: 1f,
                new ConfigDescription("Scales requested walking, jogging and running speed on seasonal ice. Limited to 100% of the speed already calculated by the game and other mods. Does not erase existing momentum or external impulses.", new AcceptableValueRange<float>(0.1f, 1f)));
            frozenOceanSlidingAcceleration = serverConfig(slipperinessSection, "Movement acceleration", defaultValue: 12f,
                new ConfigDescription("Basic forward acceleration in meters per second squared. Long glides use their own acceleration duration.", new AcceptableValueRange<float>(0.1f, 50f)));
            frozenOceanSlidingSteering = serverConfig(slipperinessSection, "Basic steering acceleration", defaultValue: 5f,
                new ConfigDescription("Lateral grip in meters per second squared, divided by Basic slipperiness factor. Lower values preserve sideways momentum longer.", new AcceptableValueRange<float>(0.1f, 50f)));
            frozenOceanSlidingBraking = serverConfig(slipperinessSection, "Basic braking deceleration", defaultValue: 4f,
                new ConfigDescription("Braking against movement input in meters per second squared, divided by Basic slipperiness factor.", new AcceptableValueRange<float>(0.1f, 50f)));
            frozenOceanSlidingCoasting = serverConfig(slipperinessSection, "Basic coasting deceleration", defaultValue: 1.5f,
                new ConfigDescription("Deceleration without movement input in meters per second squared, divided by Basic slipperiness factor.", new AcceptableValueRange<float>(0.01f, 20f)));
            frozenOceanSlidingMinimumSpeed = serverConfig(slipperinessSection, "Basic coasting minimum speed", defaultValue: 1f,
                new ConfigDescription("Below this horizontal speed, idle movement settles using basic braking instead of the slower coasting deceleration.", new AcceptableValueRange<float>(0.01f, 10f)));
            frozenOceanSlidingFriction = serverConfig(slipperinessSection, "Basic collider friction", defaultValue: 0.05f,
                new ConfigDescription("Capsule friction during ordinary player movement on seasonal ice. Higher values add physical contact losses on top of configured deceleration.", new AcceptableValueRange<float>(0f, 1f)));
            frozenOceanGlidingEnabled = serverConfig(slipperinessSection, "Long glide enabled", defaultValue: true,
                "Allow ordinary-shoe players to earn a long glide by running steadily on seasonal ice, then releasing movement. Run again during a glide to preserve momentum and recharge. Other actions cancel the glide to basic inertia.");
            frozenOceanGlidingRunUpTime = serverConfig(slipperinessSection, "Steady run duration", defaultValue: 2f,
                new ConfigDescription("Seconds of actual grounded running in approximately the same direction before visual glide preparation begins. Running again during any active long glide skips this stage, but still requires the full charge duration.", new AcceptableValueRange<float>(0f, 20f)));
            frozenOceanGlidingRunUpSpeed = serverConfig(slipperinessSection, "Run-up speed fraction", defaultValue: 0.85f,
                new ConfigDescription("Minimum fraction of the fully modified running speed required to prepare and launch a glide. Running against an obstacle does not charge it.", new AcceptableValueRange<float>(0.1f, 1f)));
            frozenOceanGlidingRunUpAngle = serverConfig(slipperinessSection, "Run-up alignment angle", defaultValue: 45f,
                new ConfigDescription("Maximum angle between actual velocity, movement input and the heading captured at the start of preparation. Larger turns restart preparation.", new AcceptableValueRange<float>(0f, 90f)));
            frozenOceanGlidingChargeTime = serverConfig(slipperinessSection, "Glide charge duration", defaultValue: 2f,
                new ConfigDescription("Seconds of steady running during which the running animation and FOV cue ramp up. Completing this stage earns one glide boost; releasing movement earlier keeps basic inertia. Also required when renewing a boosted glide.", new AcceptableValueRange<float>(0.1f, 20f)));
            frozenOceanGlidingReleaseGrace = serverConfig(slipperinessSection, "Glide release grace", defaultValue: 0.25f,
                new ConfigDescription("Seconds to retain a completed charge when Run is released slightly before movement. Does not extend readiness through actions, obstacles, a surface change or UI input capture.", new AcceptableValueRange<float>(0f, 2f)));
            frozenOceanGlidingSpeedBonus = serverConfig(slipperinessSection, "Long glide speed bonus", defaultValue: 0.2f,
                new ConfigDescription("Maximum earned speed bonus during a long glide in still air. 0.20 gives a peak of 120% of the last fully modified running speed after acceleration. Wind can modify the peak. Does not stack.", new AcceptableValueRange<float>(0f, 1f)));
            frozenOceanGlidingAccelerationDuration = serverConfig(slipperinessSection, "Long glide acceleration duration", defaultValue: 2f,
                new ConfigDescription("Seconds to accelerate smoothly from the entry speed toward the peak glide speed after releasing movement. Turning and other speed losses are not recovered.", new AcceptableValueRange<float>(0.1f, 20f)));
            frozenOceanGlidingBonusDuration = serverConfig(slipperinessSection, "Long glide bonus duration", defaultValue: 30f,
                new ConfigDescription("Seconds after acceleration for a straight unobstructed glide to lose its speed bonus and reach 100% running speed in still air.", new AcceptableValueRange<float>(0.1f, 300f)));
            frozenOceanGlidingCoastDuration = serverConfig(slipperinessSection, "Long glide coast duration", defaultValue: 10f,
                new ConfigDescription("Seconds after the bonus phase in still air to slow from 100% to Long glide end speed fraction, then return to basic inertia. Wind changes the duration. Turns, contact friction and obstacles can end a glide earlier.", new AcceptableValueRange<float>(0.1f, 120f)));
            frozenOceanGlidingEndSpeed = serverConfig(slipperinessSection, "Long glide end speed fraction", defaultValue: 0.9f,
                new ConfigDescription("Fraction of the captured running speed at which the animated glide ends. The duration limit also ends it even if an external impulse kept the body moving faster.", new AcceptableValueRange<float>(0.1f, 1f)));
            frozenOceanGlidingAnimationBonus = serverConfig(slipperinessSection, "Run-up animation speed bonus", defaultValue: 0.25f,
                new ConfigDescription("Visual locomotion-speed bonus at full charge. Rises smoothly during preparation and fades on release or cancellation. Does not accelerate the body or change attack, dodge or jump animation speed.", new AcceptableValueRange<float>(0f, 1f)));
            frozenOceanGlidingFovEnabled = clientConfig(slipperinessSection, "Glide FOV cue", defaultValue: true,
                "Add a visual FOV offset during glide preparation and boosted gliding. Does not change the configured camera FOV or gameplay speed.");
            frozenOceanGlidingMaxFov = clientConfig(slipperinessSection, "Maximum glide FOV", defaultValue: 110f,
                new ConfigDescription("Maximum horizontal field of view in degrees during glide preparation and boosted gliding. Converted to the camera's vertical FOV for the current aspect ratio. Never narrows a wider normal view.", new AcceptableValueRange<float>(60f, 150f)));
            frozenOceanGlidingTurnSpeed = serverConfig(slipperinessSection, "Long glide turn speed", defaultValue: 25f,
                new ConfigDescription("Maximum steering rate in degrees per second while using mouse look or controller look. Zero keeps the entry direction.", new AcceptableValueRange<float>(0f, 180f)));
            frozenOceanGlidingTurnLoss = serverConfig(slipperinessSection, "Long glide turning speed loss", defaultValue: 0.2f,
                new ConfigDescription("Additional speed lost in meters per second for each radian of actual trajectory turn. Steering cannot accelerate the player.", new AcceptableValueRange<float>(0f, 10f)));
            frozenOceanGlidingWindSpeed = serverConfig(slipperinessSection, "Long glide wind speed influence", defaultValue: 0.05f,
                new ConfigDescription("Speed fraction added or subtracted from the glide peak at release, scaled by the wind along the travel direction. 0.05 changes a 120% peak to 115% in maximum headwind or 125% in maximum tailwind. Zero disables this effect.", new AcceptableValueRange<float>(0f, 0.2f)));
            frozenOceanGlidingWindDeceleration = serverConfig(slipperinessSection, "Long glide wind deceleration influence", defaultValue: 0.25f,
                new ConfigDescription("Scales the rate of the two slowing phases using current wind along the travel direction. 0.25 gives 125% of the normal rate in maximum headwind or 75% in maximum tailwind. Does not change acceleration duration or running.", new AcceptableValueRange<float>(0f, 0.75f)));
            frozenOceanGlidingWindLateral = serverConfig(slipperinessSection, "Long glide wind lateral influence", defaultValue: 0.1f,
                new ConfigDescription("Adds the lateral component of wind to the glide steering direction. 0.10 gives up to about 5.7 degrees of drift. Zero disables wind drift. Does not affect running.", new AcceptableValueRange<float>(0f, 0.5f)));
            frozenOceanGlidingFriction = serverConfig(slipperinessSection, "Long glide collider friction", defaultValue: 0f,
                new ConfigDescription("Capsule friction during the animated long glide. Zero leaves deceleration to the glide calculation.", new AcceptableValueRange<float>(0f, 1f)));
            frozenOceanSlidingInputDeadZone = serverConfig(slipperinessSection, "Movement input dead zone", defaultValue: 0.1f,
                new ConfigDescription("Analog movement magnitude below which input is treated as released. Keyboard movement always cancels a long glide.", new AcceptableValueRange<float>(0.001f, 0.5f)));
            showSlidingDiagnosticsOnHover = clientConfig(slipperinessSection, "Show sliding diagnostics on hover", defaultValue: false,
                "Show live local sliding state, speeds, phase timers, FOV, animation and the last interruption in the crosshair hover text. Useful for recording gameplay tests.");
            showSlidingDiagnosticsOnHover.SettingChanged += (sender, args) => CharacterExtentions_FrozenOceanSliding.ClearSlidingDiagnostics();
            frozenOceanSlidingEnabled.SettingChanged += (sender, args) => CharacterExtentions_FrozenOceanSliding.ResetWorldState();
            frozenOceanUseVanillaSlippingPlayers.SettingChanged += (sender, args) => CharacterExtentions_FrozenOceanSliding.ResetWorldState();
            frozenOceanGlidingEnabled.SettingChanged += (sender, args) => CharacterExtentions_FrozenOceanSliding.ResetWorldState();

            summerHeatCoolingFoods = serverConfig("Season - Summer heat", "Cooling foods", defaultValue: "Eyescream,$item_eyescream", GetDescriptionSeparatedStrings("Foods that help cool you down in summer. Use prefab names or localization keys. While a cooling food is active, new heat bursts are blocked. It also protects from the older warm-clothes overheat status when the main Summer Heat mechanic is disabled."));
            summerHeatEnabled = serverConfig("Season - Summer heat", "Enabled", defaultValue: true, "Turns the new Summer Heat mechanic on or off. When disabled, the heat meter, status effect, bonuses, penalties and visual heat effects are removed. The older warm-clothes overheat status can still work if 'Warm clothes add heat' is enabled.");
            summerHeatAddsExtraWarmCloth = serverConfig("Season - Summer heat", "Warm clothes add heat", defaultValue: true, "Controls the older warm-clothes overheat status. The new Summer Heat mechanic uses the Armor heat settings below, so individual armor pieces can affect heat in a more detailed way.");
            summerHeatDays = serverConfig("Season - Summer heat", "Heat days from to", defaultValue: new Vector2(4f, 7f), "Which summer days can become dangerously hot. The first number starts the hot period, the second number ends it.");
            summerHeatTimeToMax = serverConfig("Season - Summer heat", "Time to max heat", defaultValue: 180f, "How long it takes to reach 100% heat while standing in direct sun with no shade, water or other cooling help.");
            summerHeatGreenThreshold = serverConfig("Season - Summer heat", "Comfortable heat", defaultValue: 25f, new ConfigDescription("Heat percent where the warm-weather bonus is strongest. With the default 25% threshold and 20% bonus range, the bonus starts at 5%, reaches full strength at 25%, then fades out by 45%.", new AcceptableValueRange<float>(0f, 100f)));
            summerHeatNeutralThreshold = serverConfig("Season - Summer heat", "Too hot threshold", defaultValue: 60f, new ConfigDescription("Heat percent where penalties begin. With the default 60% threshold and 20% penalty range, negative effects start at 60% and reach full strength at 80%.", new AcceptableValueRange<float>(0f, 100f)));
            summerHeatMaxThreshold = serverConfig("Season - Summer heat", "Overheated threshold", defaultValue: 95f, new ConfigDescription("Heat percent where the worst heat state begins. This is where the soft HP cap damage can become active.", new AcceptableValueRange<float>(0f, 100f)));
            summerHeatNightFactor = serverConfig("Season - Summer heat", "Night warmth factor", defaultValue: 0.5f, new ConfigDescription("How warm summer nights remain compared to daytime. At 50%, night can only hold about half of the daytime heat: the air is still warm, but without direct sun you should cool down toward a safer level instead of building up to full overheating. Set to 0% to reduce the normal night heat cap to zero.", new AcceptableValueRange<float>(0f, 1f), new CustomConfigs.ConfigurationManagerAttributes { ShowRangeAsPercent = true }));
            summerHeatZoneHysteresis = serverConfig("Season - Summer heat", "State switch buffer", defaultValue: 10f, new ConfigDescription("Small buffer around heat states, in percentage points. It prevents the status from rapidly switching back and forth when your heat is close to a boundary.", new AcceptableValueRange<float>(0f, 100f)));
            summerHeatGreenFadeWidth = serverConfig("Season - Summer heat", "Comfortable heat range", defaultValue: 20f, new ConfigDescription("How wide the bonus area is around comfortable heat, in percentage points. With the default 25% threshold and 20% range, the bonus starts at 5%, reaches full strength at 25%, then fades out by 45%.", new AcceptableValueRange<float>(0f, 100f)));
            summerHeatRedRampWidth = serverConfig("Season - Summer heat", "Penalty buildup range", defaultValue: 20f, new ConfigDescription("How gradually penalties build after you become too hot, in percentage points. With the default 60% threshold and 20% range, negative effects start at 60% and reach full strength at 80%.", new AcceptableValueRange<float>(0f, 100f)));
            summerHeatMaxOverflow = serverConfig("Season - Summer heat", "Overheat buffer", defaultValue: 5f, new ConfigDescription("Small hidden heat reserve above 100%, in percentage points. It makes full overheating take a little time to cool off instead of disappearing instantly.", new AcceptableValueRange<float>(0f, 100f)));
            summerHeatWorldHazeEnabled = config("Season - Summer heat", "World heat haze", defaultValue: true, "Shows a subtle world haze during hot sunny summer days. This is only visual and does not change heat buildup.");
            summerHeatPersonalDistortionEnabled = config("Season - Summer heat", "Personal heat distortion", defaultValue: true, "Shows the personal camera heat distortion when your own heat rises above the comfortable range. This is only visual and does not change heat buildup.");
            summerHeatNonSunnyEnvironments = serverConfig("Season - Summer heat", "Weather without direct sun", defaultValue: "Rain,LightRain,MistlandsRain,SlimeRain,SnowStorm,Thunder,MistlandsThunder,AshlandsThunder,Ashlands_SeaStorm,Mist,Ashlands_Misty,Ashlands_RainCinder,Ashlands_CinderRain", GetDescriptionSeparatedStrings("Technical weather list. Use internal EnvMan weather object names or particle system names, separated by commas. If the current weather matches one of these names, Summer Heat treats the sky as not sunny and direct sunlight heat stops."));
            summerHeatInstantHeatSources = serverConfig("Season - Summer heat", "Actions add heat", defaultValue: true, "If enabled, jumps, attacks, dodges and blocks add small heat bursts during Summer Heat.");
            summerHeatCampFireAddsHeat = serverConfig("Season - Summer heat", "Campfire adds heat", defaultValue: true, "If enabled, standing near a campfire can warm you up even during summer.");
            summerHeatEncumberedAddsHeat = serverConfig("Season - Summer heat", "Heavy load adds heat", defaultValue: true, "If enabled, carrying too much weight makes you heat up slowly.");
            summerHeatWindEffectPercent = serverConfig("Season - Summer heat", "Wind effect", defaultValue: 0.25f, new ConfigDescription("How strongly wind changes heating and cooling. With 25%, still air makes heating faster and cooling slower; strong wind does the opposite.", new AcceptableValueRange<float>(0f, 1f), new CustomConfigs.ConfigurationManagerAttributes { ShowRangeAsPercent = true }));
            summerHeatNoonEffectPercent = serverConfig("Season - Summer heat", "Midday effect", defaultValue: 0.25f, new ConfigDescription("How much stronger the sun feels around midday. With 25%, heat builds faster and cools slower near noon.", new AcceptableValueRange<float>(0f, 1f), new CustomConfigs.ConfigurationManagerAttributes { ShowRangeAsPercent = true }));

            summerHeatArmorHeatEnabled = serverConfig("Season - Summer heat - Armor heat", "Enabled", defaultValue: true, "Let equipped armor change how quickly you heat up and cool down. This replaces the simple 'two warm pieces add heat' rule inside the new Summer Heat mechanic.");
            summerHeatOpenHelmetItems = serverConfig("Season - Summer heat - Armor heat", "Open helmets", defaultValue: "HelmetAshlandsMediumHood,HelmetBerserkerUndead,HelmetBronze,HelmetDverger,HelmetFishingHat,HelmetMidsummerCrown,HelmetTrollLeather,HelmetHat1,HelmetHat2,HelmetHat5,HelmetHat6,HelmetHat7,HelmetHat10", GetDescriptionSeparatedStrings("Helmets that leave enough of the head open to trap less heat. Use prefab names or localization keys, separated by commas. Items in this list heat less than closed helmets."));
            summerHeatBareHeadHairItems = serverConfig("Season - Summer heat - Armor heat", "Bare head hairstyles", defaultValue: "HairNone,Hair9,Hair24,Hair14", GetDescriptionSeparatedStrings("Hairstyles that leave the head fully exposed to heat. Use internal hair item names, separated by commas. When no helmet is equipped, listed hairstyles add another 20% heating in direct sun and another 20% cooling outside direct sun. For an empty hair slot, use none, bald, balded or HairNone."));
            summerHeatLightCloakItems = serverConfig("Season - Summer heat - Armor heat", "Light cloaks", defaultValue: "", GetDescriptionSeparatedStrings("Cloaks that should behave like light summer clothing. Use prefab names or localization keys, separated by commas. Items in this list reduce heat gain and help cooling a little."));
            summerHeatOpenChestItems = serverConfig("Season - Summer heat - Armor heat", "Open chest armor", defaultValue: "ArmorBerserkerChest,ArmorBerserkerUndeadChest", GetDescriptionSeparatedStrings("Chest pieces that leave the body more open. Use prefab names or localization keys, separated by commas. Items in this list heat less than closed armor."));
            summerHeatOpenLegItems = serverConfig("Season - Summer heat - Armor heat", "Open leg armor", defaultValue: "ArmorBerserkerLegs,ArmorBerserkerUndeadLegs", GetDescriptionSeparatedStrings("Leg pieces that leave the body more open. Use prefab names or localization keys, separated by commas. Items in this list heat less than closed armor."));
            summerHeatUncoveredHeadSunHeating = serverConfig("Season - Summer heat - Armor heat", "Uncovered head sun heating", defaultValue: 0.25f, new ConfigDescription("How much faster you heat up in direct sun with no helmet. At 25%, sun heat becomes 25% stronger.", new AcceptableValueRange<float>(0f, 1f), new CustomConfigs.ConfigurationManagerAttributes { ShowRangeAsPercent = true }));
            summerHeatUncoveredHeadShadeCooling = serverConfig("Season - Summer heat - Armor heat", "Uncovered head shade cooling", defaultValue: 0.2f, new ConfigDescription("How much faster you cool down without a helmet when you are not in direct sun. At 20%, cooling becomes 20% stronger.", new AcceptableValueRange<float>(0f, 1f), new CustomConfigs.ConfigurationManagerAttributes { ShowRangeAsPercent = true }));
            summerHeatOpenHelmetHeating = serverConfig("Season - Summer heat - Armor heat", "Open helmet heating", defaultValue: 0.1f, new ConfigDescription("Extra heat gain from helmets listed as open. At 10%, you heat up 10% faster while wearing one.", new AcceptableValueRange<float>(0f, 1f), new CustomConfigs.ConfigurationManagerAttributes { ShowRangeAsPercent = true }));
            summerHeatClosedHelmetHeating = serverConfig("Season - Summer heat - Armor heat", "Closed helmet heating", defaultValue: 0.2f, new ConfigDescription("Extra heat gain from any helmet not listed as open. At 20%, you heat up 20% faster while wearing one.", new AcceptableValueRange<float>(0f, 1f), new CustomConfigs.ConfigurationManagerAttributes { ShowRangeAsPercent = true }));
            summerHeatClosedHelmetCoolingPenalty = serverConfig("Season - Summer heat - Armor heat", "Closed helmet cooling penalty", defaultValue: 0.1f, new ConfigDescription("How much closed helmets slow cooling. At 10%, cooling becomes 10% weaker while wearing one.", new AcceptableValueRange<float>(0f, 1f), new CustomConfigs.ConfigurationManagerAttributes { ShowRangeAsPercent = true }));
            summerHeatNoCloakHeatingReduction = serverConfig("Season - Summer heat - Armor heat", "No cloak heating reduction", defaultValue: 0.1f, new ConfigDescription("How much slower you heat up without a cloak. At 10%, heat gain becomes 10% weaker.", new AcceptableValueRange<float>(0f, 1f), new CustomConfigs.ConfigurationManagerAttributes { ShowRangeAsPercent = true }));
            summerHeatNoCloakCoolingBonus = serverConfig("Season - Summer heat - Armor heat", "No cloak cooling bonus", defaultValue: 0.15f, new ConfigDescription("How much faster you cool down without a cloak. At 15%, cooling becomes 15% stronger.", new AcceptableValueRange<float>(0f, 1f), new CustomConfigs.ConfigurationManagerAttributes { ShowRangeAsPercent = true }));
            summerHeatLightCloakHeatingReduction = serverConfig("Season - Summer heat - Armor heat", "Light cloak heating reduction", defaultValue: 0.05f, new ConfigDescription("How much slower you heat up with a cloak listed as light. At 5%, heat gain becomes 5% weaker.", new AcceptableValueRange<float>(0f, 1f), new CustomConfigs.ConfigurationManagerAttributes { ShowRangeAsPercent = true }));
            summerHeatLightCloakCoolingBonus = serverConfig("Season - Summer heat - Armor heat", "Light cloak cooling bonus", defaultValue: 0.1f, new ConfigDescription("How much faster you cool down with a cloak listed as light. At 10%, cooling becomes 10% stronger.", new AcceptableValueRange<float>(0f, 1f), new CustomConfigs.ConfigurationManagerAttributes { ShowRangeAsPercent = true }));
            summerHeatCloakHeating = serverConfig("Season - Summer heat - Armor heat", "Cloak heating", defaultValue: 0.15f, new ConfigDescription("Extra heat gain from ordinary cloaks. At 15%, you heat up 15% faster while wearing one.", new AcceptableValueRange<float>(0f, 1f), new CustomConfigs.ConfigurationManagerAttributes { ShowRangeAsPercent = true }));
            summerHeatColdCloakHeating = serverConfig("Season - Summer heat - Armor heat", "Cold cloak heating", defaultValue: 0.3f, new ConfigDescription("Extra heat gain from cloaks with frost resistance. At 30%, you heat up 30% faster while wearing one.", new AcceptableValueRange<float>(0f, 1f), new CustomConfigs.ConfigurationManagerAttributes { ShowRangeAsPercent = true }));
            summerHeatColdCloakCoolingPenalty = serverConfig("Season - Summer heat - Armor heat", "Cold cloak cooling penalty", defaultValue: 0.1f, new ConfigDescription("How much frost-resistant cloaks slow cooling. At 10%, cooling becomes 10% weaker.", new AcceptableValueRange<float>(0f, 1f), new CustomConfigs.ConfigurationManagerAttributes { ShowRangeAsPercent = true }));
            summerHeatEmptyArmorSlotHeatingReduction = serverConfig("Season - Summer heat - Armor heat", "Empty body slot heating reduction", defaultValue: 0.1f, new ConfigDescription("How much slower you heat up for each empty chest or leg armor slot. At 10%, each empty slot reduces heat gain by 10%.", new AcceptableValueRange<float>(0f, 1f), new CustomConfigs.ConfigurationManagerAttributes { ShowRangeAsPercent = true }));
            summerHeatEmptyArmorSlotCoolingBonus = serverConfig("Season - Summer heat - Armor heat", "Empty body slot cooling bonus", defaultValue: 0.15f, new ConfigDescription("How much faster you cool down for each empty chest or leg armor slot. At 15%, each empty slot improves cooling by 15%.", new AcceptableValueRange<float>(0f, 1f), new CustomConfigs.ConfigurationManagerAttributes { ShowRangeAsPercent = true }));
            summerHeatOpenArmorHeatingReduction = serverConfig("Season - Summer heat - Armor heat", "Open armor heating reduction", defaultValue: 0.05f, new ConfigDescription("How much slower you heat up with chest or leg armor listed as open. At 5%, each matching item reduces heat gain by 5%.", new AcceptableValueRange<float>(0f, 1f), new CustomConfigs.ConfigurationManagerAttributes { ShowRangeAsPercent = true }));
            summerHeatOpenArmorCoolingBonus = serverConfig("Season - Summer heat - Armor heat", "Open armor cooling bonus", defaultValue: 0.05f, new ConfigDescription("How much faster you cool down with chest or leg armor listed as open. At 5%, each matching item improves cooling by 5%.", new AcceptableValueRange<float>(0f, 1f), new CustomConfigs.ConfigurationManagerAttributes { ShowRangeAsPercent = true }));
            summerHeatClosedArmorHeating = serverConfig("Season - Summer heat - Armor heat", "Closed armor heating", defaultValue: 0.1f, new ConfigDescription("Extra heat gain from ordinary chest and leg armor. At 10%, each closed item makes you heat up 10% faster.", new AcceptableValueRange<float>(0f, 1f), new CustomConfigs.ConfigurationManagerAttributes { ShowRangeAsPercent = true }));
            summerHeatColdArmorHeating = serverConfig("Season - Summer heat - Armor heat", "Cold armor heating", defaultValue: 0.25f, new ConfigDescription("Extra heat gain from chest and leg armor with frost resistance. At 25%, each warm item makes you heat up 25% faster.", new AcceptableValueRange<float>(0f, 1f), new CustomConfigs.ConfigurationManagerAttributes { ShowRangeAsPercent = true }));
            summerHeatColdArmorCoolingPenalty = serverConfig("Season - Summer heat - Armor heat", "Cold armor cooling penalty", defaultValue: 0.1f, new ConfigDescription("How much frost-resistant chest and leg armor slows cooling. At 10%, each warm item makes cooling 10% weaker.", new AcceptableValueRange<float>(0f, 1f), new CustomConfigs.ConfigurationManagerAttributes { ShowRangeAsPercent = true }));

            summerHeatDamageEnabled = serverConfig("Season - Summer heat - Damage in red zone", "Enable heat damage", defaultValue: true,
                "Allow Summer Heat to deal periodic health damage. Disable to keep heat accumulation, zones, visual feedback and other heat modifiers without this damage. Damage tuning values are preserved.");
            summerHeatDamageTickInterval = serverConfig("Season - Summer heat - Damage in red zone", "Damage tick interval", defaultValue: 2f, "Seconds between damage ticks while heat is forcing your health down.");
            summerHeatDamageHealthPerTickMinHealthPercentage = serverConfig("Season - Summer heat - Damage in red zone", "Soft HP cap percentage", defaultValue: 0.8f, new ConfigDescription("Lowest health percentage that Summer Heat can push you toward. You will take constant damage when your HP is higher than this percent. This damage only lowers current HP toward the set mark; it does not reduce your real maximum HP. Values below 1% are treated as 1%.", new AcceptableValueRange<float>(0f, 1f), new CustomConfigs.ConfigurationManagerAttributes { ShowRangeAsPercent = true }));
            summerHeatDamageHealthPerTick = serverConfig("Season - Summer heat - Damage in red zone", "Damage per tick", defaultValue: 2f, "How much damage is dealt each tick while Summer Heat is pushing your HP down toward the soft cap.");
            summerHeatDamageHitType = serverConfig("Season - Summer heat - Damage in red zone", "Damage hit type", defaultValue: HitData.HitType.Self, "How the game should mark this damage. Most players can leave this unchanged.");
            summerHeatDamageMaxOnly = serverConfig("Season - Summer heat - Damage in red zone", "Damage only when overheated", defaultValue: true, "If enabled, HP cap damage waits until the status reaches Overheated. If disabled, the damage can start as soon as the top heat damage ramp begins near the end of the red zone.");

            summerHeatStaminaUseMultiplier = serverConfig("Season - Summer heat - Multipliers", "Stamina use effect", defaultValue: 0.2f, new ConfigDescription("How strongly heat changes running stamina cost. With 20%, red heat can make running cost up to 20% more, while comfortable heat can make it cost up to 20% less.", new AcceptableValueRange<float>(0f, 1f), new CustomConfigs.ConfigurationManagerAttributes { ShowRangeAsPercent = true }));
            summerHeatAdrenalineMultiplier = serverConfig("Season - Summer heat - Multipliers", "Adrenaline effect", defaultValue: 0.15f, new ConfigDescription("How strongly heat changes adrenaline use. With 15%, red heat can cost up to 15% more, while comfortable heat can cost up to 15% less.", new AcceptableValueRange<float>(0f, 1f), new CustomConfigs.ConfigurationManagerAttributes { ShowRangeAsPercent = true }));
            summerHeatHealthRegenMultiplier = serverConfig("Season - Summer heat - Multipliers", "Health regen effect", defaultValue: 0.15f, new ConfigDescription("How strongly heat changes health regeneration. With 15%, red heat can reduce regeneration by up to 15%, while comfortable heat can increase it by up to 15%.", new AcceptableValueRange<float>(0f, 1f), new CustomConfigs.ConfigurationManagerAttributes { ShowRangeAsPercent = true }));
            summerHeatStaminaRegenMultiplier = serverConfig("Season - Summer heat - Multipliers", "Stamina regen effect", defaultValue: 0.15f, new ConfigDescription("How strongly heat changes stamina regeneration. With 15%, red heat can reduce regeneration by up to 15%, while comfortable heat can increase it by up to 15%.", new AcceptableValueRange<float>(0f, 1f), new CustomConfigs.ConfigurationManagerAttributes { ShowRangeAsPercent = true }));
            summerHeatEitrRegenMultiplier = serverConfig("Season - Summer heat - Multipliers", "Eitr regen effect", defaultValue: 0.1f, new ConfigDescription("How strongly heat changes eitr regeneration. With 10%, red heat can reduce regeneration by up to 10%, while comfortable heat can increase it by up to 10%.", new AcceptableValueRange<float>(0f, 1f), new CustomConfigs.ConfigurationManagerAttributes { ShowRangeAsPercent = true }));

            bool myLittleUiStatusElementEnabled = Compatibility.MyLittleUICompat.IsMapStatusEffectListElementEnabled();
            SummerHeatBarTagMode defaultSummerHeatBarTagMode = myLittleUiStatusElementEnabled ? SummerHeatBarTagMode.Sup : SummerHeatBarTagMode.None;
            int defaultSummerHeatBarSegments = myLittleUiStatusElementEnabled ? 12 : 10;

            summerHeatStatusEffectDisplay = config("Season - Summer heat - Status", "Status effect visibility", defaultValue: SummerHeatStatusEffectDisplay.StatusList, "Where to show the Summer Heat status effect. StatusList shows it normally, RavenMenuOnly hides it from the status list but keeps it in the Raven active effects menu, None hides it everywhere.");
            summerHeatRavenTechnicalInfo = config("Season - Summer heat - Status", "Raven menu technical info", defaultValue: false, "Show extra heat numbers in the Raven active effects menu. Useful for server admins while tuning the mechanic.");
            summerHeatDisplayMode = config("Season - Summer heat - Status", "Value display mode", defaultValue: SummerHeatDisplayMode.Bar, "How the status icon shows current heat: bar, percent, or nothing.");
            summerHeatBarTagMode = config("Season - Summer heat - Status", "Bar vertical tag", defaultValue: defaultSummerHeatBarTagMode, "Optional rich-text tag around the heat bar. Sup makes compact raised blocks, Sub lowers them, None draws the bar without vertical adjustment. Defaults to None when My Little UI custom map status-effect elements are enabled.");
            summerHeatBarSegments = config("Season - Summer heat - Status", "Bar segments", defaultValue: defaultSummerHeatBarSegments, new ConfigDescription("Number of blocks in the heat bar. Defaults to 10 when My Little UI custom map status-effect elements are enabled.", new AcceptableValueRange<int>(1, 32)));
            summerHeatBarSymbol = config("Season - Summer heat - Status", "Bar symbol", defaultValue: "▄", "Character used for each heat bar block. Use one character, for example ▄, ▀, ■ or ▬.");
            summerHeatBarMinBrightness = config("Season - Summer heat - Status", "Bar minimum brightness", defaultValue: 0.2f, new ConfigDescription("Brightness of empty bar blocks. Higher values make the empty part easier to see.", new AcceptableValueRange<float>(0f, 1f), new CustomConfigs.ConfigurationManagerAttributes { ShowRangeAsPercent = true }));
            summerHeatBarMaxBrightness = config("Season - Summer heat - Status", "Bar maximum brightness", defaultValue: 1f, new ConfigDescription("Brightness of filled bar blocks. Lower values make the whole bar less bright.", new AcceptableValueRange<float>(0f, 1f), new CustomConfigs.ConfigurationManagerAttributes { ShowRangeAsPercent = true }));
            summerHeatBarBonusColor = config("Season - Summer heat - Status", "Bar color bonus", defaultValue: new Color(0.49804f, 0.72941f, 0.03529f, 1f), "Color used when current heat gives bonuses.");
            summerHeatBarNeutralColor = config("Season - Summer heat - Status", "Bar color neutral", defaultValue: new Color(0.84314f, 0.72941f, 0.03529f, 1f), "Color used when current heat is safe but gives no bonus.");
            summerHeatBarPenaltyColor = config("Season - Summer heat - Status", "Bar color penalty", defaultValue: new Color(0.69020f, 0.34902f, 0.03529f, 1f), "Color used when current heat applies penalties.");
            summerHeatBarMaxColor = config("Season - Summer heat - Status", "Bar color overheat", defaultValue: new Color(0.72941f, 0.03529f, 0.03529f, 1f), "Color used when current heat reaches the most dangerous state.");

            EventHandler summerHeatRefreshHandler = (sender, args) =>
            {
                seasonState?.CheckOverheatStatus(Player.m_localPlayer);
                SummerHeatController.Instance?.RefreshState();
                SummerHeatVisuals.UpdateHazeState();
                LoadingTips.UpdateLoadingTips();
            };
            summerHeatEnabled.SettingChanged += summerHeatRefreshHandler;
            summerHeatAddsExtraWarmCloth.SettingChanged += summerHeatRefreshHandler;
            summerHeatCoolingFoods.SettingChanged += summerHeatRefreshHandler;
            summerHeatDays.SettingChanged += summerHeatRefreshHandler;
            summerHeatTimeToMax.SettingChanged += summerHeatRefreshHandler;
            summerHeatGreenThreshold.SettingChanged += summerHeatRefreshHandler;
            summerHeatNeutralThreshold.SettingChanged += summerHeatRefreshHandler;
            summerHeatMaxThreshold.SettingChanged += summerHeatRefreshHandler;
            summerHeatNightFactor.SettingChanged += summerHeatRefreshHandler;
            summerHeatZoneHysteresis.SettingChanged += summerHeatRefreshHandler;
            summerHeatGreenFadeWidth.SettingChanged += summerHeatRefreshHandler;
            summerHeatRedRampWidth.SettingChanged += summerHeatRefreshHandler;
            summerHeatMaxOverflow.SettingChanged += summerHeatRefreshHandler;
            summerHeatWorldHazeEnabled.SettingChanged += summerHeatRefreshHandler;
            summerHeatPersonalDistortionEnabled.SettingChanged += summerHeatRefreshHandler;
            summerHeatNonSunnyEnvironments.SettingChanged += summerHeatRefreshHandler;
            summerHeatDamageTickInterval.SettingChanged += summerHeatRefreshHandler;
            summerHeatDamageHealthPerTickMinHealthPercentage.SettingChanged += summerHeatRefreshHandler;
            summerHeatDamageHealthPerTick.SettingChanged += summerHeatRefreshHandler;
            summerHeatDamageHitType.SettingChanged += summerHeatRefreshHandler;
            summerHeatDamageMaxOnly.SettingChanged += summerHeatRefreshHandler;
            summerHeatStaminaUseMultiplier.SettingChanged += summerHeatRefreshHandler;
            summerHeatAdrenalineMultiplier.SettingChanged += summerHeatRefreshHandler;
            summerHeatHealthRegenMultiplier.SettingChanged += summerHeatRefreshHandler;
            summerHeatStaminaRegenMultiplier.SettingChanged += summerHeatRefreshHandler;
            summerHeatEitrRegenMultiplier.SettingChanged += summerHeatRefreshHandler;
            summerHeatInstantHeatSources.SettingChanged += summerHeatRefreshHandler;
            summerHeatCampFireAddsHeat.SettingChanged += summerHeatRefreshHandler;
            summerHeatEncumberedAddsHeat.SettingChanged += summerHeatRefreshHandler;
            summerHeatWindEffectPercent.SettingChanged += summerHeatRefreshHandler;
            summerHeatNoonEffectPercent.SettingChanged += summerHeatRefreshHandler;
            summerHeatArmorHeatEnabled.SettingChanged += summerHeatRefreshHandler;
            summerHeatOpenHelmetItems.SettingChanged += summerHeatRefreshHandler;
            summerHeatBareHeadHairItems.SettingChanged += summerHeatRefreshHandler;
            summerHeatLightCloakItems.SettingChanged += summerHeatRefreshHandler;
            summerHeatOpenChestItems.SettingChanged += summerHeatRefreshHandler;
            summerHeatOpenLegItems.SettingChanged += summerHeatRefreshHandler;
            summerHeatUncoveredHeadSunHeating.SettingChanged += summerHeatRefreshHandler;
            summerHeatUncoveredHeadShadeCooling.SettingChanged += summerHeatRefreshHandler;
            summerHeatOpenHelmetHeating.SettingChanged += summerHeatRefreshHandler;
            summerHeatClosedHelmetHeating.SettingChanged += summerHeatRefreshHandler;
            summerHeatClosedHelmetCoolingPenalty.SettingChanged += summerHeatRefreshHandler;
            summerHeatNoCloakHeatingReduction.SettingChanged += summerHeatRefreshHandler;
            summerHeatNoCloakCoolingBonus.SettingChanged += summerHeatRefreshHandler;
            summerHeatLightCloakHeatingReduction.SettingChanged += summerHeatRefreshHandler;
            summerHeatLightCloakCoolingBonus.SettingChanged += summerHeatRefreshHandler;
            summerHeatCloakHeating.SettingChanged += summerHeatRefreshHandler;
            summerHeatColdCloakHeating.SettingChanged += summerHeatRefreshHandler;
            summerHeatColdCloakCoolingPenalty.SettingChanged += summerHeatRefreshHandler;
            summerHeatEmptyArmorSlotHeatingReduction.SettingChanged += summerHeatRefreshHandler;
            summerHeatEmptyArmorSlotCoolingBonus.SettingChanged += summerHeatRefreshHandler;
            summerHeatOpenArmorHeatingReduction.SettingChanged += summerHeatRefreshHandler;
            summerHeatOpenArmorCoolingBonus.SettingChanged += summerHeatRefreshHandler;
            summerHeatClosedArmorHeating.SettingChanged += summerHeatRefreshHandler;
            summerHeatColdArmorHeating.SettingChanged += summerHeatRefreshHandler;
            summerHeatColdArmorCoolingPenalty.SettingChanged += summerHeatRefreshHandler;

            EventHandler summerHeatStatusDisplayHandler = (sender, args) => StatusEffectHud.EnsureTimeTextRichText();
            summerHeatStatusEffectDisplay.SettingChanged += summerHeatStatusDisplayHandler;
            summerHeatRavenTechnicalInfo.SettingChanged += summerHeatStatusDisplayHandler;
            summerHeatDisplayMode.SettingChanged += summerHeatStatusDisplayHandler;
            summerHeatBarTagMode.SettingChanged += summerHeatStatusDisplayHandler;
            summerHeatBarSegments.SettingChanged += summerHeatStatusDisplayHandler;
            summerHeatBarSymbol.SettingChanged += summerHeatStatusDisplayHandler;
            summerHeatBarMinBrightness.SettingChanged += summerHeatStatusDisplayHandler;
            summerHeatBarMaxBrightness.SettingChanged += summerHeatStatusDisplayHandler;
            summerHeatBarBonusColor.SettingChanged += summerHeatStatusDisplayHandler;
            summerHeatBarNeutralColor.SettingChanged += summerHeatStatusDisplayHandler;
            summerHeatBarPenaltyColor.SettingChanged += summerHeatStatusDisplayHandler;
            summerHeatBarMaxColor.SettingChanged += summerHeatStatusDisplayHandler;

            enableSeasonalGlobalKeys = serverConfig("Seasons - Global keys", "Enable setting seasonal Global Keys", defaultValue: false, "Enables setting seasonal global key");
            seasonalGlobalKeyFall = serverConfig("Seasons - Global keys", "Fall", defaultValue: "Season_Fall", "Seasonal global key for autumn. You can set config value like \"Season Fall\" space separated and it will be treated as key value pair.");
            seasonalGlobalKeySpring = serverConfig("Seasons - Global keys", "Spring", defaultValue: "Season_Spring", "Seasonal global key for spring. You can set config value like \"Season Spring\" space separated and it will be treated as key value pair.");
            seasonalGlobalKeySummer = serverConfig("Seasons - Global keys", "Summer", defaultValue: "Season_Summer", "Seasonal global key for summer. You can set config value like \"Season Summer\" space separated and it will be treated as key value pair.");
            seasonalGlobalKeyWinter = serverConfig("Seasons - Global keys", "Winter", defaultValue: "Season_Winter", "Seasonal global key for winter. You can set config value like \"Season Winter\" space separated and it will be treated as key value pair.");
            seasonalGlobalKeyDay = serverConfig("Seasons - Global keys", "Day number", defaultValue: "SeasonDay_{0}", "Seasonal global key for current day number. You can set config value like \"SeasonDay {0}\" space separated and it will be treated as key value pair.");

            enableSeasonalGlobalKeys.SettingChanged += (sender, args) => seasonState?.UpdateGlobalKeys();
            seasonalGlobalKeyFall.SettingChanged += (sender, args) => seasonState?.UpdateGlobalKeys();
            seasonalGlobalKeySpring.SettingChanged += (sender, args) => seasonState?.UpdateGlobalKeys();
            seasonalGlobalKeySummer.SettingChanged += (sender, args) => seasonState?.UpdateGlobalKeys();
            seasonalGlobalKeyWinter.SettingChanged += (sender, args) => seasonState?.UpdateGlobalKeys();
            seasonalGlobalKeyDay.SettingChanged += (sender, args) => seasonState?.UpdateGlobalKeys();

            cacheStorageFormat = clientConfig("Test", "Cache format", defaultValue: CacheFormat.Binary, "Cache storage format. Binary uses Brotli-compressed raw textures in separate season files. JSON preserves editable PNG files and cache.json. SaveBothLoadBinary saves both and loads the binary cache.");
            logTime = clientConfig("Test", "Log time", defaultValue: false, "Log time info on state update");
            logFloes = clientConfig("Test", "Log ice floes", defaultValue: false, "Log ice-floe placement and removal.");
            logControllersTime = clientConfig("Test", "Log prefab caching time", defaultValue: false, "Log elapsed time of prefabs caching process in descending order");
            plainsSwampBorderFix = clientConfig("Test", "Plains Swamp border fix", defaultValue: true, "Fix clipping into ground on Plains - Swamp border");
            hideStoneFenceMossUnderRoof = clientConfig("Test", "Hide stone fence moss under roof", defaultValue: true, "Hide moss on stone fences under a roof.");
            frozenKarvePositionFix = serverConfig("Test", "Fix position for frozen Karve", defaultValue: false, "Make Karve storage always available if frozen. If Karve is below certain level it will be pushed to the surface.");
            lastDayTerrainFactor = clientConfig("Test", "Last day terrain factor", defaultValue: 0.0f, "Last day");
            firstDayTerrainFactor = clientConfig("Test", "First day terrain factor", defaultValue: 0.0f, "First day");
            runTextureCachingSync = clientConfig("Test", "Run texture caching without indicator", defaultValue: false, "It is significantly faster than running with loading indicator but lacks visual progress");

            plainsSwampBorderFix.SettingChanged += (sender, args) => ZoneSystemVariantController.UpdateTerrainColors();
            hideStoneFenceMossUnderRoof.SettingChanged += (sender, args) => PrefabVariantController.UpdatePrefabColors();
            lastDayTerrainFactor.SettingChanged += (sender, args) => ZoneSystemVariantController.UpdateTerrainColors();
            firstDayTerrainFactor.SettingChanged += (sender, args) => ZoneSystemVariantController.UpdateTerrainColors();

            configDirectory = Path.Combine(Paths.ConfigPath, pluginID);
            cacheDirectory = Path.Combine(Paths.CachePath, pluginID);

            TerminalCommandsInit();
        }

        public void TerminalCommandsInit()
        {
            new ConsoleCommand("resetseasonscache", "Rebuild Seasons texture cache", delegate (ConsoleEventArgs args)
            {
                if (!SeasonState.IsActive)
                {
                    args.Context.AddString($"Start the game before rebuilding cache");
                    return false;
                }

                StartCacheRebuild();

                args.Context.AddString($"Texture cache rebuilding process started");
                return true;
            });
        }

#pragma warning disable IDE1006 // Naming Styles
        ConfigEntry<T> config<T>(string group, string name, T defaultValue, ConfigDescription description, bool synchronizedSetting = true)
        {
            return configSync.AddConfigEntry(Config, group, name, defaultValue, description, syncMode: ConfigSyncMode.Conditional, synchronizedSetting).SourceConfig;
        }

        ConfigEntry<T> serverConfig<T>(string group, string name, T defaultValue, ConfigDescription description)
        {
            return configSync.AddConfigEntry(Config, group, name, defaultValue, description, syncMode: ConfigSyncMode.AlwaysServerControlled, serverControlledByDefault:true).SourceConfig;
        }

        ConfigEntry<T> clientConfig<T>(string group, string name, T defaultValue, ConfigDescription description)
        {
            return configSync.AddConfigEntry(Config, group, name, defaultValue, description, syncMode: ConfigSyncMode.AlwaysClientControlled).SourceConfig;
        }

        ConfigEntry<T> config<T>(string group, string name, T defaultValue, string description, bool synchronizedSetting = true) => config(group, name, defaultValue, new ConfigDescription(description), synchronizedSetting);

        ConfigEntry<T> serverConfig<T>(string group, string name, T defaultValue, string description) => serverConfig(group, name, defaultValue, new ConfigDescription(description));
        ConfigEntry<T> clientConfig<T>(string group, string name, T defaultValue, string description) => clientConfig(group, name, defaultValue, new ConfigDescription(description));
#pragma warning restore IDE1006 // Naming Styles

        private void LoadIcons()
        {
            LoadIcon("season_spring.png", ref iconSpring);
            LoadIcon("season_fall.png", ref iconFall);
            LoadIcon("season_summer.png", ref iconSummer);
            LoadIcon("season_winter.png", ref iconWinter);
            LoadIcon("valheim_warm.png", ref iconWarm);

            Minimap_Summer_ForestTex = new Texture2D(512, 512, TextureFormat.RGBA32, false);
            LoadTexture("Minimap_Summer_ForestTex.png", ref Minimap_Summer_ForestTex);
            Minimap_Summer_ForestTex.wrapMode = TextureWrapMode.Repeat;
            Minimap_Summer_ForestTex.filterMode = FilterMode.Bilinear;

            Minimap_Fall_ForestTex = new Texture2D(512, 512, TextureFormat.RGBA32, false);
            LoadTexture("Minimap_Fall_ForestTex.png", ref Minimap_Fall_ForestTex);
            Minimap_Fall_ForestTex.wrapMode = TextureWrapMode.Repeat;
            Minimap_Fall_ForestTex.filterMode = FilterMode.Bilinear;

            Minimap_Winter_ForestTex = new Texture2D(512, 512, TextureFormat.RGBA32, false);
            LoadTexture("Minimap_Winter_ForestTex.png", ref Minimap_Winter_ForestTex);
            Minimap_Winter_ForestTex.wrapMode = TextureWrapMode.Repeat;
            Minimap_Winter_ForestTex.filterMode = FilterMode.Bilinear;
        }

        internal static void LoadIcon(string filename, ref Sprite icon)
        {
            Texture2D tex = new Texture2D(2, 2);
            if (LoadTexture(filename, ref tex))
                icon = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), Vector2.zero);
        }

        internal static bool LoadTexture(string filename, ref Texture2D tex)
        {
            string fileInConfigFolder = Path.Combine(configDirectory, filename);
            if (File.Exists(fileInConfigFolder))
            {
                LogInfo($"Loaded image: {fileInConfigFolder}");
                return tex.LoadImage(File.ReadAllBytes(fileInConfigFolder));
            }

            Assembly executingAssembly = Assembly.GetExecutingAssembly();
            string name = executingAssembly.GetManifestResourceNames().FirstOrDefault(str => str.EndsWith(filename));
            if (name == null)
                return false;

            using Stream resourceStream = executingAssembly.GetManifestResourceStream(name);
            if (resourceStream == null)
                return false;

            byte[] data = new byte[resourceStream.Length];
            resourceStream.Read(data, 0, data.Length);

            tex.name = Path.GetFileNameWithoutExtension(filename);
            return tex.LoadImage(data, true);
        }

        private Sprite GetSpriteConfig(string fieldName) => GetType().GetField(fieldName).GetValue(this) as Sprite;

        public static string GetSeasonTooltip(Season season) => $"$seasons_season_{season.ToString().ToLower()}_has_come";

        public static string GetSeasonName(Season season) => $"$seasons_season_{season.ToString().ToLower()}_name";

        public static string GetSeasonIsComing(Season season) => $"$seasons_season_{season.ToString().ToLower()}_is_coming";

        public static Sprite GetSeasonIcon(Season season) => showCurrentSeasonBuff.Value ? instance.GetSpriteConfig($"icon{season}") : null;

        public static string FromSeconds(double seconds)
        {
            if (seconds <= 0)
                return "$hud_ready".Localize();

            if (double.IsPositiveInfinity(seconds))
                return "\u221e";

            TimeSpan ts = TimeSpan.FromSeconds(seconds);
            return ts.ToString(ts.Hours > 0 ? @"h\:mm\:ss" : @"m\:ss");
        }

        public static string FromPercent(double percent) => "<sup><alpha=#ff>▀▀▀▀▀▀▀▀▀▀<alpha=#ff></sup>".Insert(Mathf.Clamp(Mathf.RoundToInt((float)percent * 10), 0, 10) + 16, "<alpha=#33>");

        public static bool UseTextureControllers()
        {
            return (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null) && (ZNet.instance?.IsDedicated() != true);
        }

        private static HashSet<string> ConfigToHashSet(string configString)
        {
            return new HashSet<string>(configString.Split(',').Select(p => p.Trim().ToLower()).Where(p => !string.IsNullOrWhiteSpace(p)).ToList());
        }

        private static void FillGrassToControlSize()
        {
            _GrassToControlSize = ConfigToHashSet(grassToControlSize.Value);
            _GrassToControlSize.Add(ClutterVariantController.c_meadowsFlowersPrefabName.ToLower());
            _GrassToControlSize.Add(ClutterVariantController.c_forestBloomPrefabName.ToLower());
            _GrassToControlSize.Add(ClutterVariantController.c_swampGrassBloomName.ToLower());
        }

        public static void FillListsToControl()
        {
            _PlantsToControlGrowth = ConfigToHashSet(cropsToControlGrowth.Value);
            _PlantsToSurviveWinter = ConfigToHashSet(cropsToSurviveInWinter.Value);

            _WoodToControlDrop = ConfigToHashSet(woodListToControlDrop.Value);
            _MeatToControlDrop = ConfigToHashSet(meatListToControlDrop.Value);

            _treeRegrowthPrefabs.Clear();

            if (ZNetScene.instance?.m_prefabs == null)
                return;

            Dictionary<GameObject, GameObject> stubs = new Dictionary<GameObject, GameObject>();

            // At first fill all grown state pickables and stubs prefabs
            foreach (GameObject prefab in ZNetScene.instance.m_prefabs)
            {
                if (prefab?.TryGetComponent(out Pickable pickable) == true && pickable.m_itemPrefab != null &&
                    pickable.m_itemPrefab.TryGetComponent(out ItemDrop itemDrop) && itemDrop.m_itemData.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Consumable)
                    _PlantsToControlGrowth.Add(pickable.gameObject.name.ToLower());

                if (prefab?.TryGetComponent(out TreeBase tree) == true && tree.m_stubPrefab != null &&
                    tree.m_stubPrefab.TryGetComponent(out Destructible destructible) && IsTree(destructible))
                    stubs.Add(prefab, tree.m_stubPrefab);
            }

            // Add Plant that will later have Pickable in grown state and a stub of grown prefab
            foreach (GameObject prefab in ZNetScene.instance.m_prefabs)
            {
                if (prefab?.TryGetComponent(out Plant plant) == true && plant.m_grownPrefabs != null)
                {
                    if (plant.m_grownPrefabs.Any(prefab => ControlPlantGrowth(prefab)))
                        _PlantsToControlGrowth.Add(plant.gameObject.name.ToLower());

                    if (plant.m_tolerateCold || plant.m_grownPrefabs.Any(prefab => PlantWillSurviveWinter(prefab)))
                        _PlantsToSurviveWinter.Add(plant.gameObject.name.ToLower());

                    foreach (GameObject grown in plant.m_grownPrefabs.Where(grown => stubs.ContainsKey(grown)))
                    {
                        string stubName = stubs[grown].name;
                        if (!_treeRegrowthPrefabs.ContainsKey(stubName))
                            _treeRegrowthPrefabs.Add(stubName, prefab);
                    }
                }
            }

            static bool IsTree(Destructible destructible)
            {
                try
                {
                    return destructible.GetDestructibleType() == DestructibleType.Tree;
                }
                catch
                {
                    return destructible.m_destructibleType == DestructibleType.Tree;
                }
            }
        }

        public static bool ControlPlantGrowth(GameObject gameObject)
        {
            return _PlantsToControlGrowth.Contains(PrefabVariantController.GetPrefabName(gameObject).ToLower());
        }

        public static bool PlantWillSurviveWinter(GameObject gameObject)
        {
            return _PlantsToSurviveWinter.Contains(PrefabVariantController.GetPrefabName(gameObject).ToLower());
        }

        public static bool ControlWoodDrop(GameObject gameObject)
        {
            return _WoodToControlDrop.Contains(PrefabVariantController.GetPrefabName(gameObject).ToLower());
        }

        public static bool ControlMeatDrop(GameObject gameObject)
        {
            return _MeatToControlDrop.Contains(PrefabVariantController.GetPrefabName(gameObject).ToLower());
        }

        public static GameObject TreeToRegrowth(GameObject gameObject)
        {
            return _treeRegrowthPrefabs.GetValueSafe(PrefabVariantController.GetPrefabName(gameObject));
        }

        public static bool ControlGrassSize(GameObject gameObject)
        {
            return _GrassToControlSize.Contains(PrefabVariantController.GetPrefabName(gameObject).ToLower());
        }

        public static void ResetWorldRuntimeState()
        {
            _treeRegrowthPrefabs.Clear();
            _cachedIgnoredPositions.Clear();
            _cachedShieldedPositions.Clear();
            _instanceChangeIDShieldGeneratorCache = 0;
            _cachedShieldedPositionsChangeID = 0;
        }

        public static void InvalidatePositionsCache()
        {
            _cachedIgnoredPositions.Clear();
            _cachedShieldedPositions.Clear();
            _cachedShieldedPositionsChangeID = ShieldGenerator.m_instanceChangeID;
        }

        public static bool IsIgnoredPosition(Vector3 position)
        {
            if (Character.InInterior(position))
                return true;

            if (WorldGenerator.instance == null)
                return true;

            Vector2 pos = new(position.x, position.z);
            if (_cachedIgnoredPositions.TryGetValue(pos, out bool ignored))
                return ignored;

            if (_cachedIgnoredPositions.Count > 15000)
                InvalidatePositionsCache();

            Heightmap.Biome biome = WorldGenerator.instance.GetBiome(position);

            ignored = biome == Heightmap.Biome.AshLands ||
                      biome == Heightmap.Biome.DeepNorth ||
                      biome == Heightmap.Biome.Mountain && WorldGenerator.instance.GetBaseHeight(position.x, position.z, menuTerrain: false) > WorldGenerator.mountainBaseHeightMin + 0.05f;

            _cachedIgnoredPositions[pos] = ignored;
            return ignored;
        }

        public static bool IsShieldProtectionActive()
        {
            return shieldGeneratorProtection.Value && (!shieldGeneratorOnlyWinter.Value || seasonState.GetCurrentSeason() == Season.Winter);
        }

        public static bool IsShieldedPosition(Vector3 position)
        {
            if (!IsShieldProtectionActive())
                return false;

            int shieldChangeID = ShieldGenerator.m_instanceChangeID;
            if (_cachedShieldedPositionsChangeID != shieldChangeID)
            {
                _cachedShieldedPositions.Clear();
                _cachedShieldedPositionsChangeID = shieldChangeID;
            }

            Vector3 pos = position;
            if (_cachedShieldedPositions.TryGetValue(pos, out bool shielded))
                return shielded;

            if (_cachedShieldedPositions.Count > 15000)
                _cachedShieldedPositions.Clear();

            shielded = ShieldGenerator.IsInsideShieldCached(position, ref _instanceChangeIDShieldGeneratorCache);
            _cachedShieldedPositions[pos] = shielded;

            return shielded;
        }

        public static bool IsProtectedPosition(Vector3 position)
        {
            return IsIgnoredPosition(position) || IsShieldedPosition(position);
        }

        public static bool ProtectedWithHeat(Vector3 position)
        {
            return fireHeatProtectsFromPerish.Value && EffectArea.IsPointInsideArea(position, EffectArea.Type.Heat);
        }

        public static void StartCacheRebuild()
        {
            if (SeasonState.IsActive)
                instance.StartCoroutine(texturesVariants.RebuildCache());
        }

        public static void StartCoroutineSync(IEnumerator routine)
        {
            while (routine.MoveNext())
            {
                if (routine.Current != null)
                {
                    IEnumerator func;
                    try
                    {
                        func = (IEnumerator)routine.Current;
                    }
                    catch (InvalidCastException)
                    {
                        continue;
                    }
                    StartCoroutineSync(func);
                }
            }
        }

        public static IEnumerator PickableSetPickedInWinter(Pickable pickable)
        {
            ZNetScene scene = ZNetScene.instance;
            yield return waitFor1Second;

            if (!scene || ZNetScene.instance != scene || !pickable || !pickable.ShouldBePickedInWinter())
                yield break;

            if (!pickable.m_nview || !pickable.m_nview.IsValid() || !pickable.m_nview.IsOwner())
                yield break;

            if (UnityEngine.Random.Range(0f, 1f) < Mathf.Clamp01(chanceToProduceACropInWinter.Value))
                pickable.m_nview.GetZDO().Set(SeasonsVars.s_cropSurvivedWinterDayHash, seasonState.GetCurrentWorldDay());
            else
                pickable.m_nview.InvokeRPC(ZNetView.Everybody, "RPC_SetPicked", true);
        }

        public static IEnumerator ReplantTree(GameObject prefab, Vector3 position, Quaternion rotation, float scale)
        {
            ZNetScene scene = ZNetScene.instance;
            ZoneSystem zones = ZoneSystem.instance;
            yield return waitFor5Seconds;

            if (!enableTreeRegrowth.Value || !scene || ZNetScene.instance != scene || !zones || ZoneSystem.instance != zones || !prefab)
                yield break;

            if (zones.IsBlocked(position))
                yield break;

            if ((bool)EffectArea.IsPointInsideArea(position, EffectArea.Type.PlayerBase))
                yield break;

            GameObject result = Instantiate(prefab, position, rotation);

            yield return waitForFixedUpdate;

            if (!scene || ZNetScene.instance != scene)
                yield break;

            if (result != null && result.TryGetComponent(out ZNetView m_nview) && m_nview.IsValid() && m_nview.IsOwner())
            {
                m_nview.GetZDO().Set(SeasonsVars.s_treeRegrowthHaveGrowSpace, true);

                if (scale != 0f && result.TryGetComponent(out Plant plant))
                {
                    plant.m_minScale = scale;
                    plant.m_maxScale = scale;
                }
            }

            LogInfo($"Replanted {prefab}");
        }

        [HarmonyPatch(typeof(SE_Shield), nameof(SE_Shield.OnDamaged))]
        public static class SE_Shield_OnDamaged_PreventEffectSpam
        {
            [HarmonyPriority(Priority.Last)]
            private static bool Prefix(ref HitData hit)
            {
                if (preventLookVectorConsoleSpam.Value && hit != null && hit.m_dir.sqrMagnitude < 0.1f)
                    hit.m_dir = Vector3.down;
                return true;
            }
        }
    }
}
