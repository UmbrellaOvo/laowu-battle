using System.Collections.Generic;

namespace LaoWu.Core
{
    /// <summary>
    /// Read-only view of a match, implemented both by the authoritative Simulation (practice / host)
    /// and by ClientState (a match snapshot stream from the host). Rendering and HUD only need this.
    /// </summary>
    public interface IMatchView
    {
        MatchConfig Config { get; }
        List<Cat> Cats { get; }
        List<Vehicle> Vehicles { get; }
        List<LightSpot> Lights { get; }
        List<Prop> Props { get; }
        List<Critter> Critters { get; }
        List<GameEvent> Events { get; }
        MatchResult Result { get; }

        float Time { get; }
        float TimeRemaining { get; }
        int Tick { get; }
        GamePhase Phase { get; }

        RuleType ActiveRule { get; }
        RuleCategory ActiveRuleCategory { get; }
        RuleType PendingRule { get; }      // rule announced during the 5s preparation period (None when not preparing)
        float RulePrepLeft { get; }        // seconds left before the pending rule becomes active
        Vec2 MeteorPos { get; }            // incoming / last meteor impact position
        float MeteorTimer { get; }         // > 0 while a meteor is falling (seconds to impact)
        float MeteorFxTimer { get; }       // > 0 right after impact (explosion flash countdown)
        MapEventKind MapEvent { get; }     // large-scale event (train / tornado)
        Vec2 MapEventPos { get; }          // event position (train center / tornado center)
        Vec2 MapEventTarget { get; }       // event target (train end point)
        float MapEventTimer { get; }       // event total remaining time
        float MapEventWarn { get; }        // > 0 during the warning phase
        ulong BuildingDownMask { get; }    // bit i = Arena.Buildings[i] was smashed by the train
        int RuleTabooCatId { get; }
        float RuleTimeLeft { get; }
        float RuleDuration { get; }
        Vec2 RuleZoneCenter { get; }
        float RuleZoneRadius { get; }

        Vec2 GetPrevCatPos(int index);
        Vec2 GetPrevVehiclePos(int index);
    }
}
