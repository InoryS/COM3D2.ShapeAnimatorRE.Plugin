using System;
using System.Collections.Generic;
using System.Globalization;
using COM3D2.ShapeAnimatorRE.Plugin.Core;
using COM3D2.ShapeAnimatorRE.Plugin.Data;
using UnityEngine;

namespace COM3D2.ShapeAnimatorRE.Plugin.UI;

/// <summary>
///     ShapeAnimatorRE 的 IMGUI 界面层（主面板、动画类型弹出菜单、带搜索下拉框、参数滑块数值输入与说明）。
/// </summary>
public sealed class ShapeAnimatorUI
{
    private const int MainWindowId = 19042;
    private const int AnimePopupWindowId = 19043;
    private const int ComboWindowId = 19044;

    private enum FilterMode
    {
        All,
        Normal,
        Id,
        Name,
        Count
    }

    private const int ParamCount = 3;

    private readonly ShapeAnimatorPlugin _plugin;
    private readonly SearchableComboBox _combo = new(ComboWindowId);
    private readonly Dictionary<ShapeAnimatorEntry, ParamFieldState> _paramFieldStates = new();

    private Rect _winRect;
    private Rect _animePopupRect;
    private Vector2 _lastScreenSize = Vector2.zero;
    private Vector2 _scrollPos = Vector2.zero;
    private float _scrollInnerHeight;
    private float _winHeight = 120f;

    private bool _showAnimePopup;
    private int _activeAnimePopupIndex = -1;
    private int _animePopupOpenedFrame = -1;
    private int _confirmRemoveIndex = -1;
    private float _messageTimer;
    private string _messageText = string.Empty;

    private FilterMode _filterMode = FilterMode.All;
    private int _filterMaidIndex;

    // 缓存 GUIStyle，仅在字体大小变化时重建
    private int _cachedFontSize = -1;
    private GUIStyle _gsWin;
    private GUIStyle _gsLabel;
    private GUIStyle _gsLabelR;
    private GUIStyle _gsLabelMid;
    private GUIStyle _gsHelp;
    private GUIStyle _gsToggle;
    private GUIStyle _gsButton;
    private GUIStyle _gsText;
    private GUIStyle _gsSelectionGrid;

    public bool Visible { get; set; }

    public ShapeAnimatorUI(ShapeAnimatorPlugin plugin)
    {
        _plugin = plugin;
    }

    public void ResetTransientState()
    {
        Visible = false;
        _showAnimePopup = false;
        _activeAnimePopupIndex = -1;
        _confirmRemoveIndex = -1;
        _combo.Close();
        _paramFieldStates.Clear();
    }

    public bool IsMouseOverAnyWindow()
    {
        if (!Visible)
            return false;

        var mouse = GetGuiMousePosition();
        if (_winRect.Contains(mouse))
            return true;
        if (_showAnimePopup && _animePopupRect.Contains(mouse))
            return true;
        if (_combo.Show && _combo.Rect.Contains(mouse))
            return true;

        return false;
    }

    public void Draw()
    {
        if (!Visible)
            return;

        if (_messageTimer > 0f)
        {
            _messageTimer -= Time.unscaledDeltaTime;
            if (_messageTimer < 0f)
                _messageTimer = 0f;
        }

        var fontSize = GetScaledPixels(ShapeAnimatorPlugin.FontSizeConfig.Value);
        EnsureStyles(fontSize);

        // 预留参数名称和数值输入框的空间，避免三个参数挤在一条滑块上。
        var winWidth = fontSize * 28f;
        if (_winRect.width < 1f)
        {
            _winRect.Set(Screen.width - winWidth, 0f, winWidth, _winHeight);
        }

        if (Mathf.Abs(_winHeight - _winRect.height) > 0.5f || Mathf.Abs(winWidth - _winRect.width) > 0.5f)
        {
            _winRect.Set(_winRect.x, _winRect.y, winWidth, _winHeight);
        }

        var currentScreen = new Vector2(Screen.width, Screen.height);
        if (_lastScreenSize != currentScreen)
        {
            _winRect.Set(_winRect.x, _winRect.y, winWidth, _winHeight);
            _lastScreenSize = currentScreen;
        }

        ClampWindowToScreen(ref _winRect);

        var title = $"{ShapeAnimatorPlugin.PluginDisplayTitle} v{ShapeAnimatorPlugin.PluginVersion}";
        _winRect = GUI.Window(MainWindowId, _winRect, DrawMainWindow, title, _gsWin);

        if (_showAnimePopup)
        {
            _animePopupRect = GUI.Window(AnimePopupWindowId, _animePopupRect, DrawAnimePopupWindow, string.Empty, _gsWin);
            GUI.BringWindowToFront(AnimePopupWindowId);
            if (Time.frameCount > _animePopupOpenedFrame && GetAnyMouseDown() && !_animePopupRect.Contains(GetGuiMousePosition()))
            {
                _showAnimePopup = false;
            }
        }

        if (_combo.Show)
        {
            _combo.Rect = GUI.Window(_combo.WindowId, _combo.Rect, _combo.DrawWindow, string.Empty, _gsWin);
            GUI.BringWindowToFront(_combo.WindowId);
            if (Event.current.type == EventType.Repaint && IsMouseOnRect(_combo.Rect) && (GetAnyMouseDown() || IsMouseWheelUsed()))
            {
                Input.ResetInputAxes();
            }
        }

        if (IsMouseOnRect(_winRect))
        {
            if (GetAnyMouseDown() && _combo.Show && _combo.CanCloseByOutsideClick && !IsMouseOnRect(_combo.Rect))
            {
                _combo.Close();
            }

            if (Event.current.type == EventType.Repaint && (GetAnyMouseDown() || IsMouseWheelUsed()))
            {
                Input.ResetInputAxes();
            }
        }
    }

