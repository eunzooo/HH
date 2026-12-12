using System.Collections.Generic;
using UnityEngine;

// 난동 망자 (2026-12-13 은주 요청)
// - 40명의 망자와 별개인 난동 전용 망자. 판정 직후 다음 망자 대화 전에만 끼어든다.
// - 판정한 망자 수·하루 망자 상한·질문 한도·판정 정정 전화·청탁 이행 판정에 들어가지 않는다. 제한 시간 없음.
// - 플레이어는 전화기를 눌러 연락처에서 [보안팀]을 불러야 한다.
// - 데이터: Resources/HH_rioter_data.csv (rioter_id, name, portrait, riot_lines, security_lines, memo). '|'로 대사를 나눈다.
public class RioterData
{
    public string id;
    public string name;
    public string portrait;                 // Resources/Images/ 아래 스프라이트 이름 (없으면 지금 그림 그대로)
    public List<string> riotLines = new List<string>();
    public List<string> securityLines = new List<string>();   // 보안팀 통화 대사
}

public static class RioterDatabase
{
    const string FileName = "HH_rioter_data";
    static List<RioterData> list;

    public static List<RioterData> All
    {
        get { if (list == null) Load(); return list; }
    }

    static void Load()
    {
        list = new List<RioterData>();
        foreach (var r in CsvTable.Load(FileName))
        {
            string id = r.Get("rioter_id");
            if (string.IsNullOrEmpty(id)) continue;
            var d = new RioterData { id = id, name = r.Get("name"), portrait = r.Get("portrait") };
            d.riotLines = CsvTable.SplitLines(r.Get("riot_lines"));
            d.securityLines = CsvTable.SplitLines(r.Get("security_lines"));
            list.Add(d);
        }
    }
}

// 전화기 연락처 (거는 전화). Resources/HH_phone_contact_data.csv
//   contact_id, name, unlock(always / accepted:외부인 ext_id), idle_lines(부를 일이 없을 때 대사), memo
//   ❓ 지금은 보안팀만. 저승사자 등은 청탁 수락 뒤에 목록에 나오게 할 예정
public class PhoneContact
{
    public string id;
    public string name;
    public string unlock;
    public List<string> idleLines = new List<string>();
    public List<string> actionLines = new List<string>();   // 할 일이 있을 때 통화 대사 (저승사자: 대상 망자를 데려갈 때)

    public bool IsAvailable()
    {
        if (string.IsNullOrEmpty(unlock) || unlock == "always") return true;
        if (unlock.StartsWith("accepted:") && GameManager.Instance != null)
        {
            string ext = unlock.Substring("accepted:".Length).Trim();
            foreach (AcceptedRequest req in GameManager.Instance.acceptedRequests)
                if (req.extId == ext && !req.resolved && !req.hidden) return true;   // 이행·불이행이 정해지면 연락처에서 사라진다
        }
        return false;
    }
}

public static class PhoneContactDatabase
{
    const string FileName = "HH_phone_contact_data";
    static List<PhoneContact> list;

    public static List<PhoneContact> All
    {
        get { if (list == null) Load(); return list; }
    }

    static void Load()
    {
        list = new List<PhoneContact>();
        foreach (var r in CsvTable.Load(FileName))
        {
            string id = r.Get("contact_id");
            if (string.IsNullOrEmpty(id)) continue;
            list.Add(new PhoneContact
            {
                id = id,
                name = r.Get("name"),
                unlock = r.Get("unlock"),
                idleLines = CsvTable.SplitLines(r.Get("idle_lines")),
                actionLines = CsvTable.SplitLines(r.Get("action_lines")),
            });
        }
    }
}

// 헤더 이름으로 칸을 읽는 간단한 CSV 표 (DialogueDatabase.ParseCsv 사용)
public class CsvTable
{
    public class Row
    {
        public List<string> header;
        public List<string> cells;
        public string Get(string name)
        {
            for (int i = 0; i < header.Count; i++)
                if (header[i].Trim().Trim('﻿') == name)
                    return i < cells.Count ? cells[i].Trim() : "";
            return "";
        }
    }

    public static List<Row> Load(string resourceName)
    {
        var rows = new List<Row>();
        TextAsset csv = Resources.Load<TextAsset>(resourceName);
        if (csv == null) { Debug.LogWarning("CSV 없음: Resources/" + resourceName + ".csv"); return rows; }
        List<List<string>> raw = DialogueDatabase.ParseCsv(csv.text);
        if (raw.Count == 0) return rows;
        for (int i = 1; i < raw.Count; i++) rows.Add(new Row { header = raw[0], cells = raw[i] });
        return rows;
    }

    public static List<string> SplitLines(string value)
    {
        var result = new List<string>();
        if (string.IsNullOrEmpty(value)) return result;
        foreach (string line in value.Split('|'))
            if (line.Trim().Length > 0) result.Add(line.Trim().Replace("\\n", "\n"));
        return result;
    }
}
