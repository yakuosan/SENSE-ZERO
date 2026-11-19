using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 企画書の撮影用：Game ビューを 1920×1080 に固定する（Docs/Pitch）。
/// メニュー SenseZero → Pitch → Game View 1080p。
/// </summary>
public static class SZPitchCapture
{
    [MenuItem("SenseZero/Pitch/Game View 1080p")]
    public static void SetGameView1080p() => SetGameViewSize(1920, 1080);

    public static void SetGameViewSize(int w, int h)
    {
        var sizesType = Type.GetType("UnityEditor.GameViewSizes,UnityEditor");
        var singleType = typeof(ScriptableSingleton<>).MakeGenericType(sizesType);
        var instance = singleType.GetProperty("instance").GetValue(null);
        var group = sizesType.GetMethod("GetGroup").Invoke(instance, new object[] { (int)GameViewSizeGroupType.Standalone });
        var groupType = group.GetType();

        // 同じ大きさが無ければ足す
        int count = (int)groupType.GetMethod("GetTotalCount").Invoke(group, null);
        int index = -1;
        for (int i = 0; i < count; i++)
        {
            var size = groupType.GetMethod("GetGameViewSize").Invoke(group, new object[] { i });
            var st = size.GetType();
            if ((int)st.GetProperty("width").GetValue(size) == w && (int)st.GetProperty("height").GetValue(size) == h) { index = i; break; }
        }
        if (index < 0)
        {
            var sizeType = Type.GetType("UnityEditor.GameViewSize,UnityEditor");
            var kindType = Type.GetType("UnityEditor.GameViewSizeType,UnityEditor");
            var ctor = sizeType.GetConstructor(new[] { kindType, typeof(int), typeof(int), typeof(string) });
            var newSize = ctor.Invoke(new object[] { Enum.ToObject(kindType, 1), w, h, $"SZ {w}x{h}" });   // 1 = FixedResolution
            groupType.GetMethod("AddCustomSize").Invoke(group, new[] { newSize });
            index = (int)groupType.GetMethod("GetTotalCount").Invoke(group, null) - 1;
        }

        var gvType = Type.GetType("UnityEditor.GameView,UnityEditor");
        var gv = EditorWindow.GetWindow(gvType);
        var prop = gvType.GetProperty("selectedSizeIndex", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        prop.SetValue(gv, index);
        gv.Repaint();
    }
}