    private void DrawMainWindow(int winId)
    {
        var entries = _plugin.Entries;
        var maids = _plugin.MaidTracker;
        var groups = _plugin.GroupManager;
        var sliderRange = ShapeAnimatorPlugin.SliderRangeConfig.Value;

        float fontSize = _gsLabel.fontSize;
        var itemHeight = fontSize * 1.5f;
        var margin = fontSize * 0.5f;

        var rectInner = new Rect(fontSize * 0.5f, fontSize + margin, _winRect.width - fontSize, _winRect.height - fontSize);
        var rectItem = new Rect(rectInner.x, rectInner.y, rectInner.width, itemHeight);

        var closeBtnSize = GetScaledPixels(8) * 2f;
        if (GUI.Button(new Rect(0f, 0f, closeBtnSize, closeBtnSize), "×", _gsButton))
        {
            Visible = false;
            _showAnimePopup = false;
            _combo.Close();
        }

        if (maids.Maids.Count == 0)
        {
            GUI.Label(rectItem, UiText.NoMaidHint, _gsLabel);
            _winHeight = rectItem.y + rectItem.height + margin;
            GUI.DragWindow();
            ConsumeMouseUpIfOverGui();
            return;
        }

        if (_filterMaidIndex >= maids.Maids.Count)
            _filterMaidIndex = 0;

        rectItem.Set(rectInner.x, rectItem.y, rectInner.width * 0.5f, itemHeight);
        GUI.Label(rectItem, UiText.ColumnName, _gsLabel);
        rectItem.Set(rectItem.x + rectItem.width, rectItem.y, rectItem.width, itemHeight);
        GUI.Label(rectItem, UiText.ColumnKey, _gsLabel);

        var scrollViewHeight = Mathf.Min(_scrollInnerHeight, Screen.height * 0.7f);
        var rectScrollView = new Rect(0f, rectItem.y + rectItem.height, _winRect.width, scrollViewHeight);
        var rectScroll = new Rect(0f, 0f, _winRect.width - fontSize * 1.5f, _scrollInnerHeight);
        var rectScrollInner = new Rect(fontSize * 0.5f, 0f, rectScroll.width - fontSize, _scrollInnerHeight);

        var bindingsChanged = false;
        var anyValueChanged = false;
        var animeLabels = UiText.GetAnimeTypeLabels();

        rectItem.Set(0f, 0f, 0f, 0f);
        _scrollPos = GUI.BeginScrollView(rectScrollView, _scrollPos, rectScroll);

        for (var i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            if (!MatchesFilter(entry))
                continue;

            GUI.enabled = entry.Enable;

            var savedColor = GUI.color;
            if (entry.GroupMaster)
                GUI.color = Color.green;

            // 分组按钮
            rectItem.Set(rectScrollInner.x, rectItem.y + margin + itemHeight * 0.1f, fontSize * 2f, itemHeight * 1.1f);
            if (GUI.Button(rectItem, entry.Group < 0 ? "G" : entry.Group.ToString(), _gsButton))
            {
                var capturedIndex = i;
                var menus = groups.BuildMenu(capturedIndex);
                _combo.Open(
                    new Rect(_winRect.x + rectItem.x,
                        _winRect.y + rectItem.y + itemHeight + rectScrollView.y - _scrollPos.y,
                        rectScrollInner.width * 0.6f,
                        itemHeight * menus.Length),
                    menus,
                    (int)fontSize,
                    searchable: false,
                    onSelect: selected =>
                    {
                        groups.ExecuteMenuSelection(capturedIndex, selected);
                        _plugin.OnStructureChanged();
                    });
            }

            GUI.color = savedColor;

            // 名称输入框
            rectItem.Set(rectItem.x + rectItem.width, rectItem.y, rectScrollInner.width * 0.5f - fontSize * 2f, rectItem.height);
            var newName = GUI.TextField(rectItem, entry.Name ?? string.Empty, _gsText);
            if (newName != entry.Name)
            {
                entry.Name = newName;
                maids.OnEntryNameChanged(entry);
                bindingsChanged = true;
            }

            // 形态键 Tag 输入框
            rectItem.Set(rectItem.x + rectItem.width, rectItem.y, rectItem.width, rectItem.height);
            var newTag = GUI.TextField(rectItem, entry.Tag ?? string.Empty, _gsText);
            if (newTag != entry.Tag)
            {
                entry.Tag = newTag;
                bindingsChanged = true;
            }

            // + 形态键选择下拉框（按字母排序 + 配件置后 + 部位筛选 + 关键字搜索）
            rectItem.x += rectItem.width;
            rectItem.width = fontSize * 2f;
            if (GUI.Button(rectItem, "+", _gsButton))
            {
                var catalog = GetSelectableCatalogForEntry(entry);
                if (catalog != null && catalog.Items.Count > 0)
                {
                    var capturedEntry = entry;
                    var popupWidth = Mathf.Max(rectScrollInner.width * 0.78f, fontSize * 18f);
                    var desiredHeight = Screen.height * 0.55f;
                    var itemYPos = _winRect.y + rectItem.y + itemHeight + rectScrollView.y - _scrollPos.y;
                    if (itemYPos > Screen.height * 0.5f)
                        itemYPos = Mathf.Max(0f, itemYPos - itemHeight - desiredHeight);

                    var popupX = _winRect.x + _winRect.width - popupWidth;
                    _combo.OpenShapekeyPicker(
                        new Rect(popupX, itemYPos, popupWidth, desiredHeight),
                        catalog,
                        (int)fontSize,
                        selectedKey =>
                        {
                            capturedEntry.Tag = selectedKey;
                            _plugin.OnStructureChanged();
                        });
                }
            }

            if (entry.Enable && !entry.Fold)
            {
                // 值滑块
                rectItem.Set(rectScrollInner.x, rectItem.y + rectItem.height + margin, rectScrollInner.width, itemHeight);
                var newVal = GUI.HorizontalSlider(rectItem, entry.Val, 0f, sliderRange);
                if (Mathf.Abs(newVal - entry.Val) > 1e-6f)
                {
                    entry.Val = newVal;
                    _plugin.MorphController.MarkEntryDirty(entry);
                    anyValueChanged = true;
                }

                // 角色切换与指定模式行
                rectItem.Set(rectScrollInner.x, rectItem.y + rectItem.height + margin, fontSize * 2f, itemHeight);
                if (GUI.Button(rectItem, "<", _gsButton))
                {
                    if (--entry.MaidSlotIndex < 0)
                        entry.MaidSlotIndex = maids.Maids.Count - 1;
                    maids.ResolveEntry(entry);
                    bindingsChanged = true;
                }

                rectItem.x += rectItem.width;
                if (GUI.Button(rectItem, ">", _gsButton))
                {
                    if (++entry.MaidSlotIndex >= maids.Maids.Count)
                        entry.MaidSlotIndex = 0;
                    maids.ResolveEntry(entry);
                    bindingsChanged = true;
                }

                rectItem.x += rectItem.width;
                var allBtnColor = GUI.color;
                if (entry.Mod == ModType.All)
                    GUI.color = Color.cyan;
                if (GUI.Button(rectItem, "A", _gsButton))
                {
                    entry.Mod = entry.Mod == ModType.All ? ModType.Single : ModType.All;
                    bindingsChanged = true;
                }

                GUI.color = allBtnColor;

                // 目标角色名称显示
                rectItem.Set(rectItem.x + rectItem.width, rectItem.y, rectInner.width - fontSize * 10f, itemHeight);
                GUI.enabled = entry.MaidFixedAssign < 0;
                GUI.Label(rectItem, GetTargetMaidLabel(entry), _gsLabel);
                GUI.enabled = true;

                // 指定模式切换按钮
                rectItem.Set(rectScrollInner.width - fontSize * 5.5f, rectItem.y, fontSize * 6f, itemHeight);
                var assignBtnLabel = !string.IsNullOrEmpty(entry.MaidGuid)
                    ? UiText.AssignId
                    : (entry.MaidFixedAssign >= 0 || MaidTracker.NameAssignRegex.IsMatch(entry.Name ?? string.Empty))
                        ? UiText.AssignName
                        : UiText.AssignNormal;

                if (GUI.Button(rectItem, assignBtnLabel, _gsButton))
                {
                    maids.CycleAssignMode(entry);
                    bindingsChanged = true;
                }

                // 分组从动面板 vs 独立/Master 动画控制面板
                if (groups.IsSlaveOfActiveMaster(i))
                {
                    rectItem.Set(rectScrollInner.x, rectItem.y + rectItem.height + margin, fontSize * 5f, itemHeight);
                    entry.GroupReverse = GUI.Toggle(rectItem, entry.GroupReverse, UiText.Reverse, _gsToggle);

                    rectItem.Set(rectScrollInner.width - fontSize * 3.5f, rectItem.y, fontSize * 4f, itemHeight);
                    if (GUI.Button(rectItem, UiText.ParamHelpButton, _gsButton))
                    {
                        var fieldState = GetParamFieldState(entry, isGroupSlave: true);
                        fieldState.ShowHelp = !fieldState.ShowHelp;
                    }

                    rectItem.Set(rectScrollInner.x, rectItem.y + rectItem.height + margin, rectScrollInner.width, itemHeight);
                    rectItem.y += rectItem.height;
                    var groupOffset = DrawParamSlider(rectItem, entry, isGroupSlave: true, 0, entry.GroupOffset, -1f, 1f, UiText.ParamPhase);
                    if (Mathf.Abs(groupOffset - entry.GroupOffset) > 1e-6f)
                    {
                        entry.GroupOffset = groupOffset;
                        _plugin.MorphController.MarkEntryDirty(entry);
                        anyValueChanged = true;
                    }

                    rectItem.y += rectItem.height;
                    var groupRange = DrawParamSlider(rectItem, entry, isGroupSlave: true, 1, entry.GroupModulate2, 0f, 1f, UiText.ParamRange);
                    if (Mathf.Abs(groupRange - entry.GroupModulate2) > 1e-6f)
                    {
                        entry.GroupModulate2 = groupRange;
                        _plugin.MorphController.MarkEntryDirty(entry);
                        anyValueChanged = true;
                    }

                    rectItem.y += rectItem.height;
                    var groupPoint = DrawParamSlider(rectItem, entry, isGroupSlave: true, 2, entry.GroupPoint, 0f, 1f, UiText.ParamBase);
                    if (Mathf.Abs(groupPoint - entry.GroupPoint) > 1e-6f)
                    {
                        entry.GroupPoint = groupPoint;
                        _plugin.MorphController.MarkEntryDirty(entry);
                        anyValueChanged = true;
                    }

                    if (GetParamFieldState(entry, isGroupSlave: true).ShowHelp)
                    {
                        rectItem.y += rectItem.height;
                        var helpHeight = _gsHelp.CalcHeight(new GUIContent(UiText.ParamHelpGroup), rectScrollInner.width);
                        rectItem.Set(rectScrollInner.x, rectItem.y, rectScrollInner.width, helpHeight);
                        GUI.Label(rectItem, UiText.ParamHelpGroup, _gsHelp);
                        rectItem.y += helpHeight - itemHeight;
                    }
                }
                else
                {
                    rectItem.Set(rectScrollInner.x, rectItem.y + rectItem.height + margin, fontSize * 8f, itemHeight);
                    var animeIdx = (int)entry.AnimeType;
                    var animeText = animeIdx >= 0 && animeIdx < animeLabels.Length ? animeLabels[animeIdx] : animeLabels[0];
                    if (GUI.Button(rectItem, animeText, _gsButton))
                    {
                        if (_showAnimePopup && _activeAnimePopupIndex == i)
                        {
                            _showAnimePopup = false;
                        }
                        else
                        {
                            _activeAnimePopupIndex = i;
                            _showAnimePopup = true;
                            _animePopupOpenedFrame = Time.frameCount;
                            var popupHeight = rectItem.height * animeLabels.Length;
                            var popupY = _winRect.y + rectScrollView.y + rectItem.y + rectItem.height - _scrollPos.y;
                            if (popupY + popupHeight > Screen.height)
                                popupY = Mathf.Max(0f, Screen.height - popupHeight);
                            _animePopupRect.Set(
                                _winRect.x + rectItem.x,
                                popupY,
                                rectItem.width,
                                popupHeight);
                        }
                    }

                    if (entry.AnimeType != AnimeType.None)
                    {
                        rectItem.Set(rectItem.x + rectItem.width + fontSize * 0.5f, rectItem.y, fontSize * 6f, itemHeight);
                        if (GUI.Button(rectItem, UiText.TimerSetting, _gsButton))
                        {
                            entry.ExtraSetting = !entry.ExtraSetting;
                        }

                        if (entry.ActionTimeMax != 0 && entry.ActionIntervalMax != 0)
                        {
                            rectItem.Set(rectItem.x + rectItem.width, rectItem.y, fontSize * 3f, itemHeight);
                            var remain = entry.ActionTimer >= 0f
                                ? Mathf.CeilToInt(entry.ActionTimer)
                                : Mathf.CeilToInt(-entry.ActionTime - entry.ActionTimer);
                            GUI.Label(rectItem, remain.ToString(CultureInfo.InvariantCulture), _gsLabelR);
                        }

                        rectItem.Set(rectScrollInner.width - fontSize * 3.5f, rectItem.y, fontSize * 4f, itemHeight);
                        if (GUI.Button(rectItem, UiText.ParamHelpButton, _gsButton))
                        {
                            var fieldState = GetParamFieldState(entry, isGroupSlave: false);
                            fieldState.ShowHelpAnim = !fieldState.ShowHelpAnim;
                        }

                        rectItem.Set(rectScrollInner.x, rectItem.y + itemHeight, rectScrollInner.width, itemHeight);
                        var speed = DrawParamSlider(rectItem, entry, isGroupSlave: false, 0, entry.Modulate1, 0f, 1f, UiText.ParamSpeed);
                        if (Mathf.Abs(speed - entry.Modulate1) > 1e-6f)
                        {
                            entry.Modulate1 = speed;
                            _plugin.MorphController.MarkEntryDirty(entry);
                            anyValueChanged = true;
                        }

                        rectItem.Set(rectScrollInner.x, rectItem.y + itemHeight * 2f, rectScrollInner.width, itemHeight);
                        var range = DrawParamSlider(rectItem, entry, isGroupSlave: false, 1, entry.Modulate2, 0f, 1f, UiText.ParamRange);
                        if (Mathf.Abs(range - entry.Modulate2) > 1e-6f)
                        {
                            entry.Modulate2 = range;
                            _plugin.MorphController.MarkEntryDirty(entry);
                            anyValueChanged = true;
                        }

                        rectItem.Set(rectScrollInner.x, rectItem.y + itemHeight * 3f, rectScrollInner.width, itemHeight);
                        var point = DrawParamSlider(rectItem, entry, isGroupSlave: false, 2, entry.Point, 0f, 1f, UiText.ParamBase);
                        if (Mathf.Abs(point - entry.Point) > 1e-6f)
                        {
                            entry.Point = point;
                            _plugin.MorphController.MarkEntryDirty(entry);
                            anyValueChanged = true;
                        }

                        if (GetParamFieldState(entry, isGroupSlave: false).ShowHelpAnim)
                        {
                            var helpHeight = _gsHelp.CalcHeight(new GUIContent(UiText.ParamHelpAnim), rectScrollInner.width);
                            rectItem.Set(rectScrollInner.x, rectItem.y + itemHeight * 4f, rectScrollInner.width, helpHeight);
                            GUI.Label(rectItem, UiText.ParamHelpAnim, _gsHelp);
                        }

                        if (entry.ExtraSetting)
                        {
                            rectItem.Set(rectScrollInner.x, rectItem.y + itemHeight, rectScrollInner.width * 0.5f, itemHeight);
                            GUI.Label(rectItem, $"{UiText.ActionTime}: {entry.ActionTimeMin}/{entry.ActionTimeMax}/{entry.ActionTime}", _gsLabel);

                            rectItem.Set(rectItem.x + rectItem.width, rectItem.y, rectItem.width, itemHeight);
                            GUI.Label(rectItem, $"{UiText.ActionInterval}: {entry.ActionIntervalMin}/{entry.ActionIntervalMax}/{entry.ActionInterval}", _gsLabel);

                            rectItem.Set(rectScrollInner.x, rectItem.y + itemHeight, rectScrollInner.width * 0.5f, itemHeight);
                            entry.ActionTimeMin = (int)GUI.HorizontalSlider(rectItem, entry.ActionTimeMin, 0f, 600f);
                            if (entry.ActionTimeMin > entry.ActionTimeMax)
                                entry.ActionTimeMax = entry.ActionTimeMin;

                            rectItem.Set(rectItem.x + rectItem.width, rectItem.y, rectItem.width, itemHeight);
                            entry.ActionIntervalMin = (int)GUI.HorizontalSlider(rectItem, entry.ActionIntervalMin, 0f, 600f);
                            if (entry.ActionIntervalMin > entry.ActionIntervalMax)
                                entry.ActionIntervalMax = entry.ActionIntervalMin;

                            rectItem.Set(rectScrollInner.x, rectItem.y + itemHeight, rectScrollInner.width * 0.5f, itemHeight);
                            entry.ActionTimeMax = (int)GUI.HorizontalSlider(rectItem, entry.ActionTimeMax, 0f, 600f);
                            if (entry.ActionTimeMin > entry.ActionTimeMax)
                                entry.ActionTimeMin = entry.ActionTimeMax;

                            rectItem.Set(rectItem.x + rectItem.width, rectItem.y, rectItem.width, itemHeight);
                            entry.ActionIntervalMax = (int)GUI.HorizontalSlider(rectItem, entry.ActionIntervalMax, 0f, 600f);
                            if (entry.ActionIntervalMin > entry.ActionIntervalMax)
                                entry.ActionIntervalMin = entry.ActionIntervalMax;

                            rectItem.Set(rectScrollInner.x, rectItem.y + itemHeight, fontSize * 7f, itemHeight);
                            GUI.Label(rectItem, UiText.WaitValueLabel, _gsLabel);

                            var isZero = entry.TimerWaitType == TimerWaitType.Zero;
                            var isPoint = entry.TimerWaitType == TimerWaitType.Point;

                            rectItem.Set(rectItem.x + rectItem.width, rectItem.y, fontSize * 5.5f, itemHeight);
                            var nextZero = GUI.Toggle(rectItem, isZero, UiText.WaitZero, _gsToggle);
                            if (nextZero != isZero)
                                entry.TimerWaitType = nextZero ? TimerWaitType.Zero : TimerWaitType.None;

                            rectItem.Set(rectItem.x + rectItem.width, rectItem.y, fontSize * 6f, itemHeight);
                            var nextPoint = GUI.Toggle(rectItem, isPoint, UiText.WaitPoint, _gsToggle);
                            if (nextPoint != isPoint)
                                entry.TimerWaitType = nextPoint ? TimerWaitType.Point : TimerWaitType.None;
                        }
                    }
                    else
                    {
                        entry.ExtraSetting = false;
                        rectItem.Set(rectScrollInner.width - fontSize * 1.5f, rectItem.y, fontSize * 2f, itemHeight);
                        if (GUI.Button(rectItem, "|", _gsButton))
                        {
                            entry.Val = 0.5f;
                            _plugin.MorphController.MarkEntryDirty(entry);
                            anyValueChanged = true;
                        }
                    }
                }
            }
            else
            {
                // 折叠或禁用时简要显示目标角色
                rectItem.Set(rectScrollInner.x + fontSize * 4f, rectItem.y + itemHeight + margin, rectInner.width - fontSize * 16f, itemHeight);
                GUI.Label(rectItem, GetTargetMaidLabel(entry), _gsLabel);
                rectItem.y -= itemHeight + margin;
            }

            // 底部控制按钮行：上移 / 下移 / 折叠 / 启停 / 删除
            GUI.enabled = true;
            rectItem.Set(rectScrollInner.x, rectItem.y + itemHeight + margin, fontSize * 2f, itemHeight);
            if (GUI.Button(rectItem, "△", _gsButton))
            {
                _plugin.MoveEntry(i, moveUp: true);
                bindingsChanged = true;
            }

            rectItem.x += rectItem.width;
            if (GUI.Button(rectItem, "▽", _gsButton))
            {
                _plugin.MoveEntry(i, moveUp: false);
                bindingsChanged = true;
            }

            GUI.enabled = entry.Enable;
            rectItem.Set(rectScrollInner.width - fontSize * 11.5f, rectItem.y, fontSize * 4f, itemHeight);
            if (GUI.Button(rectItem, entry.Fold ? "↓" : "↑", _gsButton))
            {
                entry.Fold = !entry.Fold;
            }

            GUI.enabled = true;
            rectItem.Set(rectScrollInner.width - fontSize * 7.5f, rectItem.y, fontSize * 4f, itemHeight);
            if (GUI.Button(rectItem, entry.Enable ? UiText.Disable : UiText.Enable, _gsButton))
            {
                entry.Enable = !entry.Enable;
                bindingsChanged = true;
            }

            rectItem.Set(rectScrollInner.width - fontSize * 3.5f, rectItem.y, fontSize * 4f, itemHeight);
            if (GUI.Button(rectItem, UiText.Delete, _gsButton))
            {
                _confirmRemoveIndex = i;
            }

            rectItem.Set(rectScrollInner.x, rectItem.y + rectItem.height + itemHeight * 0.1f, rectScrollInner.width, 1f);
            GUI.DrawTexture(rectItem, Texture2D.whiteTexture);
        }

        _scrollInnerHeight = rectItem.y + rectItem.height + margin;
        GUI.enabled = true;
        GUI.EndScrollView();

        // 底部全局工具栏：添加 / 提示 / 恢复 / 保存
        rectItem.Set(rectInner.x, rectScrollView.y + rectScrollView.height + margin * 2f, fontSize * 4f, itemHeight);
        if (GUI.Button(rectItem, UiText.Add, _gsButton))
        {
            _confirmRemoveIndex = -1;
            _plugin.AddEntry();
            ShowToast(UiText.MsgAdded);
            bindingsChanged = true;
        }

        if (_messageTimer > 0f)
        {
            rectItem.Set(rectItem.x + rectItem.width + fontSize * 0.5f, rectItem.y, fontSize * 6f, itemHeight);
            GUI.Label(rectItem, _messageText, _gsLabel);
        }

        rectItem.Set(_winRect.width - fontSize * 12.5f, rectItem.y, fontSize * 6f, itemHeight);
        if (GUI.Button(rectItem, UiText.Reload, _gsButton))
        {
            _confirmRemoveIndex = -1;
            _plugin.ReloadPresets();
            ShowToast(UiText.MsgReloaded);
            bindingsChanged = true;
        }

        rectItem.Set(_winRect.width - fontSize * 6.5f, rectItem.y, fontSize * 6f, itemHeight);
        if (GUI.Button(rectItem, UiText.Save, _gsButton))
        {
            _plugin.SavePresets();
            ShowToast(UiText.MsgSaved);
        }

        // 筛选器栏
        rectItem.Set(rectInner.x, rectItem.y + rectItem.height + margin * 0.5f, fontSize * 6f, itemHeight);
        var filterLabel = _filterMode switch
        {
            FilterMode.All => UiText.FilterAll,
            FilterMode.Normal => UiText.FilterNormal,
            FilterMode.Id => UiText.FilterId,
            _ => UiText.FilterName
        };

        if (GUI.Button(rectItem, filterLabel, _gsButton))
        {
            _filterMode = (FilterMode)(((int)_filterMode + 1) % (int)FilterMode.Count);
        }

        if (_filterMode == FilterMode.Name)
        {
            rectItem.Set(rectInner.x + fontSize * 6f, rectItem.y, fontSize * 2f, itemHeight);
            if (GUI.Button(rectItem, "<", _gsButton))
            {
                if (--_filterMaidIndex < 0)
                    _filterMaidIndex = maids.Maids.Count - 1;
            }

            rectItem.x += rectItem.width;
            if (GUI.Button(rectItem, ">", _gsButton))
            {
                if (++_filterMaidIndex >= maids.Maids.Count)
                    _filterMaidIndex = 0;
            }

            rectItem.Set(rectItem.x + rectItem.width, rectItem.y, rectInner.width - fontSize * 10f, itemHeight);
            GUI.Label(rectItem, maids.Names[_filterMaidIndex], _gsLabel);
        }

        // 删除二次确认栏
        if (_confirmRemoveIndex >= 0 && _confirmRemoveIndex < entries.Count)
        {
            rectItem.Set(rectInner.x, rectItem.y + rectItem.height + margin, rectInner.width, itemHeight * 2f);
            var displayName = string.IsNullOrEmpty(entries[_confirmRemoveIndex].Name)
                ? entries[_confirmRemoveIndex].Tag
                : entries[_confirmRemoveIndex].Name;
            GUI.Label(rectItem, UiText.ConfirmDeletePrompt(displayName), _gsLabel);

            rectItem.Set(rectInner.xMax - fontSize * 8.5f, rectItem.y + rectItem.height + margin, fontSize * 4f, itemHeight);
            if (GUI.Button(rectItem, UiText.Yes, _gsButton))
            {
                _plugin.RemoveEntry(_confirmRemoveIndex);
                _confirmRemoveIndex = -1;
                ShowToast(UiText.MsgDeleted);
                bindingsChanged = true;
            }

            rectItem.Set(rectInner.xMax - fontSize * 4f, rectItem.y, fontSize * 4f, itemHeight);
            if (GUI.Button(rectItem, UiText.No, _gsButton))
            {
                _confirmRemoveIndex = -1;
            }
        }
        else if (_confirmRemoveIndex >= entries.Count)
        {
            _confirmRemoveIndex = -1;
        }

        _winHeight = rectItem.y + rectItem.height + margin;

        if (bindingsChanged)
        {
            _plugin.OnStructureChanged();
        }
        else if (anyValueChanged)
        {
            _plugin.MorphController.FlushDirtyMorphs();
        }

        GUI.DragWindow();
        ConsumeMouseUpIfOverGui();
    }

