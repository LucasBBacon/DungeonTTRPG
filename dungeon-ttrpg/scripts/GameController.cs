using System.Collections.Generic;
using Dungeon.Core;
using Godot;
using CoreEngine = Dungeon.Core.Engine;

namespace DungeonTTRPG;

/// <summary>
/// Owns the current game state. Turns input into commands for the rules core and plays the
/// events it returns, in order, one at a time. It never changes the state itself and decides
/// no rule: what is legal comes from <c>Engine.Apply</c> and <c>Queries</c>.
/// </summary>
public partial class GameController : Node3D
{
    private readonly Queue<GameEvent> _events = new();

    private GameState _state = DemoLevel.CreateState();
    private bool _playing;

    private BoardView _board = null!;
    private UnitView _hero = null!;
    private IsoCamera _camera = null!;
    private DecisionPanel _panel = null!;

    public override void _Ready()
    {
        _board = GetNode<BoardView>("BoardView");
        _hero = GetNode<UnitView>("UnitView");
        _camera = GetNode<IsoCamera>("IsoCamera");
        _panel = GetNode<DecisionPanel>("UI/DecisionPanel");

        _board.Build(_state.Map);
        _camera.Frame(_state.Map.Width, _state.Map.Height);
        _hero.Place(_state.FindUnit(DemoLevel.Hero)!.Pos);
        _hero.MoveFinished += PlayNext;
        _panel.OptionChosen += Answer;
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        // The action may be rebound to a key: then the target is whatever the pointer is over.
        if (@event.IsActionPressed("select"))
        {
            WalkTo(@event is InputEventMouse mouse ? mouse.Position : GetViewport().GetMousePosition());
        }
    }

    /// <summary>
    /// True while input must be ignored: the run has ended (the core refuses every command after it), events are still
    /// playing, or a decision is pending.
    /// </summary>
    private bool Busy => _state.Ended is not null || Animating || _state.Pending is not null;

    /// <summary>True while events from an accepted command are still being shown.</summary>
    private bool Animating => _playing || _events.Count > 0;

    private void WalkTo(Vector2 screen)
    {
        if (Busy)
        {
            return;
        }

        var target = GridCoords.Pick(_camera, screen, _board.DrawnHeight, BoardView.MaxDrawnHeight);
        if (target is null)
        {
            return;
        }

        var path = Queries.FindPath(_state, DemoLevel.Hero, target.Value);
        if (path is null)
        {
            return;
        }

        foreach (var dir in path.Value)
        {
            var queued = _events.Count;
            var error = Submit(new MoveCommand(DemoLevel.Hero, dir));
            if (error is CommandError.NoMovementLeft or CommandError.MovementDenied or CommandError.MovingTowardFear)
            {
                // Out of movement, or a condition forbids walking: stop quietly, the player can see why.
                break;
            }

            if (error != CommandError.None)
            {
                // The path came from the core's own query, so this means query and rules disagree.
                GD.PushWarning($"Move {dir} rejected mid-path: {error}");
                break;
            }

            // The step did not land where the path expects: out of combat a hero denied movement (Stunned, say) waits the
            // tick out in place (MoveDenied); in combat an opportunity attack may displace the hero (a Push) or kill it,
            // which ends the step's segment. The rest of the path no longer starts where the hero stands, so stop here;
            // the next click waits or walks again. A Receive comes after the step has landed: one that kills the hero ends
            // the run, so stop then too (the core refuses every command after it). The core's events say what happened;
            // the display computes no step.
            if (_state.Pending is not null || _state.Ended is not null || _state.FindUnit(DemoLevel.Hero) is null
                || !StepLanded(queued))
            {
                break;
            }
        }

        PlayNext();
    }

    private void Answer(int optionIndex)
    {
        if (_state.Ended is not null || Animating || _state.Pending is not { } pending)
        {
            return;
        }

        // An option key outside the offered range is rejected by the core and quietly ignored.
        if (Submit(new AnswerDecisionCommand(pending.Id, optionIndex)) == CommandError.None)
        {
            PlayNext();
        }
    }

