using UnityEngine;
using UnityEngine.SceneManagement;

public class CharacterSelectController : MonoBehaviour
{
    [Header("把刚才做好的角色数据拖到这里")]
    // 注意：这两个字段名被场景引用着，改名会断连线，所以即使叫 warrior/ranger 也不要动。
    public CharacterData warriorData; // 清道夫数据
    public CharacterData rangerData;  // 解剖师数据

    [Header("选完角色后去哪个场景？")]
    public string nextSceneName = "MapScene"; // 默认去大地图

    private bool skipLesson;

    private void Start()
    {
        // 版式写在 UiLayout.cs 里（坐标从代码来，场景里那块灰板只当按钮用）
        // v2（千问4 样张落地）：回滚 = 把下一行换回 CharacterSelectLayout.Apply(warriorData, rangerData);
        CharacterSelectLayoutV2.Apply(warriorData, rangerData);
        Canvas canvas = Object.FindObjectOfType<Canvas>();
        if (canvas == null) return;
        // Choosing a mode is local until the player confirms a new run.
        var corner = new Vector2(0f, 1f);
        var size = new Vector2(204f, 60f);
        var teach = UiSkin.CreateButton(canvas.transform, "PlayLesson", "新手教程", corner, corner,
            new Vector2(120f, -778f), size, 22f);
        var skip = UiSkin.CreateButton(canvas.transform, "SkipLesson", "跳过教程", corner, corner,
            new Vector2(337f, -778f), size, 22f);
        void Choose(bool direct)
        {
            skipLesson = direct;
            Color gold = new Color32(239, 195, 123, 255);
            Color dark = new Color32(10, 31, 35, 255);
            UiSkin.StyleButton(teach, 22, direct ? dark : gold, direct ? UiSkin.Mint : gold,
                direct ? UiSkin.Ink : dark);
            UiSkin.StyleButton(skip, 22, direct ? gold : dark, direct ? gold : UiSkin.Mint,
                direct ? dark : UiSkin.Ink);
        }
        teach.onClick.AddListener(() => Choose(false));
        skip.onClick.AddListener(() => Choose(true));
        Choose(Tutorial.StorySeen);

        Vector2 left = new Vector2(0f, 0f);
        var back = UiSkin.CreateButton(canvas.transform, "BackToMenu", "返回主菜单", left, left,
            new Vector2(118f, 88f), new Vector2(220f, 52f), 21f);
        back.onClick.AddListener(() => SceneManager.LoadScene("MainMenu"));
    }

    /// <summary>
    /// 给“清道夫”按钮绑定的方法（方法名被场景的 onClick 引用，不要改）
    /// </summary>
    public void OnSelectWarrior()
    {
        Debug.Log("选择了：" + (warriorData != null ? warriorData.characterName : "清道夫"));
        StartGameWithCharacter(warriorData);
    }

    /// <summary>
    /// 给“解剖师”按钮绑定的方法（方法名被场景的 onClick 引用，不要改）
    /// </summary>
    public void OnSelectRanger()
    {
        Debug.Log("选择了：" + (rangerData != null ? rangerData.characterName : "解剖师"));
        StartGameWithCharacter(rangerData);
    }

    /// <summary>
    /// 核心通用逻辑：把数据塞给全局管家，然后切场景
    /// </summary>
    private void StartGameWithCharacter(CharacterData selectedData)
    {
        if (SaveSystem.Exists())
        {
            RunPrompt.Show("开始新的夜班？", "抵达地图后，新进度将替换当前存档。", "确认出发",
                () => Depart(selectedData));
            return;
        }
        Depart(selectedData);
    }

    private void Depart(CharacterData selectedData)
    {
        if (GameManager.Instance != null)
        {
            // 1. 让 GameManager 吞下这个角色的所有专属数据！
            GameManager.Instance.StartNewRun(selectedData);

            if (!skipLesson)
            {
                Canvas canvas = GetComponentInParent<Canvas>();
                if (canvas == null) canvas = Object.FindObjectOfType<Canvas>();

                ProloguePanel.Show(canvas != null ? canvas.transform : null, () =>
                {
                    Tutorial.BeginBattle();
                    SceneManager.LoadScene("BattleScene");
                });
                return;
            }

            Tutorial.Skip();
            SceneManager.LoadScene(nextSceneName);
        }
        else
        {
            Debug.LogError("【致命错误】找不到 GameManager！请务必从 MainMenu 场景启动游戏！");
        }
    }
}

internal static class RunPrompt
{
    public static void Show(string title, string body, string action, System.Action confirm)
    {
        var canvas = Object.FindObjectOfType<Canvas>();
        if (canvas == null || canvas.transform.Find("RunPrompt") != null) return;
        var shade = UiSkin.CreatePanel(canvas.transform, "RunPrompt", new Color(.002f,.015f,.02f,.78f));
        shade.raycastTarget = true;
        Vector2 c = new Vector2(.5f,.5f);
        var panel = UiSkin.CreatePanel(shade.transform, "Paper", Color.white);
        UiSkin.SetRect(panel.gameObject, c, c, Vector2.zero, new Vector2(780f,310f));
        UiSkin.Frame(panel, new Color(.025f,.075f,.08f,.99f), UiSkin.Mint, 1, 16);
        UiSkin.CreateText(panel.transform,"Title",title,c,c,new Vector2(0,86),new Vector2(720,55),35,UiSkin.Mint);
        UiSkin.CreateText(panel.transform,"Body",body,c,c,new Vector2(0,15),new Vector2(720,65),22,UiSkin.Ink);
        var ok = UiSkin.CreateButton(panel.transform,"Confirm",action,c,c,new Vector2(confirm == null ? 0 : 140,-83),new Vector2(244,62),23);
        ok.onClick.AddListener(() => { Object.Destroy(shade.gameObject); confirm?.Invoke(); });
        if (confirm == null) return;
        var back = UiSkin.CreateButton(panel.transform,"Cancel","取消",c,c,new Vector2(-140,-83),new Vector2(244,62),23);
        back.onClick.AddListener(() => Object.Destroy(shade.gameObject));
    }
}