    private void DrawAnimePopupWindow(int winId)
    {
        var labels = UiText.GetAnimeTypeLabels();
        var rectItem = new Rect(0f, 0f, _animePopupRect.width, _animePopupRect.height);
        var selected = GUI.SelectionGrid(rectItem, -1, labels, 1, _gsSelectionGrid);
        if (selected >= 0)
        {
            var entries = _plugin.Entries;
            if (_activeAnimePopupIndex >= 0 && _activeAnimePopupIndex < entries.Count)
            {
                entries[_activeAnimePopupIndex].ChangeAnimeType((AnimeType)selected);
            }

            _activeAnimePopupIndex = -1;
            _showAnimePopup = false;
        }
    }

    private bool MatchesFilter(ShapeAnimatorEntry entry)
    {
        return _filterMode switch
        {
            FilterMode.All => true,
            FilterMode.Id => !string.IsNullOrEmpty(entry.MaidGuid),
            FilterMode.Name => string.IsNullOrEmpty(entry.MaidGuid) &&
                               entry.MaidFixedAssign == _filterMaidIndex,
            FilterMode.Normal => string.IsNullOrEmpty(entry.MaidGuid) &&
                                 entry.MaidFixedAssign < 0 &&
                                 !MaidTracker.NameAssignRegex.IsMatch(entry.Name ?? string.Empty),
            _ => true
        };
    }

