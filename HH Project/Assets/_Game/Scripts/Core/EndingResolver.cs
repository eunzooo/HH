using System.Collections.Generic;

// Day 10 종료 시 엔딩 판별 (GDD v1.3 §5.4, §6.1, §8.3)
// 가장 높은 업보 수치 항목의 엔딩이 발동된다.
// 동점 우선순위는 기획 TBD → 임시로 엔딩 A > B > C > D > E (Resolve 참고).
public class EndingResult
{
    public bool isTie;                 // 최고값 항목이 2개 이상
    public List<KarmaType> topSlots = new List<KarmaType>();
    public float topValue;
    public string endingId;            // 발동 엔딩 (동점이면 임시 우선순위로 고른 것)

    public string EndingName => EndingResolver.GetEndingName(endingId);

    public override string ToString()
    {
        string s = EndingName + " (" + endingId + ")";
        if (!isTie) return s;

        List<string> ids = new List<string>();
        foreach (KarmaType t in topSlots) ids.Add(EndingResolver.GetEndingId(t));
        return s + " | 동점 " + string.Join(" / ", ids) + " → 임시 우선순위 적용";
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

        // 임시 동점 규칙 (사용자 결정 2026-12-12, 엔딩 씬 제작용): 엔딩 A > B > C > D > E 순으로 앞선 엔딩 발동.
        // 정식 동점 규칙이 정해지면 여기만 바꾸면 된다.
        result.endingId = null;
        foreach (KarmaType t in result.topSlots)
        {
            string id = GetEndingId(t);
            if (result.endingId == null || string.CompareOrdinal(id, result.endingId) < 0) result.endingId = id;
        }
        return result;
    }
}
