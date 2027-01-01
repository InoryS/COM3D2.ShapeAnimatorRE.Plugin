using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace COM3D2.ShapeAnimatorRE.Plugin.Patches;

// Keep the game's weight checks, blink/CRC handling, mesh upload and attachment updates.
// Only replace the inner loop over a single BlendData, after the game selects its weight.
internal static class MorphBlend
{
    [HarmonyPatch(typeof(TMorph), nameof(TMorph.FixBlendValues))]
    [HarmonyPatch(typeof(TMorph), nameof(TMorph.FixBlendValues_Face))]
#if COM3D25_UNITY_2022
    [HarmonyPatch(typeof(TMorphSkin), nameof(TMorphSkin.FixBlendValues))]
    [HarmonyPatch(typeof(TMorphSkin), nameof(TMorphSkin.FixBlendValues_Face))]
#endif
    [HarmonyTranspiler]
    [HarmonyPriority(Priority.Last)]
    private static IEnumerable<CodeInstruction> Optimize(IEnumerable<CodeInstruction> instructions, MethodBase original)
    {
        var code = new List<CodeInstruction>(instructions);
        if (code.Exists(op => op.operand is MethodInfo method &&
                              method.DeclaringType?.FullName == "COM3D2.GraphicEnhance.ShapekeyEnhance"))
            return code;

        var indices = AccessTools.Field(typeof(BlendData), nameof(BlendData.v_index));
        int start = code.FindIndex(op => op.LoadsField(indices));
        // The stack holds the current BlendData just before v_index.Length.
        if (start < 0 || start + 7 >= code.Count || code[start + 1].opcode != OpCodes.Ldlen ||
            code[start + 2].opcode != OpCodes.Conv_I4 || !code[start + 3].IsStloc() ||
            code[start + 4].opcode != OpCodes.Ldc_I4_0 || !code[start + 5].IsStloc() ||
            !(code[start + 6].operand is Label check) ||
            (code[start + 6].opcode != OpCodes.Br && code[start + 6].opcode != OpCodes.Br_S))
            return code;

        int test = code.FindIndex(start + 7, op => op.labels.Contains(check));
        if (test <= start + 7 || test + 3 >= code.Count || !code[test].IsLdloc() || !code[test + 1].IsLdloc() ||
            (code[test + 2].opcode != OpCodes.Blt && code[test + 2].opcode != OpCodes.Blt_S) ||
            !(code[test + 2].operand is Label loop) || !code[start + 7].labels.Contains(loop))
            return code;

        bool includeNormals = original.Name == nameof(TMorph.FixBlendValues);
        var vertices = AccessTools.Field(original.DeclaringType, "m_vTmpVert");
        var normals = AccessTools.Field(original.DeclaringType, "m_vTmpNorm");
        if (vertices == null || normals == null)
            return code;

        // Another transpiler may have added instrumentation, branches or extra work.
        // Never remove an external jump target or an exception boundary.
        for (int i = start; i <= test + 2; i++)
        {
            var op = code[i];
            int expectedLabels = i == test || i == start + 7 ? 1 : 0;
            if (op.blocks.Count != 0 || (i != start && op.labels.Count != expectedLabels))
                return code;
        }

        var body = code.GetRange(start + 7, test - start - 7);
        var multiply = AccessTools.Method(typeof(Vector3), "op_Multiply", new[] { typeof(Vector3), typeof(float) });
        var add = AccessTools.Method(typeof(Vector3), "op_Addition");
        var getData = AccessTools.PropertyGetter(typeof(List<BlendData>), "Item");
        if (body.Exists(op => op.operand is MethodBase && !op.Calls(multiply) && !op.Calls(add) && !op.Calls(getData)))
            return code;

        int channels = includeNormals ? 2 : 1;
        int mul = body.FindIndex(op => op.Calls(multiply));
        if (mul < 1 || !body[mul - 1].IsLdloc() || !body.Exists(op => op.LoadsField(vertices)) ||
            body.Exists(op => op.LoadsField(normals)) != includeNormals ||
            body.FindAll(op => op.Calls(add)).Count != channels ||
            body.FindAll(op => op.Calls(multiply)).Count != channels)
            return code;

        var weight = body[mul - 1];
        var replacement = new List<CodeInstruction>
        {
            new CodeInstruction(weight.opcode, weight.operand),
            new CodeInstruction(OpCodes.Ldarg_0),
            new CodeInstruction(OpCodes.Ldfld, vertices)
        };
        if (includeNormals)
        {
            replacement.Add(new CodeInstruction(OpCodes.Ldarg_0));
            replacement.Add(new CodeInstruction(OpCodes.Ldfld, normals));
        }
        replacement.Add(new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(MorphBlend),
            includeNormals ? nameof(AddPositionsAndNormals) : nameof(AddPositions))));
        replacement[0].labels.AddRange(code[start].labels);
        code.RemoveRange(start, test + 3 - start);
        code.InsertRange(start, replacement);
        return code;
    }

    private static void AddPositions(BlendData data, float weight, Vector3[] vertices)
    {
        var indices = data.v_index;
        var offsets = data.vert;
        for (int i = 0; i < indices.Length; i++)
        {
            ref var vertex = ref vertices[indices[i]];
            ref var offset = ref offsets[i];
            vertex.x += offset.x * weight;
            vertex.y += offset.y * weight;
            vertex.z += offset.z * weight;
        }
    }

    private static void AddPositionsAndNormals(BlendData data, float weight, Vector3[] vertices, Vector3[] normals)
    {
        var indices = data.v_index;
        var offsets = data.vert;
        var normalOffsets = data.norm;
        for (int i = 0; i < indices.Length; i++)
        {
            int index = indices[i];
            ref var vertex = ref vertices[index];
            ref var offset = ref offsets[i];
            vertex.x += offset.x * weight;
            vertex.y += offset.y * weight;
            vertex.z += offset.z * weight;
            ref var normal = ref normals[index];
            ref var normalOffset = ref normalOffsets[i];
            normal.x += normalOffset.x * weight;
            normal.y += normalOffset.y * weight;
            normal.z += normalOffset.z * weight;
        }
    }
}