    private string GetTargetMaidLabel(ShapeAnimatorEntry entry)
    {
        if (entry.Mod == ModType.All)
            return UiText.AllMaids;

        var maids = _plugin.MaidTracker;
        if (!string.IsNullOrEmpty(entry.MaidGuid))
        {
            var suffix = entry.ResolvedMaidIndex < 0 ? " (N/A)" : string.Empty;
            return "!!" + entry.MaidNameByGuid + suffix;
        }

        if (entry.ResolvedMaidIndex >= 0 && entry.ResolvedMaidIndex < maids.Names.Count)
            return maids.Names[entry.ResolvedMaidIndex];

        if (entry.MaidSlotIndex >= 0 && entry.MaidSlotIndex < maids.Names.Count)
            return maids.Names[entry.MaidSlotIndex];

        return $"#{entry.MaidSlotIndex} (N/A)";
    }

    private MorphController.ShapekeyCatalog GetSelectableCatalogForEntry(ShapeAnimatorEntry entry)
    {
        var maids = _plugin.MaidTracker;
        if (maids.Maids.Count == 0)
            return null;

        if (entry.Mod == ModType.All)
            return MorphController.BuildShapekeyCatalogFromMaids(maids.Maids, _plugin.IgnoreKeys);

        var targetIdx = entry.ResolvedMaidIndex >= 0 && entry.ResolvedMaidIndex < maids.Maids.Count
            ? entry.ResolvedMaidIndex
            : 0;

        return MorphController.BuildShapekeyCatalog(maids.Maids[targetIdx].body0, _plugin.IgnoreKeys);
    }

