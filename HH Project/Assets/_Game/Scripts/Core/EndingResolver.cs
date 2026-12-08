using System.Collections.Generic;

// Day 10 종료 시 엔딩 판별 (GDD v1.3 §5.4, §6.1, §8.3)
// 가장 높은 업보 수치 항목의 엔딩이 발동된다.
// 동점 우선순위는 기획 TBD → 임의로 정하지 않고 동점 상태를 그대로 돌려준다.
public class EndingResult
{
    public bool isTie;                 // 최고값 항목이 2개 이상
    public List<KarmaType> topSlots = new List<KarmaType>();
    public float topValue;
    public string endingId;            // 동점이면 null

    public override string ToString()
    {
        if (!isTie) return EndingResolver.GetEndingName(endingId) + " (" + endingId + ")";

        List<string> ids = new List<string>();
        foreach (KarmaType t in topSlots) ids.Add(EndingResolver.GetEndingId(t));
        return "동점 " + string.Join(" / ", ids) + " (우선순위 미정)";
    }
}

public static class EndingResolver
{
    public static string GetEndingId(KarmaType type)
    {
        switch (type)
        {
            case KarmaType.God: return "end_A";
            case KarmaType.Normal: return "end_B";
            case KarmaType.Warning: return "end_C";
            case KarmaType.Fired: return "end_D";
            case KarmaType.Devil: return "end_E";
            default: return null;
        }
    }

    public static string GetEndingName(string endingId)
    {
        switch (endingId)
        {
            case "end_A": return "엔딩 A 드림 휴가";
            case "end_B": return "엔딩 B 평범한 직원";
            case "end_C": return "엔딩 C 경고장";
            case "end_D": return "엔딩 D 해고";
            case "end_E": return "엔딩 E 악마 채용";
            default: return endingId;
        }
    }

    public static EndingResult Resolve(KarmaSlots karma)
    {
        EndingResult result = new EndingResult();
        result.topValue = float.MinValue;

        for (int i = 0; i < KarmaSlots.Count; i++)
        {
            float v = karma.values[i];
            if (v > result.topValue)
            {
                result.topValue = v;
                result.topSlots.Clear();
                result.topSlots.Add((KarmaType)i);
            }
            else if (v == result.topValue)
            {
                result.topSlots.Add((KarmaType)i);
            }
        }

        result.isTie = result.topSlots.Count > 1;
        result.endingId = result.isTie ? null : GetEndingId(result.topSlots[0]);
        return result;
    }
}
