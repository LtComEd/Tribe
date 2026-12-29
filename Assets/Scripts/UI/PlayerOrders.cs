using UnityEngine;

/// <summary>
/// Player orders by mouse, posted to the tribe's TaskBoard:
///
///   right-click a tile        an order for what is there — build the site,
///                             gather the resource, or go there. The order is
///                             given when the button is let go, and only if
///                             the mouse hardly moved: dragging with the right
///                             button pans the map (WorldRenderer)
///   … with a character shown  the order is for that character only;
///                             otherwise the most suitable free adult does it
///   Backspace                 cancel the last order given
///   (not while a zone or road tool is in hand: ZoneTool)
///
/// The order competes with the creatures' needs by priority (individuals.json
/// tasks.priorities.order): eating, sleeping and fetching a child come first,
/// housekeeping and the job after.
/// </summary>
public class PlayerOrders : MonoBehaviour
{
    public Camera     mainCamera;
    public OnScreenUI ui;

    private GameTask _last;
    private bool     _rightDown, _rightDragged;
    private Vector2  _rightPressAt;

    void Start()
    {
        if (mainCamera == null) mainCamera = Camera.main;
        if (ui == null) ui = FindFirstObjectByType<OnScreenUI>();
    }

    void Update()
    {
        if (mainCamera == null) return;

        Vector2 screen;
        bool rightPressed, rightReleased, cancel;
#if ENABLE_LEGACY_INPUT_MANAGER
        screen        = Input.mousePosition;
        rightPressed  = Input.GetMouseButtonDown(1);
        rightReleased = Input.GetMouseButtonUp(1);
        cancel        = Input.GetKeyDown(KeyCode.Backspace);
#else
        var mouse = UnityEngine.InputSystem.Mouse.current;
        var kb    = UnityEngine.InputSystem.Keyboard.current;
        if (mouse == null) return;
        screen        = mouse.position.ReadValue();
        rightPressed  = mouse.rightButton.wasPressedThisFrame;
        rightReleased = mouse.rightButton.wasReleasedThisFrame;
        cancel        = kb != null && kb.backspaceKey.wasPressedThisFrame;
#endif
        if (rightPressed) { _rightDown = true; _rightDragged = false; _rightPressAt = screen; }
        if (_rightDown && (screen - _rightPressAt).magnitude > WorldRenderer.DragThresholdPixels)
            _rightDragged = true;   // the map is being panned (WorldRenderer)

        // A click is a press and release without moving away in between.
        bool rightClick = rightReleased && _rightDown && !_rightDragged;
        if (rightReleased) _rightDown = false;
        var tasks = GameRoot.Context.Tasks;

        if (cancel && _last != null)
        {
            if (!_last.IsFinished)
            {
                tasks.Cancel(_last);
                EventLog.Log("Order cancelled: " + _last.label + ".");
            }
            _last = null;
        }

        if (!rightClick || ZoneTool.Busy || DevView.Busy || Hud.HasMouse) return;   // a right click with a zone tool in hand puts the tool down
        var tile = IsoView.TileUnderScreen(mainCamera, screen);
        if (GameRoot.Context.Grid.GetTile(tile) == null) return;

        int assignee = -1;
        if (ui != null && ui.SelectedCharacter != null && ui.SelectedCharacter.Character != null)
            assignee = ui.SelectedCharacter.Character.Id;

        var order = tasks.OrderAt(tile, assignee);
        if (order != null) _last = order;
    }
}
