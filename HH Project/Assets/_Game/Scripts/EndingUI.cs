using TMPro;
using UnityEngine;

// 엔딩 씬: 발동한 엔딩 이름을 텍스트로 표시 (임시, 2026-12-12 사용자 결정).
// 엔딩 연출·문구는 기획 TBD. 업보 수치는 표시하지 않는다.
public class EndingUI : MonoBehaviour
{
    public TMP_Text endingText;

    void Start()
    {
        if (endingText == null) return;

        EndingResult ending = GameManager.Instance != null ? GameManager.Instance.lastEnding : null;
        endingText.text = ending != null ? ending.EndingName : "(엔딩 정보 없음 - Title 씬부터 플레이하세요)";
    }
}
