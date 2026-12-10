using System;
using System.Text;

// 업보 수치 슬롯 (로드맵 1-4: 엔딩 수만큼 float[] 배열)
// 항목별로 독립 증감한다. (GDD v1.3 §5.1)
[Serializable]
public class KarmaSlots
{
    public static readonly int Count = Enum.GetValues(typeof(KarmaType)).Length;

    public float[] values = new float[Count];

    public float Get(KarmaType type)
    {
        return values[(int)type];
    }

    // min~max 범위로 제한해서 더한다. 실제로 변한 양을 돌려준다.
    public float Add(KarmaType type, float amount, float min, float max)
    {
        int i = (int)type;
        float before = values[i];
        float after = before + amount;
        if (after > max) after = max;
        if (after < min) after = min;
        values[i] = after;
        return after - before;
    }

    public void Reset()
    {
        values = new float[Count];
    }

    public override string ToString()
    {
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < Count; i++)
        {
            if (i > 0) sb.Append(", ");
            sb.Append(KarmaNames.Get((KarmaType)i)).Append('=').Append(values[i]);
        }
        return sb.ToString();
    }
}

public static class KarmaNames
{
    public static string Get(KarmaType type)
    {
        switch (type)
        {
            case KarmaType.God: return "신";
            case KarmaType.Devil: return "악마";
            case KarmaType.Normal: return "평범";
            case KarmaType.Warning: return "경고";
            case KarmaType.Fired: return "해고";
            default: return type.ToString();
        }
    }

    // "신" 같은 한글 이름 또는 "God" 같은 enum 이름 → KarmaType
    public static bool TryParse(string text, out KarmaType type)
    {
        foreach (KarmaType t in Enum.GetValues(typeof(KarmaType)))
        {
            if (Get(t) == text || string.Equals(t.ToString(), text, StringComparison.OrdinalIgnoreCase))
            {
                type = t;
                return true;
            }
        }
        type = default(KarmaType);
        return false;
    }
}