    private ParamFieldState GetParamFieldState(ShapeAnimatorEntry entry, bool isGroupSlave)
    {
        if (_paramFieldStates.TryGetValue(entry, out var state))
            return state;

        state = new ParamFieldState();
        _paramFieldStates.Add(entry, state);
        return state;
    }

    /// <summary>
    ///     绘制一个带名称、滑块和精确数值输入框的参数行。
    /// </summary>
    private float DrawParamSlider(
        Rect row,
        ShapeAnimatorEntry entry,
        bool isGroupSlave,
        int index,
        float value,
        float minValue,
        float maxValue,
        string label)
    {
        var state = GetParamFieldState(entry, isGroupSlave);
        var fontSize = _gsLabel.fontSize;
        var labelWidth = fontSize * 5.2f;
        var inputWidth = fontSize * 5f;
        var gap = fontSize * 0.35f;

        if (!state.Initialized[index])
        {
            state.Texts[index] = FormatParamValue(value);
            state.Values[index] = value;
            state.Initialized[index] = true;
        }
        else if (!state.Editing[index] && Mathf.Abs(state.Values[index] - value) > 1e-5f)
        {
            state.Texts[index] = FormatParamValue(value);
            state.Values[index] = value;
        }

        var labelRect = new Rect(row.x, row.y, labelWidth, row.height);
        GUI.Label(labelRect, label, _gsLabelMid);

        var sliderWidth = Mathf.Max(fontSize * 3f, row.width - labelWidth - inputWidth - gap);
        var sliderRect = new Rect(row.x + labelWidth, row.y, sliderWidth, row.height);
        var nextValue = GUI.HorizontalSlider(sliderRect, value, minValue, maxValue);
        if (Mathf.Abs(nextValue - value) > 1e-6f)
        {
            state.Values[index] = nextValue;
            state.Texts[index] = FormatParamValue(nextValue);
            state.Editing[index] = false;
        }

        var inputRect = new Rect(sliderRect.xMax + gap, row.y, inputWidth, row.height);
        var nextText = GUI.TextField(inputRect, state.Texts[index], _gsText);
        if (nextText != state.Texts[index])
        {
            state.Texts[index] = nextText;
            if (TryParseParamValue(nextText, out var parsed))
            {
                var clamped = Mathf.Clamp(parsed, minValue, maxValue);
                nextValue = clamped;
                state.Values[index] = clamped;
                state.Editing[index] = false;
                if (Mathf.Abs(parsed - clamped) > 1e-6f)
                    state.Texts[index] = FormatParamValue(clamped);
            }
            else
            {
                state.Editing[index] = true;
            }
        }

        return nextValue;
    }

