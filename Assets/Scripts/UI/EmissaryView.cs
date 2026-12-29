using UnityEngine;

/// <summary>
/// The foes' emissary before the elder: why it has come, and the choice to
/// fight or to submit. The game stands still meanwhile and stays so after the
/// answer: the story ends there for now. "Look round" makes the window a small
/// line, so that the player can see how things stand before answering.
///
/// Creates itself when the game starts, so scenes need no change. View only:
/// when it comes and what the answer does is EmissarySystem's.
/// </summary>
public class EmissaryView : MonoBehaviour
{
    bool     _small, _was;
    string   _problem;
    GUIStyle _window;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var go = new GameObject("Emissary");
        DontDestroyOnLoad(go);
        go.AddComponent<EmissaryView>();
    }

    void OnGUI()
    {
        var ctx = GameRoot.Context;
        bool here = ctx != null && ctx.Emissary.IsHere;
        if (here != _was) { _was = here; _small = false; _problem = null; }
        if (!here) return;
        Hud.Begin();
        GUI.depth = -2;   // over the panels, under the question on leaving
        if (_window == null) _window = Hud.Background(new Color(0.07f, 0.07f, 0.10f, 1f));
        if (_small) Banner(ctx.Emissary); else Window(ctx);
    }

    void Window(SimulationContext ctx)
    {
        var e = ctx.Emissary;
        bool answered = e.Answer != EmissaryAnswer.None;
        string title = answered ? (e.Answer == EmissaryAnswer.Fight ? "You chose to fight" : "You chose to submit") : "An emissary asks for the elder";
        string text = answered
            ? "The story ends here for now: what follows from your answer isn't built yet. You can look round the village, or load an older save."
            : "One of the " + e.Crowd + " comes forward alone. " + Reason(ctx) + "\n\nIt offers the village its life, if you submit. What do you answer?";

        float w = Mathf.Min(Hud.S(330f), Screen.width - 20f), pad = Hud.S(12f), inner = w - 2f * pad, button = Hud.S(24f);
        float h = pad + Hud.Height(title, inner, Hud.Title) + 6f + Hud.Height(text, inner, Hud.Label) + 8f
                + (_problem != null ? Hud.Height(_problem, inner, Hud.Label) + 6f : 0f) + (answered ? 2f : 3f) * (button + 6f) + pad;
        var r = new Rect(Mathf.Round((Screen.width - w) / 2f), Mathf.Round((Screen.height - h) / 2f), w, h);
        Hud.Cover("emissary", r);
        GUI.Box(r, GUIContent.none, _window);
        float x = r.x + pad, y = r.y + pad;
        Hud.Line(x, ref y, inner, title, Hud.Title);
        y += 6f;
        Hud.Line(x, ref y, inner, text, Hud.Label);
        y += 8f;
        if (_problem != null)
        {
            var old = GUI.color;
            GUI.color = new Color(1f, 0.6f, 0.5f);
            Hud.Line(x, ref y, inner, _problem, Hud.Label);
            GUI.color = old;
            y += 6f;
        }
        if (!answered)
        {
            if (GUI.Button(new Rect(x, y, inner, button), "We fight", Hud.Button)) e.Reply(EmissaryAnswer.Fight);
            y += button + 6f;
            if (GUI.Button(new Rect(x, y, inner, button), "We submit", Hud.Button)) e.Reply(EmissaryAnswer.Submit);
            y += button + 6f;
        }
        else
        {
            if (GUI.Button(new Rect(x, y, inner, button), "Load the quick save", Hud.Button))
            {
                var saves = SaveGameManager.Instance;
                _problem = saves != null && saves.QuickLoad() ? null : "There is no quick save that can be loaded.";
            }
            y += button + 6f;
        }
        if (GUI.Button(new Rect(x, y, inner, button), "Look round", Hud.Button)) _small = true;
        Hud.KeepClicks(r);
    }

    static string Reason(SimulationContext ctx)
    {
        var e = ctx.Emissary;
        if (e.Why == EmissaryWhy.HalfKilled)
            return "They have killed " + e.Killed + " of our people; " + ctx.Tribe.Population + (ctx.Tribe.Population == 1 ? " is left." : " are left.");
        if (e.VillagePower <= 0f) return "Nobody in the village is fit to fight them.";
        if (e.FoePower < e.VillagePower) return "It says that many more are waiting below.";   // only called by the developer menu
        return "They are " + (e.FoePower / e.VillagePower).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " times as strong as all of us who can fight.";
    }

    /// In the place of the alarm line.
    void Banner(EmissarySystem e)
    {
        string text = e.Answer == EmissaryAnswer.None ? "The emissary is waiting for your answer." : "The story ends here for now.";
        float pad = Hud.S(6f), b = Hud.S(18f), show = Hud.Width("Back", Hud.Button) + 10f, row = Hud.Row(Hud.Bright);
        float w = Mathf.Min(Hud.Width(text, Hud.Bright), Mathf.Max(Hud.S(60f), Hud.MiddleEnd - Hud.MiddleX - 3f * pad - show));
        row = Mathf.Max(row, Hud.Height(text, w, Hud.Bright));
        float h = Mathf.Max(b, row) + 2f * pad;
        var box = new Rect(Hud.MiddleX, Hud.LogTop - h - Hud.Gap, w + show + 3f * pad, h);
        Hud.Cover("emissary", box);
        GUI.Box(box, GUIContent.none, Hud.Panel);
        GUI.Label(new Rect(box.x + pad, box.y + Mathf.Round((h - row) / 2f), w, row), text, Hud.Bright);
        if (GUI.Button(new Rect(box.xMax - pad - show, box.y + Mathf.Round((h - b) / 2f), show, b), "Back", Hud.Button)) _small = false;
        Hud.KeepClicks(box);
    }
}
