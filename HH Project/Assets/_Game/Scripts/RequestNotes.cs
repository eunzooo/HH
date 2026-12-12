using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 받은 의뢰(휴게실에서 수락한 청탁) 포스트잇 (2026-12-12 사용자 요청)
// - 분류 씬 상단(망자·말풍선 영역) 옆 빈 공간에, 지금까지 수락한 의뢰를 전부 포스트잇처럼 붙여 둔다.
// - 포스트잇에 마우스를 올리면 어떤 의뢰인지 작은 설명창이 뜬다.
// - 데이터: GameManager.acceptedRequests (+ 외부인 CSV에서 request_type을 찾아 함께 표시)
public class RequestNotes : MonoBehaviour
{
    [Header("포스트잇")]
    public RectTransform noteArea;          // 포스트잇이 붙는 영역 (GridLayoutGroup)
    public GameObject noteTemplate;         // 비활성 견본 (자식에 TMP_Text)
    public float maxTilt = 5f;              // 포스트잇이 살짝 기울어진 각도 (붙인 느낌)
    [Tooltip("포스트잇 열 수 (2026-12-13 은주 요청: 1열). 영역 왼쪽 끝은 그대로 두고 폭만 줄인다")]
    public int columns = 1;

    [Header("설명창")]
    public RectTransform tooltip;           // 평소 꺼둠
    public TMP_Text tooltipText;
    public Vector2 tooltipOffset = new Vector2(16f, 0f);

    readonly List<GameObject> notes = new List<GameObject>();

    void Awake()
    {
        if (noteTemplate != null) noteTemplate.SetActive(false);
        if (tooltip != null) tooltip.gameObject.SetActive(false);
        ApplyColumns();
    }

    void ApplyColumns()
    {
        if (noteArea == null || columns <= 0) return;
        GridLayoutGroup grid = noteArea.GetComponent<GridLayoutGroup>();
        if (grid == null) return;
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = columns;
        float width = grid.padding.left + grid.padding.right + grid.cellSize.x * columns + grid.spacing.x * (columns - 1);
        float left = noteArea.anchoredPosition.x - noteArea.sizeDelta.x * noteArea.pivot.x;   // 왼쪽 끝 유지
        noteArea.sizeDelta = new Vector2(width, noteArea.sizeDelta.y);
        noteArea.anchoredPosition = new Vector2(left + width * noteArea.pivot.x, noteArea.anchoredPosition.y);
    }

    void Start()
    {
        Refresh();
    }

    public void Refresh()
    {
        foreach (GameObject go in notes) { go.SetActive(false); Destroy(go); }
        notes.Clear();
        if (tooltip != null) tooltip.gameObject.SetActive(false);
        if (GameManager.Instance == null || noteTemplate == null) return;

        List<AcceptedRequest> list = GameManager.Instance.acceptedRequests;
        for (int i = 0; i < list.Count; i++)
        {
            AcceptedRequest req = list[i];
            if (req.hidden) continue;
            GameObject note = Instantiate(noteTemplate, noteArea);
            note.name = "Note " + (i + 1);
            note.SetActive(true);

            // 포스트잇 앞면: 의뢰인 이름 + 남은 기간 (오늘까지 / N일 남음 / 내일부터 / 이행함)
            TMP_Text label = note.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = req.outsiderName + "\n<size=75%>" + req.RemainingLabel(Today) + "</size>";

            // 살짝 기울이기 (같은 의뢰는 늘 같은 각도)
            Transform face = note.transform.childCount > 0 ? note.transform.GetChild(0) : note.transform;
            float tilt = Mathf.Lerp(-maxTilt, maxTilt, (Mathf.Abs((req.extId + req.day).GetHashCode()) % 100) / 99f);
            face.localRotation = Quaternion.Euler(0, 0, tilt);

            RequestNoteHover hover = note.AddComponent<RequestNoteHover>();
            hover.owner = this;
            hover.description = Describe(req);
            notes.Add(note);
        }
    }

    static int Today { get { return GameManager.Instance != null ? GameManager.Instance.currentDay : 1; } }

    static string Describe(AcceptedRequest req)
    {
        string deadline = "\n<size=80%><color=#C9B88A>" + req.DeadlineText(Today) + "</color></size>";
        if (req.IsPhone)
        {
            // 근무 중 전화로 수락한 청탁 (심판부장·신·악마)
            return "<b>" + req.outsiderName + "</b>  <size=80%><color=#C9B88A>Day " + req.day + " 전화 청탁 수락"
                   + "</color></size>\n" + req.summary + deadline;
        }

        string type = "";
        foreach (OutsiderData o in OutsiderDatabase.All)
            if (o.extId == req.extId) { type = o.requestType; break; }

        string text = "<b>" + req.outsiderName + "</b>  <size=80%><color=#C9B88A>Day " + req.day + " 수락</color></size>\n" + req.summary;
        if (!string.IsNullOrEmpty(type)) text += "\n<size=80%><color=#C9B88A>" + type + "</color></size>";
        return text + deadline;
    }

    public void ShowTooltip(RectTransform note, string text)
    {
        if (tooltip == null) return;
        tooltipText.text = text;
        tooltip.gameObject.SetActive(true);

        // 포스트잇 오른쪽에 붙여서 표시
        Vector3[] corners = new Vector3[4];
        note.GetWorldCorners(corners);                 // 0 좌하, 1 좌상, 2 우상, 3 우하
        Vector3 rightMid = (corners[2] + corners[3]) * 0.5f;
        tooltip.position = rightMid;
        tooltip.anchoredPosition += tooltipOffset;
        LayoutRebuilder.ForceRebuildLayoutImmediate(tooltip);
        KeepOnScreen();
    }

    // 설명창이 화면 밖으로 나가지 않게 밀어 넣기
    void KeepOnScreen()
    {
        RectTransform parent = tooltip.parent as RectTransform;
        if (parent == null) return;
        Vector3[] c = new Vector3[4];
        tooltip.GetWorldCorners(c);
        Vector3[] p = new Vector3[4];
        parent.GetWorldCorners(p);
        Vector3 shift = Vector3.zero;
        if (c[1].y > p[1].y) shift.y = p[1].y - c[1].y;      // 위
        if (c[0].y < p[0].y) shift.y = p[0].y - c[0].y;      // 아래
        if (c[2].x > p[2].x) shift.x = p[2].x - c[2].x;      // 오른쪽
        tooltip.position += shift;
    }

    public void HideTooltip()
    {
        if (tooltip != null) tooltip.gameObject.SetActive(false);
    }
}

public class RequestNoteHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public RequestNotes owner;
    public string description;

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (owner != null) owner.ShowTooltip((RectTransform)transform, description);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (owner != null) owner.HideTooltip();
    }

    void OnDisable()
    {
        if (owner != null) owner.HideTooltip();
    }
}
