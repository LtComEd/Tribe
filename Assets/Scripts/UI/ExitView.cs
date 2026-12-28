using UnityEngine;

/// <summary>
/// The "Exit" button in the top bar and its question: save and quit, quit
/// without saving, or go on playing. The game is paused while it asks.
/// Saving goes to the quick save, the one F9 loads. If saving fails, the game
/// stays open and says so.
///
/// Creates itself when the game starts, so scenes need no change.
/// </summary>
public class ExitView : MonoBehaviour
{
    bool     _open, _wasPaused;
    string   _problem;
    GUIStyle _shade, _window;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var go = new GameObject("Exit");
        DontDestroyOnLoad(go);
        go.AddComponent<ExitView>();
    }

    void OnGUI()
    {
        Hud.Begin();
        GUI.depth = -3;   // over everything
        if (!_open)
        {
            if (GUI.Button(Hud.BarRect(Hud.Bar.Exit), "Exit", Hud.Button)) Open();
            return;
        }
        if (_shade == null)
        {
            _shade  = Hud.Background(new Color(0f, 0f, 0f, 0.55f));
            _window = Hud.Background(new Color(0.07f, 0.07f, 0.10f, 1f));
        }
        var all = new Rect(0f, 0f, Screen.width, Screen.height);
        Hud.Cover("exit", all);
        GUI.Box(all, GUIContent.none, _shade);

        const string Question = "Save the game before you quit? It replaces your quick save, the one F9 loads.";
        float w = Mathf.Min(Hud.S(300f), Screen.width - 20f), pad = Hud.S(12f), inner = w - 2f * pad;
        float button = Hud.S(24f);
        float h = pad + Hud.Row(Hud.Title) + 6f + Hud.Height(Question, inner, Hud.Label) + 6f
                + (_problem != null ? Hud.Height(_problem, inner, Hud.Label) + 6f : 0f) + 3f * (button + 6f) + pad;
        var r = new Rect(Mathf.Round((Screen.width - w) / 2f), Mathf.Round((Screen.height - h) / 2f), w, h);
        GUI.Box(r, GUIContent.none, _window);

        float x = r.x + pad, y = r.y + pad;
        Hud.Line(x, ref y, inner, "Quit the game?", Hud.Title);
        y += 6f;
        Hud.Line(x, ref y, inner, Question, Hud.Label);
        y += 6f;
        if (_problem != null)
        {
            var old = GUI.color;
            GUI.color = new Color(1f, 0.6f, 0.5f);
            Hud.Line(x, ref y, inner, _problem, Hud.Label);
            GUI.color = old;
            y += 6f;
        }
        if (GUI.Button(new Rect(x, y, inner, button), "Save and quit", Hud.Button)) SaveAndQuit();
        y += button + 6f;
        if (GUI.Button(new Rect(x, y, inner, button), "Quit without saving", Hud.Button)) Quit();
        y += button + 6f;
        if (GUI.Button(new Rect(x, y, inner, button), "Keep playing", Hud.Button)) Close();
        Hud.KeepClicks(all);
    }

    void Open()
    {
        _open = true;
        _problem = null;
        var sim = SimulationManager.Instance;
        _wasPaused = sim != null && sim.isPaused;
        if (sim != null) sim.SetPaused(true);
    }

    void Close()
    {
        _open = false;
        var sim = SimulationManager.Instance;
        if (sim != null) sim.SetPaused(_wasPaused);
    }

    void SaveAndQuit()
    {
        var saves = SaveGameManager.Instance;
        if (saves != null && saves.QuickSave()) Quit();
        else _problem = "Saving failed, so the game is still open. The event log says why.";
    }

    static void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;   // in the editor: stop playing
#else
        Application.Quit();
#endif
    }
}
