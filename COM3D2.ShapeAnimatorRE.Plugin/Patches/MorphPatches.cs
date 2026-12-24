using System;
using HarmonyLib;

namespace COM3D2.ShapeAnimatorRE.Plugin.Patches;

/// <summary>
///     Harmony 补丁集合：
///     1. 通过安全构造函数与 DeleteObj 追踪 TMorph（及 COM3D2.5 的 TMorphSkin）的生命周期
///        （避免补丁含 unsafe/fixed 指针的 InitGameObject 导致 Mono 2.0 JIT 崩溃）；
///     2. 在 FixBlendValues / FixBlendValues_Face 执行前注入 ShapeAnimator 形态键值；
///     3. 在 Maid.AllProcProp / AllProcPropSeq 后自动恢复受控形态键；
///     4. 当鼠标悬停在插件 UI 上时阻止 UltimateOrbitCamera 响应镜头控制。
/// </summary>
internal static class MorphPatches
{
    private static bool _loggedErrorOnce;

    [HarmonyPatch(typeof(TMorph), MethodType.Constructor, typeof(TBodySkin))]
    [HarmonyPostfix]
    private static void TMorph_Ctor_Postfix(TMorph __instance)
    {
        try
        {
            ShapeAnimatorPlugin.Instance?.MorphController.RegisterMorph(__instance);
        }
        catch (Exception ex)
        {
            LogOnce("TMorph_Ctor_Postfix", ex);
        }
    }

    [HarmonyPatch(typeof(TMorph), nameof(TMorph.DeleteObj))]
    [HarmonyPrefix]
    private static void TMorph_DeleteObj_Prefix(TMorph __instance)
    {
        try
        {
            ShapeAnimatorPlugin.Instance?.MorphController.UnregisterMorph(__instance);
        }
        catch (Exception ex)
        {
            LogOnce("TMorph_DeleteObj_Prefix", ex);
        }
    }

    [HarmonyPatch(typeof(TMorph), nameof(TMorph.FixBlendValues))]
    [HarmonyPatch(typeof(TMorph), nameof(TMorph.FixBlendValues_Face))]
    [HarmonyPrefix]
    private static void TMorph_FixBlendValues_Prefix(TMorph __instance)
    {
        try
        {
            ShapeAnimatorPlugin.Instance?.MorphController.ApplyBindingsToMorph(__instance);
        }
        catch (Exception ex)
        {
            LogOnce("TMorph_FixBlendValues_Prefix", ex);
        }
    }

#if COM3D25_UNITY_2022
    // COM3D2.5 的 KCES / CRC 新身体与部件使用 TMorphSkin（继承 TMorph 并完全重写方法且隐藏基类数组字段），
    // 因此必须同步补丁 TMorphSkin 的构造函数及对应重写方法。
    [HarmonyPatch(typeof(TMorphSkin), MethodType.Constructor, typeof(TBodySkin), typeof(bool))]
    [HarmonyPostfix]
    private static void TMorphSkin_Ctor_Postfix(TMorphSkin __instance)
    {
        try
        {
            ShapeAnimatorPlugin.Instance?.MorphController.RegisterMorph(__instance);
        }
        catch (Exception ex)
        {
            LogOnce("TMorphSkin_Ctor_Postfix", ex);
        }
    }

    [HarmonyPatch(typeof(TMorphSkin), nameof(TMorphSkin.DeleteObj))]
    [HarmonyPrefix]
    private static void TMorphSkin_DeleteObj_Prefix(TMorphSkin __instance)
    {
        try
        {
            ShapeAnimatorPlugin.Instance?.MorphController.UnregisterMorph(__instance);
        }
        catch (Exception ex)
        {
            LogOnce("TMorphSkin_DeleteObj_Prefix", ex);
        }
    }

    [HarmonyPatch(typeof(TMorphSkin), nameof(TMorphSkin.FixBlendValues))]
    [HarmonyPatch(typeof(TMorphSkin), nameof(TMorphSkin.FixBlendValues_Face))]
    [HarmonyPrefix]
    private static void TMorphSkin_FixBlendValues_Prefix(TMorphSkin __instance)
    {
        try
        {
            ShapeAnimatorPlugin.Instance?.MorphController.ApplyBindingsToMorph(__instance);
        }
        catch (Exception ex)
        {
            LogOnce("TMorphSkin_FixBlendValues_Prefix", ex);
        }
    }
#endif

    [HarmonyPatch(typeof(Maid), nameof(Maid.AllProcProp))]
    [HarmonyPatch(typeof(Maid), "AllProcPropSeq")]
    [HarmonyPostfix]
    private static void Maid_AllProcProp_Postfix(Maid __instance)
    {
        try
        {
            if (__instance != null && !__instance.boAllProcPropBUSY)
            {
                ShapeAnimatorPlugin.Instance?.OnMaidPropsProcessed(__instance);
            }
        }
        catch (Exception ex)
        {
            LogOnce("Maid_AllProcProp_Postfix", ex);
        }
    }

    [HarmonyPatch(typeof(UltimateOrbitCamera), "Update")]
    [HarmonyPrefix]
    private static bool UltimateOrbitCamera_Update_Prefix()
    {
        var plugin = ShapeAnimatorPlugin.Instance;
        return plugin == null || !plugin.IsMouseOverUI;
    }

    private static void LogOnce(string source, Exception ex)
    {
        if (_loggedErrorOnce)
            return;
        _loggedErrorOnce = true;
        ShapeAnimatorPlugin.Log?.LogError($"[{source}] 补丁执行异常: {ex}");
    }
}
