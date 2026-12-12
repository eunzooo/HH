using System.Collections.Generic;
using System.IO;
using UnityEngine;

// 자동 저장 데이터. 하루(휴게실)가 끝날 때 저장되고, 불러오면 저장된 Day의 분류 업무부터 시작한다.
[System.Serializable]
public class SaveData
{
    public int day;                       // 다음에 시작할 Day
    public float[] karma;                 // 업보 수치 슬롯
    public List<AcceptedRequest> acceptedRequests = new List<AcceptedRequest>();
    public int lastOutsiderHandledDay;
    public List<string> handledCallIds = new List<string>(); // 이미 받은 근무 중 전화 id
    public int misjudgeCount;             // 오판정 누적 (N번마다 해고 +)
    public int bossWarningCount;          // 상사 경고 누적
    public List<bool> mirrorUsedByDay = new List<bool>(); // Day별 업경 사용 여부
    public List<BossWarningRecord> warningLog = new List<BossWarningRecord>(); // 상사 경고 기록 (다음 근무일 전화로 알림)
    public List<int> usedSoulIds = new List<int>(); // 이번 회차에 이미 판정한 망자 id
    public List<VerdictRecord> verdictLog = new List<VerdictRecord>(); // Day별 판정 기록 (판정 정정 요청 전화용)
}

public static class SaveSystem
{
    const string FileName = "hh_save.json";

    // 타이틀에서 불러오기를 눌렀을 때 GameManager가 아직 없으면 여기에 담아 두고,
    // Main 씬의 GameManager가 생성될 때 꺼내서 적용한다.
    public static SaveData Pending;

    static string FilePath
    {
        get { return Path.Combine(Application.persistentDataPath, FileName); }
    }

    public static bool HasSave
    {
        get { return File.Exists(FilePath); }
    }

    public static void Save(SaveData data)
    {
        File.WriteAllText(FilePath, JsonUtility.ToJson(data, true));
        Debug.Log("자동 저장: Day " + data.day + " → " + FilePath);
    }

    public static SaveData Load()
    {
        if (!HasSave) return null;
        try
        {
            return JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath));
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("저장 파일을 읽지 못했습니다: " + e.Message);
            return null;
        }
    }

    public static void Delete()
    {
        if (HasSave) File.Delete(FilePath);
    }
}
