using UnityEngine;

/// <summary>
/// Smoke over a chimney: a few soft grey puffs that rise, drift with the
/// wind, grow and fade, one after another. Sits on the building's view at the
/// chimney's top (BuildingArt.Picture.chimneyTop); WorldRenderer turns it on
/// while the fire burns (BuildingLook.Smokes). Drawn one sorting order above
/// the objects, so it stays over roofs and trees. View only; it runs on real
/// time, so it keeps drifting while the game is paused.
/// </summary>
public class ChimneySmoke : MonoBehaviour
{
    const int   Puffs     = 5;
    const float Period    = 3.2f;    // seconds a puff takes to rise and vanish
    const float Rise      = 0.75f;   // world units
    const float Drift     = 0.22f;   // sideways, with the wind

    static Sprite _puff;

    SpriteRenderer[] _puffs;
    float _phase;   // so neighbouring chimneys don't puff in step

    public static ChimneySmoke Add(Transform building, Vector2 at, int sortingOrder, float phase)
    {
        var go = new GameObject("Smoke");
        go.transform.SetParent(building, false);
        go.transform.localPosition = new Vector3(at.x, at.y, 0f);
        var smoke = go.AddComponent<ChimneySmoke>();
        smoke._phase = phase;
        smoke._puffs = new SpriteRenderer[Puffs];
        for (int i = 0; i < Puffs; i++)
        {
            var p = new GameObject("Puff " + i).AddComponent<SpriteRenderer>();
            p.transform.SetParent(go.transform, false);
            p.sprite       = PuffSprite();
            p.sortingOrder = sortingOrder + 1;
            smoke._puffs[i] = p;
        }
        smoke.Animate();
        return smoke;
    }

    void Update() { Animate(); }

    void Animate()
    {
        if (_puffs == null) return;
        float now = Time.realtimeSinceStartup + _phase;
        for (int i = 0; i < _puffs.Length; i++)
        {
            float t = Mathf.Repeat(now / Period + (float)i / _puffs.Length, 1f);   // 0 at the flue, 1 gone
            float wobble = Mathf.Sin((now + i * 1.7f) * 1.3f) * 0.03f;
            _puffs[i].transform.localPosition = new Vector3(Drift * t * t + wobble, Rise * t, 0f);
            float size = Mathf.Lerp(0.12f, 0.42f, t);
            _puffs[i].transform.localScale = new Vector3(size, size, 1f);
            float alpha = t < 0.12f ? t / 0.12f : 1f - (t - 0.12f) / 0.88f;   // quick to appear, slow to fade
            float grey  = Mathf.Lerp(0.55f, 0.85f, t);                         // darker near the flue
            _puffs[i].color = new Color(grey, grey, grey * 1.02f, 0.6f * alpha);
        }
    }

    // A soft round puff, 1 unit across at scale 1.
    static Sprite PuffSprite()
    {
        if (_puff != null) return _puff;
        const int n = 32;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float dx = (x + 0.5f - n / 2f) / (n / 2f), dy = (y + 0.5f - n / 2f) / (n / 2f);
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            float a = Mathf.Clamp01(1f - d);
            a = a * a * (3f - 2f * a);
            px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
        }
        tex.SetPixels32(px);
        tex.Apply();
        _puff = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n, 0, SpriteMeshType.FullRect);
        return _puff;
    }
}