    /// <summary>
    /// Applies a command. If the core accepts it, adopts the new state and queues its events.
    /// Returns the core's verdict: <see cref="CommandError.None"/> when accepted.
    /// </summary>
    /// <summary>
    /// True when the events queued since <paramref name="queued"/> show the hero's own step and no forced move of the hero
    /// (an opportunity attack's Push, say) after it.
    /// </summary>
    private bool StepLanded(int queued)
    {
        var moved = false;
        var index = 0;
        foreach (var e in _events)
        {
            if (index++ < queued)
            {
                continue;
            }

            if (e is UnitMoved step && step.Unit == DemoLevel.Hero)
            {
                moved = true;
            }
            else if (e is ForcedMoved forced && forced.Moved == DemoLevel.Hero)
            {
                return false;
            }
        }

        return moved;
    }

    private CommandError Submit(Command command)
    {
        var result = CoreEngine.Apply(_state, command);
        if (!result.Ok)
        {
            return result.Error;
        }

        _state = result.State;
        foreach (var e in result.Events)
        {
            _events.Enqueue(e);
        }

        return CommandError.None;
    }

    /// <summary>Plays queued events until one starts an animation; its end signal resumes playback.</summary>
    private void PlayNext()
    {
        _playing = true;
        while (_events.Count > 0)
        {
            if (Play(_events.Dequeue()))
            {
                return;
            }
        }

        _playing = false;
    }

    /// <summary>Shows one event. Returns true if it started an animation that must end before the next event.</summary>
    private bool Play(GameEvent e)
    {
        switch (e)
        {
            case UnitMoved moved when moved.Unit == DemoLevel.Hero:
                _hero.MoveTo(moved.To);
                return true;
            case UnitMoved:
                return false;   // the demo shows only the hero; another unit's move (a drag follow, say) has no sprite
            case DecisionRequested requested:
                _panel.Open(requested.Decision);
                return false;
            case DecisionResolved:
                _panel.Close();
                return false;
            case TileChanged changed:
                _board.SetTile(changed.Pos, changed.Tile);
                return false;
            case TickAdvanced:
                return false;   // the clock is not shown in M0
            case UnitStood:
            case ForcedMoved:
            case Collided:
                return false;   // a forced UnitMoved already animates above; these carry detail the client does not show yet
            case SkillContested:
                return false;   // M1-14a's skill contest roll; the demo shows no rolls yet
            case OpportunityAttacked:
                return false;   // M1-14b's opportunity-attack marker; the demo has no monsters, so no OA can reach it yet
            case AttackDeclared:
            case ExploitApplied:
            case VerbFired:
                return false;   // M1-16b and M1-16c-1 attack markers; the demo shows no rolls yet
            case MoveDenied:
                return false;   // the hero waited a tick where it stands; nothing to animate
            case ItemCreated:
            case ItemMoved:
            case ItemEquipped:
            case ItemMerged:
            case CoinChanged:
            case SupplyChanged:
            case ItemDropped:
            case ItemClaimed:
            case WeaponSetsSwapped:
            case ItemUsed:
            case ItemDestroyed:
                return false;   // the inventory and loot UI is M1-25's and M1-37's; the demo shows no items yet
            case ItemChargeSpent:
                return false;   // item charges show with M1-25's property UI
            case LungingGranted:
                return false;   // the Lunging UI is M1-25's
            case ArmourVerbFired:
                return false;   // the gear-line UI is M1-25's
            case HealApplied:
                return false;   // heal numbers are M1-25's
            case RestCompleted:
            case RestInterrupted:
                return false;   // their displays are M1-25's; the rest screen is M1-37's
            default:
                GD.PushWarning($"No display for event {e}");
                return false;
        }
    }
}
