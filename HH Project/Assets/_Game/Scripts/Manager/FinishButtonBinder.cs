using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class FinishButtonBinder : MonoBehaviour
{
    public Button finishButton;

    void Start()
    {
        finishButton.onClick.RemoveAllListeners();
        finishButton.onClick.AddListener(() => GameManager.Instance.OnFinishButton());
    }
}
