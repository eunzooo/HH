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
