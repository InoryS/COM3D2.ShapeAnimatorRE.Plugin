using System.Collections.Generic;
using COM3D2.ShapeAnimatorRE.Plugin.Data;
using UnityEngine;

namespace COM3D2.ShapeAnimatorRE.Plugin.Core;

/// <summary>
///     驱动形态键数值动画（Increase / Decrease / Repeat / Random / 定时器 / 分组主从联动）。
///     仅当数值实际发生变化时标记对应 TMorph 为脏，避免无意义的每帧顶点计算。
/// </summary>
public sealed class AnimatorEngine
{
    private const float ReferenceFps = 60f;
    private const float MaxFrameStep = 6f;
    private const float ValueEpsilon = 1e-6f;

    public void Tick(
        List<ShapeAnimatorEntry> entries,
        GroupManager groupManager,
        MorphController morphController,
        bool deltaTimeCompensation)
    {
        var step = deltaTimeCompensation
            ? Mathf.Min(Time.deltaTime * ReferenceFps, MaxFrameStep)
            : 1f;

        if (step <= 0f)
            return;

        // 1. 独立条目与分组 Master 动画推进
        for (var i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            entry.PendingGroupAnimate = false;

            if (!entry.Enable || string.IsNullOrEmpty(entry.Tag))
                continue;

            if (entry.Mod == ModType.Single && entry.ResolvedMaidIndex < 0)
                continue;

            if (groupManager.IsSlaveOfActiveMaster(i))
            {
                entry.PendingGroupAnimate = true;
                continue;
            }

            if (entry.AnimeType == AnimeType.None)
                continue;

            var oldVal = entry.Val;

            if (entry.ActionTimeMax > 0 && entry.ActionIntervalMax > 0)
            {
                entry.ActionTimer -= step;
                if (entry.ActionTimer < 0f)
                {
                    if (entry.ActionTimer < -entry.ActionTime)
                    {
                        entry.ActionInterval = Random.Range(entry.ActionIntervalMin, entry.ActionIntervalMax);
                        entry.ActionTime = Random.Range(entry.ActionTimeMin, entry.ActionTimeMax);
                        entry.ActionTimer = entry.ActionInterval;

                        switch (entry.TimerWaitType)
                        {
                            case TimerWaitType.Zero:
                                entry.Val = 0f;
                                break;
                            case TimerWaitType.Point:
                                entry.Val = entry.Point;
                                break;
                        }

                        if (Mathf.Abs(entry.Val - oldVal) > ValueEpsilon)
                            morphController.MarkEntryDirty(entry);
                        continue;
                    }
                }
                else
                {
                    continue;
                }
            }

            switch (entry.AnimeType)
            {
                case AnimeType.Increase:
                    entry.Val = ComputeIncrease(entry, step);
                    break;
                case AnimeType.Decrease:
                    entry.Val = ComputeDecrease(entry, step);
                    break;
                case AnimeType.Repeat:
                    entry.Val = ComputeRepeat(entry, step);
                    break;
                case AnimeType.Random:
                    ComputeRandom(entry, step);
                    break;
            }

            if (Mathf.Abs(entry.Val - oldVal) > ValueEpsilon)
            {
                morphController.MarkEntryDirty(entry);
            }
        }

        // 2. 分组从动（Slave）条目跟随 Master 同步计算
        for (var i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            if (!entry.PendingGroupAnimate)
                continue;

            entry.PendingGroupAnimate = false;

            var oldVal = entry.Val;
            entry.Val = ComputeGroupValue(entry, groupManager);
            if (Mathf.Abs(entry.Val - oldVal) > ValueEpsilon)
            {
                morphController.MarkEntryDirty(entry);
            }
        }
    }

    private static float ComputeGroupValue(ShapeAnimatorEntry slave, GroupManager groupManager)
    {
        if (!groupManager.TryGetMaster(slave.Group, out var master))
            return slave.Val;

        if (master.Modulate2 <= 0f)
            return slave.Point;

        GetMinMax(master.Point, master.Modulate2, out var masterMin, out var masterMax);
        var masterSpan = masterMax - masterMin;
        if (masterSpan <= ValueEpsilon)
            return slave.GroupPoint;

        var normalized = (master.Val - masterMin) / masterSpan;
        if (slave.GroupReverse)
            normalized = 1f - normalized;

        GetMinMax(slave.GroupPoint, slave.GroupModulate2, out var slaveMin, out _);

        if (master.AnimeType == AnimeType.Repeat)
        {
            var dir = master.Process >= 0f ? 1f : -1f;
            normalized = Mathf.PingPong(normalized + slave.GroupOffset * dir, 1f);
        }
        else
        {
            normalized = Mathf.Repeat(normalized + slave.GroupOffset, 1f);
        }

        return normalized * slave.GroupModulate2 + slaveMin;
    }

    private static float ComputeIncrease(ShapeAnimatorEntry d, float step)
    {
        GetMinMax(d.Point, d.Modulate2, out var min, out var max);
        var span = max - min;
        if (span <= ValueEpsilon)
            return max;

        var f = d.Val + d.Modulate2 * d.Modulate1 * 0.75f * step;
        if (f > max || f < min)
        {
            f = min + Mathf.Repeat(f - min, span);
        }

        return f;
    }

    private static float ComputeDecrease(ShapeAnimatorEntry d, float step)
    {
        GetMinMax(d.Point, d.Modulate2, out var min, out var max);
        var span = max - min;
        if (span <= ValueEpsilon)
            return max;

        var f = d.Val - d.Modulate2 * d.Modulate1 * 0.75f * step;
        if (f < min || f > max)
        {
            f = min + Mathf.Repeat(f - min, span);
        }

        return f;
    }

    private static float ComputeRepeat(ShapeAnimatorEntry d, float step)
    {
        GetMinMax(d.Point, d.Modulate2, out var min, out var max);
        var span = max - min;
        if (span <= ValueEpsilon)
            return max;

        var dir = d.Process >= 0f ? 1f : -1f;
        var f = d.Val + d.Modulate2 * d.Modulate1 * 0.75f * dir * step;

        var guard = 0;
        while ((f > max || f < min) && guard++ < 8)
        {
            if (f > max)
            {
                f = max - (f - max);
                dir = -1f;
            }
            else if (f < min)
            {
                f = min + (min - f);
                dir = 1f;
            }
        }

        d.Process = dir;
        return Mathf.Clamp(f, min, max);
    }

    private static void ComputeRandom(ShapeAnimatorEntry d, float step)
    {
        d.Process -= step;
        if (d.Process < 0f)
        {
            GetMinMax(d.Point, d.Modulate2, out var min, out var max);
            d.Val = Random.Range(min, max);
            d.Process = 20f - (int)(d.Modulate1 * 20f);
        }
    }

    private static void GetMinMax(float point, float modulate2, out float min, out float max)
    {
        min = (1f - modulate2) * point;
        max = min + modulate2;
    }
}
