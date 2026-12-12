using System.Collections.Generic;
using UnityEngine;

// 업보 수치 변동 1건 (예: 신 +5)
public struct KarmaDelta
{
    public KarmaType slot;
    public float amount;
}

// 외부인 1명 = HH_outsider_data.csv 1행 (GDD v1.3 §8.0 outsider_data.csv + 휴게실용 추가 칸)
//   request_lines : 청탁 대사. '|'로 나누면 "▼ 계속"으로 한 줄씩 넘어간다.
//   reward_karma / penalty_karma / reject_karma : "신:5|악마:-5" 형식. 비우거나 0이면 변화 없음.
//     ※ 로드맵 2-9 임시 규칙: 수락 버튼을 누르면 reward_karma(이행 보상)를 바로 반영, 거절은 reject_karma.
//       penalty_karma(불이행 패널티)는 3-4 청탁 이행 판정에서 사용 예정.
//   target_condition : 청탁 대상 조건. 형식 미정(기획 TBD) → 지금은 읽기만 하고 쓰지 않는다.
public class OutsiderData
{
    public string extId;
    public string name;
    public string requestType;
    public string targetCondition;
    public string requestSummary;            // 게시판에 표시할 한 줄 요약
    public List<string> requestLines = new List<string>();
    public string acceptLine;
    public string rejectLine;
    public List<KarmaDelta> reward = new List<KarmaDelta>();
    public List<KarmaDelta> penalty = new List<KarmaDelta>();
    public List<KarmaDelta> reject = new List<KarmaDelta>();
    public int appearDayMin;
    public int appearDayMax;
    public float appearWeight;
    public int durationDays = 1;   // 이행 기간 (일). 휴게실 청탁은 다음 Day부터 센다
    public string targetAppearance;  // 청탁 대상 망자의 겉모습 (예: 파란머리). 있으면 결과로 판정하는 청탁 (이행·불이행 때 업보)
    public string failLine;          // 기한까지 이행하지 않았을 때 마감일 저녁 휴게실 대사
    public bool HasTarget { get { return !string.IsNullOrEmpty(targetAppearance); } }
    public string sprite;                    // Resources/Images/ 아래 스프라이트 이름 (없으면 임시 표시)

    public bool CanAppearOn(int day)
    {
        return day >= appearDayMin && day <= appearDayMax;
    }
}

// 수락한 청탁 1건 (휴게실 게시판에 표시)
[System.Serializable]
public class AcceptedRequest
{
    public int day;          // 수락한 Day
    public string extId;
    public string outsiderName;
    public string summary;

    // 근무 중 전화로 수락한 청탁 (PhoneCallData). 휴게실 외부인 청탁이면 callId가 비어 있다.
    public string callId;
    public string kind;      // request (지금은 청탁만)
    public bool resolved;    // 그날 업무 종료 때 이행 판정을 마쳤는지
    public bool fulfilled;   // 판정 결과

    public bool IsPhone { get { return !string.IsNullOrEmpty(callId); } }

    // 이행 기간 (2026-12-13 은주 요청: 청탁마다 1일 또는 2일)
    // 근무 중 전화: 받은 Day부터. 휴게실 청탁: 다음 Day부터. endDay가 마감일(그날 업무 종료 때 판정)
    public int startDay;
    public int endDay;
    public int progJudged;   // 기간 동안 누적 (전화 청탁 이행 판정용)
    public int progHeaven;
    public int progHell;
    public bool hidden;      // 포스트잇·게시판에서 뺌 (저승사자 청탁: 이행했거나 불이행 장면을 본 뒤)

    public int StartDay { get { return startDay > 0 ? startDay : day; } }
    public int EndDay { get { return endDay > 0 ? endDay : day; } }   // 옛 저장 파일은 받은 날 하루짜리
    public int Duration { get { return EndDay - StartDay + 1; } }

    // 포스트잇 앞면에 쓸 짧은 남은 기간
    public string RemainingLabel(int today)
    {
        if (resolved) return fulfilled ? "이행함" : "이행 못 함";
        if (today < StartDay) return today + 1 == StartDay ? "내일부터" : "Day " + StartDay + "부터";
        if (today > EndDay) return "기한 지남";
        int left = EndDay - today + 1;   // 오늘 포함
        return left == 1 ? "오늘까지" : left + "일 남음";
    }

