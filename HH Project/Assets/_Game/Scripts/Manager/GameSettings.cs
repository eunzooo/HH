using System;
using UnityEngine;

// 설정 값 (배경음 / 효과음 / 대사 속도). PlayerPrefs에 저장되어 게임을 껐다 켜도 유지된다.
public static class GameSettings
{
    const string BgmKey = "HH_BgmVolume";
    const string SfxKey = "HH_SfxVolume";
    const string TextSpeedKey = "HH_TextSpeed";

    // 값이 바뀌면 BGMPlayer 등이 즉시 반영하도록 알림
    public static event Action Changed;

    // 0 ~ 1
    public static float BgmVolume
    {
        get { return PlayerPrefs.GetFloat(BgmKey, 1f); }
        set { PlayerPrefs.SetFloat(BgmKey, Mathf.Clamp01(value)); Save(); }
    }

    // 0 ~ 1 (효과음 리소스는 아직 없음. 효과음을 넣을 때 이 값을 AudioSource.volume에 곱해서 쓴다)
    public static float SfxVolume
    {
        get { return PlayerPrefs.GetFloat(SfxKey, 1f); }
        set { PlayerPrefs.SetFloat(SfxKey, Mathf.Clamp01(value)); Save(); }
    }

    // 0(느림) ~ 0.5(기본) ~ 1(빠름)
    public static float TextSpeed
    {
        get { return PlayerPrefs.GetFloat(TextSpeedKey, 0.5f); }
        set { PlayerPrefs.SetFloat(TextSpeedKey, Mathf.Clamp01(value)); Save(); }
    }

    // 기본 글자 간격(초)에 대사 속도를 반영한 값. 느림 = 2배 느리게, 빠름 = 2배 빠르게
    public static float ApplyTextSpeed(float baseInterval)
    {
        return baseInterval * Mathf.Pow(2f, (0.5f - TextSpeed) * 2f);
    }

    static void Save()
    {
        PlayerPrefs.Save();
        if (Changed != null) Changed();
    }
}
