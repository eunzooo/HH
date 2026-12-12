using UnityEngine;

// 서류(프로필) 팝업 열기/닫기 (GDD v1.3 §2.3)
// - 서류 버튼 클릭 → Open()  (업경 재생 중에는 열리지 않음, 기획서 §6.2)
// - 서류 바깥 영역(Outside Click Area) 클릭 → Close()
// 서류 안의 글자(이름, 직업 등)는 NPCUI가 현재 망자 기준으로 채운다.
public class DocumentPopup : MonoBehaviour
{
    [Tooltip("열고 닫을 팝업 전체 (바깥 클릭 영역 + 서류 패널)")]
    public GameObject popupRoot;

    void Awake()
    {
        if (popupRoot != null) popupRoot.SetActive(false);
    }

    public void Open()
    {
        if (DialogueUI.MirrorPlaying || DialogueUI.Interrupted) return;   // 업경 재생 중·난동 망자 중에는 서류를 열 수 없다
        if (popupRoot != null) popupRoot.SetActive(true);
    }

    public void Close()
    {
        if (popupRoot != null) popupRoot.SetActive(false);
    }
}
