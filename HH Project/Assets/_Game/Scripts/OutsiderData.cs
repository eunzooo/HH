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
}

public static class OutsiderDatabase
{
    const string FileName = "HH_outsider_data";

    static List<OutsiderData> list;

    public static List<OutsiderData> All
    {
        get { if (list == null) Load(); return list; }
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

            list.Add(o);
        }
    }

    // "신:5|악마:-5" → KarmaDelta 목록. 빈 칸, "0", 수치 0은 건너뛴다.
    static List<KarmaDelta> ParseKarma(string value, string extId)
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
