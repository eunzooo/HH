using System.Collections.Generic;
using UnityEngine;

// 판정 1건 기록 (판정 정정 요청 전화용, 저장됨)
[System.Serializable]
public class VerdictRecord
{
    public int day;
    public int soulId;
    public string soulName;
    public bool correct;
}

// 판정 정정 요청 전화 (2026-12-13 은주 요청)
// - Day 2부터 업무 시작 전(다른 전화·첫 망자 대화보다 먼저) 심판부장이 전화로 "전날 잘못 보낸 망자"가 있었는지 알려 준다.
// - 업보 변화는 없다 (오판은 판정할 때 이미 반영됨). 수락/거절 없이 [확인]만.
// - 대본: Resources/HH_phone_correction_data.csv
//   stage, day_from, day_to, has_mistake(y/n), speaker, lines('|'로 나눔, {count} = 잘못 보낸 망자 수. 누구인지는 알려 주지 않는다 — 2026-12-13 은주 결정), memo
//   단계: Day 2~4 유함 / 5~7 엄격 / 8~10 매우 엄격 (확정). ❓ 대사는 임시값
public class CorrectionScript
{
    public string stage;
    public int dayFrom;
    public int dayTo;
    public bool hasMistake;
    public string speaker;
    public List<string> lines = new List<string>();
}

public static class CorrectionDatabase
{
    const string FileName = "HH_phone_correction_data";
    static List<CorrectionScript> list;

    public static List<CorrectionScript> All
    {
        get { if (list == null) Load(); return list; }
    }

    public static CorrectionScript Get(int day, bool hasMistake)
    {
        foreach (CorrectionScript s in All)
            if (day >= s.dayFrom && day <= s.dayTo && s.hasMistake == hasMistake) return s;
        return null;
    }

    // 이름 목록 ({names}, 지금 대본에서는 쓰지 않음)
    public static string JoinNames(List<string> names)
    {
        return string.Join(", ", names.ToArray());
    }

    static void Load()
    {
        list = new List<CorrectionScript>();
        TextAsset csv = Resources.Load<TextAsset>(FileName);
        if (csv == null) { Debug.LogWarning("판정 정정 전화 대본 없음: Resources/" + FileName + ".csv"); return; }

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
            string lines = Get(r, "lines");
            if (string.IsNullOrEmpty(lines)) continue;
            var s = new CorrectionScript
            {
                stage = Get(r, "stage"),
                hasMistake = Get(r, "has_mistake").ToLowerInvariant().StartsWith("y"),
                speaker = Get(r, "speaker"),
            };
            if (string.IsNullOrEmpty(s.speaker)) s.speaker = "심판부장";
            int.TryParse(Get(r, "day_from"), out s.dayFrom);
            if (!int.TryParse(Get(r, "day_to"), out s.dayTo)) s.dayTo = GameManager.MaxDay;
            foreach (string line in lines.Split('|'))
                if (line.Trim().Length > 0) s.lines.Add(line.Trim().Replace("\\n", "\n"));
            list.Add(s);
        }
    }
}
