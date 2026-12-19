using UnityEngine;
using UnityEngine.UI;
using TMPro;

// The scene canvas uses MatchWidthOrHeight. Keep the work surface inside its safe area.
public sealed class SalvageLayout : MonoBehaviour
{
    static readonly Vector2 C = Vector2.one*.5f;
    public static readonly Color Gold = new Color32(255,215,145,255);
    public static readonly Color Green = new Color32(134,235,209,255);
    public static readonly Color Deep = new Color32(7,22,26,245);
    public static readonly Color Brass = new Color32(174,138,84,255);
    public static readonly Color Grey = new Color32(180,202,198,255);

    public static RectTransform Box(Transform parent,string name,float x,float y,float width,float height)
    {
        var go = new GameObject(name,typeof(RectTransform));
        go.transform.SetParent(parent,false);
        UiSkin.SetRect(go,C,C,new Vector2(x,y),new Vector2(width,height));
        return (RectTransform)go.transform;
    }

    public static RectTransform Surface(Transform parent,string name)
    {
        var rt = Box(parent,name,0,0,1640,1010);
        rt.gameObject.AddComponent<SalvageLayout>().Fit();
        return rt;
    }

    void OnRectTransformDimensionsChange() => Fit();
    void Fit()
    {
        if (!(transform.parent is RectTransform p)) return;
        float scale = Mathf.Min(1f,Mathf.Min(p.rect.width/1656f,p.rect.height/1024f));
        transform.localScale = Vector3.one*Mathf.Max(.01f,scale);
    }

    public static Image Plate(Transform parent,string name,float x,float y,float w,float h,Color fill)
    {
        var panel = UiSkin.CreatePanel(parent,name,fill);
        UiSkin.SetRect(panel.gameObject,C,C,new Vector2(x,y),new Vector2(w,h));
        return panel;
    }

    public static TextMeshProUGUI Label(Transform p,string name,string text,float x,float y,float w,float h,
        int size,Color color,TextAlignmentOptions align=TextAlignmentOptions.Center)
    {
        var label=UiSkin.CreateText(p,name,text,C,C,new Vector2(x,y),new Vector2(w,h),size,color,align);
        label.enableAutoSizing=true;
        label.fontSizeMax=size;
        label.fontSizeMin=Mathf.Max(10,size*.73f);
        return label;
    }

    public static Button Key(Transform p,string name,string text,float x,float y,float w,float h,int size)
    {
        var b=UiSkin.CreateButton(p,name,text,C,C,new Vector2(x,y),new Vector2(w,h),size);
        b.navigation = new Navigation{mode=Navigation.Mode.None};
        return b;
    }

    // Brass rails and studs repeat the engraving on the battle console.
    public static void Rail(Transform parent,float x,float y,float length,Color tint)
    {
        Plate(parent,"Rule",x,y,length,1.5f,tint);
        for(int i=-1;i<=1;i+=2)
        {
            var stud=Plate(parent,"Stud",x+i*length*.5f,y,7,7,tint);
            stud.rectTransform.localRotation=Quaternion.Euler(0,0,45);
        }
    }

    public static void Heading(Transform p,string title,string top,float y)
    {
        var text=Label(p,"ClearTitle",title,0,y,520,84,59,UiSkin.Ink);
        text.characterSpacing=12;
        text.fontStyle=FontStyles.Bold;
        var stamp=Label(p,"Sector",top,0,y+65,760,36,23,Gold);
        stamp.characterSpacing=4;
        for(int side=-1;side<=1;side+=2)
        {
            Rail(p,side*339,y,307,Brass);
            Rail(p,side*297,y-9,189,new Color32(186,142,78,135));
            var diamond=Plate(p,"Seal",side*160,y,16,16,Gold);
            diamond.rectTransform.localRotation=Quaternion.Euler(0,0,45);
            Plate(diamond.transform,"Inset",0,0,10,10,Deep);
        }
    }
}
