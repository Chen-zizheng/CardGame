using UnityEngine;
using UnityEngine.EventSystems;

// 整座竖井保持同一比例，滚轮按层移动。挂在视口上，鼠标停在图标上也能拖动。
public sealed class MapDrag:MonoBehaviour,IBeginDragHandler,IDragHandler,IEndDragHandler,IScrollHandler
{
    RectTransform content,viewport,backdrop;
    Canvas canvas;
    float target,velocity,limit,spacing,scale,fling;
    Vector2 previousSize;
    bool dragging;
    float lastMove;
    public void Configure(RectTransform body,RectTransform window,Canvas owner,float floorGap)
    {
        content=body;viewport=window;canvas=owner;spacing=floorGap;
        backdrop=owner.transform.Find("SceneBackdrop") as RectTransform;
        dragging=false;velocity=fling=0;
        Resize();
        Place(-limit);target=-limit;
    }
    void Resize()
    {
        previousSize=viewport.rect.size;
        float old=scale;
        scale=Mathf.Clamp(Mathf.Min(previousSize.y/797f,previousSize.x/1360f),.88f,1.42f);
        content.localScale=Vector3.one*scale;
        limit=Mathf.Max(0,(content.sizeDelta.y*scale-previousSize.y)*.5f);
        if(old>0){
            target=Mathf.Clamp(target*scale/old,-limit,limit);
            Place(content.anchoredPosition.y*scale/old);
        }
    }
    void Place(float p)
    {
        p=Mathf.Clamp(p,-limit,limit);
        content.anchoredPosition=new Vector2(0,p);
        if(!backdrop)return;
        float range=LivingLayer.Enabled?backdrop.rect.height*.029f:0;
        backdrop.localScale=Vector3.one*(range>0?1.06f:1);
        backdrop.anchoredPosition=new Vector2(0,limit>0?p/limit*range:0);
    }
    public void FocusContentY(float y,float anchor,bool instant=true)
    {
        if(!content)return;
        dragging=false;velocity=fling=0;
        target=Mathf.Clamp((anchor-.5f)*previousSize.y-y*scale,-limit,limit);
        if(instant)Place(target);
    }
    void LateUpdate()
    {
        if(!content||!viewport)return;
        if(viewport.rect.size!=previousSize)Resize();
        if(dragging||PauseMenu.IsOpen)return;
        float p=content.anchoredPosition.y;
        float next=Mathf.SmoothDamp(p,target,ref velocity,.155f,3600f,Time.unscaledDeltaTime);
        if(Mathf.Abs(next-target)<.2f){next=target;velocity=0;}
        if(next!=p||backdrop&&LivingLayer.Enabled!=(backdrop.localScale.x>1.01f))Place(next);
    }
    public void OnBeginDrag(PointerEventData e)
    {
        if(!content||PauseMenu.IsOpen)return;
        dragging=true;velocity=fling=0;target=content.anchoredPosition.y;
    }
    public void OnDrag(PointerEventData e)
    {
        if(!dragging||!content)return;
        float dy=e.delta.y/Mathf.Max(.01f,canvas.scaleFactor);
        lastMove=Time.unscaledTime;
        target=Mathf.Clamp(target+dy,-limit,limit);
        fling=Mathf.Lerp(fling,dy/Mathf.Max(.008f,Time.unscaledDeltaTime),.42f);
        Place(target);
    }
    public void OnEndDrag(PointerEventData e)
    {
        if(!dragging)return;
        dragging=false;
        if(Time.unscaledTime-lastMove>.085f)fling=0;
        target=Mathf.Clamp(target+Mathf.Clamp(fling*.095f,-spacing*scale,spacing*scale),-limit,limit);
        fling=0;
    }
    public void OnScroll(PointerEventData e)
    {
        if(!content||dragging||PauseMenu.IsOpen)return;
        target=Mathf.Clamp(target-Mathf.Clamp(e.scrollDelta.y,-3,3)*spacing*scale,-limit,limit);
    }
}
