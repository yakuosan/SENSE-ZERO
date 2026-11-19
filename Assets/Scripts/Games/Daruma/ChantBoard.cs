using UnityEngine;

/// <summary>
/// 唱え声のランプ（Docs/GameplayRedesign.md §1）。音の無い検査室で、鬼の「だるまさんがころんだ」を光で唱える。
/// DarumaEnemy が、唱え声の進み具合に合わせて SetLit(何個目まで) を呼ぶ。
/// ランプの材質は SZ_EmitOff（発光がオフ）なので、インスタンスで発光を有効にしてから色を入れる。
/// </summary>
public class ChantBoard : MonoBehaviour
{
    [SerializeField] private Renderer[] lamps;
    [SerializeField] private Color      litColor  = new Color32(0xF0, 0xA0, 0x30, 0xFF);   // ゲーム 1 の固有色
    [SerializeField] private float      intensity = 4f;

    private Material[] mats;
    private int lit = -1;

    public int Count => lamps != null ? lamps.Length : 0;

    void Awake()
    {
        mats = new Material[Count];
        for (int i = 0; i < Count; i++)
        {
            if (lamps[i] == null) continue;
            mats[i] = lamps[i].material;
            mats[i].EnableKeyword("_EMISSION");
            mats[i].globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        SetLit(0);
    }

    /// <summary>先頭から count 個を灯す（0 ならすべて消す）。</summary>
    public void SetLit(int count)
    {
        if (count == lit || mats == null) return;
        lit = count;
        for (int i = 0; i < mats.Length; i++)
        {
            if (mats[i] == null) continue;
            mats[i].SetColor("_EmissionColor", i < count ? litColor * intensity : Color.black);
        }
    }

    /// <summary>振り返りの間：すべてを強く灯す（count = 全部、強さを上げる）。</summary>
    public void SetAllBright(bool on)
    {
        if (mats == null) return;
        lit = -1;
        for (int i = 0; i < mats.Length; i++)
            if (mats[i] != null) mats[i].SetColor("_EmissionColor", on ? litColor * intensity * 2f : Color.black);
    }
}