    // 툴팁용 기한 설명
    public string DeadlineText(int today)
    {
        string range = Duration == 1 ? "Day " + EndDay + " 하루" : "Day " + StartDay + "~" + EndDay + " (" + Duration + "일)";
        return "기한: " + range + " · " + RemainingLabel(today);
    }
}

public static class OutsiderDatabase
{
    const string FileName = "HH_outsider_data";

    static List<OutsiderData> list;

    public static List<OutsiderData> All
    {
        get { if (list == null) Load(); return list; }
    }

    public static OutsiderData Get(string extId)
    {
        foreach (OutsiderData o in All) if (o.extId == extId) return o;
        return null;
    }

    // 로드맵 2-9: 랜덤 없이 CSV 순서대로 해당 Day에 나올 수 있는 첫 외부인 1명.
    // Day 10(마지막 날)에는 다음 날 이행할 기회가 없으므로 등장하지 않는다. (2026-12-10 확정)
    public static OutsiderData GetForDay(int day)
    {
        if (day >= GameManager.MaxDay) return null;
        foreach (OutsiderData o in All)
            if (o.CanAppearOn(day)) return o;
        return null;
    }

    static void Load()
    {
        list = new List<OutsiderData>();
        TextAsset csv = Resources.Load<TextAsset>(FileName);
        if (csv == null) { Debug.LogError("외부인 CSV 못 찾음: Resources/" + FileName); return; }

        List<List<string>> rows = DialogueDatabase.ParseCsv(csv.text);
        if (rows.Count == 0) return;

        List<string> header = rows[0];
        int Col(string name)
        {
            for (int i = 0; i < header.Count; i++)
                if (header[i].Trim().Trim('﻿') == name) return i;
            return -1;
        }
        string Get(List<string> r, string name)
        {
            int c = Col(name);
            return (c >= 0 && c < r.Count) ? r[c].Trim() : "";
        }

        for (int i = 1; i < rows.Count; i++)
        {
            var r = rows[i];
            string id = Get(r, "ext_id");
            if (string.IsNullOrEmpty(id)) continue;

            var o = new OutsiderData
            {
                extId = id,
                name = Get(r, "name"),
                requestType = Get(r, "request_type"),
                targetCondition = Get(r, "target_condition"),
                requestSummary = Get(r, "request_summary"),
                acceptLine = Get(r, "accept_line"),
                rejectLine = Get(r, "reject_line"),
                reward = ParseKarma(Get(r, "reward_karma"), id),
                penalty = ParseKarma(Get(r, "penalty_karma"), id),
                reject = ParseKarma(Get(r, "reject_karma"), id),
                sprite = Get(r, "sprite"),
            };

            foreach (string line in Get(r, "request_lines").Split('|'))
                if (line.Trim().Length > 0) o.requestLines.Add(line.Trim());

            int.TryParse(Get(r, "appear_day_min"), out o.appearDayMin);
            if (!int.TryParse(Get(r, "appear_day_max"), out o.appearDayMax)) o.appearDayMax = GameManager.MaxDay;
            if (!float.TryParse(Get(r, "appear_weight"), out o.appearWeight)) o.appearWeight = 1f;
            if (!int.TryParse(Get(r, "duration_days"), out o.durationDays) || o.durationDays < 1) o.durationDays = 1;
            o.targetAppearance = Get(r, "target_appearance");
            o.failLine = Get(r, "fail_line");

            list.Add(o);
        }
    }

    // "신:5|악마:-5" → KarmaDelta 목록. 빈 칸, "0", 수치 0은 건너뛴다.
    public static List<KarmaDelta> ParseKarma(string value, string extId)
    {
        var result = new List<KarmaDelta>();
        if (string.IsNullOrEmpty(value)) return result;

        foreach (string part in value.Split('|'))
        {
            string p = part.Trim();
            if (p.Length == 0 || p == "0") continue;

            string[] kv = p.Split(':');
            if (kv.Length != 2 || !KarmaNames.TryParse(kv[0].Trim(), out KarmaType slot)
                || !float.TryParse(kv[1].Trim(), out float amount))
            {
                Debug.LogWarning("외부인 업보 값 인식 불가 (" + extId + "): " + p);
                continue;
            }
            if (amount != 0f) result.Add(new KarmaDelta { slot = slot, amount = amount });
        }
        return result;
    }
}
