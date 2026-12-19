using UnityEngine;
using UnityEngine.UI;

public class DeckViewController : MonoBehaviour
{
    // Keep the map scene's serialized bindings. Both scenes now open the same reader.
    public GameObject deckPanel;
    public Transform cardGridParent;
    public GameObject cardViewPrefab;
    public Button viewDeckButton;
    public Button closeDeckButton;

    void Start()
    {
        if(deckPanel) deckPanel.SetActive(false);
        var canvas=GetComponentInParent<Canvas>() ?? FindObjectOfType<Canvas>();
        if(!viewDeckButton || !canvas)return;
        viewDeckButton.transform.SetParent(canvas.transform,false);
        viewDeckButton.transform.SetAsLastSibling();
        UiSkin.SetRect(viewDeckButton.gameObject,Vector2.one,Vector2.one,new Vector2(-56,-44),new Vector2(148,52));
        UiSkin.StyleButton(viewDeckButton,22);
        viewDeckButton.onClick.AddListener(()=>DeckLedger.Open(canvas.transform,false));
    }
}
