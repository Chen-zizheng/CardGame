using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.SceneManagement;
using System.Collections.Generic;
using CardCombat;

public class ShopController : MonoBehaviour
{
    [Header("UI 引用")]
    public TextMeshProUGUI goldText;         // 显示当前金币
    public Transform cardGridParent;         // 货架（挂载了LayoutGroup的容器）
    public GameObject cardViewPrefab;        // 卡牌预制体

    [Header("商店服务")]
    public Button healButton;                // 花钱回血的按钮
    public TextMeshProUGUI healButtonText;   // 回血按钮上的文字
    public int healPrice = 50;               // 回血价格
    public int healAmount = 20;              // 回血量

    public Button leaveButton;               // 离开商店按钮

    [Header("遗物货架")]
    public int relicSlots = 2;               // 一次摆几件
    public int relicPriceMin = 130;
    public int relicPriceMax = 181;

    void Start()
    {
        var canvas=goldText.canvas.transform;
        var legacy=canvas.Find("Wintext");
        if(legacy)legacy.gameObject.SetActive(false);
        foreach(var old in new Component[]{goldText,cardGridParent,healButton,leaveButton})
            if(old)old.gameObject.SetActive(false);
        NightCounter.Show(canvas,this);
    }
}
