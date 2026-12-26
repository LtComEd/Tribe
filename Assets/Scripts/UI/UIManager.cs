using UnityEngine;

// ── UIManager ─────────────────────────────────────────────────────────────────

public class UIManager : MonoBehaviour
{
    public static UIManager Instance { get; private set; }

    private OnScreenUI _onScreenUI;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    void Start()
    {
        _onScreenUI = GetComponent<OnScreenUI>();
        if (_onScreenUI == null) _onScreenUI = FindFirstObjectByType<OnScreenUI>();
        if (_onScreenUI == null) _onScreenUI = gameObject.AddComponent<OnScreenUI>();
    }

    public void ShowCharacterSheet(CharacterController2D ctrl)
    {
        if (_onScreenUI != null) _onScreenUI.SelectCharacter(ctrl);
    }

    public void HideCharacterSheet()
    {
        if (_onScreenUI != null) _onScreenUI.SelectCharacter(null);
    }
}