    private static string FormatParamValue(float value)
    {
        return value.ToString("0.####", CultureInfo.InvariantCulture);
    }

    private static bool TryParseParamValue(string text, out float value)
    {
        return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) ||
               float.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out value);
    }

    private void ShowToast(string text)
    {
        _messageText = text;
        _messageTimer = 2f;
    }

    private void EnsureStyles(int fontSize)
    {
        if (_cachedFontSize == fontSize && _gsWin != null)
            return;

        _cachedFontSize = fontSize;

        _gsWin = new GUIStyle(GUI.skin.box)
        {
            fontSize = fontSize,
            alignment = TextAnchor.UpperRight
        };

        _gsLabel = new GUIStyle(GUI.skin.label)
        {
            fontSize = fontSize,
            alignment = TextAnchor.UpperLeft
        };

        _gsLabelR = new GUIStyle(GUI.skin.label)
        {
            fontSize = fontSize,
            alignment = TextAnchor.UpperRight
        };

        _gsLabelMid = new GUIStyle(GUI.skin.label)
        {
            fontSize = fontSize,
            alignment = TextAnchor.MiddleLeft
        };

        _gsHelp = new GUIStyle(GUI.skin.label)
        {
            fontSize = fontSize,
            alignment = TextAnchor.UpperLeft,
            wordWrap = true
        };

        _gsToggle = new GUIStyle(GUI.skin.toggle)
        {
            fontSize = fontSize,
            alignment = TextAnchor.MiddleLeft
        };

        _gsButton = new GUIStyle(GUI.skin.button)
        {
            fontSize = fontSize,
            alignment = TextAnchor.MiddleCenter
        };

        _gsText = new GUIStyle(GUI.skin.textField)
        {
            fontSize = fontSize,
            alignment = TextAnchor.UpperLeft
        };

        _gsSelectionGrid = new GUIStyle
        {
            fontSize = fontSize,
            normal = new GUIStyleState
            {
                textColor = Color.white,
                background = Texture2D.blackTexture
            },
            hover = new GUIStyleState
            {
                textColor = Color.black,
                background = Texture2D.whiteTexture
            }
        };
    }

    private void ConsumeMouseUpIfOverGui()
    {
        if (Event.current.type == EventType.Repaint && Input.GetMouseButtonUp(0) && IsMouseOverAnyWindow())
        {
            Input.ResetInputAxes();
        }
    }

    private static void ClampWindowToScreen(ref Rect rect)
    {
        if (rect.x < -rect.width * 0.9f)
            rect.x = 0f;
        else if (rect.x > Screen.width - rect.width * 0.1f)
            rect.x = Screen.width - rect.width;

        if (rect.y < -rect.height * 0.9f)
            rect.y = 0f;
        else if (rect.y > Screen.height - rect.height * 0.1f)
            rect.y = Screen.height - rect.height;
    }

    private static int GetScaledPixels(int basePixels)
    {
        var scale = 1f + (Screen.width / 1280f - 1f) * 0.6f;
        return Mathf.Max(8, (int)(scale * basePixels));
    }

    private static Vector2 GetGuiMousePosition()
    {
        return new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
    }

    private static bool IsMouseOnRect(Rect rect)
    {
        return rect.Contains(GetGuiMousePosition());
    }

    private static bool GetAnyMouseDown()
    {
        return Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2);
    }

    private static bool IsMouseWheelUsed()
    {
        return Mathf.Abs(Input.GetAxis("Mouse ScrollWheel")) > 0f || Mathf.Abs(Input.mouseScrollDelta.y) > 0f;
    }

    private sealed class ParamFieldState
    {
        public readonly string[] Texts = new string[ParamCount];
        public readonly float[] Values = new float[ParamCount];
        public readonly bool[] Initialized = new bool[ParamCount];
        public readonly bool[] Editing = new bool[ParamCount];
        public bool ShowHelp;
        public bool ShowHelpAnim;
    }

    /// <summary>
    ///     支持关键字搜索与按部位筛选的弹出下拉菜单。
    /// </summary>
    private sealed class SearchableComboBox
    {
        private const string PartFilterAll = "__ALL__";
        private const string PartFilterAllAccessories = "__ACC__";

        private struct PartTab
        {
            public string FilterKey;
            public string Label;
        }

        public int WindowId { get; }
        public Rect Rect { get; set; }
        public bool Show { get; private set; }
        public bool CanCloseByOutsideClick => Time.frameCount > _openedFrame;

        private int _openedFrame = -1;
        private bool _isCatalogMode;
        private MorphController.ShapekeyCatalog _catalog;
        private PartTab[] _partTabs = new PartTab[0];
        private string _selectedPartFilter = PartFilterAll;
        private Vector2 _partScrollPos;

        private string[] _allItems = new string[0];
        private string[] _filteredLabels = new string[0];
        private string[] _filteredKeys = new string[0];
        private int[] _filteredOriginalIndices = new int[0];
        private string _searchText = string.Empty;
        private bool _searchable;
        private float _itemHeight;
        private int _fontSize;
        private Action<int> _onSelectIndex;
        private Action<string> _onSelectKey;
        private Vector2 _scrollPos;

        private GUIStyle _gsSelectionGrid;
        private GUIStyle _gsText;
        private GUIStyle _gsLabel;
        private GUIStyle _gsButton;

        public SearchableComboBox(int windowId)
        {
            WindowId = windowId;
        }

        public void Open(Rect desiredRect, string[] items, int fontSize, bool searchable, Action<int> onSelect)
        {
            _isCatalogMode = false;
            _catalog = null;
            _partTabs = new PartTab[0];
            _selectedPartFilter = PartFilterAll;

            _allItems = items ?? new string[0];
            _searchable = searchable;
            _searchText = string.Empty;
            _fontSize = fontSize;
            _itemHeight = fontSize * 1.5f;
            _onSelectIndex = onSelect;
            _onSelectKey = null;
            _scrollPos = Vector2.zero;

            RebuildFiltered();
            InitRectAndStyles(desiredRect, fontSize, Screen.height * 0.5f);

            _openedFrame = Time.frameCount;
            Show = true;
        }

        public void OpenShapekeyPicker(Rect desiredRect, MorphController.ShapekeyCatalog catalog, int fontSize, Action<string> onSelectKey)
        {
            _isCatalogMode = true;
            _catalog = catalog;
            _searchable = true;
            _searchText = string.Empty;
            _selectedPartFilter = PartFilterAll;
            _fontSize = fontSize;
            _itemHeight = fontSize * 1.5f;
            _onSelectIndex = null;
            _onSelectKey = onSelectKey;
            _scrollPos = Vector2.zero;
            _partScrollPos = Vector2.zero;

            BuildPartTabs();
            RebuildFiltered();
            InitRectAndStyles(desiredRect, fontSize, Screen.height * 0.6f);

            _openedFrame = Time.frameCount;
            Show = true;
        }

        public void Close()
        {
            Show = false;
        }

        public void DrawWindow(int winId)
        {
            var topOffset = 0f;
            if (_searchable)
            {
                var labelWidth = _fontSize * 3.5f;
                var clearBtnWidth = _fontSize * 1.8f;
                GUI.Label(new Rect(4f, 2f, labelWidth, _itemHeight), UiText.SearchLabel, _gsLabel);
                var textWidth = Rect.width - labelWidth - clearBtnWidth - 10f;
                var nextSearch = GUI.TextField(
                    new Rect(labelWidth + 4f, 2f, textWidth, _itemHeight),
                    _searchText,
                    _gsText);
                if (nextSearch != _searchText)
                {
                    _searchText = nextSearch;
                    _scrollPos = Vector2.zero;
                    RebuildFiltered();
                }

                if (GUI.Button(new Rect(Rect.width - clearBtnWidth - 4f, 2f, clearBtnWidth, _itemHeight), "×", _gsButton) &&
                    _searchText.Length > 0)
                {
                    _searchText = string.Empty;
                    _scrollPos = Vector2.zero;
                    RebuildFiltered();
                }

                topOffset = _itemHeight + 4f;
            }

            // 部位筛选按钮区（仅形态键选择模式显示）
            if (_isCatalogMode && _partTabs.Length > 1)
            {
                const int cols = 3;
                var btnHeight = _itemHeight * 0.9f;
                var totalRows = (_partTabs.Length + cols - 1) / cols;
                var visibleRows = Math.Min(totalRows, 3);
                var areaHeight = visibleRows * btnHeight + 2f;
                var contentHeight = totalRows * btnHeight + 2f;
                var needPartScroll = totalRows > visibleRows;
                var areaWidth = Rect.width - 8f;
                var innerWidth = needPartScroll ? areaWidth - 16f : areaWidth;
                var colWidth = innerWidth / cols;

                if (needPartScroll)
                {
                    _partScrollPos = GUI.BeginScrollView(
                        new Rect(4f, topOffset, areaWidth, areaHeight),
                        _partScrollPos,
                        new Rect(0f, 0f, innerWidth, contentHeight));
                }

                for (var i = 0; i < _partTabs.Length; i++)
                {
                    var row = i / cols;
                    var col = i % cols;
                    var x = (needPartScroll ? 0f : 4f) + col * colWidth;
                    var y = (needPartScroll ? 0f : topOffset) + row * btnHeight;

                    var tab = _partTabs[i];
                    var isSelected = string.Equals(_selectedPartFilter, tab.FilterKey, StringComparison.OrdinalIgnoreCase);
                    var prevColor = GUI.color;
                    if (isSelected)
                        GUI.color = Color.cyan;

                    if (GUI.Button(new Rect(x, y, colWidth - 2f, btnHeight - 2f), tab.Label, _gsButton))
                    {
                        if (!isSelected)
                        {
                            _selectedPartFilter = tab.FilterKey;
                            _scrollPos = Vector2.zero;
                            RebuildFiltered();
                        }
                    }

                    GUI.color = prevColor;
                }

                if (needPartScroll)
                {
                    GUI.EndScrollView();
                }

                topOffset += areaHeight + 3f;
                GUI.DrawTexture(new Rect(4f, topOffset - 2f, Rect.width - 8f, 1f), Texture2D.whiteTexture);
            }

            var listAreaHeight = Mathf.Max(_itemHeight, Rect.height - topOffset);
            var listContentHeight = Mathf.Max(listAreaHeight, _filteredLabels.Length * _itemHeight);
            var needScroll = listContentHeight > listAreaHeight + 1f;
            var itemWidth = needScroll ? Rect.width - 18f : Rect.width;

            if (needScroll)
            {
                _scrollPos = GUI.BeginScrollView(
                    new Rect(0f, topOffset, Rect.width, listAreaHeight),
                    _scrollPos,
                    new Rect(0f, 0f, itemWidth, listContentHeight));
            }

            var clicked = -1;
            if (_filteredLabels.Length > 0)
            {
                var gridRect = new Rect(0f, needScroll ? 0f : topOffset, itemWidth, _filteredLabels.Length * _itemHeight);
                clicked = GUI.SelectionGrid(gridRect, -1, _filteredLabels, 1, _gsSelectionGrid);
            }
            else
            {
                GUI.Label(new Rect(6f, needScroll ? 4f : topOffset + 4f, itemWidth - 12f, _itemHeight), UiText.NoMatchingKeys, _gsLabel);
            }

            if (needScroll)
            {
                GUI.EndScrollView();
            }

            if (clicked >= 0)
            {
                if (_isCatalogMode)
                {
                    if (clicked < _filteredKeys.Length)
                    {
                        var selectedKey = _filteredKeys[clicked];
                        Show = false;
                        _onSelectKey?.Invoke(selectedKey);
                        return;
                    }
                }
                else if (clicked < _filteredOriginalIndices.Length)
                {
                    var originalIndex = _filteredOriginalIndices[clicked];
                    Show = false;
                    _onSelectIndex?.Invoke(originalIndex);
                    return;
                }
            }

            if (CanCloseByOutsideClick && GetAnyMouseDown() && !Rect.Contains(GetGuiMousePosition()))
            {
                Show = false;
            }
        }

        private void InitRectAndStyles(Rect desiredRect, int fontSize, float maxHeight)
        {
            var actualHeight = Mathf.Min(desiredRect.height, maxHeight);
            var clampedX = Mathf.Clamp(desiredRect.x, 0f, Mathf.Max(0f, Screen.width - desiredRect.width));
            var clampedY = Mathf.Clamp(desiredRect.y, 0f, Mathf.Max(0f, Screen.height - actualHeight));
            Rect = new Rect(clampedX, clampedY, desiredRect.width, actualHeight);

            _gsSelectionGrid = new GUIStyle
            {
                fontSize = fontSize,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(6, 4, 0, 0),
                normal = new GUIStyleState { textColor = Color.white, background = Texture2D.blackTexture },
                hover = new GUIStyleState { textColor = Color.black, background = Texture2D.whiteTexture }
            };

            _gsText = new GUIStyle(GUI.skin.textField)
            {
                fontSize = fontSize,
                alignment = TextAnchor.MiddleLeft
            };

            _gsLabel = new GUIStyle(GUI.skin.label)
            {
                fontSize = fontSize,
                alignment = TextAnchor.MiddleLeft
            };

            _gsButton = new GUIStyle(GUI.skin.button)
            {
                fontSize = Mathf.Max(8, fontSize - 1),
                alignment = TextAnchor.MiddleCenter
            };
        }

        private void BuildPartTabs()
        {
            if (_catalog == null)
            {
                _partTabs = new PartTab[0];
                return;
            }

            var tabs = new List<PartTab>
            {
                new PartTab { FilterKey = PartFilterAll, Label = UiText.PartAll }
            };

            var insertedAllAcc = false;
            for (var i = 0; i < _catalog.AvailableSlots.Count; i++)
            {
                var slot = _catalog.AvailableSlots[i];
                if (!insertedAllAcc && _catalog.AccessorySlotCount > 1 && MorphController.IsAccessorySlot(slot))
                {
                    tabs.Add(new PartTab { FilterKey = PartFilterAllAccessories, Label = UiText.PartAccessories });
                    insertedAllAcc = true;
                }

                tabs.Add(new PartTab
                {
                    FilterKey = slot,
                    Label = UiText.GetSlotDisplayName(slot)
                });
            }

            _partTabs = tabs.ToArray();
        }

        private void RebuildFiltered()
        {
            if (_isCatalogMode)
            {
                RebuildCatalogFiltered();
                return;
            }

            if (!_searchable || string.IsNullOrEmpty(_searchText))
            {
                _filteredLabels = _allItems;
                _filteredOriginalIndices = new int[_allItems.Length];
                for (var i = 0; i < _allItems.Length; i++)
                    _filteredOriginalIndices[i] = i;
                return;
            }

            var labels = new List<string>();
            var indices = new List<int>();
            for (var i = 0; i < _allItems.Length; i++)
            {
                if (_allItems[i].IndexOf(_searchText, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    labels.Add(_allItems[i]);
                    indices.Add(i);
                }
            }

            _filteredLabels = labels.ToArray();
            _filteredOriginalIndices = indices.ToArray();
        }

        private void RebuildCatalogFiltered()
        {
            if (_catalog == null || _catalog.Items.Count == 0)
            {
                _filteredLabels = new string[0];
                _filteredKeys = new string[0];
                return;
            }

            var isAll = string.Equals(_selectedPartFilter, PartFilterAll, StringComparison.Ordinal);
            var isAllAcc = string.Equals(_selectedPartFilter, PartFilterAllAccessories, StringComparison.Ordinal);
            var hasSearch = !string.IsNullOrEmpty(_searchText);

            var matched = new List<MorphController.ShapekeyItem>();
            for (var i = 0; i < _catalog.Items.Count; i++)
            {
                var item = _catalog.Items[i];
                if (!isAll)
                {
                    if (isAllAcc)
                    {
                        var inAnyAcc = false;
                        foreach (var slot in item.Slots)
                        {
                            if (MorphController.IsAccessorySlot(slot))
                            {
                                inAnyAcc = true;
                                break;
                            }
                        }

                        if (!inAnyAcc)
                            continue;
                    }
                    else if (!item.Slots.Contains(_selectedPartFilter))
                    {
                        continue;
                    }
                }

                if (hasSearch &&
                    item.Key.IndexOf(_searchText, StringComparison.OrdinalIgnoreCase) < 0 &&
                    item.DisplayLabel.IndexOf(_searchText, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                matched.Add(item);
            }

            // 在非“全部”视图下（单部位或全部配件），直接按纯字母顺序排序
            if (!isAll)
            {
                matched.Sort((a, b) =>
                {
                    var cmp = StringComparer.OrdinalIgnoreCase.Compare(a.Key, b.Key);
                    return cmp != 0 ? cmp : StringComparer.Ordinal.Compare(a.Key, b.Key);
                });
            }

            _filteredLabels = new string[matched.Count];
            _filteredKeys = new string[matched.Count];
            for (var i = 0; i < matched.Count; i++)
            {
                _filteredKeys[i] = matched[i].Key;
                _filteredLabels[i] = isAll || isAllAcc ? matched[i].DisplayLabel : matched[i].Key;
            }
        }
    }

}
