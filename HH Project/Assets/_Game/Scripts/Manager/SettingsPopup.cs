using UnityEngine;
using UnityEngine.UI;

// 설정 팝업: 배경음 / 효과음 / 대사 속도 슬라이더.
// Title 씬의 설정 버튼 → Open(), 닫기 버튼 → Close()
public class SettingsPopup : MonoBehaviour
{
    public GameObject panel;
    public Slider bgmSlider;
    public Slider sfxSlider;
    public Slider textSpeedSlider;

    void Awake()
    {
        bgmSlider.onValueChanged.AddListener(v => GameSettings.BgmVolume = v);
        sfxSlider.onValueChanged.AddListener(v => GameSettings.SfxVolume = v);
        textSpeedSlider.onValueChanged.AddListener(v => GameSettings.TextSpeed = v);
        panel.SetActive(false);
    }

    public void Open()
    {
        bgmSlider.SetValueWithoutNotify(GameSettings.BgmVolume);
        sfxSlider.SetValueWithoutNotify(GameSettings.SfxVolume);
        textSpeedSlider.SetValueWithoutNotify(GameSettings.TextSpeed);
        panel.SetActive(true);
    }

    public void Close()
    {
        panel.SetActive(false);
    }
}
