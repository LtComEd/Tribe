using UnityEngine;

/// <summary>
/// Inspector/HUD window onto a character's Core Brain. The decision logic
/// itself is in Brain (Core) and runs whether or not this component exists.
/// </summary>
[RequireComponent(typeof(CharacterController2D))]
public class BrainController : MonoBehaviour
{
    private Character _character;

    public void Bind(Character character) { _character = character; }

    public Brain Brain { get { return _character != null ? _character.Brain : null; } }

    public BrainState CurrentState { get { return Brain != null ? Brain.State : BrainState.Idle; } }

    public bool IsSleeping { get { return Brain != null && Brain.IsSleeping; } }

    /// What the character is walking to do, or null.
    public BrainTask CurrentTask { get { return Brain != null ? Brain.CurrentTask : null; } }

    static readonly Cargo Nothing = new Cargo();

    /// What the character is carrying.
    public Cargo Cargo { get { return Brain != null ? Brain.Cargo : Nothing; } }

    /// Walking speed multiplier from the load (1 = normal).
    public float SpeedFactor { get { return _character != null ? _character.Body.SpeedFactor : 1f; } }

    /// Hours spent on the job today.
    public float JobHoursToday { get { return Brain != null ? Brain.JobHoursToday : 0f; } }
}
