using System;

namespace COM3D2.ShapeAnimatorRE.Plugin.Data;

/// <summary>
///     动画类型枚举。
/// </summary>
public enum AnimeType
{
    None = 0,
    Increase = 1,
    Decrease = 2,
    Repeat = 3,
    Random = 4
}

/// <summary>
///     定时器等待期间的目标值策略。
/// </summary>
public enum TimerWaitType
{
    None = 0,
    Zero = 1,
    Point = 2
}

/// <summary>
///     应用范围模式（单角色 / 全部角色）。
/// </summary>
public enum ModType
{
    Single = 0,
    All = 1
}

/// <summary>
///     单个形态键动画条目的配置与运行时状态。
/// </summary>
public sealed class ShapeAnimatorEntry : ICloneable
{
    public ModType Mod { get; set; } = ModType.Single;

    public bool Enable { get; set; } = true;
    public bool Fold { get; set; }

    public string Name { get; set; } = string.Empty;
    public string Tag { get; set; } = string.Empty;
    public float Val { get; set; }

    /// <summary>
    ///     当前场景解析到的目标角色索引（-1 表示当前场景未匹配到目标角色）。
    /// </summary>
    public int ResolvedMaidIndex { get; set; } = -1;

    /// <summary>
    ///     用户通过 &lt; / &gt; 选择的角色序号（也是普通模式保存的 maid 序号）。
    /// </summary>
    public int MaidSlotIndex { get; set; }

    /// <summary>
    ///     姓名/GUID 固定指定时匹配到的角色序号（-1 表示未处于固定指定或当前场景未匹配）。
    /// </summary>
    public int MaidFixedAssign { get; set; } = -1;

    public string MaidGuid { get; set; } = string.Empty;
    public string MaidNameByGuid { get; set; } = string.Empty;

    public AnimeType AnimeType { get; set; } = AnimeType.None;
    public float Modulate1 { get; set; } = 0.1f;
    public float Modulate2 { get; set; } = 1f;
    public float Point { get; set; }

    /// <summary>
    ///     Repeat 方向 (+1 / -1) 或 Random 倒计时剩余帧数。
    /// </summary>
    public float Process { get; set; } = 1f;

    public bool ExtraSetting { get; set; }
    public float ActionTimer { get; set; }
    public int ActionTimeMin { get; set; }
    public int ActionTimeMax { get; set; }
    public int ActionIntervalMin { get; set; }
    public int ActionIntervalMax { get; set; }
    public int ActionTime { get; set; }
    public int ActionInterval { get; set; }

    public TimerWaitType TimerWaitType { get; set; } = TimerWaitType.None;

    public int Group { get; set; } = -1;
    public bool GroupMaster { get; set; }
    public bool GroupReverse { get; set; }
    public float GroupOffset { get; set; }
    public float GroupModulate2 { get; set; } = 1f;
    public float GroupPoint { get; set; }

    /// <summary>
    ///     运行时标记：该条目本帧需要跟随同组 Master 更新数值。
    /// </summary>
    internal bool PendingGroupAnimate { get; set; }

    /// <summary>
    ///     运行时标记：当前场景是否有任意已加载的 TMorph 包含该 Tag。
    /// </summary>
    internal bool HasMatchedMorph { get; set; }

    public ShapeAnimatorEntry()
    {
    }

    public ShapeAnimatorEntry(string name, string tag, float val)
    {
        Name = name ?? string.Empty;
        Tag = tag ?? string.Empty;
        Val = val;
        Enable = true;
        Modulate1 = 0.1f;
        Modulate2 = 1f;
        Process = 1f;
        MaidFixedAssign = -1;
        Group = -1;
        GroupModulate2 = 1f;
    }

    public void ChangeAnimeType(AnimeType anime)
    {
        AnimeType = anime;
        Process = anime == AnimeType.Decrease ? -1f : 1f;
    }

    public object Clone()
    {
        return MemberwiseClone();
    }
}
