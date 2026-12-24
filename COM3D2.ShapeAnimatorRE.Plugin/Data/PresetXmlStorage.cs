using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Xml;
using BepInEx;

namespace COM3D2.ShapeAnimatorRE.Plugin.Data;

/// <summary>
///     兼容旧版 UnityInjector ShapeAnimator.xml 与 ShapeAnimator_IgnoreKeys.txt 的持久化管理。
/// </summary>
public sealed class PresetXmlStorage
{
    public string ConfigDirectory { get; }
    public string XmlFilePath { get; }
    public string IgnoreKeysFilePath { get; }

    public PresetXmlStorage()
    {
        ConfigDirectory = Path.Combine(Paths.ConfigPath, "ShapeAnimatorRE");
        XmlFilePath = Path.Combine(ConfigDirectory, "ShapeAnimator.xml");
        IgnoreKeysFilePath = Path.Combine(ConfigDirectory, "ShapeAnimator_IgnoreKeys.txt");
    }

    /// <summary>
    ///     加载忽略形态键列表，自动兼容旧版路径。
    /// </summary>
    public HashSet<string> LoadIgnoreKeys()
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        var path = ResolveExistingPath(IgnoreKeysFilePath, "ShapeAnimator_IgnoreKeys.txt");
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
            return result;

        try
        {
            foreach (var rawLine in File.ReadAllLines(path))
            {
                var line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
                    continue;
                result.Add(line);
            }
        }
        catch (Exception ex)
        {
            ShapeAnimatorPlugin.Log.LogWarning($"读取忽略键列表失败 ({path}): {ex.Message}");
        }

