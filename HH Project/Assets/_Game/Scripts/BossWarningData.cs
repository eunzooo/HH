using System.Collections.Generic;
using UnityEngine;

// 상사 경고 1건 (저장됨). 2026-12-13 은주 요청: 상사 경고 전화 연출
// - 경고는 받은 Day에 해고 수치가 오르고(GameManager.AddBossWarning), 다음 근무일 업무 시작에 심판부장 전화로 알린다.
// - 순서: 판정 정정 전화 → 상사 경고 전화 → 청탁 전화 → 첫 망자. 이유가 여럿이면 한 통에서 차례로 말한다.
// - Day 10에 받은 경고는 엔딩으로 넘어가므로 전화가 오지 않는다.
[System.Serializable]
public class BossWarningRecord
{
    public const string MirrorRatio = "mirror_ratio";       // 하루 망자의 50% 이상에게 업경
    public const string MirrorStreak = "mirror_streak";     // 3일 동안 매일 업경
    public const string RequestFail = "request_fail";       // 심판부장 청탁 수락 후 불이행
    public const string RequestReject = "request_reject";   // 심판부장 청탁 거절
    public const string RequestOk = "request_ok";           // (청탁 이행인데 경고가 붙은 경우, 지금 데이터에는 없음)

    public int day;            // 경고를 받은 Day
    public string reason;      // 위 코드
    public string detail;      // 로그용 설명
    public int total;          // 이 경고까지의 누적 횟수
    public bool delivered;     // 전화로 알렸는지
}

// 상사 경고 전화 대본: Resources/HH_phone_warning_data.csv
//   reason, speaker, lines('|'), memo
//   reason = mirror_ratio / mirror_streak / request_fail / request_reject / opening(첫 인사) / closing(마무리, {total} = 누적 경고 수) / default(대본 없는 이유)
//   ❓ 대사는 전부 임시값
public static class BossWarningDatabase
{
    const string FileName = "HH_phone_warning_data";
    static Dictionary<string, List<string>> lines;
    static string speaker;

    public static string Speaker
    {
        get { if (lines == null) Load(); return string.IsNullOrEmpty(speaker) ? "심판부장" : speaker; }
    }

    public static List<string> Get(string reason)
    {
        if (lines == null) Load();
        List<string> l;
        if (lines.TryGetValue(reason, out l)) return l;
        if (lines.TryGetValue("default", out l)) return l;
        return new List<string>();
    }

    static void Load()
    {
        lines = new Dictionary<string, List<string>>();
        foreach (var r in CsvTable.Load(FileName))
        {
            string reason = r.Get("reason");
            if (string.IsNullOrEmpty(reason)) continue;
            lines[reason] = CsvTable.SplitLines(r.Get("lines"));
            if (string.IsNullOrEmpty(speaker)) speaker = r.Get("speaker");
        }
    }
}
