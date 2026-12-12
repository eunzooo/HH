using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 전화기 연락처 (거는 전화, 2026-12-13)
// - 걸려 온 전화가 없을 때 전화기를 누르면 전화기 옆에 연락처 창이 열린다. 지금은 [보안팀]만 (❓ 임시 설계).
// - 연락처는 Resources/HH_phone_contact_data.csv. unlock 칸으로 나중에 저승사자 등을 청탁 수락 뒤에 보이게 할 수 있다.
// - 보안팀: 난동 망자가 있으면 보안팀 통화 → 난동 망자가 끌려 나가고 다음 망자로. 없으면 "별일 없으면 끊겠습니다" (불이익 없음, 임시)
// - 씬을 고치지 않도록 창과 버튼은 실행할 때 만든다 (버튼은 전화 건너뛰기 버튼 모양을 복제).
public class PhoneDialer : MonoBehaviour
{
    public PhoneTutorial visuals;           // 전화기·버튼 견본
    public PhoneCall phoneCall;
    public NPCUI npcUI;

    public string closeLabel = "닫기";
    public Vector2 buttonSize = new Vector2(170f, 56f);
    public float spacing = 8f;
    public float padding = 12f;
    public Color panelColor = new Color(0.15f, 0.13f, 0.12f, 0.95f);

    RectTransform panel;
    readonly List<GameObject> buttons = new List<GameObject>();

    public bool IsOpen { get { return panel != null && panel.gameObject.activeSelf; } }

    void Start()
    {
        if (visuals == null) visuals = GetComponent<PhoneTutorial>();
        if (phoneCall == null) phoneCall = GetComponent<PhoneCall>();
        if (npcUI == null) npcUI = FindObjectOfType<NPCUI>();
        if (visuals == null || visuals.phone == null) return;

        Button b = visuals.phone.GetComponent<Button>();
        if (b == null) b = visuals.phone.gameObject.AddComponent<Button>();
        b.onClick.AddListener(Toggle);
    }

    public void Toggle()
    {
        if (IsOpen) { Close(); return; }
        Open();
    }

    public void Open()
    {
        // 걸려 온 전화·튜토리얼 중에는 열지 않는다
        if (PhoneCall.IsRunning || PhoneTutorial.IsRunning || DialogueUI.MirrorPlaying) return;   // 업경 장면 중에도 안 열림
        BuildPanel();
        panel.gameObject.SetActive(true);
        panel.SetAsLastSibling();
    }

    public void Close()
    {
        if (panel != null) panel.gameObject.SetActive(false);
    }

    void BuildPanel()
    {
        if (panel == null)
        {
            var go = new GameObject("Phone Contacts", typeof(RectTransform), typeof(Image));
            Transform root = visuals.rootCanvas != null ? visuals.rootCanvas.transform : visuals.phone.parent;
            go.transform.SetParent(root, false);
            panel = go.GetComponent<RectTransform>();
            go.GetComponent<Image>().color = panelColor;
        }
        foreach (GameObject g in buttons) if (g != null) { g.SetActive(false); Destroy(g); }
        buttons.Clear();

        var items = new List<KeyValuePair<string, System.Action>>();
        foreach (PhoneContact c in PhoneContactDatabase.All)
        {
            if (!c.IsAvailable()) continue;
            PhoneContact contact = c;
            items.Add(new KeyValuePair<string, System.Action>(c.name, () => Call(contact)));
        }
        items.Add(new KeyValuePair<string, System.Action>(closeLabel, Close));

        float h = padding * 2 + items.Count * buttonSize.y + (items.Count - 1) * spacing;
        float w = padding * 2 + buttonSize.x;
        panel.sizeDelta = new Vector2(w, h);
        panel.pivot = new Vector2(1f, 0.5f);
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);

        // 전화기 왼쪽에 붙인다
        Vector3[] c4 = new Vector3[4];
        visuals.phone.GetWorldCorners(c4);
        Vector3 leftMid = (c4[0] + c4[1]) * 0.5f;
        panel.position = leftMid;
        panel.anchoredPosition += new Vector2(-12f, 0f);

        for (int i = 0; i < items.Count; i++)
        {
            GameObject btn = MakeButton(items[i].Key, items[i].Value);
            RectTransform rt = btn.transform as RectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = buttonSize;
            rt.anchoredPosition = new Vector2(0f, -padding - i * (buttonSize.y + spacing));
            buttons.Add(btn);
        }
    }

    GameObject MakeButton(string label, System.Action onClick)
    {
        GameObject go;
        if (visuals.skipButton != null)
        {
            go = Instantiate(visuals.skipButton.gameObject, panel);
            go.SetActive(true);
            Canvas extra = go.GetComponent<Canvas>();
            if (extra != null) Destroy(extra);
        }
        else
        {
            go = new GameObject("Button", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(panel, false);
        }
        go.name = "Contact " + label;
        Button b = go.GetComponent<Button>();
        b.onClick.RemoveAllListeners();
        b.onClick.AddListener(() => onClick());
        TMP_Text t = go.GetComponentInChildren<TMP_Text>(true);
        if (t != null) t.text = label;
        return go;
    }

    void Call(PhoneContact contact)
    {
        Close();
        if (PhoneCall.IsRunning) return;   // 이미 통화 중이면 무시 (겹쳐 걸지 않음)
        Debug.Log("전화 걸기: " + contact.name);
        if (contact.id == "security" && npcUI != null && npcUI.RioterActive)
        {
            npcUI.CallSecurity(contact.name);
            return;
        }
        // 청탁으로 생긴 연락처 (unlock = accepted:외부인): 지금 앞의 망자가 청탁 대상이면 데려간다
        if (npcUI != null && npcUI.TryCallForTarget(contact)) return;
        if (phoneCall != null) phoneCall.PlayInfo(contact.name, contact.idleLines, null);
    }
}
