using System;
using System.Collections.Generic;
using COM3D2.ShapeAnimatorRE.Plugin.Data;

namespace COM3D2.ShapeAnimatorRE.Plugin.Core;

/// <summary>
///     参考 COM3D2.ShapekeyMaster 设计的形态键核心控制器：
///     通过 Harmony 追踪 TMorph / TMorphSkin 生命周期、预缓存形态键索引映射，
///     在 FixBlendValues / FixBlendValues_Face 钩子中零 GC 注入数值，并按帧合并刷新脏网格。
/// </summary>
public sealed class MorphController
{
    public struct BoundEntry
    {
        public ShapeAnimatorEntry Entry;
        public int MorphIndex;
    }

    private struct MorphKeyPair : IEquatable<MorphKeyPair>
    {
        public readonly TMorph Morph;
        public readonly int MorphIndex;

        public MorphKeyPair(TMorph morph, int morphIndex)
        {
            Morph = morph;
            MorphIndex = morphIndex;
        }

        public bool Equals(MorphKeyPair other)
        {
            return ReferenceEquals(Morph, other.Morph) && MorphIndex == other.MorphIndex;
        }

        public override bool Equals(object obj)
        {
            return obj is MorphKeyPair other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return ((Morph != null ? Morph.GetHashCode() : 0) * 397) ^ MorphIndex;
            }
        }
    }

    private readonly HashSet<TMorph> _activeMorphs = new();
    private readonly HashSet<TMorph> _pendingMorphs = new();
    private readonly Dictionary<TMorph, List<BoundEntry>> _morphBindings = new();
    private readonly Dictionary<ShapeAnimatorEntry, List<TMorph>> _entryToMorphs = new();

    private readonly HashSet<MorphKeyPair> _previousBoundPairs = new();
    private readonly HashSet<MorphKeyPair> _currentBoundPairs = new();
    private readonly List<MorphKeyPair> _pendingResets = new();
    private readonly HashSet<TMorph> _dirtyMorphs = new();
    private readonly List<TMorph> _flushList = new();
    private readonly List<TMorph> _scratchMorphList = new();
    private readonly List<TMorph> _deadMorphs = new();

    private readonly HashSet<Maid> _blinkDisabledMaids = new();
    private readonly HashSet<Maid> _currentFaceControlledMaids = new();
    private readonly List<Maid> _blinkRestoreScratch = new();

    public bool BindingsDirty { get; set; } = true;

    public static bool IsMorphUsable(TMorph morph)
    {
        return morph != null &&
               morph.bodyskin != null &&
               morph.bodyskin.body != null &&
               morph.bodyskin.body.maid != null &&
               morph.m_mesh != null &&
               morph.hash != null &&
               morph.MorphCount > 0;
    }

    public static bool IsFaceMorph(TMorph morph)
    {
        if (morph?.bodyskin?.body == null)
            return false;

        var faceSkin = morph.bodyskin.body.Face;
        return faceSkin != null && ReferenceEquals(faceSkin.morph, morph);
    }

    /// <summary>
    ///     兼容 COM3D2 (List&lt;TBodySkin&gt;) 与 COM3D2.5 (TBody.Slot 含子槽位) 遍历所有可用 TMorph。
    /// </summary>
    public static void CollectBodyMorphs(TBody body, List<TMorph> destination)
    {
        if (body == null || body.goSlot == null)
            return;

#if COM3D25_UNITY_2022
        var slotCount = body.goSlot.Count;
        for (var i = 0; i < slotCount; i++)
        {
            var childCount = body.goSlot.CountChildren(i);
            for (var j = 0; j < childCount; j++)
            {
                var skin = body.goSlot[i, j];
                var morph = skin?.morph;
                if (IsMorphUsable(morph))
                    destination.Add(morph);
            }
        }
#else
        var slotCount = body.goSlot.Count;
        for (var i = 0; i < slotCount; i++)
        {
            var skin = body.goSlot[i];
            var morph = skin?.morph;
            if (IsMorphUsable(morph))
                destination.Add(morph);
        }
#endif
    }

    /// <summary>
    ///     由 Harmony Postfix (TMorph/TMorphSkin 构造函数) 调用，注册新创建的 TMorph。
    ///     构造时其 hash/mesh 尚未填充，先加入待初始化集合，待 InitGameObject 完成后自动绑定。
    /// </summary>
    public void RegisterMorph(TMorph morph)
    {
        if (morph == null)
            return;

        _activeMorphs.Add(morph);
        _pendingMorphs.Add(morph);
        BindingsDirty = true;
    }

    /// <summary>
    ///     检查是否有新构造的 TMorph 已经完成 InitGameObject 初始化（可用）。
    /// </summary>
    public void CheckPendingMorphsReady()
    {
        if (_pendingMorphs.Count == 0)
            return;

        _scratchMorphList.Clear();
        foreach (var morph in _pendingMorphs)
        {
            if (morph == null || morph.bodyskin == null)
            {
                _scratchMorphList.Add(morph);
            }
            else if (IsMorphUsable(morph))
            {
                _scratchMorphList.Add(morph);
                BindingsDirty = true;
            }
        }

        for (var i = 0; i < _scratchMorphList.Count; i++)
        {
            _pendingMorphs.Remove(_scratchMorphList[i]);
        }
    }

    /// <summary>
    ///     由 Harmony Prefix (TMorph/TMorphSkin.DeleteObj) 调用，清理即将销毁的 TMorph。
    /// </summary>
    public void UnregisterMorph(TMorph morph)
    {
        if (morph == null)
            return;

        _activeMorphs.Remove(morph);
        _pendingMorphs.Remove(morph);
        _morphBindings.Remove(morph);
        _dirtyMorphs.Remove(morph);

        for (var i = _pendingResets.Count - 1; i >= 0; i--)
        {
            if (ReferenceEquals(_pendingResets[i].Morph, morph))
                _pendingResets.RemoveAt(i);
        }

        BindingsDirty = true;
    }

    /// <summary>
    ///     当角色完成 AllProcProp / AllProcPropSeq 时刷新该角色的形态键绑定并触发重应用。
    /// </summary>
    public void OnMaidPropsProcessed(Maid maid)
    {
        if (maid == null || maid.body0 == null)
            return;

        // 已绑定的部件需要恢复权重，新部件由 RebuildBindings 的差量处理。
        foreach (var morph in _morphBindings.Keys)
        {
            if (ReferenceEquals(morph.bodyskin?.body, maid.body0))
                _dirtyMorphs.Add(morph);
        }

        BindingsDirty = true;
    }

    /// <summary>
    ///     扫描场景中已存在的 Maid，确保其所有 TMorph 均已纳入管理，并剔除失效的孤立 TMorph。
    /// </summary>
    public void SyncActiveMorphsFromMaids(IList<Maid> maids)
    {
        _deadMorphs.Clear();
        foreach (var morph in _activeMorphs)
        {
            if (!_pendingMorphs.Contains(morph) && !IsMorphUsable(morph))
                _deadMorphs.Add(morph);
        }

        for (var i = 0; i < _deadMorphs.Count; i++)
        {
            var dead = _deadMorphs[i];
            _activeMorphs.Remove(dead);
            _pendingMorphs.Remove(dead);
            _morphBindings.Remove(dead);
            _dirtyMorphs.Remove(dead);
        }

        if (maids == null)
            return;

        for (var i = 0; i < maids.Count; i++)
        {
            var maid = maids[i];
            if (maid == null || maid.body0 == null)
                continue;

            _scratchMorphList.Clear();
            CollectBodyMorphs(maid.body0, _scratchMorphList);
            for (var j = 0; j < _scratchMorphList.Count; j++)
            {
                if (_activeMorphs.Add(_scratchMorphList[j]))
                    BindingsDirty = true;
            }
        }
    }

    /// <summary>
    ///     重建 TMorph -&gt; BoundEntry 以及 Entry -&gt; TMorph 双向绑定缓存。
    ///     自动对比旧绑定，将不再受控的形态键加入重置队列（归零），并将新增受控的 TMorph 标记为脏。
    /// </summary>
    public void RebuildBindings(List<ShapeAnimatorEntry> entries, MaidTracker maidTracker, bool pluginEnabled)
    {
        SyncActiveMorphsFromMaids(maidTracker.Maids);
        BindingsDirty = false;

        _previousBoundPairs.Clear();
        foreach (var kvp in _morphBindings)
        {
            if (!IsMorphUsable(kvp.Key))
                continue;
            var list = kvp.Value;
            for (var i = 0; i < list.Count; i++)
            {
                _previousBoundPairs.Add(new MorphKeyPair(kvp.Key, list[i].MorphIndex));
            }
        }

        _morphBindings.Clear();
        _entryToMorphs.Clear();
        _currentBoundPairs.Clear();
        _currentFaceControlledMaids.Clear();

        for (var i = 0; i < entries.Count; i++)
        {
            entries[i].HasMatchedMorph = false;
        }

        if (pluginEnabled && maidTracker.Maids.Count > 0)
        {
            var maidMorphs = new Dictionary<Maid, List<TMorph>>(maidTracker.Maids.Count);
            for (var i = 0; i < maidTracker.Maids.Count; i++)
            {
                var maid = maidTracker.Maids[i];
                if (!MaidTracker.IsValid(maid) || maidMorphs.ContainsKey(maid))
                    continue;

                var list = new List<TMorph>(8);
                CollectBodyMorphs(maid.body0, list);
                maidMorphs[maid] = list;
            }

            for (var i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (!entry.Enable || string.IsNullOrEmpty(entry.Tag))
                    continue;

                if (entry.Mod == ModType.All)
                {
                    for (var m = 0; m < maidTracker.Maids.Count; m++)
                    {
                        var maid = maidTracker.Maids[m];
                        if (maidMorphs.TryGetValue(maid, out var morphList))
                            BindEntryToMorphList(entry, maid, morphList);
                    }
                }
                else
                {
                    var idx = entry.ResolvedMaidIndex;
                    if (idx >= 0 && idx < maidTracker.Maids.Count)
                    {
                        var maid = maidTracker.Maids[idx];
                        if (maidMorphs.TryGetValue(maid, out var morphList))
                            BindEntryToMorphList(entry, maid, morphList);
                    }
                }
            }
        }

        foreach (var oldPair in _previousBoundPairs)
        {
            if (!_currentBoundPairs.Contains(oldPair) && IsMorphUsable(oldPair.Morph))
            {
                _pendingResets.Add(oldPair);
                _dirtyMorphs.Add(oldPair.Morph);
            }
        }

        foreach (var newPair in _currentBoundPairs)
        {
            if (!_previousBoundPairs.Contains(newPair) && IsMorphUsable(newPair.Morph))
            {
                _dirtyMorphs.Add(newPair.Morph);
            }
        }

        UpdateBlinkState();
    }

    private void BindEntryToMorphList(ShapeAnimatorEntry entry, Maid maid, List<TMorph> morphList)
    {
        for (var i = 0; i < morphList.Count; i++)
        {
            var morph = morphList[i];
            var morphIdxObj = morph.hash[entry.Tag];
            if (morphIdxObj is not int morphIdx || morphIdx < 0 || morphIdx >= morph.MorphCount)
                continue;

            if (!_morphBindings.TryGetValue(morph, out var boundList))
            {
                boundList = new List<BoundEntry>(4);
                _morphBindings[morph] = boundList;
            }

            boundList.Add(new BoundEntry { Entry = entry, MorphIndex = morphIdx });

            if (!_entryToMorphs.TryGetValue(entry, out var targetMorphs))
            {
                targetMorphs = new List<TMorph>(2);
                _entryToMorphs[entry] = targetMorphs;
            }

            if (!targetMorphs.Contains(morph))
                targetMorphs.Add(morph);

            _currentBoundPairs.Add(new MorphKeyPair(morph, morphIdx));
            entry.HasMatchedMorph = true;

            if (IsFaceMorph(morph))
                _currentFaceControlledMaids.Add(maid);
        }
    }

    public void MarkEntryDirty(ShapeAnimatorEntry entry)
    {
        if (entry == null)
            return;

        if (_entryToMorphs.TryGetValue(entry, out var morphs))
        {
            for (var i = 0; i < morphs.Count; i++)
            {
                _dirtyMorphs.Add(morphs[i]);
            }
        }
    }

    public void MarkAllBoundMorphsDirty()
    {
        foreach (var morph in _morphBindings.Keys)
        {
            _dirtyMorphs.Add(morph);
        }
    }

    /// <summary>
    ///     在 Harmony Prefix (FixBlendValues / FixBlendValues_Face) 中执行的热路径：
    ///     通过预缓存索引写入 BlendValues 与 BlendValuesBackup。
    /// </summary>
    internal void OnBlend(TMorph morph, bool face)
    {
        ApplyBindingsToMorph(morph);
        if (_dirtyMorphs.Contains(morph) && face == IsFaceMorph(morph))
            _dirtyMorphs.Remove(morph);
    }

    public void ApplyBindingsToMorph(TMorph morph)
    {
        if (!ShapeAnimatorPlugin.EnabledConfig.Value)
            return;

        if (_pendingMorphs.Count > 0 && _pendingMorphs.Contains(morph) && IsMorphUsable(morph))
        {
            // 同一批换装可能创建几十个网格，交由下一次 Update 集中解析一次。
            _pendingMorphs.Remove(morph);
            ShapeAnimatorPlugin.Instance.MaidTracker.NeedsRefresh = true;
            BindingsDirty = true;
        }

        if (!_morphBindings.TryGetValue(morph, out var bindings) || bindings.Count == 0)
            return;

        if (!IsMorphUsable(morph))
            return;

        var morphCount = morph.MorphCount;
        for (var i = 0; i < bindings.Count; i++)
        {
            var binding = bindings[i];
            if (binding.Entry.Enable && binding.MorphIndex >= 0 && binding.MorphIndex < morphCount)
            {
                // SetBlendValues 在 COM3D2 为普通方法，在 COM3D2.5 为 virtual 方法（由 TMorphSkin 重写），
                // 可同时正确写入 TMorph 与 TMorphSkin 各自的 BlendValues 和 BlendValuesBackup。
                morph.SetBlendValues(binding.MorphIndex, binding.Entry.Val);
            }
        }
    }

    /// <summary>
    ///     每帧末尾统一刷新所有脏 TMorph：同一 TMorph 每帧只重算一次顶点网格。
    /// </summary>
    public void FlushDirtyMorphs()
    {
        if (_pendingResets.Count > 0)
        {
            for (var i = 0; i < _pendingResets.Count; i++)
            {
                var reset = _pendingResets[i];
                if (IsMorphUsable(reset.Morph) &&
                    reset.MorphIndex >= 0 &&
                    reset.MorphIndex < reset.Morph.MorphCount)
                {
                    reset.Morph.SetBlendValues(reset.MorphIndex, 0f);
                    _dirtyMorphs.Add(reset.Morph);
                }
            }

            _pendingResets.Clear();
        }

        if (_dirtyMorphs.Count == 0)
            return;

        // FixBlendValues 会再次进入补丁，回调可能改变待刷新集合。
        foreach (var dirty in _dirtyMorphs)
            _flushList.Add(dirty);

        for (var i = 0; i < _flushList.Count; i++)
        {
            var morph = _flushList[i];
            if (!_dirtyMorphs.Remove(morph) || !IsMorphUsable(morph))
                continue;

            try
            {
                if (IsFaceMorph(morph))
                {
                    morph.FixBlendValues_Face();
                }
                else
                {
                    morph.FixBlendValues();
                }
            }
            catch (Exception ex)
            {
                ShapeAnimatorPlugin.Log.LogWarning($"刷新 TMorph 失败: {ex.Message}");
            }
        }

        _flushList.Clear();
    }

    public sealed class ShapekeyItem
    {
        public string Key { get; set; }
        public string DisplayLabel { get; set; }
        public bool IsAccessoryOnly { get; set; }
        public HashSet<string> Slots { get; } = new(StringComparer.OrdinalIgnoreCase);
        public string PrimaryAccessorySlot { get; set; } = string.Empty;
    }

    public sealed class ShapekeyCatalog
    {
        public List<ShapekeyItem> Items { get; } = new();
        public List<string> AvailableSlots { get; } = new();
        public bool HasAccessorySlots { get; set; }
        public int AccessorySlotCount { get; set; }
    }

    public static bool IsAccessorySlot(string category)
    {
        if (string.IsNullOrEmpty(category))
            return false;

        if (category.StartsWith("acc", StringComparison.OrdinalIgnoreCase) ||
            category.StartsWith("seieki_", StringComparison.OrdinalIgnoreCase) ||
            category.StartsWith("kousoku_", StringComparison.OrdinalIgnoreCase) ||
            category.StartsWith("HandItem", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return string.Equals(category, "kubiwa", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(category, "megane", StringComparison.OrdinalIgnoreCase);
    }

    public static ShapekeyCatalog BuildShapekeyCatalog(TBody body, HashSet<string> ignoreKeys)
    {
        var bodies = new List<TBody>(1);
        if (body != null)
            bodies.Add(body);
        return BuildShapekeyCatalog(bodies, ignoreKeys);
    }

    public static ShapekeyCatalog BuildShapekeyCatalogFromMaids(IList<Maid> maids, HashSet<string> ignoreKeys)
    {
        var bodies = new List<TBody>(maids.Count);
        for (var i = 0; i < maids.Count; i++)
        {
            var body = maids[i]?.body0;
            if (body != null)
                bodies.Add(body);
        }

        return BuildShapekeyCatalog(bodies, ignoreKeys);
    }

    private static ShapekeyCatalog BuildShapekeyCatalog(List<TBody> bodies, HashSet<string> ignoreKeys)
    {
        var catalog = new ShapekeyCatalog();
        var itemMap = new Dictionary<string, ShapekeyItem>(StringComparer.Ordinal);
        var nonAccSlots = new List<string>();
        var accSlots = new List<string>();
        var seenSlots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var morphs = new List<TMorph>(16);

        for (var b = 0; b < bodies.Count; b++)
        {
            morphs.Clear();
            CollectBodyMorphs(bodies[b], morphs);

            for (var i = 0; i < morphs.Count; i++)
            {
                var morph = morphs[i];
                var slotName = morph.bodyskin != null && !string.IsNullOrEmpty(morph.bodyskin.Category)
                    ? morph.bodyskin.Category
                    : "other";
                var isAcc = IsAccessorySlot(slotName);
                var slotHasAnyValidKey = false;

                foreach (var keyObj in morph.hash.Keys)
                {
                    if (keyObj is not string key || string.IsNullOrEmpty(key))
                        continue;
                    if (ignoreKeys != null && ignoreKeys.Contains(key))
                        continue;

                    slotHasAnyValidKey = true;

                    if (!itemMap.TryGetValue(key, out var item))
                    {
                        item = new ShapekeyItem
                        {
                            Key = key,
                            IsAccessoryOnly = isAcc,
                            PrimaryAccessorySlot = isAcc ? slotName : string.Empty
                        };
                        itemMap[key] = item;
                    }
                    else
                    {
                        if (!isAcc)
                        {
                            item.IsAccessoryOnly = false;
                        }
                        else if (string.IsNullOrEmpty(item.PrimaryAccessorySlot))
                        {
                            item.PrimaryAccessorySlot = slotName;
                        }
                    }

                    item.Slots.Add(slotName);
                }

                if (slotHasAnyValidKey && seenSlots.Add(slotName))
                {
                    if (isAcc)
                        accSlots.Add(slotName);
                    else
                        nonAccSlots.Add(slotName);
                }
            }
        }

        catalog.AvailableSlots.AddRange(nonAccSlots);
        catalog.AvailableSlots.AddRange(accSlots);
        catalog.HasAccessorySlots = accSlots.Count > 0;
        catalog.AccessorySlotCount = accSlots.Count;

        foreach (var item in itemMap.Values)
        {
            item.DisplayLabel = item.IsAccessoryOnly && !string.IsNullOrEmpty(item.PrimaryAccessorySlot)
                ? $"{item.Key}  [{item.PrimaryAccessorySlot}]"
                : item.Key;
            catalog.Items.Add(item);
        }

        // 非配件形态键按字母顺序排在前面，仅由配件添加的形态键按字母顺序排在最后面
        catalog.Items.Sort(CompareShapekeyItems);
        return catalog;
    }

    private static int CompareShapekeyItems(ShapekeyItem a, ShapekeyItem b)
    {
        if (a.IsAccessoryOnly != b.IsAccessoryOnly)
            return a.IsAccessoryOnly ? 1 : -1;

        var cmp = StringComparer.OrdinalIgnoreCase.Compare(a.Key, b.Key);
        return cmp != 0 ? cmp : StringComparer.Ordinal.Compare(a.Key, b.Key);
    }

    public void UpdateBlinkState()
    {
        var preserveBlink = ShapeAnimatorPlugin.PreserveBlinkConfig.Value;

        if (preserveBlink)
        {
            RestoreAllBlinkStates();
            return;
        }

        _blinkRestoreScratch.Clear();
        foreach (var maid in _blinkDisabledMaids)
        {
            if (maid == null || !_currentFaceControlledMaids.Contains(maid))
                _blinkRestoreScratch.Add(maid);
        }

        for (var i = 0; i < _blinkRestoreScratch.Count; i++)
        {
            var maid = _blinkRestoreScratch[i];
            if (maid != null)
                maid.boMabataki = true;
            _blinkDisabledMaids.Remove(maid);
        }

        foreach (var maid in _currentFaceControlledMaids)
        {
            if (maid != null && maid.boMabataki)
            {
                maid.boMabataki = false;
                if (maid.body0?.Face?.morph != null)
                    maid.body0.Face.morph.EyeMabataki = 0f;
                _blinkDisabledMaids.Add(maid);
            }
        }
    }

    public void RestoreAllBlinkStates()
    {
        if (_blinkDisabledMaids.Count == 0)
            return;

        foreach (var maid in _blinkDisabledMaids)
        {
            if (maid != null)
                maid.boMabataki = true;
        }

        _blinkDisabledMaids.Clear();
    }

    public void Clear()
    {
        RestoreAllBlinkStates();
        _activeMorphs.Clear();
        _pendingMorphs.Clear();
        _morphBindings.Clear();
        _entryToMorphs.Clear();
        _previousBoundPairs.Clear();
        _currentBoundPairs.Clear();
        _pendingResets.Clear();
        _dirtyMorphs.Clear();
        _flushList.Clear();
        _currentFaceControlledMaids.Clear();
        BindingsDirty = true;
    }
}
