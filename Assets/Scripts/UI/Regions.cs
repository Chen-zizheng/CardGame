using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using CardCombat;

// 进度、市场和存档沿用全局层号。地图只绘制当前区域的 [Start, End)。
public static class Regions
{
    static readonly string[] Names = { "沉锈泵站", "荧孢温室", "停摆钟楼" };
    static readonly string[] Signs = { "幼体供氧室   ·   人工日照", "交班控制室   ·   夜空投影" };
    static readonly Color32[] Tints = { new Color32(118,239,213,255), new Color32(255,169,189,255), new Color32(255,212,130,255) };
    static readonly Sprite[] halls = new Sprite[3];
    public static int Index(int floor) => floor <= 8 ? 0 : floor <= 17 ? 1 : 2;
    public static int Start(int i) => i == 0 ? 0 : i == 1 ? 8 : 17;
    public static int End(int i) => i == 0 ? 8 : i == 1 ? 17 : 26;
    public static int Current => Index(MapManager.Instance.VisitedDepth + 1);
    public static string Name(int i) => Names[i];
    public static string Path(int floor) => "Art/RegionHalls/" + Index(floor);

    public static Sprite Load(string path)
    {
        if (!path.StartsWith("Art/RegionHalls/")) return null;
        return Hall(path[path.Length-1] - '0');
    }

    public static Sprite Hall(int i)
    {
        if (halls[i]) return halls[i];
        // Each chapter uses a full-width painting, including the combat and map backdrops.
        string path=i==0?"Art/battle_bg":i==1?"Art/shift_isolation":"Art/shift_watch";
        var sprite=UiSkin.SimpleSprite(path);
        if(!sprite)return null;
        halls[i]=Sprite.Create(sprite.texture,sprite.rect,Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
        halls[i].name=Names[i];
        return halls[i];
    }

    static readonly string[] ids = { "angler","coil","tide","pitcher","orchid","bloom","owl","knight","seraph" };
    static readonly string[] sheets={"BeastsPump","BeastsGarden","BeastsTower"};
    // Separate transparent strips. The knight's blade reaches left of its third.
    static readonly int[] edges={0,722,1446,2172, 0,714,1448,2172, 0,695,1425,2172};
    public static Sprite Beast(string id)
    {
        int i=System.Array.IndexOf(ids,id);
        if(i<0) return null;
        var sheet=Resources.Load<Texture2D>("Art/"+sheets[i/3]);
        if(sheet)
        {
            int k=i/3*4+i%3;
            float unit=sheet.width/2172f;
            var cell=new Rect(edges[k]*unit,0,(edges[k+1]-edges[k])*unit,sheet.height);
            return Sprite.Create(sheet,cell,Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
        }
        var tex=Resources.Load<Texture2D>("Art/RegionBeasts");
        if(!tex) return null;
        float scale=tex.width/1254f;
        int cx=i==7?612:i%3==0?215:i%3==1?626:1042;
        int cy=i<3?203:i<6?619:1030;
        int half=i==7?151:142;
        var rect=new Rect((cx-half)*scale,(1254-cy-half)*scale,2*half*scale,2*half*scale);
        return Sprite.Create(tex,rect,Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
    }

    public static void Mark(Transform canvas,int i)
    {
        var anchor=Vector2.up;
        var badge=UiSkin.CreatePanel(canvas,"RegionBadge",new Color(.025f,.058f,.077f,.92f));
        badge.raycastTarget=false;
        UiSkin.SetRect(badge.gameObject,anchor,anchor,new Vector2(40,-132),new Vector2(244,52));
        UiSkin.Frame(badge,new Color(.025f,.058f,.077f,.92f),Tints[i],1,8);
        var c=Vector2.one*.5f;
        UiSkin.CreateText(badge.transform,"RegionName",Names[i],c,c,new Vector2(34,0),new Vector2(160,48),25,Tints[i]).characterSpacing=6;
        for(int j=0;j<3;j++)
        {
            var pip=UiSkin.CreatePanel(badge.transform,"Stage"+j,j<=i?Tints[i]:new Color(.32f,.38f,.43f));
            UiSkin.SetRect(pip.gameObject,c,c,new Vector2(-95+18*j,0),Vector2.one*(i==j?12:8));
            pip.rectTransform.localRotation=Quaternion.Euler(0,0,45);
            pip.raycastTarget=false;
        }
    }

    public static IEnumerator Arrive(Transform canvas,int i)
    {
        var image=UiSkin.CreatePanel(canvas,"Crossing",Color.white);
        image.sprite=Hall(i);
        image.raycastTarget=true;
        var shade=UiSkin.CreatePanel(image.transform,"Dusk",new Color(.01f,.03f,.06f,.63f));
        shade.raycastTarget=false;
        LivingLayer.Add(image.transform,Path(Start(i)+1));
        var face=SalvageLayout.Surface(image.transform,"Destination");
        var group=image.gameObject.AddComponent<CanvasGroup>();
        var label=SalvageLayout.Label(face,"Title",Names[i],0,18,870,142,84,UiSkin.Ink);
        label.characterSpacing=18;
        SalvageLayout.Rail(face,0,-55,370,Tints[i]);
        SalvageLayout.Label(face,"Farewell",Signs[i-1],0,117,800,48,25,Tints[i]);
        yield return null;
        while(canvas.Find("RelicChoice")) yield return null;
        image.transform.SetAsLastSibling();
        BattleAudio.Ensure().Signal(WatchCue.Toll,.58f);
        float elapsed=0;
        while(elapsed<1.85f)
        {
            elapsed+=Time.unscaledDeltaTime;
            group.alpha=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.25f,1.85f,elapsed));
            label.characterSpacing=Mathf.Lerp(9,24,Mathf.SmoothStep(0,1,elapsed/1.85f));
            if(elapsed>.28f && Input.GetMouseButtonDown(0)) elapsed=Mathf.Max(elapsed,1.5f);
            yield return null;
        }
        Object.Destroy(image.gameObject);
    }
}
