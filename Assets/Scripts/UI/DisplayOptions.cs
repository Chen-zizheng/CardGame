using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public sealed class DisplayOptions : MonoBehaviour
{
    const string Key = "Shift.Display.";
    static readonly Vector2 C = Vector2.one * .5f;
    static readonly Color Gold = new Color32(239,195,123,255);
    static readonly int[] Wide = {3840,3200,2560,2304,2048,1920,1600,1536,1360,1280,1152,960};
    static readonly int[] Tall = {3840,3200,2880,2560,2304,2048,1920,1680,1600,1440,1280,1152,960};
    readonly List<Vector2Int> sizes = new List<Vector2Int>();
    readonly List<Button> presets = new List<Button>();
    GameObject home, picker, preview;
    TextMeshProUGUI status, recommendation, actual, countdown, selection;
    Button match, apply, mode, wide, tall, keep;
    Vector2Int desktop, selected, original, shown;
    FullScreenMode oldMode;
    bool fullscreen, testing, shownFull;
    float deadline;
    int readyFrame, secondsLeft;
    Vector2Int previewSize;
    bool previewFull;

    static Vector2Int Desktop
    {
        get
        {
            var display = Screen.mainWindowDisplayInfo;
            if (display.width > 0 && display.height > 0)
                return new Vector2Int(display.width, display.height);
            var r = Screen.currentResolution;
            return new Vector2Int(r.width, r.height);
        }
    }
    static Vector2Int Current => new Vector2Int(Screen.width,Screen.height);
    static string Size(Vector2Int s) => s.x + " × " + s.y;
    static string Description(Vector2Int s, bool full) => Size(s) + (full ? "    全屏" : "    窗口");
    static bool Fits(Vector2Int s, Vector2Int limit) =>
        s.x >= 960 && s.y >= 540 && s.x <= limit.x && s.y <= limit.y;
    static bool TallRatio(Vector2Int s) => s.x * 10 < s.y * 17;
    static void Set(Vector2Int size, bool full)
    {
        Screen.SetResolution(size.x, size.y, full ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Restore()
    {
        if (Application.isBatchMode || Application.isEditor || !PlayerPrefs.HasKey(Key+"Width")) return;
        var s = new Vector2Int(PlayerPrefs.GetInt(Key+"Width"), PlayerPrefs.GetInt(Key+"Height"));
        if (Fits(s, Desktop)) Set(s, PlayerPrefs.GetInt(Key+"Full") == 1);
    }

    GameObject Page(string id)
    {
        var page = new GameObject(id,typeof(RectTransform));
        page.transform.SetParent(transform,false);
        UiSpecApply.Stretch(page);
        return page;
    }
    static Button Make(GameObject page, string id, string text, float x, float y, float width,
                       UnityEngine.Events.UnityAction action, bool primary=false)
    {
        var b = UiSkin.CreateButton(page.transform,id,text,C,C,new Vector2(x,y),new Vector2(width,54),21);
        if (primary) UiSkin.StyleButton(b,22,Gold,Gold,UiSkin.Dark);
        b.onClick.AddListener(action);
        return b;
    }
    static TextMeshProUGUI Line(GameObject page,string id,string text,float y,float size,Color color) =>
        UiSkin.CreateText(page.transform,id,text,C,C,new Vector2(0,y),new Vector2(694,62),size,color);
    static TextMeshProUGUI Label(Button b) => b.GetComponentInChildren<TextMeshProUGUI>(true);
    static void Highlight(Button b, bool active)
    {
        if (active) UiSkin.StyleButton(b,21,Gold,Gold,UiSkin.Dark);
        else UiSkin.StyleButton(b,21);
    }

    public void Build(GameObject controls)
    {
        home = controls;
        status = Line(home,"Resolution","",-68,22,UiSkin.Mint);
        match = Make(home,"MatchDesktop","",0,-133,560,MatchDesktop,true);
        recommendation = Label(match);
        Make(home,"ResolutionPicker","调整分辨率",145,-222,270,OpenPicker);

        picker = Page("DisplayPresets");
        Line(picker,"Title","调整分辨率",248,36,UiSkin.Ink);
        tall = Make(picker,"RatioTall","16 : 10",-211,167,198,()=>ShowSizes(true));
        wide = Make(picker,"RatioWide","16 : 9",0,167,198,()=>ShowSizes(false));
        mode = Make(picker,"WindowMode","",211,167,198,()=>{fullscreen=!fullscreen; RefreshSelection();});
        selection = Line(picker,"Selection","",-183,20,UiSkin.Mint);
        Make(picker,"CancelDisplay","返回",-145,-250,270,ShowHome);
        apply = Make(picker,"ApplyDisplay","试用分辨率",145,-250,270,()=>Trial(selected,fullscreen),true);

        preview = Page("DisplayPreview");
        Line(preview,"Title","保留这个画面吗？",159,36,UiSkin.Ink);
        actual = Line(preview,"Actual","",51,36,Gold);
        countdown = Line(preview,"Countdown","",-36,22,UiSkin.Mint);
        Make(preview,"UndoDisplay","还原",-145,-155,270,()=>Revert());
        keep = Make(preview,"KeepDisplay","保留更改",145,-155,270,Keep,true);
        ShowHome();
    }

    void OnEnable() { if (home) ShowHome(); }
    void ShowHome()
    {
        picker.SetActive(false);
        preview.SetActive(false);
        home.SetActive(true);
        desktop = Desktop;
        shown = Current;
        shownFull = Screen.fullScreen;
        status.text = "当前分辨率    " + Description(shown,shownFull);
        bool matched = shownFull && shown == desktop;
        recommendation.text = (matched ? "已匹配屏幕    " : "一键匹配屏幕    ") + Size(desktop);
        match.interactable = !matched;
        Highlight(match,!matched);
    }

    void MatchDesktop() => Trial(Desktop,true);
    void OpenPicker()
    {
        desktop = Desktop;
        selected = Current;
        fullscreen = Screen.fullScreen;
        home.SetActive(false);
        picker.SetActive(true);
        ShowSizes(TallRatio(desktop));
    }
    void ShowSizes(bool isTall)
    {
        Highlight(tall,isTall);
        Highlight(wide,!isTall);
        sizes.Clear();
        void Add(Vector2Int s) { if (Fits(s,desktop) && !sizes.Contains(s)) sizes.Add(s); }
        if (TallRatio(desktop)==isTall) Add(desktop);
        if (TallRatio(Current)==isTall) Add(Current);
        foreach (int width in isTall ? Tall : Wide)
            Add(new Vector2Int(width, width * (isTall ? 10 : 9) / 16));
        if (!isTall) Add(new Vector2Int(1366,768));
        sizes.Sort((a,b)=>a.x==b.x ? b.y.CompareTo(a.y) : b.x.CompareTo(a.x));
        if (!sizes.Contains(selected) && sizes.Count>0)
            selected = sizes.Contains(Current) ? Current : sizes[0];
        for (int i=presets.Count; i<sizes.Count; ++i)
        {
            int slot = i;
            presets.Add(Make(picker,"Preset"+i,"",211*(i%3-1),96-60*(i/3),198,
                ()=>{selected=sizes[slot]; RefreshSelection();}));
        }
        for (int i=0; i<presets.Count; ++i)
        {
            presets[i].gameObject.SetActive(i<sizes.Count);
            if (i<sizes.Count) Label(presets[i]).text = Size(sizes[i]);
        }
        RefreshSelection();
    }
    void RefreshSelection()
    {
        Label(mode).text = fullscreen ? "全屏  /  切换" : "窗口  /  切换";
        for (int i=0; i<sizes.Count; ++i) Highlight(presets[i],sizes[i]==selected);
        selection.text = sizes.Count>0 ? "已选    " + Description(selected,fullscreen) : "当前屏幕没有可用档位";
        apply.interactable = sizes.Count>0 && (selected!=Current || fullscreen!=Screen.fullScreen) && Fits(selected,Desktop);
    }

    void Trial(Vector2Int size, bool full)
    {
        if (testing) return;
        if (!Fits(size,Desktop)) { ShowHome(); return; }
        original = Current;
        oldMode = Screen.fullScreenMode;
        home.SetActive(false);
        picker.SetActive(false);
        preview.SetActive(true);
        testing = true;
        keep.interactable = false;
        readyFrame = Time.frameCount+2;
        deadline = Time.realtimeSinceStartup+12;
        secondsLeft = 0;
        previewSize = Vector2Int.zero;
        actual.text = "正在切换";
        countdown.text = "";
        Set(size,full);
    }
    void Keep()
    {
        if (!testing || Time.frameCount<readyFrame) return;
        testing = false;
        if (!Application.isBatchMode && !Application.isEditor)
        {
            PlayerPrefs.SetInt(Key+"Width",Screen.width);
            PlayerPrefs.SetInt(Key+"Height",Screen.height);
            PlayerPrefs.SetInt(Key+"Full",Screen.fullScreen ? 1 : 0);
            PlayerPrefs.Save();
        }
        ShowHome();
    }
    public bool Revert()
    {
        if (!testing && !picker.activeSelf) return false;
        if (testing) Rollback();
        ShowHome();
        return true;
    }
    void Rollback()
    {
        testing = false;
        Screen.SetResolution(original.x,original.y,oldMode);
    }
    void OnDisable() { if (testing) Rollback(); }
    void Update()
    {
        if (!testing)
        {
            if (home.activeSelf && (Current!=shown || Screen.fullScreen!=shownFull)) ShowHome();
            return;
        }
        float left = deadline-Time.realtimeSinceStartup;
        if (left<=0) { Revert(); return; }
        if (Time.frameCount<readyFrame) return;
        keep.interactable = true;
        if (previewSize!=Current || previewFull!=Screen.fullScreen)
        {
            previewSize = Current;
            previewFull = Screen.fullScreen;
            actual.text = Description(previewSize,previewFull);
        }
        if (secondsLeft==Mathf.CeilToInt(left)) return;
        secondsLeft = Mathf.CeilToInt(left);
        countdown.text = secondsLeft+" 秒后自动还原    /    按 Esc 立即还原";
    }
}
