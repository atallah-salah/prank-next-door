using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

// Small uGUI factory helpers so every screen is built in code.
public static class UI
{
    public static RectTransform Rect(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        var g = new GameObject(name, typeof(RectTransform)); var rt = (RectTransform)g.transform; rt.SetParent(parent, false);
        rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot; rt.anchoredPosition = pos; rt.sizeDelta = size; return rt;
    }
    public static RectTransform Full(Transform parent, string name) { var r = Rect(parent, name, Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero); return r; }
    public static Image Img(Transform parent, string name, Sprite s, Color c, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size, bool sliced = false)
    {
        var rt = Rect(parent, name, aMin, aMax, pivot, pos, size); var i = rt.gameObject.AddComponent<Image>(); i.sprite = s; i.color = c;
        if (sliced) i.type = Image.Type.Sliced; i.raycastTarget = false; return i;
    }
    public static Image Panel(Transform parent, string name, Color c, Vector2 anchor, Vector2 pos, Vector2 size, int r = 18)
        => Img(parent, name, Art.Panel(r), c, anchor, anchor, anchor, pos, size, true);
    public static Text Txt(Transform parent, string s, int size, Color c, TextAnchor al, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 sz, FontStyle st = FontStyle.Normal)
    {
        var rt = Rect(parent, "txt", aMin, aMax, new Vector2(.5f, .5f), pos, sz); var t = rt.gameObject.AddComponent<Text>();
        t.font = Art.Font; t.text = s; t.fontSize = size; t.color = c; t.alignment = al; t.fontStyle = st; t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; return t;
    }
    public static Text Shadowed(Text t, float d = 2f) { return t; } // flat style: no drop shadows
    public static Button Btn(Transform parent, string label, Color c, Vector2 anchor, Vector2 pos, Vector2 size, UnityAction onClick, int fs = 30, Color? txt = null)
    {
        var img = Img(parent, "btn_" + label, Art.Panel(16), c, anchor, anchor, new Vector2(.5f, .5f), pos, size, true); img.raycastTarget = true;
        var b = img.gameObject.AddComponent<Button>(); b.targetGraphic = img; b.onClick.AddListener(() => { Sfx.Play("click"); onClick(); });
        var cb = b.colors; cb.pressedColor = new Color(.75f, .75f, .75f); cb.highlightedColor = new Color(.95f, .95f, .95f); b.colors = cb;
        Color tc = txt ?? ((c.r * .3f + c.g * .5f + c.b * .2f) > .6f ? new Color(.12f, .12f, .14f) : Color.white);
        Txt(img.transform, label, fs, tc, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, FontStyle.Bold);
        return b;
    }
    public static Text Label(Button b) => b.GetComponentInChildren<Text>();
}
