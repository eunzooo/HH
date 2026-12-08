using System.Collections.Generic;

// 판정 → 업보 수치 반영 규칙 (2026-12-08 확정)
//   착한 망자 → 천국 (정답)   : 신 +, 악마 −
//   착한 망자 → 지옥 (오판정) : 악마 +
//   나쁜 망자 → 지옥 (정답)   : 평범 +
//   나쁜 망자 → 천국 (오판정) : 경고 +
// 오판정은 정답 항목을 깎지 않고 반대 항목(신↔악마, 평범↔경고)을 올린다.
// 해고 수치 조건, 회색지대 NPC 처리는 기획 미정.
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
            if (playerVerdict == Verdict.Heaven)
            {
                Change(changes, karma, b, KarmaType.God, b.goodToHeaven_God);
                Change(changes, karma, b, KarmaType.Devil, -b.goodToHeaven_DevilDecrease);
            }
            else
            {
                Change(changes, karma, b, KarmaType.Devil, b.goodToHell_Devil);
            }
        }
        else
        {
            if (playerVerdict == Verdict.Hell)
                Change(changes, karma, b, KarmaType.Normal, b.badToHell_Normal);
            else
                Change(changes, karma, b, KarmaType.Warning, b.badToHeaven_Warning);
        }

        return changes;
    }

    static void Change(List<KarmaChange> list, KarmaSlots karma, KarmaBalance b, KarmaType slot, float amount)
    {
        float applied = karma.Add(slot, amount, b.minValue, b.maxValue);
        list.Add(new KarmaChange { slot = slot, amount = applied });
    }

    public static string Describe(List<KarmaChange> changes)
    {
        List<string> parts = new List<string>();
        foreach (KarmaChange c in changes) parts.Add(c.ToString());
        return string.Join(", ", parts);
    }
}
