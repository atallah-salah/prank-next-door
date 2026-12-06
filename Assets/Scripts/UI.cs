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
    public static Image Panel(Transform parent, string name, Color c, Vector2 anchor, Vector2 pos, Vector2 size, int r = 22)
        => Img(parent, name, Art.Panel(r), c, anchor, anchor, anchor, pos, size, true);
    public static Text Txt(Transform parent, string s, int size, Color c, TextAnchor al, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 sz, FontStyle st = FontStyle.Normal)
    {
        var rt = Rect(parent, "txt", aMin, aMax, new Vector2(.5f, .5f), pos, sz); var t = rt.gameObject.AddComponent<Text>();
        t.font = Art.Font; t.text = s; t.fontSize = size; t.color = c; t.alignment = al; t.fontStyle = st; t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; return t;
    }
    public static Text Shadowed(Text t, float d = 2.5f) { var s = t.gameObject.AddComponent<Shadow>(); s.effectColor = new Color(0, 0, 0, .45f); s.effectDistance = new Vector2(d, -d); return t; }
    public static Button Btn(Transform parent, string label, Color c, Vector2 anchor, Vector2 pos, Vector2 size, UnityAction onClick, int fs = 30, Color? txt = null)
    {
        var img = Img(parent, "btn_" + label, Art.Panel(24), c, anchor, anchor, new Vector2(.5f, .5f), pos, size, true); img.raycastTarget = true;
        // bottom lip for a chunky cartoon button
        var lip = Img(img.transform, "lip", Art.Panel(24), Paint.Dk(c, .35f), new Vector2(0, 0), new Vector2(1, 0), new Vector2(.5f, 1), new Vector2(0, 8), new Vector2(0, 16), true); lip.transform.SetAsFirstSibling();
        lip.rectTransform.anchorMax = new Vector2(1, .5f); lip.rectTransform.anchorMin = new Vector2(0, 0); lip.rectTransform.offsetMin = new Vector2(0, -6); lip.rectTransform.offsetMax = new Vector2(0, 0);
        var b = img.gameObject.AddComponent<Button>(); b.targetGraphic = img; b.onClick.AddListener(() => { Sfx.Play("click"); onClick(); });
        var cb = b.colors; cb.pressedColor = new Color(.8f, .8f, .8f); cb.highlightedColor = new Color(1.05f, 1.05f, 1.05f); b.colors = cb;
        var t = Txt(img.transform, label, fs, txt ?? Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, FontStyle.Bold);
        if (txt == null) Shadowed(t, 2);
        return b;
    }
    public static Text Label(Button b) => b.GetComponentInChildren<Text>();
}
