using System;
using System.Text;

// Phase 1 완료 기준 검증용: 씬·UI 없이 10 Day 판정 루프를 돌려 엔딩 로그를 확인한다.
// 하루 망자 수(npcPerDay)는 기획 TBD → 테스트용 인자일 뿐 게임 값이 아님.
public static class Phase1Simulation
{
    public static string Run(int seed, int npcPerDay, KarmaBalance balance)
    {
        Random rng = new Random(seed);
        KarmaSlots karma = new KarmaSlots();
        StringBuilder log = new StringBuilder();

        for (int day = 1; day <= 10; day++)
        {
            for (int n = 0; n < npcPerDay; n++)
            {
                Verdict truth = rng.Next(2) == 0 ? Verdict.Heaven : Verdict.Hell;
                Verdict player = rng.Next(2) == 0 ? Verdict.Heaven : Verdict.Hell;
                var changes = JudgmentRules.Apply(karma, balance, truth, player);
                log.AppendLine("Day " + day + " #" + (n + 1) + ": 정답 " + truth + " / 판정 " + player
                               + " → " + JudgmentRules.Describe(changes));
            }
        }

        EndingResult ending = EndingResolver.Resolve(karma);
        log.AppendLine("최종 업보 수치: " + karma);
        log.AppendLine(ending + " 발동");
        return log.ToString();
    }
}
