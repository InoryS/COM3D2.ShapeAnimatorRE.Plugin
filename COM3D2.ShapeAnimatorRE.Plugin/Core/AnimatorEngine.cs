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
                case AnimeType.SlowFastSlow:
                case AnimeType.FastSlowFast:
                case AnimeType.EaseOut:
                case AnimeType.EaseIn:
                case AnimeType.Spring:
                    entry.Val = ComputeCurve(entry, step);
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

        if (master.AnimeType == AnimeType.Repeat || ShapeAnimatorEntry.IsCurveAnimeType(master.AnimeType))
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

    /// <summary>
    ///     缓动曲线与弹簧阻尼的往返（Ping-Pong）动画：
    ///     Phase 表示单程进度 [0,1]，去程与回程各自完整播放同一条缓动曲线，
    ///     到达端点后折返，速度复用 Modulate1（与递增/往复相同标度），幅度与基准点复用 Modulate2 / Point。
    /// </summary>
    private static float ComputeCurve(ShapeAnimatorEntry d, float step)
    {
        GetMinMax(d.Point, d.Modulate2, out var min, out var max);
        var span = max - min;
        if (span <= ValueEpsilon)
            return max;

        // 与 Repeat 完全相同的推进量：每帧 advance = Modulate1 * 0.75 * step
        var advance = Mathf.Max(0f, d.Modulate1) * 0.75f * step;
        var dir = d.Process >= 0f ? 1f : -1f;

        if (advance > ValueEpsilon)
        {
            d.Phase += advance;
            // 单程进度到达 1 后从 0 重新开始并翻转方向，保证每一趟都完整播放同一条缓动曲线
            var guard = 0;
            while (d.Phase > 1f && guard++ < 8)
            {
                d.Phase -= 1f;
                dir = -dir;
            }

            d.Phase = Mathf.Clamp01(d.Phase);
            d.Process = dir;
        }

        // 去程按 min + span * curve 推进；回程镜像为 max - span * curve，
        // 使两趟都保持曲线本身的缓动特性（而非变成其反函数）。
        var shaped = EvaluateCurve(d.AnimeType, d.Phase);
        var value = dir > 0f ? min + span * shaped : max - span * shaped;
        return Mathf.Clamp(value, min, max);
    }

    /// <summary>
    ///     曲线求值：输入 t ∈ [0, 1] 的单程归一化进度，输出 0~1 的期望值系数。
    /// </summary>
    private static float EvaluateCurve(AnimeType type, float t)
    {
        t = Mathf.Clamp01(t);

        switch (type)
        {
            // 两头慢，中间快：三次 SmoothStep（两端斜率为 0，中点斜率 1.5）
            case AnimeType.SlowFastSlow:
                return t * t * (3f - 2f * t);

            // 两头快，中间慢：线性 + 余弦修正（两端斜率 1.8，中点斜率 0.2，单调不减）
            case AnimeType.FastSlowFast:
                return t + 0.8f * Mathf.Sin(2f * Mathf.PI * t) / (2f * Mathf.PI);

            // 缓出曲线：三次方减速（EaseOutCubic），起步最快、接近端点时减速为 0
            case AnimeType.EaseOut:
            {
                var inv = 1f - t;
                return 1f - inv * inv * inv;
            }

            // 缓入曲线：三次方加速（EaseInCubic），从静止起步、越走越快
            case AnimeType.EaseIn:
                return t * t * t;

            // 弹簧阻尼：欠阻尼二阶系统阶跃响应，模拟弹簧到达目标后过冲、回弹再收敛
            case AnimeType.Spring:
            {
                if (t <= 0f)
                    return 0f;
                if (t >= 1f)
                    return 1f;

                const float decay = 4f;
                const float omega = 10f;
                var envelope = Mathf.Exp(-decay * t);
                var oscillation = Mathf.Cos(omega * t) + (decay / omega) * Mathf.Sin(omega * t);
                var raw = 1f - envelope * oscillation;

                // 将超出 1 的过冲部分柔和折回区间内，形成不越界、首次回弹约 14% 的可见弹性
                const float overshootScale = 0.5f;
                if (raw > 1f)
                    return 1f - (raw - 1f) * overshootScale;
                if (raw < 0f)
                    return -raw * overshootScale;
                return raw;
            }

            default:
                return t;
        }
    }

    private static void GetMinMax(float point, float modulate2, out float min, out float max)
    {
        min = (1f - modulate2) * point;
        max = min + modulate2;
    }
}
