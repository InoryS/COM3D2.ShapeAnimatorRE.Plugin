using System.Collections.Generic;
using System.Text.RegularExpressions;
using COM3D2.ShapeAnimatorRE.Plugin.Data;

namespace COM3D2.ShapeAnimatorRE.Plugin.Core;

/// <summary>
///     追踪当前场景中的有效 Maid 列表，并负责按 GUID / *姓名* / 序号解析条目对应的目标角色。
/// </summary>
public sealed class MaidTracker
{
    public static readonly Regex NameAssignRegex = new(@"^\*.+?\*", RegexOptions.Compiled);

    private readonly List<Maid> _maids = new();
    private readonly List<string> _names = new();
    private readonly List<Maid> _scratch = new();

    public IList<Maid> Maids => _maids;
    public IList<string> Names => _names;
    public bool NeedsRefresh { get; set; } = true;

    public static bool IsValid(Maid maid)
    {
        return maid != null &&
               maid.body0 != null &&
               maid.status != null &&
               maid.Visible &&
               maid.isActiveAndEnabled;
    }

    public static string GetDisplayName(Maid maid)
    {
        if (maid?.status == null)
            return string.Empty;
        return maid.status.lastName + " " + maid.status.firstName;
    }

    /// <summary>
    ///     扫描场景内所有可见有效的 Maid；若列表内容相对上次发生变化则返回 true。
    /// </summary>
    public bool Refresh()
    {
        NeedsRefresh = false;

        var gameMain = GameMain.Instance;
        var cm = gameMain != null ? gameMain.CharacterMgr : null;
        if (cm == null)
        {
            if (_maids.Count == 0)
                return false;
            _maids.Clear();
            _names.Clear();
            return true;
        }

        _scratch.Clear();

        var activeCount = cm.GetMaidCount();
        for (var i = 0; i < activeCount; i++)
        {
            var maid = cm.GetMaid(i);
            if (IsValid(maid) && !_scratch.Contains(maid))
                _scratch.Add(maid);
        }

        var stockList = cm.GetStockMaidList();
        if (stockList != null)
        {
            for (var i = 0; i < stockList.Count; i++)
            {
                var maid = stockList[i];
                if (IsValid(maid) && !_scratch.Contains(maid))
                    _scratch.Add(maid);
            }
        }

        var changed = _scratch.Count != _maids.Count;
        if (!changed)
        {
            for (var i = 0; i < _scratch.Count; i++)
            {
                if (_scratch[i] != _maids[i])
                {
                    changed = true;
                    break;
                }
            }
        }

        if (!changed)
        {
            for (var i = 0; i < _maids.Count; i++)
            {
                var newName = GetDisplayName(_maids[i]);
                if (_names[i] != newName)
                {
                    _names[i] = newName;
                    changed = true;
                }
            }

            return changed;
        }

        _maids.Clear();
        _names.Clear();
        for (var i = 0; i < _scratch.Count; i++)
        {
            _maids.Add(_scratch[i]);
            _names.Add(GetDisplayName(_scratch[i]));
        }

        return true;
    }

    public bool AreAllCachedMaidsValid()
    {
        for (var i = 0; i < _maids.Count; i++)
        {
            if (!IsValid(_maids[i]))
                return false;
        }

        return true;
    }

    public void Clear()
    {
        _maids.Clear();
        _names.Clear();
        NeedsRefresh = true;
    }

    public void ResolveAll(List<ShapeAnimatorEntry> entries)
    {
        for (var i = 0; i < entries.Count; i++)
        {
            ResolveEntry(entries[i]);
        }
    }

    public void ResolveEntry(ShapeAnimatorEntry entry)
    {
        if (!string.IsNullOrEmpty(entry.MaidGuid))
        {
            for (var n = 0; n < _maids.Count; n++)
            {
                if (_maids[n].status.guid == entry.MaidGuid)
                {
                    entry.ResolvedMaidIndex = n;
                    entry.MaidFixedAssign = n;
                    entry.MaidNameByGuid = _names[n];
                    return;
                }
            }

            entry.ResolvedMaidIndex = -1;
            entry.MaidFixedAssign = -1;
            return;
        }

        var match = NameAssignRegex.Match(entry.Name ?? string.Empty);
        if (match.Success)
        {
            var targetName = match.Value.Replace("*", string.Empty);
            for (var n = 0; n < _maids.Count; n++)
            {
                var compactName = _names[n].Replace(" ", string.Empty);
                if (compactName == targetName)
                {
                    entry.ResolvedMaidIndex = n;
                    entry.MaidFixedAssign = n;
                    return;
                }
            }

            entry.ResolvedMaidIndex = -1;
            entry.MaidFixedAssign = -1;
            return;
        }

        entry.MaidFixedAssign = -1;
        entry.ResolvedMaidIndex = entry.MaidSlotIndex >= 0 && entry.MaidSlotIndex < _maids.Count
            ? entry.MaidSlotIndex
            : -1;
    }

    public void OnEntryNameChanged(ShapeAnimatorEntry entry)
    {
        var match = NameAssignRegex.Match(entry.Name ?? string.Empty);
        if (match.Success)
        {
            entry.MaidGuid = string.Empty;
            entry.MaidNameByGuid = string.Empty;
        }

        ResolveEntry(entry);
    }

    public void CycleAssignMode(ShapeAnimatorEntry entry)
    {
        if (!string.IsNullOrEmpty(entry.MaidGuid))
        {
            entry.MaidGuid = string.Empty;
            entry.MaidNameByGuid = string.Empty;
            entry.MaidFixedAssign = -1;
            ResolveEntry(entry);
            return;
        }

        var selectedIdx = GetClampedSlotIndex(entry);
        if (selectedIdx < 0)
            return;

        if (entry.MaidFixedAssign >= 0 || NameAssignRegex.IsMatch(entry.Name ?? string.Empty))
        {
            SetNameAssignPrefix(entry, false, selectedIdx);
            entry.MaidGuid = _maids[selectedIdx].status.guid;
            entry.MaidNameByGuid = _names[selectedIdx];
            entry.MaidFixedAssign = selectedIdx;
            entry.ResolvedMaidIndex = selectedIdx;
            return;
        }

        SetNameAssignPrefix(entry, true, selectedIdx);
        entry.MaidGuid = string.Empty;
        entry.MaidNameByGuid = string.Empty;
        entry.MaidFixedAssign = selectedIdx;
        entry.ResolvedMaidIndex = selectedIdx;
    }

    private int GetClampedSlotIndex(ShapeAnimatorEntry entry)
    {
        if (_maids.Count == 0)
            return -1;
        if (entry.MaidSlotIndex < 0 || entry.MaidSlotIndex >= _maids.Count)
            entry.MaidSlotIndex = 0;
        return entry.MaidSlotIndex;
    }

    private void SetNameAssignPrefix(ShapeAnimatorEntry entry, bool add, int maidIndex)
    {
        var current = entry.Name ?? string.Empty;
        var match = NameAssignRegex.Match(current);
        if (add)
        {
            var token = "*" + _names[maidIndex].Replace(" ", string.Empty) + "*";
            entry.Name = match.Success
                ? NameAssignRegex.Replace(current, token)
                : token + current;
        }
        else if (match.Success)
        {
            entry.Name = NameAssignRegex.Replace(current, string.Empty);
        }
    }
}
