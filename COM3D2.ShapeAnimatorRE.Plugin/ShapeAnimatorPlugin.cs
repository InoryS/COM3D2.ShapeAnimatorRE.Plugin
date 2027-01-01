using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using COM3D2.ShapeAnimatorRE.Plugin.Core;
using COM3D2.ShapeAnimatorRE.Plugin.Data;
using COM3D2.ShapeAnimatorRE.Plugin.Patches;
using COM3D2.ShapeAnimatorRE.Plugin.UI;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace COM3D2.ShapeAnimatorRE.Plugin;

[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
public sealed class ShapeAnimatorPlugin : BaseUnityPlugin
{
    public const string PluginGuid = "COM3D2.ShapeAnimatorRE.Plugin";
    public const string PluginVersion = "1.3.0";

#if COM3D25_UNITY_2022
    public const string PluginName = "COM3D25.ShapeAnimatorRE.Plugin";
    public const string PluginDisplayTitle = "ShapeAnimatorRE (2.5)";
#else
    public const string PluginName = "COM3D2.ShapeAnimatorRE.Plugin";
    public const string PluginDisplayTitle = "ShapeAnimatorRE";
#endif

    public static ShapeAnimatorPlugin Instance { get; private set; }
    public static ManualLogSource Log { get; private set; }

    public static ConfigEntry<bool> EnabledConfig { get; private set; }
    public static ConfigEntry<float> SliderRangeConfig { get; private set; }
    public static ConfigEntry<bool> DeltaTimeCompensationConfig { get; private set; }
    public static ConfigEntry<bool> PreserveBlinkConfig { get; private set; }
    public static ConfigEntry<KeyboardShortcut> ToggleUiShortcut { get; private set; }
    public static ConfigEntry<int> FontSizeConfig { get; private set; }
    public static ConfigEntry<UiLanguage> LanguageConfig { get; private set; }

    public List<ShapeAnimatorEntry> Entries { get; private set; } = new();
    public HashSet<string> IgnoreKeys { get; private set; } = new(StringComparer.Ordinal);
    public MaidTracker MaidTracker { get; private set; }
    public MorphController MorphController { get; private set; }
    public GroupManager GroupManager { get; private set; }
    public AnimatorEngine AnimatorEngine { get; private set; }
    public PresetXmlStorage Storage { get; private set; }
    public ShapeAnimatorUI Ui { get; private set; }

    public bool IsMouseOverUI => Ui != null && Ui.IsMouseOverAnyWindow();

    private Harmony _harmony;
    private bool _wasFading;
    private float _maidPollTimer;

    private void Awake()
    {
        Instance = this;
        Log = Logger;

        BindConfiguration();

        Storage = new PresetXmlStorage();
        IgnoreKeys = Storage.LoadIgnoreKeys();
        MaidTracker = new MaidTracker();
        MorphController = new MorphController();
        AnimatorEngine = new AnimatorEngine();
        Ui = new ShapeAnimatorUI(this);

        ReloadPresets();

        _harmony = Harmony.CreateAndPatchAll(typeof(MorphPatches), PluginGuid + ".MorphPatches");
        try
        {
            _harmony.PatchAll(typeof(MorphBlend));
        }
        catch (Exception ex)
        {
            Log.LogWarning($"无法应用形态键混合优化，继续使用已有混合路径。{ex.Message}");
        }

        SceneManager.sceneLoaded += OnSceneLoaded;
        SceneManager.sceneUnloaded += OnSceneUnloaded;
        Config.SettingChanged += OnConfigSettingChanged;

#if COM3D25_UNITY_2022
        Log.LogInfo($"{PluginName} v{PluginVersion} 已加载 (COM3D2.5 / Unity {Application.unityVersion})");
#else
        Log.LogInfo($"{PluginName} v{PluginVersion} 已加载 (COM3D2 / Unity {Application.unityVersion})");
#endif
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneUnloaded -= OnSceneUnloaded;
        Config.SettingChanged -= OnConfigSettingChanged;

        MorphController?.RestoreAllBlinkStates();
        MorphController?.Clear();

        _harmony?.UnpatchSelf();
        _harmony = null;

        if (ReferenceEquals(Instance, this))
            Instance = null;
    }

    private void Update()
    {
        if (ToggleUiShortcut.Value.IsDown())
        {
            Ui.Visible = !Ui.Visible;
        }

        // 检测相机淡入淡出结束，及时刷新角色列表
        var mainCamera = GameMain.Instance != null ? GameMain.Instance.MainCamera : null;
        if (mainCamera != null)
        {
            if (mainCamera.IsFadeProc())
            {
                _wasFading = true;
            }
            else if (_wasFading)
            {
                _wasFading = false;
                MaidTracker.NeedsRefresh = true;
            }
        }

        // 定期兜底检查新进场或离场的 Maid（如多女仆/工作室动态召唤角色）
        _maidPollTimer += Time.unscaledDeltaTime;
        if (_maidPollTimer >= 0.5f)
        {
            _maidPollTimer = 0f;
            MaidTracker.NeedsRefresh = true;
        }
        else if (!MaidTracker.AreAllCachedMaidsValid())
        {
            MaidTracker.NeedsRefresh = true;
        }

        if (MaidTracker.NeedsRefresh)
        {
            var listChanged = MaidTracker.Refresh();
            if (listChanged)
            {
                MaidTracker.ResolveAll(Entries);
                MorphController.BindingsDirty = true;
            }
        }

        MorphController.CheckPendingMorphsReady();

        if (MorphController.BindingsDirty)
        {
            MorphController.RebuildBindings(Entries, MaidTracker, EnabledConfig.Value);
        }

        if (EnabledConfig.Value && MaidTracker.Maids.Count > 0)
        {
            AnimatorEngine.Tick(Entries, GroupManager, MorphController, DeltaTimeCompensationConfig.Value);
        }
    }

    private void LateUpdate()
    {
        // Maid.Update 或其他插件已混合过的网格会在对应的钩子中出队。
        MorphController.FlushDirtyMorphs();
    }

    private void OnGUI()
    {
        Ui?.Draw();
    }

    public void OnMaidPropsProcessed(Maid maid)
    {
        MaidTracker.NeedsRefresh = true;
        MorphController.OnMaidPropsProcessed(maid);
    }

    public void OnStructureChanged()
    {
        GroupManager.RebuildIndex();
        MaidTracker.ResolveAll(Entries);
        MorphController.BindingsDirty = true;
        MorphController.RebuildBindings(Entries, MaidTracker, EnabledConfig.Value);
        MorphController.FlushDirtyMorphs();
    }

    public void AddEntry()
    {
        Entries.Add(new ShapeAnimatorEntry(string.Empty, string.Empty, 0f));
        GroupManager.RebuildIndex();
        MaidTracker.ResolveEntry(Entries[Entries.Count - 1]);
    }

    public void RemoveEntry(int index)
    {
        if (index < 0 || index >= Entries.Count)
            return;

        Entries.RemoveAt(index);
        OnStructureChanged();
    }

    public void MoveEntry(int index, bool moveUp)
    {
        if (index < 0 || index >= Entries.Count)
            return;
        if ((index == 0 && moveUp) || (index == Entries.Count - 1 && !moveUp))
            return;

        var target = moveUp ? index - 1 : index + 1;
        var tmp = Entries[target];
        Entries[target] = Entries[index];
        Entries[index] = tmp;

        GroupManager.RebuildIndex();
        MorphController.BindingsDirty = true;
    }

    public void ReloadPresets()
    {
        var loaded = Storage.LoadEntries(out var legacySliderRange);
        if (legacySliderRange.HasValue &&
            Mathf.Abs(SliderRangeConfig.Value - 1.0f) < 1e-4f &&
            Mathf.Abs(legacySliderRange.Value - 1.0f) > 1e-4f)
        {
            SliderRangeConfig.Value = Mathf.Clamp(legacySliderRange.Value, 0.1f, 10f);
        }

        Entries = loaded;
        GroupManager = new GroupManager(Entries);
        GroupManager.RebuildIndex();
        MaidTracker.NeedsRefresh = true;
        MaidTracker.ResolveAll(Entries);
        MorphController.BindingsDirty = true;
    }

    public void SavePresets()
    {
        Storage.SaveEntries(Entries, SliderRangeConfig.Value);
    }

    private void BindConfiguration()
    {
        EnabledConfig = Config.Bind(
            "General",
            "Enabled",
            true,
            "启用或暂停 ShapeAnimatorRE 的形态键控制（热重载）");

        SliderRangeConfig = Config.Bind(
            "General",
            "SliderRange",
            1.0f,
            new ConfigDescription(
                "形态键滑块的最大值范围",
                new AcceptableValueRange<float>(0.1f, 10.0f)));

        DeltaTimeCompensationConfig = Config.Bind(
            "General",
            "DeltaTimeCompensation",
            true,
            "按 60fps 基准进行帧时间补偿，防止高刷新率下动画速度过快");

        PreserveBlinkConfig = Config.Bind(
            "General",
            "PreserveBlink",
            true,
            "保持角色自动眨眼与表情混合（基于 Harmony 补丁，不再强制关闭 boMabataki）");

        ToggleUiShortcut = Config.Bind(
            "Shortcut",
            "ToggleUI",
            new KeyboardShortcut(KeyCode.F4),
            "打开/关闭 ShapeAnimatorRE 界面的快捷键（默认 F4）");

        FontSizeConfig = Config.Bind(
            "UI",
            "FontSize",
            12,
            new ConfigDescription(
                "界面基础字体大小（会按屏幕宽度自动缩放）",
                new AcceptableValueRange<int>(8, 24)));

        LanguageConfig = Config.Bind(
            "UI",
            "Language",
            UiLanguage.Chinese,
            "界面语言（Chinese / Japanese / English）");
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single)
        {
            Ui.ResetTransientState();
            MaidTracker.Clear();
            MorphController.Clear();
            _wasFading = false;
            _maidPollTimer = 0f;
        }
        else
        {
            MaidTracker.NeedsRefresh = true;
            MorphController.BindingsDirty = true;
        }
    }

    private void OnSceneUnloaded(Scene scene)
    {
        MaidTracker.NeedsRefresh = true;
        MorphController.BindingsDirty = true;
    }

    private void OnConfigSettingChanged(object sender, SettingChangedEventArgs e)
    {
        if (ReferenceEquals(e.ChangedSetting, EnabledConfig) ||
            ReferenceEquals(e.ChangedSetting, PreserveBlinkConfig))
        {
            MorphController.BindingsDirty = true;
        }
    }
}
