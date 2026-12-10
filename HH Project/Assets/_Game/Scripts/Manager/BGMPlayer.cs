using UnityEngine;

// 배경음 재생기. 씬이 바뀌어도 끊기지 않도록 하나만 유지한다.
// 볼륨은 설정(GameSettings.BgmVolume)을 따른다. BGM 파일은 아직 없으므로 clip은 비워 둬도 된다.
[RequireComponent(typeof(AudioSource))]
public class BGMPlayer : MonoBehaviour
{
    public static BGMPlayer Instance { get; private set; }

    AudioSource source;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        source = GetComponent<AudioSource>();
        source.loop = true;
        source.playOnAwake = false;
        ApplyVolume();
        if (source.clip != null) source.Play();

        GameSettings.Changed += ApplyVolume;
    }

    void OnDestroy()
    {
        if (Instance == this) GameSettings.Changed -= ApplyVolume;
    }

    void ApplyVolume()
    {
        if (source != null) source.volume = GameSettings.BgmVolume;
    }

    // 씬마다 다른 BGM을 틀고 싶을 때 사용
    public void Play(AudioClip clip)
    {
        if (clip == null || source.clip == clip) return;
        source.clip = clip;
        source.Play();
    }
}
