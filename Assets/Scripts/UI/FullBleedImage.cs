using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 把一张图按 cover 方式铺满父容器：等比放大到刚好盖住，多出来的部分溢出父级裁掉。
/// 用于主菜单主视觉 —— CanvasScaler 会让根节点尺寸随分辨率变化，只靠 stretch 会把画面拉变形。
/// 只处理 Image；sprite 为空时退化成普通满屏拉伸。
/// </summary>
[RequireComponent(typeof(Image))]
public class FullBleedImage : MonoBehaviour
{
    private RectTransform _rt;
    private RectTransform _parent;
    private Vector2 _lastParentSize;

    private void Awake() { Cache(); Apply(true); }
    private void OnEnable() { Cache(); Apply(true); }
    private void LateUpdate() { Apply(false); }

    private void Cache()
    {
        if (_rt == null) _rt = transform as RectTransform;
        if (_parent == null && transform.parent != null) _parent = transform.parent as RectTransform;
    }

    private void Apply(bool force)
    {
        Cache();
        if (_rt == null || _parent == null) return;
        Vector2 ps = _parent.rect.size;
        if (ps.x < 1f || ps.y < 1f) return;
        if (!force && Vector2.Distance(ps, _lastParentSize) < 0.5f) return;
        _lastParentSize = ps;

        Image img = GetComponent<Image>();
        Sprite sp = img != null ? img.sprite : null;
        if (sp == null || sp.rect.height < 1f) { _rt.sizeDelta = ps; return; }

        float ar = sp.rect.width / sp.rect.height;
        float w = ps.y * ar;
        if (w < ps.x) w = ps.x;
        float h = w / ar;
        if (h < ps.y) { h = ps.y; w = h * ar; }

        _rt.anchorMin = new Vector2(0.5f, 0.5f);
        _rt.anchorMax = new Vector2(0.5f, 0.5f);
        _rt.pivot = new Vector2(0.5f, 0.5f);
        _rt.anchoredPosition = Vector2.zero;
        _rt.sizeDelta = new Vector2(w, h);
    }
}
