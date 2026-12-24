using System.Collections.Generic;
using System.Linq;
using COM3D2.ShapeAnimatorRE.Plugin.Data;
using COM3D2.ShapeAnimatorRE.Plugin.UI;

namespace COM3D2.ShapeAnimatorRE.Plugin.Core;

/// <summary>
///     管理形态键动画条目的分组与主从（Master/Slave）联动关系。
/// </summary>
public sealed class GroupManager
{
    private readonly List<ShapeAnimatorEntry> _entries;
    private readonly Dictionary<int, int> _groupToMasterIndex = new();

    private string[] _lastMenuLabels = new string[0];
    private MenuAction[] _lastMenuActions = new MenuAction[0];

    private struct MenuAction
    {
        public MenuActionType Type;
        public int GroupNumber;
    }

    private enum MenuActionType
    {
        AssignGroup,
        Release,
        SetMaster,
        CreateNew,
        DeleteGroup
    }

    public GroupManager(List<ShapeAnimatorEntry> entries)
    {
        _entries = entries;
    }

    public void RebuildIndex()
    {
        _groupToMasterIndex.Clear();

        var groupNumbers = new HashSet<int>();
        for (var i = 0; i < _entries.Count; i++)
        {
            if (_entries[i].Group >= 0)
                groupNumbers.Add(_entries[i].Group);
        }

        var sortedGroups = groupNumbers.ToList();
        sortedGroups.Sort();
        for (var i = 0; i < sortedGroups.Count; i++)
        {
            _groupToMasterIndex[sortedGroups[i]] = -1;
        }

        for (var i = 0; i < _entries.Count; i++)
        {
            if (_entries[i].GroupMaster && _groupToMasterIndex.ContainsKey(_entries[i].Group))
            {
                _groupToMasterIndex[_entries[i].Group] = i;
            }
        }
    }

    public bool IsValidMaster(int groupId)
    {
        return _groupToMasterIndex.TryGetValue(groupId, out var masterIdx) &&
               masterIdx >= 0 &&
               masterIdx < _entries.Count &&
               _entries[masterIdx].Enable;
    }

    public bool IsSlaveOfActiveMaster(int entryIndex)
    {
        if (entryIndex < 0 || entryIndex >= _entries.Count)
            return false;

        var entry = _entries[entryIndex];
        return entry.Group >= 0 && !entry.GroupMaster && IsValidMaster(entry.Group);
    }

    public bool TryGetMaster(int groupId, out ShapeAnimatorEntry master)
    {
        if (_groupToMasterIndex.TryGetValue(groupId, out var idx) &&
            idx >= 0 && idx < _entries.Count)
        {
            master = _entries[idx];
            return true;
        }

        master = null;
        return false;
    }

    public string[] BuildMenu(int entryIndex)
    {
        RebuildIndex();
        var entry = _entries[entryIndex];
        var labels = new List<string>();
        var actions = new List<MenuAction>();

        if (entry.Group >= 0)
        {
            labels.Add(UiText.GroupNone);
            actions.Add(new MenuAction { Type = MenuActionType.Release });
        }

        foreach (var kvp in _groupToMasterIndex)
        {
            labels.Add(kvp.Key.ToString());
            actions.Add(new MenuAction { Type = MenuActionType.AssignGroup, GroupNumber = kvp.Key });
        }

        if (entry.Group >= 0 && !entry.GroupMaster)
        {
            labels.Add(UiText.GroupMaster);
            actions.Add(new MenuAction { Type = MenuActionType.SetMaster });
        }

        labels.Add(UiText.GroupNew);
        actions.Add(new MenuAction { Type = MenuActionType.CreateNew });

        if (entry.Group >= 0)
        {
            labels.Add(UiText.GroupDelete);
            actions.Add(new MenuAction { Type = MenuActionType.DeleteGroup });
        }

        _lastMenuLabels = labels.ToArray();
        _lastMenuActions = actions.ToArray();
        return _lastMenuLabels;
    }

    public void ExecuteMenuSelection(int entryIndex, int menuIndex)
    {
        if (entryIndex < 0 || entryIndex >= _entries.Count)
            return;
        if (menuIndex < 0 || menuIndex >= _lastMenuActions.Length)
            return;

        var action = _lastMenuActions[menuIndex];
        switch (action.Type)
        {
            case MenuActionType.AssignGroup:
                if (_entries[entryIndex].Group != action.GroupNumber)
                    _entries[entryIndex].GroupMaster = false;
                _entries[entryIndex].Group = action.GroupNumber;
                break;
            case MenuActionType.Release:
                Release(entryIndex);
                break;
            case MenuActionType.SetMaster:
                SetMaster(entryIndex);
                break;
            case MenuActionType.CreateNew:
                Create(entryIndex);
                break;
            case MenuActionType.DeleteGroup:
                Delete(entryIndex);
                break;
        }

        RebuildIndex();
    }

    private void Create(int entryIndex)
    {
        var groupId = 0;
        while (_groupToMasterIndex.ContainsKey(groupId))
            groupId++;

        _entries[entryIndex].Group = groupId;
        _entries[entryIndex].GroupMaster = true;
    }

    private void Delete(int entryIndex)
    {
        var groupId = _entries[entryIndex].Group;
        if (groupId < 0)
            return;

        for (var i = 0; i < _entries.Count; i++)
        {
            if (_entries[i].Group == groupId)
            {
                _entries[i].Group = -1;
                _entries[i].GroupMaster = false;
            }
        }
    }

    private void Release(int entryIndex)
    {
        _entries[entryIndex].Group = -1;
        _entries[entryIndex].GroupMaster = false;
    }

    private void SetMaster(int entryIndex)
    {
        var groupId = _entries[entryIndex].Group;
        if (groupId < 0)
            return;

        for (var i = 0; i < _entries.Count; i++)
        {
            if (_entries[i].Group == groupId)
            {
                _entries[i].GroupMaster = i == entryIndex;
            }
        }
    }
}