        return result;
    }

    /// <summary>
    ///     从 XML 加载所有动画条目；如新路径尚不存在则自动尝试读取旧版路径并迁移。
    /// </summary>
    public List<ShapeAnimatorEntry> LoadEntries(out float? legacySliderRange)
    {
        legacySliderRange = null;
        var entries = new List<ShapeAnimatorEntry>();

        EnsureConfigDirectory();

        var sourcePath = ResolveExistingPath(XmlFilePath, "ShapeAnimator.xml");
        if (string.IsNullOrEmpty(sourcePath) || !File.Exists(sourcePath))
        {
            CreateEmptyXml(XmlFilePath);
            return entries;
        }

        var isMigrating = !string.Equals(sourcePath, XmlFilePath, StringComparison.OrdinalIgnoreCase);
        if (isMigrating)
        {
            ShapeAnimatorPlugin.Log.LogInfo($"检测到旧版配置文件，正在从 {sourcePath} 导入并迁移至 {XmlFilePath}");
        }

        try
        {
            var doc = new XmlDocument();
            doc.Load(sourcePath);

            var configNodes = doc.GetElementsByTagName("config");
            if (configNodes.Count > 0)
            {
                var sliderNode = configNodes[0].SelectSingleNode("sliderRange");
                if (sliderNode?.Attributes?["val"] != null &&
                    TryParseFloat(sliderNode.Attributes["val"].Value, out var parsedRange) &&
                    parsedRange > 0f)
                {
                    legacySliderRange = parsedRange;
                }
            }

            var itemsNodes = doc.GetElementsByTagName("items");
            if (itemsNodes.Count == 0)
                return entries;

            var itemList = itemsNodes[0].SelectNodes("item");
            if (itemList == null)
                return entries;

            for (var i = 0; i < itemList.Count; i++)
            {
                var attrs = itemList[i].Attributes;
                if (attrs == null)
                    continue;

                var entry = ParseEntry(attrs);
                if (!string.IsNullOrEmpty(entry.Tag))
                {
                    entries.Add(entry);
                }
            }

            if (isMigrating)
            {
                SaveEntries(entries, legacySliderRange ?? ShapeAnimatorPlugin.SliderRangeConfig.Value);
            }
        }
        catch (Exception ex)
        {
            ShapeAnimatorPlugin.Log.LogError($"加载预设 XML 失败 ({sourcePath}): {ex}");
        }

        return entries;
    }

    /// <summary>
    ///     将当前条目列表保存到 BepInEx/config/ShapeAnimatorRE/ShapeAnimator.xml（保持旧版 XML 结构兼容）。
    /// </summary>
    public void SaveEntries(List<ShapeAnimatorEntry> entries, float sliderRange)
    {
        EnsureConfigDirectory();

        try
        {
            var doc = new XmlDocument();
            var declaration = doc.CreateXmlDeclaration("1.0", "UTF-8", null);
            doc.AppendChild(declaration);

            var root = doc.CreateElement("root");
            var items = doc.CreateElement("items");
            var config = doc.CreateElement("config");

            var sliderNode = doc.CreateElement("sliderRange");
            sliderNode.SetAttribute("val", FormatFloat(sliderRange));
            config.AppendChild(sliderNode);

            foreach (var d in entries)
            {
                if (string.IsNullOrEmpty(d.Tag))
                    continue;

                var nodeItem = doc.CreateElement("item");
                nodeItem.SetAttribute("mod", ((int)d.Mod).ToString(CultureInfo.InvariantCulture));
                nodeItem.SetAttribute("name", d.Name ?? string.Empty);
                nodeItem.SetAttribute("tag", d.Tag);
                nodeItem.SetAttribute("val", FormatFloat(d.Val));
                nodeItem.SetAttribute("enable", d.Enable.ToString());
                nodeItem.SetAttribute("fold", d.Fold.ToString());
                nodeItem.SetAttribute("animetype", ((int)d.AnimeType).ToString(CultureInfo.InvariantCulture));
                nodeItem.SetAttribute("modulate1", FormatFloat(d.Modulate1));
                nodeItem.SetAttribute("modulate2", FormatFloat(d.Modulate2));
                nodeItem.SetAttribute("point", FormatFloat(d.Point));
                nodeItem.SetAttribute("actiontimemin", d.ActionTimeMin.ToString(CultureInfo.InvariantCulture));
                nodeItem.SetAttribute("actiontimemax", d.ActionTimeMax.ToString(CultureInfo.InvariantCulture));
                nodeItem.SetAttribute("actionintervalmin", d.ActionIntervalMin.ToString(CultureInfo.InvariantCulture));
                nodeItem.SetAttribute("actionintervalmax", d.ActionIntervalMax.ToString(CultureInfo.InvariantCulture));
                nodeItem.SetAttribute("timerwaittype", ((int)d.TimerWaitType).ToString(CultureInfo.InvariantCulture));
                nodeItem.SetAttribute("maid", d.MaidSlotIndex.ToString(CultureInfo.InvariantCulture));
                nodeItem.SetAttribute("maidguid", d.MaidGuid ?? string.Empty);
                nodeItem.SetAttribute("maidnamebyguid", d.MaidNameByGuid ?? string.Empty);
                nodeItem.SetAttribute("group", d.Group.ToString(CultureInfo.InvariantCulture));
                nodeItem.SetAttribute("groupmaster", d.GroupMaster.ToString());
                nodeItem.SetAttribute("groupreverse", d.GroupReverse.ToString());
                nodeItem.SetAttribute("groupoffset", FormatFloat(d.GroupOffset));
                nodeItem.SetAttribute("groupmodulate2", FormatFloat(d.GroupModulate2));
                nodeItem.SetAttribute("grouppoint", FormatFloat(d.GroupPoint));
                items.AppendChild(nodeItem);
            }

            root.AppendChild(items);
            root.AppendChild(config);
            doc.AppendChild(root);
            doc.Save(XmlFilePath);
        }
        catch (Exception ex)
        {
            ShapeAnimatorPlugin.Log.LogError($"保存预设 XML 失败 ({XmlFilePath}): {ex}");
        }
    }

    private static ShapeAnimatorEntry ParseEntry(XmlAttributeCollection attrs)
    {
        var entry = new ShapeAnimatorEntry
        {
            Enable = false,
            Group = -1,
            GroupModulate2 = 1f
        };

        var animeTypeInt = 0;

        for (var i = 0; i < attrs.Count; i++)
        {
            var attr = attrs[i];
            var key = attr.Name;
            var val = attr.Value;

            switch (key)
            {
                case "mod":
                    if (TryParseInt(val, out var mod))
                        entry.Mod = mod == (int)ModType.All ? ModType.All : ModType.Single;
                    break;
                case "name":
                    entry.Name = val;
                    break;
                case "tag":
                    entry.Tag = val;
                    break;
                case "val":
                    if (TryParseFloat(val, out var fVal))
                        entry.Val = fVal;
                    break;
                case "enable":
                    if (bool.TryParse(val, out var enable))
                        entry.Enable = enable;
                    break;
                case "fold":
                    if (bool.TryParse(val, out var fold))
                        entry.Fold = fold;
                    break;
                case "animetype":
                    TryParseInt(val, out animeTypeInt);
                    break;
                case "modulate1":
                    if (TryParseFloat(val, out var mod1))
                        entry.Modulate1 = mod1;
                    break;
                case "modulate2":
                    if (TryParseFloat(val, out var mod2))
                        entry.Modulate2 = mod2;
                    break;
                case "point":
                    if (TryParseFloat(val, out var point))
                        entry.Point = point > 1f ? 1f : (point < 0f ? 0f : point);
                    break;
                case "actiontimemin":
                    if (TryParseInt(val, out var atMin))
                        entry.ActionTimeMin = atMin;
                    break;
                case "actiontimemax":
                    if (TryParseInt(val, out var atMax))
                        entry.ActionTimeMax = atMax;
                    break;
                case "actionintervalmin":
                    if (TryParseInt(val, out var aiMin))
                        entry.ActionIntervalMin = aiMin;
                    break;
                case "actionintervalmax":
                    if (TryParseInt(val, out var aiMax))
                        entry.ActionIntervalMax = aiMax;
                    break;
                case "timerwaittype":
                    if (TryParseInt(val, out var waitType) && Enum.IsDefined(typeof(TimerWaitType), waitType))
                        entry.TimerWaitType = (TimerWaitType)waitType;
                    break;
                case "maid":
                    if (TryParseInt(val, out var maidIdx))
                        entry.MaidSlotIndex = maidIdx < 0 ? 0 : maidIdx;
                    break;
                case "maidguid":
                    entry.MaidGuid = val;
                    break;
                case "maidnamebyguid":
                    entry.MaidNameByGuid = val;
                    break;
                case "group":
                    if (TryParseInt(val, out var group))
                        entry.Group = group;
                    break;
                case "groupmaster":
                    if (bool.TryParse(val, out var groupMaster))
                        entry.GroupMaster = groupMaster;
                    break;
                case "groupreverse":
                    if (bool.TryParse(val, out var groupReverse))
                        entry.GroupReverse = groupReverse;
                    break;
                case "groupoffset":
                    if (TryParseFloat(val, out var groupOffset))
                        entry.GroupOffset = groupOffset;
                    break;
                case "groupmodulate2":
                    if (TryParseFloat(val, out var groupMod2))
                        entry.GroupModulate2 = groupMod2;
                    break;
                case "grouppoint":
                    if (TryParseFloat(val, out var groupPoint))
                        entry.GroupPoint = groupPoint;
                    break;
            }
        }

        entry.ChangeAnimeType(Enum.IsDefined(typeof(AnimeType), animeTypeInt)
            ? (AnimeType)animeTypeInt
            : AnimeType.None);

        return entry;
    }

    private static string ResolveExistingPath(string primaryPath, string fileName)
    {
        if (File.Exists(primaryPath))
            return primaryPath;

        // 兼容旧版 UnityInjector / Sybaris 与 BepInEx 配置位置
        var legacyCandidates = new[]
        {
            Path.Combine(Path.Combine(Paths.ConfigPath, "ShapeAnimator"), fileName),
            Path.Combine(Path.Combine(Paths.GameRootPath, "Sybaris"), Path.Combine(Path.Combine("UnityInjector", "Config"), fileName)),
            Path.Combine(Paths.ConfigPath, fileName)
        };

        foreach (var candidate in legacyCandidates)
        {
            if (File.Exists(candidate))
                return candidate;
        }

        return null;
    }

    private void EnsureConfigDirectory()
    {
        if (!Directory.Exists(ConfigDirectory))
        {
            Directory.CreateDirectory(ConfigDirectory);
        }
    }

    private static void CreateEmptyXml(string path)
    {
        try
        {
            var doc = new XmlDocument();
            doc.AppendChild(doc.CreateXmlDeclaration("1.0", "UTF-8", null));
            var root = doc.CreateElement("root");
            root.AppendChild(doc.CreateElement("items"));
            root.AppendChild(doc.CreateElement("config"));
            doc.AppendChild(root);
            doc.Save(path);
        }
        catch (Exception ex)
        {
            ShapeAnimatorPlugin.Log.LogWarning($"初始化默认 XML 失败 ({path}): {ex.Message}");
        }
    }

    private static bool TryParseFloat(string text, out float value)
    {
        return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) ||
               float.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out value);
    }

    private static bool TryParseInt(string text, out int value)
    {
        return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }

    private static string FormatFloat(float value)
    {
        return value.ToString("R", CultureInfo.InvariantCulture);
    }
}
