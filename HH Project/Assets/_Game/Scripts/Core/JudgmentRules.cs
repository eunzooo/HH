using System.Collections.Generic;

// 판정 → 업보 수치 반영 규칙 (기획서 §9.1·§9.2, 2026-12-13)
//   착한 망자 → 천국 (정답)   : 신 +
//   착한 망자 → 지옥 (오판정) : 신 −, 오판정 횟수 +1
//   나쁜 망자 → 지옥 (정답)   : 악마 +
//   나쁜 망자 → 천국 (오판정) : 오판정 횟수 +1
// 오판정 N번마다 해고 + 는 GameManager가 처리한다. 회색지대 NPC는 기획 미정.
public struct KarmaChange
{
    public KarmaType slot;
    public float amount;   // 실제 반영량 (범위 제한 후)

    public override string ToString()
    {
        return KarmaNames.Get(slot) + (amount >= 0 ? " +" : " ") + amount;
    }
}

public static class JudgmentRules
{
    public static bool IsCorrect(Verdict trueVerdict, Verdict playerVerdict)
    {
        return trueVerdict == playerVerdict;
    }

    // 판정 1회를 업보 슬롯에 반영하고, 변동 내역을 돌려준다.
    public static List<KarmaChange> Apply(KarmaSlots karma, KarmaBalance b, Verdict trueVerdict, Verdict playerVerdict)
    {
        List<KarmaChange> changes = new List<KarmaChange>();

        if (trueVerdict == Verdict.Heaven)
        {
            if (playerVerdict == Verdict.Heaven) Change(changes, karma, b, KarmaType.God, b.goodToHeaven_God);
            else Change(changes, karma, b, KarmaType.God, -b.goodToHell_GodDecrease);
        }
        else if (playerVerdict == Verdict.Hell)
        {
            Change(changes, karma, b, KarmaType.Devil, b.badToHell_Devil);
        }

        return changes;
    }

    public static void Change(List<KarmaChange> list, KarmaSlots karma, KarmaBalance b, KarmaType slot, float amount)
    {
        float applied = karma.Add(slot, amount, b.minValue, b.maxValue);
        list.Add(new KarmaChange { slot = slot, amount = applied });
    }

    public static string Describe(List<KarmaChange> changes)
    {
        if (changes.Count == 0) return "업보 변화 없음";
        List<string> parts = new List<string>();
        foreach (KarmaChange c in changes) parts.Add(c.ToString());
        return string.Join(", ", parts);
    }
}
